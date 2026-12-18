#if TEST
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows; using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;

partial class Shell {
 static void Require(bool condition,string msg){if(!condition)throw new Exception("Failed: "+msg);}
 static void Sample(string file,int n,int w,int h){
  string[] sets={"#171A45 #3E59A7 #93B5CE #FF9779 #FFE6AB","#F2E3C9 #FD7A47 #B13F42 #292443 #FDCC5C","#052F33 #308A82 #82C3AA #EFECCF #E4A74C","#524592 #9C84C6 #F7B797 #D95361 #FDECCD","#19213C #366B9B #98CBD8 #E2F2E8 #F49454","#471942 #AF3960 #F28374 #FAC190 #FFEBC4"};
  var pal=sets[(n*5+n/4)%6].Split(' ').Select(ParseColor).ToArray();
  Func<int,Brush> flat=i=>new SolidColorBrush(pal[i]);
  Func<int,int,double,Brush> grad=(a,b,an)=>new LinearGradientBrush(pal[a],pal[b],an);
  var visual=new DrawingVisual();var r=new Random(325+n*741);
  using(var g=visual.RenderOpen()){
   g.DrawRectangle(grad(0,2,90),null,new Rect(0,0,w,h));
   double x=w*(.29+r.NextDouble()*.45),y=h*.35;
   if(n%5==0||n%5==2){
    g.DrawEllipse(grad(4,3,95),null,new Point(x,y),w*.14,w*.14);
    for(int i=0;i<35;i++){var p=new Point(r.Next(w),r.Next((int)(h*.52)));g.DrawEllipse(flat(4),null,p,1.2,1.2);}
    for(int i=0;i<6;i++){
     var geo=new StreamGeometry();using(var ctx=geo.Open()){
      ctx.BeginFigure(new Point(-1,h+2),true,true);
      for(int j=-4;j<=w+5;j+=4)ctx.LineTo(new Point(j,h*(.51+.086*i+.09*Math.Cos(j*.008+n+i*1.3)+.035*Math.Cos(j*.017+i))+r.NextDouble()*2),true,false);
      ctx.LineTo(new Point(w+5,h+2),true,false);
     }
     g.DrawGeometry(grad(i<=1?3:(i<=3?1:0),i%2==0?1:0,95),null,geo);
    }
   }else if(n%5==1){
    g.DrawRectangle(flat(4),null,new Rect(0,0,w,h));
    for(int i=0;i<20;i++){
     double rad=w*.48-i*w*.021;
     g.DrawRoundedRectangle(grad((i/3+1)%4,((i+4)/4)%4,15*i),null,new Rect(w*.5-rad,h*.52-rad,rad*2,h+rad),rad,rad);
    }
    g.DrawEllipse(grad(4,1,50),null,new Point(w*.51,h*.27),w*.13,w*.13);
   }else if(n%5==3){
    g.DrawRectangle(grad(3,4,85),null,new Rect(0,0,w,h));
    for(int j=0;j<3;j++){
     int count=8+j*2;for(int i=0;i<count;i++){
      g.PushTransform(new RotateTransform(i*360d/count+10*j,w*.5,h*.49));
      g.DrawEllipse(grad(j,Math.Min(4,j+2),35+i*2),null,new Point(w*.5,h*.49-w*(.21-.046*j)),w*(.11-.022*j),w*(.22-.05*j));
      g.Pop();
     }
    }
    g.DrawEllipse(flat(4),null,new Point(w*.5,h*.49),w*.064,w*.064);
   }else{
    g.DrawRectangle(grad(1,3,55),null,new Rect(0,0,w,h));
    for(int j=0;j<7;j++){
     double radius=w*(.10+r.NextDouble()*.17);
     var brush=new RadialGradientBrush(pal[3],pal[0]){Center=new Point(.32,.28),GradientOrigin=new Point(.24,.18),RadiusX=.84,RadiusY=.84};
     brush.GradientStops.Add(new GradientStop(pal[2],.43));brush.GradientStops.Add(new GradientStop(pal[4],.07));
     g.DrawEllipse(brush,null,new Point(r.Next(w),r.Next(h)),radius,radius);
    }
   }
  }
  var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
  var pixels=new byte[w*h*4];bmp.CopyPixels(pixels,w*4,0);
  for(int i=0;i<pixels.Length;i+=4){int d=r.Next(-9,10);for(int j=0;j<3;j++)pixels[i+j]=(byte)Math.Max(0,Math.Min(255,pixels[i+j]+d));}
  ArtLibrary.Png(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4),file);
 }
 static void Shot(Shell shell,string file,int w,int h){
  var root=(FrameworkElement)shell.W.Content;
  for(int t=0;t<4;t++){root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();shell.RenderWall();}
  root.UpdateLayout();
  var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(root);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(file))enc.Save(f);
 }
 static IEnumerable<T> VisualChildren<T>(DependencyObject root)where T:DependencyObject{
  if(root==null)yield break;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T)yield return (T)child;foreach(var nested in VisualChildren<T>(child))yield return nested;}
 }
 static void ShotWindow(Window window,string file,int w,int h){window.UpdateLayout();var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(window);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(file))enc.Save(f);}
 static void PumpUntil(Func<bool> done,string reason){
  var watch=Stopwatch.StartNew();
  do{
   var frame=new DispatcherFrame();
   Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
   Dispatcher.PushFrame(frame);
   if(watch.ElapsedMilliseconds>12000)throw new TimeoutException(reason);
   Thread.Sleep(4);
  }while(!done());
 }
 static void TestGifPlayback(){
  var bytes=new List<byte>();bytes.AddRange(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
  Action<int> word=value=>{bytes.Add((byte)value);bytes.Add((byte)(value>>8));};
  word(1);word(1);bytes.AddRange(new byte[]{0x80,0,0,0,0,0,255,255,255});
  for(int frame=0;frame<2;frame++){
   bytes.AddRange(new byte[]{0x21,0xF9,4,0,5,0,0,0,0x2C});word(0);word(0);word(1);word(1);bytes.Add(0);
   bytes.AddRange(new byte[]{2,2,(byte)(frame==0?0x44:0x4C),1,0});
  }
  bytes.Add(0x3B);string path=Path.Combine(Environment.CurrentDirectory,"animated-test.gif");File.WriteAllBytes(path,bytes.ToArray());
  try{
   using(var gif=new GifClip(path)){Require(gif.FrameCount==2,"animated GIF frame count");Require(gif.Frame(0).PixelWidth==1&&gif.Frame(1).PixelHeight==1,"animated GIF frame decoding");Require(gif.Delay(0).TotalMilliseconds>=20,"animated GIF frame delay");}
   var library=new ArtLibrary(Path.Combine(Environment.CurrentDirectory,"gif-storage-check"));var result=library.Import(new[]{path},"",CancellationToken.None);Require(result.Added.Count==1,"animated GIF import");var stored=library.Items.Single();Require(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(library.Original(stored))),"GIF original byte preservation");using(var clip=new GifClip(library.Original(stored)))Require(clip.FrameCount==2,"stored GIF playback");Require(File.Exists(library.Thumb(stored)),"GIF preview thumbnail");
  }
  finally{if(File.Exists(path))File.Delete(path);}
 }
 public static int TestArt(){
  TestIntegrations();
  TestGifPlayback();
  var parsed=ParseAiResults("A000001\t自然/建筑\nA000002\t忽略\nA000001\t粉色建筑",new[]{"A000001"});
  Require(parsed.Count==1&&parsed["A000001"]=="粉色建筑","AI result identifiers and last valid row");
  Require(CleanAiValue("分类"," 自然 / 建筑 ")=="自然/建筑"&&CleanAiValue("分类","../越界")=="","AI category validation");
  Require(CleanAiValue("标签","#建筑，白色；建筑")=="建筑, 白色","AI tag normalization");
  Require(CleanAiValue("命名","  白色/建筑:*  ")=="白色建筑","AI title sanitization");
  var closeHashes=new List<Tuple<ArtItem,ulong>>{Tuple.Create(new ArtItem{Key="a"},0UL),Tuple.Create(new ArtItem{Key="b"},1UL),Tuple.Create(new ArtItem{Key="c"},3UL),Tuple.Create(new ArtItem{Key="d"},UInt64.MaxValue)};
  Require(SimilarGroups(closeHashes,1,CancellationToken.None).Single().Count==3,"similar image candidate grouping");
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var shell=new Shell(new Vault{Demo=true});shell.ShowGallery(true);
  string dir=Path.Combine(Environment.CurrentDirectory,"artcheck-"+Guid.NewGuid().ToString("N").Substring(0,7));
  string src=Path.Combine(dir,"source");Directory.CreateDirectory(src);string db=Path.Combine(dir,"Gallery");
  var lib=new ArtLibrary(db);shell.lib=lib;shell.ResetAll();
  shell.Txt("LibraryPath").Text=@"导入副本保存在 E:\凤凰座A素材库";
  Shot(shell,"empty.png",1370,850);
  var heights=new[]{510,820,600,720,435,690,510,842,625,770,466,581};
  var names=new[]{"薄暮山谷","拱门练习","潮汐","向阳花","气泡","晚风","过廊","北岸","纸花","微光","远山","迷宫","雾色","花海","浮岛","日落","门廊","琥珀","花瓣","星球","晴空","重叠","深山","花序"};
  var files=new List<string>();
  for(int i=0;i<names.Length;i++){string file=Path.Combine(src,names[i]+".png");Sample(file,i,600,heights[i%heights.Length]);files.Add(file);}
  File.WriteAllText(Path.Combine(src,"wrong.png"),"not an image");
  File.Copy(files[0],Path.Combine(src,"copy.jpg"));
  var result=lib.Import(files.Concat(new[]{Path.Combine(src,"copy.jpg"),Path.Combine(src,"wrong.png")}),"",CancellationToken.None);
  Require(result.Added.Count==24&&result.Duplicates==1&&result.Skipped==1,"import / dedup / malformed");
  var first=lib.Items.First();
  var smartRule=new SmartFolderRule{Id=Guid.NewGuid().ToString("N"),Name="自然检索",TitleContains=first.Title,TagContains="",Color="",Extension="",MatchAny=false};
  var autoRule=new SmartFolderRule{Id=Guid.NewGuid().ToString("N"),Name="新图自动标记",TitleContains="新素材",AutoTags="入库, 自动"};
  lib.SaveSmartFolders(new List<SmartFolderRule>{smartRule,autoRule});
  Require(new ArtLibrary(db).SmartFolders.Any(rule=>rule.Name=="自然检索")&&new ArtLibrary(db).SmartFolders.Count==2,"smart folder persistence");
  lib.SaveWorkflows(new List<SavedWorkflow>{new SavedWorkflow{Id=Guid.NewGuid().ToString("N"),Name="整理图片",Steps="分类,标签,命名"}});
  Require(new ArtLibrary(db).Workflows.Single().Steps=="分类,标签,命名","workflow persistence");
  Require(shell.MatchesSmartFolder(first,smartRule),"smart folder rule matching");
  shell.MakeNav();shell.Navigate("智能资料夹",smartRule.Id);Require(shell.found.Count==1,"smart folder navigation");shell.ResetAll();
  lib.Edit(new HashSet<string>{first.Key},it=>it.Annotations.Add(new ArtAnnotation{X=.25,Y=.75,Text="保留画面左下的光线"}));
  var annotated=new ArtLibrary(db).Items.Single(it=>it.Key==first.Key);Require(annotated.Annotations.Count==1&&annotated.Annotations[0].X==.25&&annotated.Annotations[0].Text.Contains("光线"),"annotation persistence");
  Require(File.ReadAllBytes(files[0]).SequenceEqual(File.ReadAllBytes(lib.Original(first))),"copy check");
  var stale=new ArtLibrary(db);
  int index=0;
  lib.Edit(new HashSet<string>(lib.Items.Select(i=>i.Key)),it=>{
    int i=index++;it.Imported=DateTime.UtcNow.AddHours(-i*10);it.Album=new[]{"场景设计/自然风景","建筑与空间","场景设计/自然风景","植物与花卉","材质研究"}[i%5];if(i==0)it.AdditionalAlbums.Add("复查/备份");it.Tags=new[]{"远山, 风景","构成, 建筑","风景, 光影","花卉, 配色","材质, 渐变"}[i%5];it.Rating=i%4==0?5:i%5==1?4:0;
  });
  bool refused=false;try{stale.Commit(stale.Items);}catch(IOException){refused=true;}Require(refused,"collision");
  shell.OpenLibrary(db,false);shell.Pick(first.Key,ModifierKeys.None);
  shell.Input("Comment").Text="保留远山的层次，试试用暖色点亮冷色画面。";
  Require(shell.Flush(),"save edits");shell.UpdateResults(false);
  shell.Pick(shell.found[1].Key,ModifierKeys.Control);
  shell.Input("Tags").Text="插画参考，收藏";shell.SetRating(5);Require(shell.Flush(),"multi edit");
  shell.TrashArt();Require(shell.found.Count==22,"trash");shell.Navigate("回收站","");Require(shell.found.Count==2,"filter trash");
  shell.Pick(first.Key,ModifierKeys.None);shell.Pick(shell.found[1].Key,ModifierKeys.Control);shell.TrashArt();
  shell.OpenLibrary(db,false);Require(shell.found.Count==24&&shell.found[0].Comment.Contains("远山")&&shell.found[0].Rating==5&&shell.found[0].Album=="场景设计/自然风景"&&shell.found[0].AdditionalAlbums.Contains("复查/备份"),"persist and multiple folders");
  shell.Navigate("分类","场景设计");Require(shell.found.Count==10,"hierarchy");
  shell.Navigate("分类","复查");Require(shell.found.Count==1,"multiple folder membership");
  shell.Navigate("标签","插画参考");Require(shell.found.Count==2,"tags");
  shell.ResetAll();shell.Input("Find").Text="薄暮";shell.UpdateResults();Require(shell.found.Count==1,"search");
  shell.ResetAll();shell.tagFilter="风景";shell.formatFilter=".png";shell.UpdateResults();Require(shell.found.Count>0&&shell.found.All(it=>it.Labels().Contains("风景")&&it.Ext==".png"),"combined advanced tag and format filters");
  shell.ResetAll();shell.Navigate("随机模式","");Require(shell.found.Count==24&&shell.sort=="随机顺序","random browse mode");shell.ResetAll();
  shell.ResetAll();shell.hue=first.Palette.Split(' ')[0];shell.UpdateResults();Require(shell.found.Any(i=>i.Key==first.Key),"tone");
  shell.ResetAll();shell.Pick(first.Key,ModifierKeys.None);
  foreach(var it in shell.lib.Items)shell.cache[it.Key]=GetThumb(shell.lib,it);
  shell.Tell("双击放大    ·    Ctrl 多选    ·    Ctrl + V 粘贴图片");
  Shot(shell,"gallery.png",1370,850);Shot(shell,"compact.png",1000,640);
  Require(shell.cards.Count==24,"gallery size");
  shell.viewMode="网格";shell.RenderWall();Require(shell.cards.Count==24&&shell.cards.Values.All(c=>c.Child is StackPanel),"grid layout");
  Shot(shell,"gallery-grid.png",1370,850);
  shell.viewMode="列表";shell.RenderWall();Require(shell.cards.Count==24&&shell.cards.Values.All(c=>c.Child is Grid),"list layout");
  Shot(shell,"gallery-list.png",1370,850);
  shell.viewMode="瀑布流";shell.RenderWall();
  shell.W.Show();shell.W.UpdateLayout();
  Require(shell.Picked().Count>0,"selection before preview");
  shell.Zoom(first.Key);PumpUntil(()=>Application.Current.Windows.OfType<Window>().Any(w=>w.Title=="凤凰座A · 大图预览"&&w.IsVisible),"preview open");
  var preview=Application.Current.Windows.OfType<Window>().First(w=>w.Title=="凤凰座A · 大图预览"&&w.IsVisible);PumpUntil(()=>VisualChildren<TextBlock>(preview).Any(t=>t.Text.Contains(first.Title)),"preview image load");
  Require(VisualChildren<TextBlock>(preview).Any(t=>t.Text=="适应")&&VisualChildren<Slider>(preview).Any(),"free zoom controls");
  var space=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(preview),Environment.TickCount,Key.Space){RoutedEvent=Keyboard.PreviewKeyDownEvent};preview.RaiseEvent(space);Require(VisualChildren<TextBlock>(preview).Any(t=>t.Text=="原尺寸"),"space switches to actual size");
  space=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(preview),Environment.TickCount,Key.Space){RoutedEvent=Keyboard.PreviewKeyDownEvent};preview.RaiseEvent(space);Require(VisualChildren<TextBlock>(preview).Any(t=>t.Text=="适应"),"space switches to fit size");
  var previewPin=VisualChildren<CheckBox>(preview).First(c=>c.Content.ToString()=="置顶");previewPin.IsChecked=true;Require(preview.Topmost,"preview pin");previewPin.IsChecked=false;preview.Close();
  shell.Pick(first.Key,ModifierKeys.None);shell.OpenComparePreview();PumpUntil(()=>Application.Current.Windows.OfType<Window>().Any(w=>w.Title.Contains("素材对照")&&w.IsVisible),"compare preview open");
  var compare=Application.Current.Windows.OfType<Window>().First(w=>w.Title.Contains("素材对照")&&w.IsVisible);PumpUntil(()=>VisualChildren<Image>(compare).Any(i=>i.Source!=null),"compare thumbnails: "+shell.Txt("Notice").Text);
  ShotWindow(compare,"compare.png",1000,700);
  var comparePin=VisualChildren<CheckBox>(compare).First(c=>c.Content.ToString()=="窗口置顶");comparePin.IsChecked=true;Require(compare.Topmost,"compare pin");comparePin.IsChecked=false;compare.Close();
  Require(shell.lib.Import(new[]{src},"",CancellationToken.None).Duplicates==25,"folder import");
    var jobs=new List<System.Threading.Tasks.Task>();
  shell.W.Opacity=0;shell.W.ShowInTaskbar=false;shell.W.Show();shell.W.UpdateLayout();
  shell.GalleryStart();shell.W.UpdateLayout();
  for(int i=0;i<16;i++){
   shell.cache.Clear();
   shell.Navigate("分类","场景设计");jobs.Add(shell.thumbnails);
   shell.ShowGallery(false);shell.GalleryStart();
   shell.ResetAll();jobs.Add(shell.thumbnails);
  }
  PumpUntil(()=>jobs.All(t=>t.IsCompleted)&&shell.thumbnails.IsCompleted&&!shell.paintDelay.IsEnabled,"thumbnail timeout");
  foreach(var job in jobs)job.GetAwaiter().GetResult();
  shell.thumbnails.GetAwaiter().GetResult();
  Require(shell.cache.Count==24&&shell.cards.Count==24&&shell.cards.Values.All(c=>((Image)((Grid)c.Child).Children[0]).Source!=null),"async thumbnails");
  var extra=Path.Combine(src,"新素材.png");Sample(extra,123,350,245);
  var prior=SynchronizationContext.Current;SynchronizationContext.SetSynchronizationContext(null);try{shell.ImportFiles(new[]{extra});}finally{SynchronizationContext.SetSynchronizationContext(prior);}
  PumpUntil(()=>!shell.artWorking&&shell.thumbnails.IsCompleted,"UI import");
  Require(shell.found.Count==25&&shell.selection.Count==1&&shell.Picked().Single().Title=="新素材"&&shell.Picked().Single().Labels().Contains("自动"),"UI import, smart folder auto tags and select "+shell.found.Count+" "+shell.selection.Count+" "+shell.Txt("Notice").Text);
  SynchronizationContext.SetSynchronizationContext(null);try{shell.SwitchWorkspace("云端问答");}finally{SynchronizationContext.SetSynchronizationContext(prior);}
  PumpUntil(()=>!shell.loading,"notes switch");
  Require(shell.art.Visibility==Visibility.Collapsed&&shell.db.All.Count>0,"switch to notes");
  shell.B("ArtTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  shell.W.UpdateLayout();
  var worker=System.Threading.Tasks.Task.Run(()=>shell.ImportFiles(new[]{extra}));PumpUntil(()=>worker.IsCompleted&&!shell.artWorking&&shell.Txt("Notice").Text.Contains("重复 1"),"worker import");worker.GetAwaiter().GetResult(); Require(shell.found.Count==25,"worker dedup");
  shell.cache.Clear();shell.RenderWall();var closing=shell.thumbnails;
  shell.W.Close();
  PumpUntil(()=>closing.IsCompleted,"shutdown while loading");closing.GetAwaiter().GetResult();Require(!shell.W.IsVisible,"window closed");app.Shutdown();
  File.WriteAllText("test-art.txt","PASS: GIF import/storage/playback, AI response validation, smart folders and auto tags, workflow persistence, annotations, similar-image grouping and merge, tag groups and recents, multi-folder metadata, waterfall/grid/list layouts, zoom and pin controls, compare preview, advanced filters, random mode, gallery load, import/dedup, edits, recycle/restore, async thumbnails, notes switch and shutdown");
  return 0;
 }
 static void TestIntegrations(){
  string protectedKey=AiModels.Protect("synthetic-test-api-key");Require(protectedKey!="synthetic-test-api-key"&&AiModels.Unprotect(protectedKey)=="synthetic-test-api-key","DPAPI model key roundtrip");
  Require(AiModels.ValidateEndpointForUi("openai","https://api.openai.com/v1").StartsWith("https://"),"HTTPS provider endpoint");
  bool refused=false;try{AiModels.ValidateEndpointForUi("openai-compatible","http://example.com");}catch(InvalidDataException){refused=true;}Require(refused,"refuse non-loopback HTTP model endpoint");
  Require(EagleApi.ValidId("abcDEF_123")&&!EagleApi.ValidId("../../tmp"),"Eagle item ID validation");
  var mcpTools=(object[])EagleMcpProtocol.Tools(false);Require(mcpTools.Length==7&&mcpTools.Cast<object>().All(t=>!((string)((IDictionary<string,object>)t)["name"]).Contains("update")),"MCP writes disabled by default");
  string initialized=EagleMcpProtocol.Process("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}",false);Require(initialized.Contains("phoenix-eagle")&&initialized.Contains("2025-03-26"),"MCP initialize handshake");
  string denied=EagleMcpProtocol.Process("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"eagle_update_item\",\"arguments\":{\"id\":\"abcdef12\",\"star\":5}}}",false);Require(denied.Contains("写入工具已关闭"),"MCP write tool refusal");
  var status=EagleApi.SafeStatus(new Dictionary<string,object>{{"version","4.0"},{"appPath",@"C:\\private\\Eagle.exe"}}) as IDictionary<string,object>;Require(status!=null&&status.ContainsKey("version")&&!status.ContainsKey("appPath"),"MCP status path redaction");
  var library=EagleApi.SafeLibrary(new Dictionary<string,object>{{"name","Design"},{"path",@"C:\\private\\Library"}}) as IDictionary<string,object>;Require(library!=null&&library.ContainsKey("name")&&!library.ContainsKey("path"),"MCP library path redaction");
  string temp=Path.Combine(Environment.CurrentDirectory,"catalog-merge-"+Guid.NewGuid().ToString("N"));try{
   var db=new ArtLibrary(temp);db.SetTagGroup("仰拍","构图类型");db.MarkTagUsed("仰拍");var reloaded=new ArtLibrary(temp);Require(reloaded.TagCatalog.Single().Group=="构图类型"&&reloaded.TagCatalog.Single().LastUsedUtc>DateTime.MinValue,"tag groups and recent-use persistence");
   var a=new string('a',64);var b=new string('b',64);db.Commit(new List<ArtItem>{new ArtItem{Key=a,Title="主素材",Original="main.png",Ext=".png",Width=10,Height=10,Tags="建筑",Album="参考/建筑",Comment="主备注",Rating=2},new ArtItem{Key=b,Title="重复候选",Original="copy.png",Ext=".png",Width=10,Height=10,Tags="粉色",Album="回看/粉色",Comment="候选备注",Rating=5,Source="https://example.com"}});db.MergeTo(a,new[]{b});var survivor=db.Items.Single(x=>x.Key==a);var duplicate=db.Items.Single(x=>x.Key==b);Require(survivor.Labels().Contains("建筑")&&survivor.Labels().Contains("粉色")&&survivor.Folders().Length==2&&survivor.Rating==5&&survivor.Source=="https://example.com"&&survivor.Comment.Contains("候选备注")&&duplicate.Trash,"recoverable duplicate metadata merge");
  }finally{try{if(Directory.Exists(temp))Directory.Delete(temp,true);}catch{}}
 }
}
#endif
