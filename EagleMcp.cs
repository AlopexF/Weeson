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
sealed class EagleMcpConfiguration {public bool AllowWrites;public string TokenCipher="";}
static class EagleMcpConfig {
 static readonly string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarNotes","eagle-mcp.xml");
 static readonly byte[] entropy=Encoding.UTF8.GetBytes("PhoenixA.EagleMcp.v1");
 public static EagleMcpConfiguration Load(){var c=new EagleMcpConfiguration();if(!File.Exists(path))return c;var doc=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=65536}))doc.Load(reader);var root=doc.DocumentElement;if(root==null||root.Name!="eagleMcp")throw new InvalidDataException("Eagle MCP 配置格式无效；原配置已保留。");Boolean.TryParse(root.GetAttribute("allowWrites"),out c.AllowWrites);c.TokenCipher=root.GetAttribute("token");return c;}
 public static void Save(EagleMcpConfiguration c){if(String.IsNullOrEmpty(c.TokenCipher))c.TokenCipher=Protect(Convert.ToBase64String(RandomBytes(32)));string dir=Path.GetDirectoryName(path);Directory.CreateDirectory(dir);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{var settings=new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true};using(var w=XmlWriter.Create(temp,settings)){w.WriteStartDocument();w.WriteStartElement("eagleMcp");w.WriteAttributeString("allowWrites",c.AllowWrites.ToString());w.WriteAttributeString("token",c.TokenCipher);w.WriteEndElement();w.WriteEndDocument();}if(File.Exists(path))File.Replace(temp,path,null,true);else File.Move(temp,path);}finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}}
 static byte[] RandomBytes(int count){var bytes=new byte[count];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return bytes;}
 static string Protect(string value){return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),entropy,DataProtectionScope.CurrentUser));}
 public static string Token(EagleMcpConfiguration c){if(String.IsNullOrEmpty(c.TokenCipher)){Save(c);}try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(c.TokenCipher),entropy,DataProtectionScope.CurrentUser));}catch{throw new InvalidDataException("HTTP MCP 密钥无法解密。请重新生成本机密钥。");}}
 public static void RotateToken(EagleMcpConfiguration c){c.TokenCipher="";Save(c);}
}

