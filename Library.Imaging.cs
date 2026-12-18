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
partial class ArtLibrary {
 static int Orientation(BitmapFrame frame){
  try{var m=frame.Metadata as BitmapMetadata;if(m!=null)foreach(string q in new[]{"/app1/ifd/{ushort=274}","/ifd/{ushort=274}"})if(m.ContainsQuery(q))return Convert.ToInt32(m.GetQuery(q));}catch{}return 1;
 }
 public static BitmapSource Decode(string path,int edge,out int w,out int h){
  using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
   int orientation=Orientation(frame);
   w=frame.PixelWidth;h=frame.PixelHeight;
   if(w<1||h<1||w>65535||h>65535||(long)w*h>160000000)throw new IOException("尺寸超出可预览范围。");
   stream.Position=0;
   var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=stream;
   if(w>=h&&w>edge)b.DecodePixelWidth=edge;else if(h>w&&h>edge)b.DecodePixelHeight=edge;
   b.EndInit();b.Freeze();
   BitmapSource result=b;
   if(orientation>=2&&orientation<=8){
    var t=new TransformGroup();
    if(orientation==2||orientation==5||orientation==7)t.Children.Add(new ScaleTransform(-1,1));
    if(orientation==4)t.Children.Add(new ScaleTransform(1,-1));
    if(orientation==3)t.Children.Add(new RotateTransform(180));
    if(orientation>=5){t.Children.Add(new RotateTransform(orientation==5||orientation==8?270:90));int z=w;w=h;h=z;}
    result=new TransformedBitmap(b,t);result.Freeze();
   }
   return result;
  }
 }
 public static void Png(BitmapSource b,string dst){
  var en=new PngBitmapEncoder();en.Frames.Add(BitmapFrame.Create(b));
  using(var f=new FileStream(dst,FileMode.CreateNew,FileAccess.Write,FileShare.None))en.Save(f);
 }
 public static string Swatches(BitmapSource src){
  var b=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
  var pixels=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(pixels,b.PixelWidth*4,0);
  var group=new Dictionary<int,int[]>();
  for(int i=0;i<pixels.Length;i+=4){
   if(pixels[i+3]<100)continue;int r=pixels[i+2],g=pixels[i+1],bl=pixels[i];
   int key=(r>>5)*64+(g>>5)*8+(bl>>5);int[] a;
   if(!group.TryGetValue(key,out a))group[key]=a=new int[4];
   a[0]++;a[1]+=r;a[2]+=g;a[3]+=bl;
  }
  var list=new List<Color>();
  foreach(var a in group.Values.OrderByDescending(x=>x[0])){
   var c=Color.FromRgb((byte)(a[1]/a[0]),(byte)(a[2]/a[0]),(byte)(a[3]/a[0]));
   if(list.All(p=>Distance(p,c)>1850))list.Add(c);if(list.Count==6)break;
  }
  return string.Join(" ",list.Select(c=>c.ToString().Remove(1,2)));
 }
 public static int Distance(Color x, Color y){return (x.R-y.R)*(x.R-y.R)+(x.G-y.G)*(x.G-y.G)+(x.B-y.B)*(x.B-y.B);}
 public static BitmapSource Image(string path,int edge=480){int w,h;return Decode(path,edge,out w,out h);}
 public static bool Allowed(string path){return Types.Split(' ').Contains(Path.GetExtension(path).ToLowerInvariant());}
 public IEnumerable<string> Expand(IEnumerable<string> start,ImportResult report){
  var pending=new Stack<string>(start.Reverse());
  while(pending.Count>0){
   var path=pending.Pop();
   try{
    var a=File.GetAttributes(path);
    if((a&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden))!=0)continue;
    if((a&FileAttributes.Directory)!=0){
     if(Path.GetFullPath(path).TrimEnd('\\').Equals(Root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))continue;
     foreach(var entry in Directory.GetFileSystemEntries(path).Reverse())pending.Push(entry);
     continue;
    }
   }catch(Exception ex){report.Skip(ex.Message);continue;}
   if(Allowed(path))yield return path;
  }
 }
 public ImportResult Import(IEnumerable<string> paths,string album,System.Threading.CancellationToken cancel,Action<int> progress=null){
  var report=new ImportResult();var seen=new HashSet<string>(Items.Select(i=>i.Key));int count=0;
  foreach(string file in Expand(paths,report)){
   if(cancel.IsCancellationRequested){report.Stopped=true;break;}
   if(progress!=null)progress(++count);
   try{
    var info=new FileInfo(file);
    if(info.Length>256L*1024*1024)throw new IOException("单图超过 256 MB。");
    string id;using(var f=File.OpenRead(file))id=Digest(f);
    if(seen.Contains(id)){report.Duplicates++;continue;}
    int w,h;var small=Decode(file,480,out w,out h);
    var item=new ArtItem{Key=id,Title=Path.GetFileNameWithoutExtension(file),Original=info.Name,Ext=info.Extension.ToLowerInvariant(),Length=info.Length,Width=w,Height=h,Imported=DateTime.UtcNow,Palette=Swatches(small),Album=album};
    var dst=Original(item);var thumbnail=Thumb(item);
    Directory.CreateDirectory(Path.GetDirectoryName(dst));Directory.CreateDirectory(Path.GetDirectoryName(thumbnail));
    if(!File.Exists(dst)){
     var tmp=dst+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{File.Copy(file,tmp,false);if(Fingerprint(tmp)!=id)throw new IOException("导入时文件发生变化。");File.SetAttributes(tmp,FileAttributes.Normal);File.Move(tmp,dst);}
     finally{if(File.Exists(tmp)){File.SetAttributes(tmp,FileAttributes.Normal);File.Delete(tmp);}}
    }else if(Fingerprint(dst)!=id)throw new IOException("已存在的副本与索引不符，未覆盖。");
    if(!File.Exists(thumbnail)){
     var tmp=thumbnail+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{Png(small,tmp);File.Move(tmp,thumbnail);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    seen.Add(id);report.Added.Add(item);
   }catch(Exception ex){report.Skip(ex.Message);}
  }
  if(report.Added.Count>0)Commit(Items.Concat(report.Added).ToList());
  return report;
 }
}