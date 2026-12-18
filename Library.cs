using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Serialization;

public class ArtItem {
 public string Key,Title,Original,Ext,Album="",Tags="",Comment="",Source="",Palette="";
 public List<ArtAnnotation> Annotations=new List<ArtAnnotation>();
 public List<string> AdditionalAlbums=new List<string>();
 public int Width,Height,Rating;
 public long Length;
 public DateTime Imported;
 public bool Trash;
 public string[] Labels(){return Split(Tags);}
 public string[] Folders(){return new[]{Album}.Concat(AdditionalAlbums??new List<string>()).Select(Folder).Where(a=>a!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
 public static string[] Split(string s){return Regex.Split(s??"",@"[,，;；、\r\n]+").Select(t=>t.Trim().TrimStart('#')).Where(t=>t.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
 public static string Folder(string s){return string.Join("/",(s??"").Replace('\\','/').Split('/').Select(t=>t.Trim()).Where(t=>t.Length>0));}
 public ArtItem Copy(){var item=(ArtItem)MemberwiseClone();item.Annotations=(Annotations??new List<ArtAnnotation>()).Where(a=>a!=null).Select(a=>a.Copy()).ToList();item.AdditionalAlbums=(AdditionalAlbums??new List<string>()).ToList();return item;}
 public string Info(){return Width+" × "+Height+"   ·   "+Ext.TrimStart('.').ToUpperInvariant()+"   ·   "+(Length<1048576?(Length/1024d).ToString("0.#")+" KB":(Length/1048576d).ToString("0.#")+" MB");}
 public string Link(string path){return "!["+Regex.Replace(Title,@"[\[\]\r\n]","")+"]("+new Uri(path).AbsoluteUri.Replace("(","%28").Replace(")","%29")+")";}
}
public class SmartFolderRule{
 public string Id="",Name="",TitleContains="",TagContains="",Color="",Extension="",AutoTags="";
 public bool MatchAny;
}
public class ArtAnnotation{
 public double X,Y;
 public string Text="";
 public ArtAnnotation Copy(){return new ArtAnnotation{X=X,Y=Y,Text=Text};}
}
public class SavedWorkflow{
 public string Id="",Name="",Steps="";
}
public class TagCatalogEntry{
 public string Name="",Group="";
 public DateTime LastUsedUtc;
}
class ImportResult {
 public int Duplicates,Skipped;public bool Stopped;
 public List<ArtItem> Added=new List<ArtItem>();
 public string LastError="";
 public void Skip(string err){Skipped++;LastError=err;}
 public string Report(){return (Stopped?"已停止 · ":"")+"新增 "+Added.Count+" 张    重复 "+Duplicates+" 张    跳过 "+Skipped+" 项";}
}
partial class ArtLibrary {
 public readonly string Root;
 public List<ArtItem> Items=new List<ArtItem>();
 public List<SmartFolderRule> SmartFolders=new List<SmartFolderRule>();
 public List<SavedWorkflow> Workflows=new List<SavedWorkflow>();
 public List<TagCatalogEntry> TagCatalog=new List<TagCatalogEntry>();
 string Index{get{return Path.Combine(Root,"StarNotes.xml");}}
 string SmartIndex{get{return Path.Combine(Root,"SmartFolders.xml");}}
 string ActionsIndex{get{return Path.Combine(Root,"Actions.xml");}}
 string TagsIndex{get{return Path.Combine(Root,"Tags.xml");}}
 string token="",smartToken="",actionsToken="",tagsToken="";
 static XmlSerializer ser=new XmlSerializer(typeof(List<ArtItem>));
 static XmlSerializer smartSer=new XmlSerializer(typeof(List<SmartFolderRule>));
 static XmlSerializer actionsSer=new XmlSerializer(typeof(List<SavedWorkflow>));
 static XmlSerializer tagsSer=new XmlSerializer(typeof(List<TagCatalogEntry>));
 public const string Types=".jpg .jpeg .png .bmp .gif .tif .tiff .webp .jfif";
 public ArtLibrary(string root){Root=Path.GetFullPath(root);if(File.Exists(Index))Load();LoadSmartFolders();LoadWorkflows();LoadTagCatalog();}
 public string Original(ArtItem it){return Path.Combine(Root,"Images",it.Key.Substring(0,2),it.Key+it.Ext);}
 public string Thumb(ArtItem it){return Path.Combine(Root,"Thumbs",it.Key.Substring(0,2),it.Key+".png");}
 public static string Digest(Stream input){using(var alg=SHA256.Create())return BitConverter.ToString(alg.ComputeHash(input)).Replace("-","").ToLowerInvariant();}
 static string Fingerprint(string path){if(!File.Exists(path))return "";using(var stream=File.OpenRead(path))return Digest(stream);}
 void Load(){
  var data=File.ReadAllBytes(Index);
  using(var content=new MemoryStream(data)){
   token=Digest(content);content.Position=0;
   using(var reader=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))Items=(List<ArtItem>)ser.Deserialize(reader);
  }
  var known=new HashSet<string>();
  foreach(var it in Items){
   if(it==null||!Regex.IsMatch(it.Key??"","^[a-f0-9]{64}$")||!known.Add(it.Key)||!Types.Split(' ').Contains(it.Ext)||it.Width<=0||it.Height<=0||it.Rating<0||it.Rating>5||string.IsNullOrEmpty(it.Title))throw new InvalidDataException("素材索引格式有误，未覆盖原文件。");
   it.Palette=string.Join(" ",(it.Palette??"").Split(' ').Where(k=>Regex.IsMatch(k,"^#[0-9A-Fa-f]{6}$")));
   it.Original=it.Original??it.Title;it.Tags=it.Tags??"";it.Album=it.Album??"";it.Comment=it.Comment??"";it.Source=it.Source??"";it.Annotations=it.Annotations??new List<ArtAnnotation>();it.AdditionalAlbums=it.AdditionalAlbums??new List<string>();it.AdditionalAlbums=it.AdditionalAlbums.Select(ArtItem.Folder).Where(a=>a!="").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   if(it.Annotations.Count>500||it.Annotations.Any(a=>a==null||a.X<0||a.X>1||a.Y<0||a.Y>1||String.IsNullOrWhiteSpace(a.Text)||a.Text.Length>500))throw new InvalidDataException("图片标注数据无效；未覆盖原文件。");
  }
 }
 void LoadSmartFolders(){
  if(!File.Exists(SmartIndex))return;
  var data=File.ReadAllBytes(SmartIndex);
  using(var content=new MemoryStream(data)){
   smartToken=Digest(content);content.Position=0;
   using(var reader=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))SmartFolders=(List<SmartFolderRule>)smartSer.Deserialize(reader);
  }
  ValidateSmartFolders(SmartFolders);
 }
 static void ValidateSmartFolders(List<SmartFolderRule> rules){
  if(rules==null||rules.Count>100)throw new InvalidDataException("智能资料夹索引格式有误。");
  var ids=new HashSet<string>(StringComparer.Ordinal);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var rule in rules){
   if(rule==null||!Regex.IsMatch(rule.Id??"","^[a-f0-9]{32}$")||!ids.Add(rule.Id)||String.IsNullOrWhiteSpace(rule.Name)||rule.Name.Trim().Length>60||!names.Add(rule.Name.Trim())||rule.TitleContains==null||rule.TitleContains.Length>120||rule.TagContains==null||rule.TagContains.Length>80||rule.Color==null||!(rule.Color==""||Regex.IsMatch(rule.Color,"^#[0-9A-Fa-f]{6}$"))||rule.Extension==null||!(rule.Extension==""||Types.Split(' ').Contains(rule.Extension,StringComparer.OrdinalIgnoreCase))||rule.AutoTags==null||rule.AutoTags.Length>750)throw new InvalidDataException("智能资料夹规则无效；未覆盖原文件。");
  }
 }
 public void SaveSmartFolders(List<SmartFolderRule> next){
  ValidateSmartFolders(next);Directory.CreateDirectory(Root);
  using(var locked=File.Open(Path.Combine(Root,"StarNotes.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
   if(Fingerprint(SmartIndex)!=smartToken)throw new IOException("智能资料夹已被另一个窗口更新。请按 F5 刷新后重试。");
   var tmp=Path.Combine(Root,"smart-"+Guid.NewGuid().ToString("N")+".tmp");
   try{
    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){smartSer.Serialize(f,next);f.Flush(true);}
    var stamp=Fingerprint(tmp);
    if(File.Exists(SmartIndex))File.Replace(tmp,SmartIndex,SmartIndex+".bak",true);else File.Move(tmp,SmartIndex);
    smartToken=stamp;SmartFolders=next;
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 void LoadWorkflows(){
  if(!File.Exists(ActionsIndex))return;var data=File.ReadAllBytes(ActionsIndex);
  using(var content=new MemoryStream(data)){actionsToken=Digest(content);content.Position=0;using(var reader=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))Workflows=(List<SavedWorkflow>)actionsSer.Deserialize(reader);}
  ValidateWorkflows(Workflows);
 }
 static void ValidateWorkflows(List<SavedWorkflow> list){
  if(list==null||list.Count>100)throw new InvalidDataException("动作工作流索引格式有误。");var ids=new HashSet<string>(StringComparer.Ordinal);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var workflow in list)if(workflow==null||!Regex.IsMatch(workflow.Id??"","^[a-f0-9]{32}$")||!ids.Add(workflow.Id)||String.IsNullOrWhiteSpace(workflow.Name)||workflow.Name.Trim().Length>60||!names.Add(workflow.Name.Trim())||workflow.Steps==null||workflow.Steps.Split(',').Length<1||workflow.Steps.Split(',').Length>4||workflow.Steps.Split(',').Any(step=>!new[]{"分类","标签","命名","描述"}.Contains(step)))throw new InvalidDataException("动作工作流无效；未覆盖原文件。");
 }
 public void SaveWorkflows(List<SavedWorkflow> next){
  ValidateWorkflows(next);Directory.CreateDirectory(Root);
  using(var locked=File.Open(Path.Combine(Root,"StarNotes.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
   if(Fingerprint(ActionsIndex)!=actionsToken)throw new IOException("动作工作流已被另一个窗口更新。请按 F5 刷新后重试。");
   var tmp=Path.Combine(Root,"actions-"+Guid.NewGuid().ToString("N")+".tmp");
   try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){actionsSer.Serialize(f,next);f.Flush(true);}var stamp=Fingerprint(tmp);if(File.Exists(ActionsIndex))File.Replace(tmp,ActionsIndex,ActionsIndex+".bak",true);else File.Move(tmp,ActionsIndex);actionsToken=stamp;Workflows=next;}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 void LoadTagCatalog(){
  if(!File.Exists(TagsIndex))return;var data=File.ReadAllBytes(TagsIndex);
  using(var content=new MemoryStream(data)){tagsToken=Digest(content);content.Position=0;using(var reader=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2*1024*1024}))TagCatalog=(List<TagCatalogEntry>)tagsSer.Deserialize(reader);}
  ValidateTagCatalog(TagCatalog);
 }
 static void ValidateTagCatalog(List<TagCatalogEntry> entries){
  if(entries==null||entries.Count>10000)throw new InvalidDataException("标签整理索引格式有误；未覆盖原文件。");var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var entry in entries)if(entry==null||String.IsNullOrWhiteSpace(entry.Name)||entry.Name.Trim().Length>80||!seen.Add(entry.Name.Trim())||entry.Group==null||entry.Group.Length>60)throw new InvalidDataException("标签分组数据无效；未覆盖原文件。");
 }
 public void SaveTagCatalog(List<TagCatalogEntry> next){
  ValidateTagCatalog(next);Directory.CreateDirectory(Root);
  using(var locked=File.Open(Path.Combine(Root,"StarNotes.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
   if(Fingerprint(TagsIndex)!=tagsToken)throw new IOException("标签分组已被另一个窗口更新。请按 F5 刷新后重试。");
   var tmp=Path.Combine(Root,"tags-"+Guid.NewGuid().ToString("N")+".tmp");
   try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){tagsSer.Serialize(f,next);f.Flush(true);}var stamp=Fingerprint(tmp);if(File.Exists(TagsIndex))File.Replace(tmp,TagsIndex,TagsIndex+".bak",true);else File.Move(tmp,TagsIndex);tagsToken=stamp;TagCatalog=next;}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 public void MarkTagUsed(string tag){
  tag=(tag??"").Trim();if(tag==""||tag.Length>80)return;var next=TagCatalog.Select(x=>new TagCatalogEntry{Name=x.Name,Group=x.Group,LastUsedUtc=x.LastUsedUtc}).ToList();var entry=next.FirstOrDefault(x=>String.Equals(x.Name,tag,StringComparison.OrdinalIgnoreCase));if(entry==null){entry=new TagCatalogEntry{Name=tag};next.Add(entry);}entry.LastUsedUtc=DateTime.UtcNow;SaveTagCatalog(next);
 }
 public void SetTagGroup(string tag,string group){
  tag=(tag??"").Trim();group=(group??"").Trim();if(tag==""||tag.Length>80||group.Length>60||group.Any(Char.IsControl))throw new InvalidDataException("标签或分组名称无效。");var next=TagCatalog.Select(x=>new TagCatalogEntry{Name=x.Name,Group=x.Group,LastUsedUtc=x.LastUsedUtc}).ToList();var entry=next.FirstOrDefault(x=>String.Equals(x.Name,tag,StringComparison.OrdinalIgnoreCase));if(entry==null){entry=new TagCatalogEntry{Name=tag};next.Add(entry);}entry.Group=group;SaveTagCatalog(next);
 }
 public void Commit(List<ArtItem> next){
  Directory.CreateDirectory(Root);
  using(var locked=File.Open(Path.Combine(Root,"StarNotes.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
   if(Fingerprint(Index)!=token)throw new IOException("此图库已被另一个窗口更新。请按 F5 刷新后重试。");
   var tmp=Path.Combine(Root,"index-"+Guid.NewGuid().ToString("N")+".tmp");
   try{
    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){ser.Serialize(f,next);f.Flush(true);}
    var stamp=Fingerprint(tmp);
    if(File.Exists(Index))File.Replace(tmp,Index,Index+".bak",true);else File.Move(tmp,Index);
    token=stamp;Items=next;
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 public void Edit(HashSet<string> ids,Action<ArtItem> edit){
  var next=Items.Select(i=>{if(!ids.Contains(i.Key))return i;var clone=i.Copy();edit(clone);return clone;}).ToList();
  Commit(next);
 }
 public void MergeTo(string keepKey,IEnumerable<string> duplicateKeys){
  var keys=new HashSet<string>(duplicateKeys??new string[0],StringComparer.Ordinal);if(keys.Count==0||keys.Contains(keepKey))throw new InvalidDataException("请为合并选择一个保留素材和至少一个重复候选。");
  var keep=Items.FirstOrDefault(x=>x.Key==keepKey&&!x.Trash);if(keep==null)throw new InvalidOperationException("保留素材已不存在或已在回收站。");var duplicates=Items.Where(x=>keys.Contains(x.Key)&&!x.Trash).ToList();if(duplicates.Count!=keys.Count)throw new InvalidOperationException("部分候选已不存在或已在回收站，请重新扫描。");
  var next=Items.Select(x=>x.Key==keepKey?x.Copy():keys.Contains(x.Key)?MarkTrash(x):x).ToList();var merged=next.First(x=>x.Key==keepKey);
  merged.Tags=String.Join(", ",merged.Labels().Concat(duplicates.SelectMany(x=>x.Labels())).Distinct(StringComparer.OrdinalIgnoreCase));
  var folders=merged.Folders().Concat(duplicates.SelectMany(x=>x.Folders())).Distinct(StringComparer.OrdinalIgnoreCase).ToList();merged.Album=folders.FirstOrDefault()??"";merged.AdditionalAlbums=folders.Skip(1).ToList();
  merged.Rating=Math.Max(merged.Rating,duplicates.Select(x=>x.Rating).DefaultIfEmpty(0).Max());
  if(merged.Source=="")merged.Source=duplicates.Select(x=>x.Source).FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x))??"";
  var comments=new List<string>();if(!String.IsNullOrWhiteSpace(merged.Comment))comments.Add(merged.Comment.Trim());foreach(var item in duplicates)if(!String.IsNullOrWhiteSpace(item.Comment))comments.Add("【"+item.Title+"】"+item.Comment.Trim());merged.Comment=String.Join("\n\n",comments.Distinct(StringComparer.Ordinal));if(merged.Comment.Length>6000)throw new InvalidDataException("合并后的备注超过 6000 字符。请先缩短部分素材备注后再试；图库尚未修改。");
  Commit(next);
 }
 static ArtItem MarkTrash(ArtItem item){var clone=item.Copy();clone.Trash=true;return clone;}
}