static class EagleApi {
 const string baseUrl="http://127.0.0.1:41595/api/";
 static readonly Regex idPattern=new Regex("^[A-Za-z0-9_-]{6,64}$",RegexOptions.Compiled);
 public static bool ValidId(string id){return !String.IsNullOrWhiteSpace(id)&&idPattern.IsMatch(id);}
 static object Request(string route,string method="GET",object payload=null){
  if(route.Length>512||route.Contains("..")||!route.StartsWith("api/",StringComparison.Ordinal))throw new InvalidDataException("Eagle API 路径无效。");
  var req=(HttpWebRequest)WebRequest.Create(baseUrl+route.Substring(4));req.Method=method;req.Timeout=6000;req.ReadWriteTimeout=6000;req.AllowAutoRedirect=false;req.KeepAlive=false;
  if(payload!=null){req.ContentType="application/json";byte[] data=Encoding.UTF8.GetBytes(AiModels.Json().Serialize(payload));if(data.Length>1024*1024)throw new InvalidDataException("Eagle 请求超过大小上限。");req.ContentLength=data.Length;using(var stream=req.GetRequestStream())stream.Write(data,0,data.Length);}
  try{using(var response=(HttpWebResponse)req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){string json=reader.ReadToEnd();if(json.Length>6*1024*1024)throw new InvalidDataException("Eagle 返回数据过大。");var result=AiModels.Json().DeserializeObject(json);string status=Text(Field(result,"status"));if(status=="error")throw new InvalidOperationException("Eagle API 拒绝请求。");return Field(result,"data");}}
  catch(WebException ex){var response=ex.Response as HttpWebResponse;throw new InvalidOperationException("无法访问本机 Eagle API"+(response==null?"；请确认 Eagle 已启动。":" · HTTP "+(int)response.StatusCode),ex);}
 }
 static object Field(object value,string key){var d=value as IDictionary<string,object>;object v;return d!=null&&d.TryGetValue(key,out v)?v:null;}
 static string Text(object value){return value==null?"":Convert.ToString(value);}
 static object Pick(object item,params string[] names){var r=new Dictionary<string,object>();foreach(string name in names){var v=Field(item,name);if(v!=null)r[name]=v;}return r;}
 public static object Status(){return SafeStatus(Request("api/application/info"));}
 public static object Library(){return SafeLibrary(Request("api/library/info"));}
 internal static object SafeStatus(object data){return Pick(data,"version","appVersion","buildVersion","platform");}
 internal static object SafeLibrary(object data){return Pick(data,"id","name","modificationTime");}
 public static object ListItems(int offset,int limit,string keyword){string q="api/item/list?limit="+limit+"&offset="+offset;if(keyword!="")q+="&keyword="+Uri.EscapeDataString(keyword);var raw=Request(q);var rows=raw as object[];return (rows??new object[0]).Select(x=>Pick(x,"id","name","ext","size","tags","folders","annotation","url","width","height","star")).ToArray();}
 public static object Item(string id){if(!ValidId(id))throw new InvalidDataException("素材 ID 格式无效。");var raw=Request("api/item/info?id="+Uri.EscapeDataString(id));return Pick(raw,"id","name","ext","size","tags","folders","annotation","url","width","height","star","modificationTime");}
 public static object Folders(){var rows=Request("api/folder/list") as object[];return (rows??new object[0]).Select(x=>Pick(x,"id","name","description","parent")).ToArray();}
 public static object Tags(){object raw;try{raw=Request("api/tag/all");}catch{raw=Request("api/tag/list");}var rows=raw as object[];return (rows??new object[0]).Select(x=>x is string?(object)x:Pick(x,"name","count","groupId")).ToArray();}
 public static object Update(IDictionary<string,object> args){string id=Text(args.ContainsKey("id")?args["id"]:null);if(!ValidId(id))throw new InvalidDataException("素材 ID 格式无效。");var body=new Dictionary<string,object>{{"id",id}};bool changed=false;
  if(args.ContainsKey("tags")){var tags=args["tags"] as object[];if(tags==null||tags.Length>40||tags.Any(t=>Text(t).Length>64||Text(t).Any(Char.IsControl)))throw new InvalidDataException("标签须为最多 40 个、每个不超过 64 字符。");body["tags"]=tags.Select(Text).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();changed=true;}
  if(args.ContainsKey("annotation")){string value=Text(args["annotation"]);if(value.Length>5000||value.Any(c=>c=='\0'))throw new InvalidDataException("备注不能超过 5000 字符。");body["annotation"]=value;changed=true;}
  if(args.ContainsKey("url")){string value=Text(args["url"]);Uri uri;if(value!=""&&(!Uri.TryCreate(value,UriKind.Absolute,out uri)||!(uri.Scheme=="http"||uri.Scheme=="https")))throw new InvalidDataException("来源网址须为 HTTP 或 HTTPS。");body["url"]=value;changed=true;}
  if(args.ContainsKey("star")){int star;try{star=Convert.ToInt32(args["star"]);}catch{throw new InvalidDataException("星级须为 0 到 5。");}if(star<0||star>5)throw new InvalidDataException("星级须为 0 到 5。");body["star"]=star;changed=true;}
  if(!changed)throw new InvalidDataException("至少提供一个要更新的字段。");return Request("api/item/update","POST",body);
 }
}

