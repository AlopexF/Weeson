using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
partial class Shell {
 Grid art; ArtLibrary lib; bool artWorking,aiWorking,updating,dirty,showRight=true,editingBatch,started;
 string kind="全部素材",key="",sort="最新导入",orientation="全部方向",hue="",anchor="",preference,viewMode="瀑布流";
 int minRating,page,rating;const int pageSize=64;string tagFilter="",formatFilter="";bool filtersPinned;
 bool smartActive,hasSemanticQuery;string activeSmartQuery="",smartReference="",activeSmartReference="",smartColor="",activeSmartColor="";int similarityLimit=16,activeSimilarityLimit=16;
 Dictionary<string,int> semanticScores=new Dictionary<string,int>(),visualScores=new Dictionary<string,int>();
 static readonly ConcurrentDictionary<string,ulong> visualHashes=new ConcurrentDictionary<string,ulong>();
 CancellationTokenSource smartSearchStop;
 List<ArtItem> found=new List<ArtItem>(); HashSet<string> selection=new HashSet<string>();
 Dictionary<string,Button> navButtons=new Dictionary<string,Button>();
 Dictionary<int,Button> similarityButtons=new Dictionary<int,Button>();
 CancellationTokenSource similarScanStop;
 Dictionary<string,Border> cards=new Dictionary<string,Border>();
 Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>();
 CancellationTokenSource stopLoad,aiActionStop;
 DispatcherTimer paintDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
 static readonly string[] filters={"全部素材","最近 7 天","未分类","未标记","随机模式","回收站"};
 static readonly string[] symbols={"\uE8B9","\uE823","\uE8B7","\uE8EC","\uE8B2","\uE74D"};
 Dictionary<string,double> shuffleRanks=new Dictionary<string,double>(StringComparer.Ordinal);
 static readonly string[] tones={"#E05D66","#EC975B","#F3CB64","#72BC82","#50C3BD","#548DE3","#936DDD","#EB8CBD","#F6F6F6","#95959B","#242424"};
 sealed class QuickTarget{public string Kind,Key,Title,Search;}
 U A<U>(string n)where U:class{return (U)art.FindName(n);}
 Button Btn(string n){return A<Button>(n);}
 TextBox Input(string n){return A<TextBox>(n);}
 TextBlock Txt(string n){return A<TextBlock>(n);}
 void Av(string n,bool v){A<UIElement>(n).Visibility=v?Visibility.Visible:Visibility.Collapsed;}
 void Click(string n,Action act){Btn(n).Click+=(s,e)=>act();}
 void Tell(string msg){Txt("Notice").Text=msg;Txt("Notice").ToolTip=msg;}
 void InitArt(){
  using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Gallery.xaml"))art=(Grid)XamlReader.Load(f);
  Grid.SetColumnSpan(art,2);F<Grid>("MainGrid").Children.Add(art);art.Visibility=Visibility.Collapsed;
  preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarNotes","library.txt");
  var ico=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
  if(ico!=null){using(ico){var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();A<Image>("Logo").Source=image;W.Icon=image;}}
  W.Closed+=(s,e)=>{closed=true;StopPainting();CancelSmartSearch();if(aiActionStop!=null)aiActionStop.Cancel();if(similarScanStop!=null)similarScanStop.Cancel();if(eagleMcpHost!=null){eagleMcpHost.Dispose();eagleMcpHost=null;}};On("ArtTab",GalleryStart);Click("Diagnostics",Diagnostics);Click("WorkspaceSwitch",()=>OpenWorkspaceMenu(Btn("WorkspaceSwitch")));
  Click("Min",()=>W.WindowState=WindowState.Minimized);Click("Max",Toggle);Click("Close",W.Close);
  A<Border>("TitleBar").MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Toggle();else if(e.LeftButton==MouseButtonState.Pressed)W.DragMove();};
  W.Closing+=(s,e)=>{if(artWorking){e.Cancel=true;Tell("请先停止导入或等待完成。");}else if(aiWorking){e.Cancel=true;if(aiActionStop!=null)aiActionStop.Cancel();Tell("正在停止 AI 动作，结束后可以关闭窗口。");}else if(!Flush())e.Cancel=true;};
  Click("Switch",ChooseLibrary);
  Click("Location",()=>{try{if(lib==null){ChooseLibrary();return;}Directory.CreateDirectory(lib.Root);Process.Start(new ProcessStartInfo("explorer.exe","\""+lib.Root+"\""){UseShellExecute=true});}catch(Exception ex){Tell(ex.Message);}});
  Click("CancelImport",()=>{if(stopLoad!=null)stopLoad.Cancel();});
  art.PreviewDragOver+=(s,e)=>{e.Effects=(!artWorking&&e.Data.GetDataPresent(DataFormats.FileDrop))?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  art.PreviewDrop+=(s,e)=>{e.Handled=true;if(!artWorking&&e.Data.GetDataPresent(DataFormats.FileDrop))ImportFiles((string[])e.Data.GetData(DataFormats.FileDrop));};
  Click("Panel",()=>{showRight=!showRight;LayoutArt();});
  Click("ModelSettings",ModelSettings);Click("McpSettings",EagleMcpSettings);
  Click("ViewMode",()=>Menu("ViewMode",new[]{"瀑布流","网格","列表"},s=>{viewMode=s;Btn("ViewMode").ToolTip="排列方式 · "+s;Schedule();},viewMode));
  Click("Compare",()=>OpenComparePreview());
  Click("Sort",()=>Menu("Sort",new[]{"最新导入","最早导入","评分优先","按标题","文件大小","随机顺序"},s=>{sort=s;if(s=="随机顺序")ShuffleRanks();Btn("Sort").ToolTip="排序 · "+sort;UpdateQuickFilterButtons();UpdateResults();},sort));
  Click("Filter",()=>{Av("Filters",A<Border>("Filters").Visibility!=Visibility.Visible);MakeFilters();});
  Click("FilterPin",()=>{filtersPinned=!filtersPinned;Btn("FilterPin").Content=filtersPinned?"已固定":"固定筛选";Btn("FilterPin").Background=filtersPinned?C("#E5E7EB"):Brushes.Transparent;});
  Click("Clear",()=>Input("Find").Clear());
  Click("SmartRun",RunSmartSearch);Click("SmartClear",ClearSmartSearch);Click("SmartReference",SetSmartReference);Click("ScanSimilar",RunSimilarScan);
  Click("RatingSortQuick",()=>{sort="评分优先";Btn("Sort").ToolTip="排序 · "+sort;UpdateQuickFilterButtons();UpdateResults();});Click("RandomQuick",()=>Navigate("随机模式",""));
  Input("SmartQuery").TextChanged+=(s,e)=>{Av("SmartHint",Input("SmartQuery").Text.Length==0);if(!updating)CancelSmartSearch();};
  Input("SmartQuery").PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){RunSmartSearch();e.Handled=true;}};BuildSmartControls();
  var findTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
  findTimer.Tick+=(s,e)=>{findTimer.Stop();if(art.Visibility==Visibility.Visible&&lib!=null&&!artWorking)UpdateResults();};
  Input("Find").TextChanged+=(s,e)=>{bool empty=Input("Find").Text.Length==0;Av("Hint",empty);Av("Clear",!empty);if(!updating){CancelSmartSearch();findTimer.Stop();findTimer.Start();}};
  Click("EmptyAction",()=>{if(lib==null)ChooseLibrary();else if(lib.Items.Count==0)PickFiles();else ResetAll();});
  Click("Prev",()=>PageTo(page-1));Click("Next",()=>PageTo(page+1));
  A<Slider>("Scale").ValueChanged+=(s,e)=>Schedule();A<ScrollViewer>("Wall").SizeChanged+=(s,e)=>Schedule();
  Click("SmartColorAdd",()=>{string color=Input("SmartCustomColor").Text.Trim();if(!Regex.IsMatch(color,"^#[0-9A-Fa-f]{6}$")){Tell("请输入 #RRGGBB 格式的颜色值。");return;}ToggleSmartColor(color.ToUpperInvariant());});
  art.SizeChanged+=(s,e)=>LayoutArt();paintDelay.Tick+=(s,e)=>{paintDelay.Stop();if(art.IsVisible)RenderWall();};
  foreach(var id in new[]{"NameBox","Tags","Source","Comment","Album"})Input(id).TextChanged+=(s,e)=>{if(!updating){dirty=true;Btn("Save").Content="保存更改  •";}};
  Click("AlbumList",()=>{if(lib!=null)Menu("AlbumList",new[]{"未分类"}.Concat(Albums()).ToArray(),s=>{Input("Album").Text=s=="未分类"?"":s;dirty=true;},Input("Album").Text);});
  Click("Save",()=>{if(Flush()){UpdateResults(false);Tell("更改已保存到本地图库。");}});
  Click("AiActions",()=>OpenAiMenu(Btn("AiActions")));
  Click("Trash",TrashArt);Click("Link",CopyArt);
  Click("Reveal",()=>{var it=Picked().FirstOrDefault();if(it==null)return;try{Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+lib.Original(it)+"\""){UseShellExecute=true});}catch(Exception ex){Tell(ex.Message);}});
  A<Image>("Small").MouseLeftButtonUp+=(s,e)=>{if(selection.Count==1)Zoom(selection.First());};
 }
 void LayoutArt(){
  double size=art.ActualWidth>0?art.ActualWidth:W.Width;
  bool right=showRight;
  double navWidth=size<1100?190:250;double inspectorWidth=right?(size<1100?220:size<1280?260:300):0;
  Av("Inspector",right);
  A<ColumnDefinition>("RightWidth").Width=new GridLength(inspectorWidth);A<ColumnDefinition>("NavWidth").Width=new GridLength(navWidth);
  bool compact=size-navWidth-inspectorWidth<760;
  Av("ScaleIcon",!compact);Av("Scale",!compact);Av("SmartCustomColor",!compact);Av("SmartColorAdd",!compact);
  A<Border>("SearchFrame").Width=compact?190:220;
  A<Grid>("SmartQueryFrame").Width=compact?240:310;
  Schedule();
 }
 void Schedule(){paintDelay.Stop();paintDelay.Start();}
 public void GalleryStart(){
  ShowGallery(true);art.Focus();LayoutArt();
  if(lib!=null){Schedule();return;}
  string parent=Directory.Exists(@"E:\obsidian\1")?@"E:\":Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
  string previous=Path.Combine(parent,"星笺素材库");
  string root=Directory.Exists(previous)?previous:Path.Combine(parent,"凤凰座A素材库");
  try{if(File.Exists(preference))root=File.ReadAllText(preference).Trim();OpenLibrary(root,false);}
  catch(Exception ex){Tell(ex.Message);Blank();}
 }
 void Blank(){
  Av("Empty",true);Av("Fields",false);Txt("EmptyHint").Text="请选择一个可用的图库目录。";Txt("EmptyTitle").Text="图库暂不可用";Btn("EmptyAction").Content="选择图库";
 }
 void OpenLibrary(string path,bool remember){
  if(!Flush()||artWorking)return;
  try{
   var next=new ArtLibrary(path);
   if(remember){
    Directory.CreateDirectory(next.Root);Directory.CreateDirectory(Path.GetDirectoryName(preference));
    File.WriteAllText(preference,next.Root);
   }
   lib=next;cache.Clear();selection.Clear();anchor="";MakeNav();ResetAll();
   Btn("Location").ToolTip=lib.Root;Txt("LibraryPath").Text="导入副本保存在 "+lib.Root;
   Tell("双击放大    ·    Ctrl 多选    ·    Ctrl + V 粘贴图片");
  }catch(Exception ex){if(lib==null)Blank();Tell("无法打开图库："+ex.Message);}
 }
 void ChooseLibrary(){
  if(!Flush()||artWorking)return;
  using(var d=new Forms.FolderBrowserDialog{Description="选择已有凤凰座A素材库，或选择空目录新建。不会自动搬移旧图库。",ShowNewFolderButton=true}){
   if(d.ShowDialog()!=Forms.DialogResult.OK)return;
   try{
    if(!File.Exists(Path.Combine(d.SelectedPath,"StarNotes.xml"))&&Directory.EnumerateFileSystemEntries(d.SelectedPath).Any()){Tell("新素材库请选择空文件夹。原图库保留在原处。");return;}
    OpenLibrary(d.SelectedPath,true);
   }catch(Exception ex){Tell(ex.Message);}
  }
 }
 void PickFiles(){
  if(artWorking)return;
  if(lib==null){ChooseLibrary();return;}
  var d=new Microsoft.Win32.OpenFileDialog{Title="导入原图副本",Multiselect=true,Filter="图片|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.jfif"};
  if(d.ShowDialog(W)==true)ImportFiles(d.FileNames);
 }
 void PasteArt(){
  if(artWorking||lib==null)return;
  try{
   if(Clipboard.ContainsFileDropList()){ImportFiles(Clipboard.GetFileDropList().Cast<string>().ToArray());return;}
   if(!Clipboard.ContainsImage()){Tell("剪贴板里没有位图。请先复制图片本身或文件。");return;}
   var pic=Clipboard.GetImage();var temp=Path.Combine(Path.GetTempPath(),"剪贴板-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png");
   ArtLibrary.Png(pic,temp);ImportFiles(new[]{temp},temp);
  }catch(Exception ex){Tell("粘贴失败："+ex.Message);}
 }
 void ImportFiles(string[] files,string temp=null){RunUi("导入图片",()=>ImportCore(files,temp));} async Task ImportCore(string[] files,string temp){
  try{
   if(artWorking||files==null||files.Length==0||lib==null||!Flush())return;
   CancelSmartSearch();
   var target=kind=="分类"?key:"";
   if(!File.Exists(Path.Combine(lib.Root,"StarNotes.xml"))&&MessageBox.Show(W,"图片会复制到以下本地目录，原文件保留。\n\n"+lib.Root+"\n\n如需更换，请取消后点击左下角切换图库按钮。","创建凤凰座A素材库",MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
   artWorking=true;stopLoad=new CancellationTokenSource();
   try{
    foreach(var k in new[]{"Switch","Save","Trash","Link"})Btn(k).IsEnabled=false;
    A<DockPanel>("Fields").IsEnabled=false;Av("CancelImport",true);Tell("正在读取本地文件…");
    var operation=stopLoad;var catalog=lib;var ui=W.Dispatcher;Action<int> progress=v=>{if(!ui.HasShutdownStarted) _=ui.InvokeAsync(()=>{if(!closed&&artWorking&&operation==stopLoad)Tell("正在导入第 "+v+" 张图片…");});};
    var result=await Task.Run(()=>catalog.Import(files,target,operation.Token,c=>{if(c%5==1)progress(c);}));
    string autoTagWarning="";
    if(result.Added.Count>0){var rules=catalog.SmartFolders.Where(rule=>rule.AutoTags!="").ToList();if(rules.Count>0)try{var ids=new HashSet<string>(result.Added.Select(it=>it.Key),StringComparer.Ordinal);catalog.Edit(ids,it=>{var tags=rules.Where(rule=>MatchesSmartFolder(it,rule)).SelectMany(rule=>ArtItem.Split(rule.AutoTags));it.Tags=string.Join(", ",it.Labels().Concat(tags).Distinct(StringComparer.OrdinalIgnoreCase));});}catch(Exception ex){autoTagWarning="  自动标签未应用："+ex.Message;}}
    artWorking=false;
    if(result.Added.Count>0){sort="最新导入";MakeNav();ResetAll();if(target.Length>0)Navigate("分类",target);Pick(result.Added.Last().Key,ModifierKeys.None);}
    else UpdateResults(false);
    Tell(result.Report()+(result.Skipped>0?"    "+result.LastError:result.Duplicates>0?"    含回收站中的相同文件":"")+autoTagWarning);
   }catch(Exception ex){Tell("导入未完成："+ex.Message);}
   finally{
    artWorking=false;stopLoad.Dispose();stopLoad=null;
    foreach(var k in new[]{"Switch","Save","Trash","Link"})Btn(k).IsEnabled=true;
    A<DockPanel>("Fields").IsEnabled=true;Av("CancelImport",false);
   }
  }finally{if(temp!=null)try{File.Delete(temp);}catch{}}
 }
}
