using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml;
sealed class AiProfile {
 public string Id="",Name="",Provider="codex",Endpoint="",Model="",KeyCipher="";
 public AiProfile Copy(){return (AiProfile)MemberwiseClone();}
}
sealed class AiConfiguration {public string Active="codex";public List<AiProfile> Profiles=new List<AiProfile>();}
static class AiModels {
 static readonly object gate=new object();
 static string Root{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarNotes");}}
 static string FilePath{get{return Path.Combine(Root,"models.xml");}}
 static readonly byte[] entropy=Encoding.UTF8.GetBytes("PhoenixA.ModelProfile.v1");
 public static AiConfiguration Load(){
  lock(gate){var config=new AiConfiguration();if(File.Exists(FilePath)){
   var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024};var doc=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(FilePath,settings))doc.Load(reader);
   var root=doc.DocumentElement;if(root==null||root.Name!="models")throw new InvalidDataException("模型配置格式无效；原配置已保留。");config.Active=Attr(root,"active","codex");
   foreach(XmlNode node in root.SelectNodes("profile")){var p=new AiProfile{Id=Attr(node,"id",""),Name=Attr(node,"name",""),Provider=Attr(node,"provider",""),Endpoint=Attr(node,"endpoint",""),Model=Attr(node,"model",""),KeyCipher=Attr(node,"key","")};if(!ValidProfile(p))throw new InvalidDataException("模型配置中包含无效项目；旧配置已保留，请检查或恢复备份。");config.Profiles.Add(p);}
  }
  if(!config.Profiles.Any(p=>p.Id=="codex"))config.Profiles.Insert(0,new AiProfile{Id="codex",Name="Codex 登录",Provider="codex"});
  if(!config.Profiles.Any(p=>p.Id==config.Active))config.Active="codex";return config;
  }
 }
 static string Attr(XmlNode node,string name,string fallback){var a=node.Attributes==null?null:node.Attributes[name];return a==null?fallback:a.Value;}
 static bool ValidProfile(AiProfile p){return p.Id.Length>0&&p.Id.Length<=64&&p.Name.Length>0&&p.Name.Length<=80&&new[]{"codex","openai","anthropic","gemini","openai-compatible"}.Contains(p.Provider)&&p.Endpoint.Length<=500&&p.Model.Length<=160&&p.KeyCipher.Length<=8192;}
 public static void Save(AiConfiguration config){
  if(config==null||config.Profiles==null||config.Profiles.Count>20||!config.Profiles.Any(p=>p.Id==config.Active)||config.Profiles.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=config.Profiles.Count)throw new InvalidDataException("模型配置无效。");
  lock(gate){Directory.CreateDirectory(Root);string temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";try{
   var settings=new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true};using(var writer=XmlWriter.Create(temp,settings)){writer.WriteStartDocument();writer.WriteStartElement("models");writer.WriteAttributeString("active",config.Active);foreach(var p in config.Profiles){if(!ValidProfile(p))throw new InvalidDataException("模型名称、端点或供应商无效。");writer.WriteStartElement("profile");writer.WriteAttributeString("id",p.Id);writer.WriteAttributeString("name",p.Name);writer.WriteAttributeString("provider",p.Provider);writer.WriteAttributeString("endpoint",p.Endpoint);writer.WriteAttributeString("model",p.Model);writer.WriteAttributeString("key",p.KeyCipher);writer.WriteEndElement();}writer.WriteEndElement();writer.WriteEndDocument();}
   AtomicReplace(temp,FilePath);
  }finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}}
 }
 static void AtomicReplace(string temp,string path){if(!File.Exists(path)){File.Move(temp,path);return;}string swap=path+"."+Guid.NewGuid().ToString("N")+".old";try{File.Replace(temp,path,swap,true);}finally{try{if(File.Exists(swap))File.Delete(swap);}catch{}}}
 public static string Protect(string value){if(String.IsNullOrEmpty(value))return "";return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),entropy,DataProtectionScope.CurrentUser));}
 public static string Unprotect(string value){if(String.IsNullOrEmpty(value))return "";try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value),entropy,DataProtectionScope.CurrentUser));}catch{throw new InvalidDataException("API 密钥无法由当前 Windows 用户解密。请重新输入密钥；旧配置不会被重置。");}}
 public static AiProfile Active(){var config=Load();return config.Profiles.First(p=>p.Id==config.Active).Copy();}
 public static string ActiveName(){try{return Active().Name;}catch{return "Codex 登录";}}
 public static string RunImages(string prompt,IEnumerable<string> paths,CancellationToken token){
  var profile=Active();if(profile.Provider=="codex")return Cloud.RunImages(prompt,paths,token);
  string key=Unprotect(profile.KeyCipher);if(key.Length<8)throw new InvalidOperationException("请先在 AI 模型套件中保存此供应商的 API 密钥。");
  string endpoint=ValidateEndpoint(profile.Provider,profile.Endpoint);if(profile.Model.Trim().Length==0)throw new InvalidOperationException("请先设置此模型的模型 ID。");
  var files=paths.Take(25).ToList();long total=0;foreach(string path in files){var info=new FileInfo(path);if(!info.Exists)throw new FileNotFoundException("缩略图不存在。");total+=info.Length;if(info.Length>8*1024*1024)throw new InvalidDataException("单张缩略图超过 8 MB。请先降低图库缩略图大小。");}if(total>24*1024*1024)throw new InvalidDataException("本次缩略图总量超过 24 MB。");
  ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
  string url,body;var headers=new Dictionary<string,string>();
  if(profile.Provider=="anthropic"){
   url=endpoint.TrimEnd('/')+"/v1/messages";headers["x-api-key"]=key;headers["anthropic-version"]="2023-06-01";
   var content=new List<object>();content.Add(new Dictionary<string,object>{{"type","text"},{"text",prompt}});foreach(string path in files)content.Add(ImageBlock(path,true));
   body=Json().Serialize(new Dictionary<string,object>{{"model",profile.Model},{"max_tokens",4096},{"messages",new object[]{new Dictionary<string,object>{{"role","user"},{"content",content.ToArray()}}}}});
  }else if(profile.Provider=="gemini"){
   url=endpoint.TrimEnd('/')+"/v1beta/models/"+Uri.EscapeDataString(profile.Model)+":generateContent";headers["x-goog-api-key"]=key;
   var parts=new List<object>();parts.Add(new Dictionary<string,object>{{"text",prompt}});foreach(string path in files)parts.Add(ImageBlock(path,false));body=Json().Serialize(new Dictionary<string,object>{{"contents",new object[]{new Dictionary<string,object>{{"parts",parts.ToArray()}}}}});
  }else{
   url=endpoint.TrimEnd('/')+(endpoint.TrimEnd('/').EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase)?"":"/chat/completions");headers["Authorization"]="Bearer "+key;
   var content=new List<object>();content.Add(new Dictionary<string,object>{{"type","text"},{"text",prompt}});foreach(string path in files){byte[] data=File.ReadAllBytes(path);content.Add(new Dictionary<string,object>{{"type","image_url"},{"image_url",new Dictionary<string,object>{{"url","data:"+Mime(path)+";base64,"+Convert.ToBase64String(data)}}}});}
   body=Json().Serialize(new Dictionary<string,object>{{"model",profile.Model},{"messages",new object[]{new Dictionary<string,object>{{"role","user"},{"content",content.ToArray()}}}}});
  }
  string response=Post(url,body,headers,token);return ExtractResponse(profile.Provider,response);
 }
 static Dictionary<string,object> ImageBlock(string path,bool anthropic){byte[] data=File.ReadAllBytes(path);if(anthropic)return new Dictionary<string,object>{{"type","image"},{"source",new Dictionary<string,object>{{"type","base64"},{"media_type",Mime(path)},{"data",Convert.ToBase64String(data)}}}};return new Dictionary<string,object>{{"inlineData",new Dictionary<string,object>{{"mimeType",Mime(path)},{"data",Convert.ToBase64String(data)}}}};}
 static string Mime(string p){string e=Path.GetExtension(p).ToLowerInvariant();return e==".jpg"||e==".jpeg"?"image/jpeg":e==".webp"?"image/webp":"image/png";}
 static string ValidateEndpoint(string provider,string value){Uri uri;if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||uri.UserInfo.Length>0||uri.Query.Length>0||uri.Fragment.Length>0||!(uri.Scheme==Uri.UriSchemeHttps||(uri.Scheme==Uri.UriSchemeHttp&&(uri.IsLoopback||uri.Host=="localhost"))))throw new InvalidDataException("模型端点须使用 HTTPS；仅允许 localhost 使用 HTTP。");if(provider!="openai-compatible"&&uri.Host.Length==0)throw new InvalidDataException("模型端点无效。");return uri.ToString().TrimEnd('/');}
 public static string ValidateEndpointForUi(string provider,string value){if(!new[]{"openai","anthropic","gemini","openai-compatible"}.Contains(provider))throw new InvalidDataException("模型供应商无效。");return ValidateEndpoint(provider,value);}
 static string Post(string url,string body,Dictionary<string,string> headers,CancellationToken token){
  var req=(HttpWebRequest)WebRequest.Create(url);req.Method="POST";req.ContentType="application/json";req.Timeout=150000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;req.KeepAlive=false;foreach(var h in headers)req.Headers[h.Key]=h.Value;
  using(token.Register(()=>{try{req.Abort();}catch{}}))try{byte[] bytes=Encoding.UTF8.GetBytes(body);req.ContentLength=bytes.Length;using(var stream=req.GetRequestStream()){stream.Write(bytes,0,bytes.Length);}using(var response=(HttpWebResponse)req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){string text=reader.ReadToEnd();if(text.Length>4*1024*1024)throw new InvalidDataException("模型回复超过大小上限。");return text;}}
  catch(WebException ex){if(token.IsCancellationRequested)throw new OperationCanceledException(token);var response=ex.Response as HttpWebResponse;string code=response==null?"连接失败":"HTTP "+(int)response.StatusCode;throw new InvalidOperationException("模型请求未完成（"+code+"）。请检查模型 ID、密钥和供应商额度。",ex);}
 }
 static string ExtractResponse(string provider,string json){object root=Json().DeserializeObject(json);if(provider=="anthropic"){var blocks=Get(root,"content") as object[];return String.Join("\n",(blocks??new object[0]).Select(x=>Str(Get(x,"text"))).Where(x=>x.Length>0));}
  if(provider=="gemini"){var candidates=Get(root,"candidates") as object[];if(candidates==null||candidates.Length==0)throw new InvalidDataException("模型没有返回可用内容。");var content=Get(candidates[0],"content");var parts=Get(content,"parts") as object[];return String.Join("\n",(parts??new object[0]).Select(x=>Str(Get(x,"text"))).Where(x=>x.Length>0));}
  var choices=Get(root,"choices") as object[];if(choices==null||choices.Length==0)throw new InvalidDataException("模型没有返回可用内容。");return Str(Get(Get(choices[0],"message"),"content"));
 }
 static object Get(object obj,string key){var d=obj as IDictionary<string,object>;object value;return d!=null&&d.TryGetValue(key,out value)?value:null;}
 static string Str(object value){return value==null?"":Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture);}
 internal static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=4*1024*1024,RecursionLimit=32};}
}