static class EagleMcpProtocol {
 static Dictionary<string,object> D(params object[] pairs){var d=new Dictionary<string,object>();for(int i=0;i+1<pairs.Length;i+=2)d[Convert.ToString(pairs[i])]=pairs[i+1];return d;}
 static object Schema(object props,string[] required=null){var d=D("type","object","properties",props);if(required!=null)d["required"]=required;d["additionalProperties"]=false;return d;}
 static object Prop(string type,string description,object extra=null){var d=D("type",type,"description",description);var e=extra as IDictionary<string,object>;if(e!=null)foreach(var p in e)d[p.Key]=p.Value;return d;}
 public static object Tools(bool writes){var tools=new List<object>{
  D("name","eagle_status","description","读取本机 Eagle 版本与状态。","inputSchema",Schema(D())),
  D("name","eagle_library_info","description","读取当前 Eagle 资料库的名称和基本信息。","inputSchema",Schema(D())),
  D("name","eagle_list_items","description","分页列出素材；每次最多 100 项，不返回本机绝对路径。","inputSchema",Schema(D("offset",Prop("integer","分页偏移。",D("minimum",0)),"limit",Prop("integer","每页 1 到 100 项。",D("minimum",1,"maximum",100))))),
  D("name","eagle_search_items","description","按关键词搜索 Eagle 素材；只返回元数据，不读取原图。","inputSchema",Schema(D("query",Prop("string","搜索词，最多 160 字符。",D("maxLength",160)),"limit",Prop("integer","最多 100 项。",D("minimum",1,"maximum",100))))),
  D("name","eagle_get_item","description","按 ID 读取一项素材的标题、标签、文件夹和尺寸等元数据。","inputSchema",Schema(D("id",Prop("string","素材 ID。",D("minLength",6,"maxLength",64))),new[]{"id"})),
  D("name","eagle_list_folders","description","列出 Eagle 文件夹和层级。","inputSchema",Schema(D())),
  D("name","eagle_list_tags","description","列出 Eagle 标签。","inputSchema",Schema(D()))
 };
  if(writes)tools.Add(D("name","eagle_update_item","description","更新素材标签、备注、来源网址或星级。此操作会修改 Eagle 元数据；不会删除文件或改写原图。","inputSchema",Schema(D("id",Prop("string","素材 ID。"),"tags",Prop("array","替换为这些标签。",D("items",D("type","string","maxLength",64),"maxItems",40)),"annotation",Prop("string","备注，最多 5000 字符。",D("maxLength",5000)),"url",Prop("string","HTTP/HTTPS 来源网址。",D("maxLength",2048)),"star",Prop("integer","0 到 5 星。",D("minimum",0,"maximum",5))),new[]{"id"})));
  return tools.ToArray();
 }
 public static string Process(string line,bool writes){
  if(line==null||line.Length>1024*1024)return "";
  var json=AiModels.Json();object request;try{request=json.DeserializeObject(line);}catch{return Error(null,-32700,"Invalid JSON");}
  object id=Get(request,"id"),methodObj=Get(request,"method");string method=Convert.ToString(methodObj??"");if(method.StartsWith("notifications/",StringComparison.Ordinal))return "";
  try{object result;
   if(method=="initialize")result=D("protocolVersion","2025-03-26","capabilities",D("tools",D("listChanged",false)),"serverInfo",D("name","phoenix-eagle-mcp","title","凤凰座A Eagle MCP","version","1.0.0"));
   else if(method=="ping")result=D();
   else if(method=="tools/list")result=D("tools",Tools(writes));
   else if(method=="tools/call")result=Call(Get(Get(request,"params"),"name"),Get(Get(request,"params"),"arguments"),writes);
   else if(id==null)return "";else return Error(id,-32601,"Method not found");
   return json.Serialize(D("jsonrpc","2.0","id",id,"result",result));
  }catch(Exception ex){if(method=="tools/call")return json.Serialize(D("jsonrpc","2.0","id",id,"result",D("isError",true,"content",new[]{D("type","text","text",SafeError(ex))})));return Error(id,-32602,SafeError(ex));}
 }
 static object Call(object nameValue,object argsValue,bool writes){string name=Convert.ToString(nameValue??"");var args=argsValue as IDictionary<string,object>??new Dictionary<string,object>();object data;
  switch(name){case "eagle_status":data=EagleApi.Status();break;case "eagle_library_info":data=EagleApi.Library();break;
   case "eagle_list_items":data=EagleApi.ListItems(Int(args,"offset",0,1000000),Int(args,"limit",20,100),"");break;
   case "eagle_search_items":string q=StringArg(args,"query",160,true);data=EagleApi.ListItems(0,Int(args,"limit",20,100),q);break;
   case "eagle_get_item":data=EagleApi.Item(StringArg(args,"id",64,true));break;case "eagle_list_folders":data=EagleApi.Folders();break;case "eagle_list_tags":data=EagleApi.Tags();break;
   case "eagle_update_item":if(!writes)throw new InvalidOperationException("写入工具已关闭；请在凤凰座A的 Eagle MCP 设置里启用。 ");data=EagleApi.Update(args);break;
   default:throw new InvalidOperationException("未启用此 MCP 工具。");
  }
  string text=AiModels.Json().Serialize(data);if(text.Length>600000)text=text.Substring(0,600000)+"…（内容已截断）";return D("content",new[]{D("type","text","text",text)},"structuredContent",data);
 }
 static int Int(IDictionary<string,object> args,string key,int fallback,int max){object v;if(!args.TryGetValue(key,out v)||v==null)return fallback;int n;try{n=Convert.ToInt32(v);}catch{throw new InvalidDataException("参数 "+key+" 须为整数。");}if(n<0||n>max)throw new InvalidDataException("参数 "+key+" 超出允许范围。");return n;}
 static string StringArg(IDictionary<string,object> args,string key,int max,bool required){object v;if(!args.TryGetValue(key,out v)||v==null){if(required)throw new InvalidDataException("缺少参数 "+key+"。");return "";}string s=Convert.ToString(v);if(s.Length>max||s.Any(Char.IsControl))throw new InvalidDataException("参数 "+key+" 无效或超长。");return s.Trim();}
 static object Get(object obj,string key){var d=obj as IDictionary<string,object>;object v;return d!=null&&d.TryGetValue(key,out v)?v:null;}
 static string Error(object id,int code,string message){return AiModels.Json().Serialize(D("jsonrpc","2.0","id",id,"error",D("code",code,"message",message)));}
 static string SafeError(Exception ex){return ex is InvalidDataException||ex is InvalidOperationException?ex.Message:"请求失败 · "+ex.GetType().Name;}
}

sealed class EagleMcpHost:IDisposable {
 readonly HttpListener listener=new HttpListener();readonly string token;readonly Func<bool> writes;volatile bool stopped;
 public const int Port=47892;
 public EagleMcpHost(string token,Func<bool> writes){this.token=token;this.writes=writes;listener.Prefixes.Add("http://127.0.0.1:"+Port+"/mcp/");}
 public void Start(){listener.Start();Task.Run((Action)AcceptLoop);}
 void AcceptLoop(){while(!stopped){HttpListenerContext context=null;try{context=listener.GetContext();}catch{if(stopped)return;continue;}Task.Run(()=>Respond(context));}}
 void Respond(HttpListenerContext c){try{
  if(!c.Request.IsLocal){c.Response.StatusCode=403;return;}
  string origin=c.Request.Headers["Origin"];if(!String.IsNullOrEmpty(origin)&&!Regex.IsMatch(origin,@"^https?://(localhost|127\.0\.0\.1)(:\d+)?$",RegexOptions.IgnoreCase)){c.Response.StatusCode=403;return;}
  if(!String.Equals(c.Request.HttpMethod,"POST",StringComparison.OrdinalIgnoreCase)){c.Response.StatusCode=405;return;}
  if(c.Request.ContentLength64<0||c.Request.ContentLength64>1024*1024){c.Response.StatusCode=413;return;}
  string auth=c.Request.Headers["Authorization"];if(auth!="Bearer "+token){c.Response.StatusCode=401;return;}
  string body;using(var reader=new StreamReader(c.Request.InputStream,Encoding.UTF8)){body=reader.ReadToEnd();}if(body.Length>1024*1024){c.Response.StatusCode=413;return;}string response=EagleMcpProtocol.Process(body,writes());if(response==""){c.Response.StatusCode=202;return;}byte[] bytes=Encoding.UTF8.GetBytes(response);c.Response.StatusCode=200;c.Response.ContentType="application/json; charset=utf-8";c.Response.ContentLength64=bytes.Length;c.Response.OutputStream.Write(bytes,0,bytes.Length);
 }catch{try{c.Response.StatusCode=500;}catch{}}finally{try{c.Response.Close();}catch{}}}
 public void Dispose(){stopped=true;try{listener.Stop();listener.Close();}catch{}}
}

static class EagleMcp {
 public static int RunStdio(){try{var config=EagleMcpConfig.Load();string line;while((line=ReadLineBounded(1024*1024))!=null){string result=EagleMcpProtocol.Process(line,config.AllowWrites);if(result.Length>0){Console.Out.WriteLine(result);Console.Out.Flush();}}return 0;}catch{return 1;}}
 static string ReadLineBounded(int max){var b=new StringBuilder();while(true){int c=Console.In.Read();if(c<0)return b.Length==0?null:b.ToString();if(c=='\n')return b.ToString().TrimEnd('\r');if(b.Length>=max)return "{";b.Append((char)c);}}
 public static string StdioConfig(){string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;return AiModels.Json().Serialize(new Dictionary<string,object>{{"mcpServers",new Dictionary<string,object>{{"phoenix-eagle",new Dictionary<string,object>{{"command",exe},{"args",new[]{"--mcp"}}}}}}});}
 public static string HttpConfig(string token){return AiModels.Json().Serialize(new Dictionary<string,object>{{"mcpServers",new Dictionary<string,object>{{"phoenix-eagle",new Dictionary<string,object>{{"url","http://127.0.0.1:"+EagleMcpHost.Port+"/mcp/"},{"headers",new Dictionary<string,object>{{"Authorization","Bearer "+token}}}}}}}});}
}
