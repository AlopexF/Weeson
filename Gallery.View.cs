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
 void PageTo(int n){
  if(n<0||n*pageSize>=found.Count||!Flush())return;
  page=n;selection.Clear();anchor="";A<ScrollViewer>("Wall").ScrollToTop();Display();RenderWall();
 }
 Canvas Board{get{return A<Canvas>("Board");}}
 void RenderWall(){
  if(lib==null)return;int generation=++paintId;
  var wall=A<ScrollViewer>("Wall");
  double width=wall.ViewportWidth;if(width<120)width=wall.ActualWidth-12;if(width<120)return;
  cards.Clear();Board.Children.Clear();Av("Pager",found.Count>pageSize);
  Btn("Prev").IsEnabled=page>0;Btn("Next").IsEnabled=(page+1)*pageSize<found.Count;
  Txt("Page").Text=(page+1)+" / "+Math.Max(1,(found.Count+pageSize-1)/pageSize);
  double gap=10,margin=14;bool list=viewMode=="列表",grid=viewMode=="网格";
  int cols=list?1:Math.Max(1,(int)Math.Round((width-margin*2+gap)/(A<Slider>("Scale").Value+gap)));
  double tile=list?width-margin*2:Math.Floor((width-margin*2-gap*(cols-1))/cols);
  var heights=new double[cols];var todo=new List<Tuple<ArtItem,Image>>();int layoutIndex=0;
  foreach(var item in found.Skip(page*pageSize).Take(pageSize)){
   int col=list?0:(grid?layoutIndex%cols:Array.IndexOf(heights,heights.Min()));double ratio=(double)item.Height/item.Width;
   double h=list?78:(grid?Math.Max(100,Math.Round(tile*.78)):Math.Max(85,Math.Min(tile*1.85,Math.Round(tile*ratio))));
   var g=new Grid{ClipToBounds=true};
   var pic=new Image{Stretch=list?Stretch.Uniform:grid?Stretch.UniformToFill:(ratio>1.85||tile*ratio<85?Stretch.Uniform:Stretch.UniformToFill)};
   RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);
   g.Children.Add(pic);
   if(smartActive&&activeSmartReference!=""&&visualScores.ContainsKey(item.Key)){
    int distance=visualScores[item.Key];string level=distance<=8?"高":distance<=16?"中":"低";
    g.Children.Add(new Border{Background=C("#B8171822"),CornerRadius=new CornerRadius(5),Padding=new Thickness(5,2,5,2),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(5),Child=new TextBlock{Text=level+"相似",FontSize=10,Foreground=Brushes.White}});
   }
   if(item.Rating>0){var mark=new Border{Background=C("#BA171521"),CornerRadius=new CornerRadius(6),Padding=new Thickness(6,2,6,2),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(5),Child=new TextBlock{Text="★ "+item.Rating,FontSize=11,Foreground=C("#FFE2A1")}};g.Children.Add(mark);}
   UIElement content=g;double cardHeight=h+6;
   if(list){
    var row=new Grid{Margin=new Thickness(5,4,7,4),VerticalAlignment=VerticalAlignment.Center};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(116)});row.ColumnDefinitions.Add(new ColumnDefinition());
    g.Width=108;g.Height=72;g.Clip=new RectangleGeometry(new Rect(0,0,108,72),4,4);Grid.SetColumn(g,0);row.Children.Add(g);
    var details=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};details.Children.Add(new TextBlock{Text=item.Title,FontSize=14,Foreground=C("#202124"),TextTrimming=TextTrimming.CharacterEllipsis});details.Children.Add(new TextBlock{Text=item.Info(),FontSize=12,Foreground=C("#62666D"),Margin=new Thickness(0,5,0,0),TextTrimming=TextTrimming.CharacterEllipsis});Grid.SetColumn(details,1);row.Children.Add(details);content=row;cardHeight=88;
   }else if(grid){
    var tileContent=new StackPanel();g.Height=h;g.Clip=new RectangleGeometry(new Rect(0,0,tile-4,h),4,4);tileContent.Children.Add(g);tileContent.Children.Add(new TextBlock{Text=item.Title,FontSize=12,Foreground=C("#202124"),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,6,2,0)});tileContent.Children.Add(new TextBlock{Text=item.Info(),FontSize=10,Foreground=C("#62666D"),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,2,2,0)});content=tileContent;cardHeight=h+42;
   }else{g.Clip=new RectangleGeometry(new Rect(0,0,tile-6,h),4,4);}
   var tileBox=new Border{Child=content,Width=tile,Height=cardHeight,BorderThickness=new Thickness(1),Padding=new Thickness(1),CornerRadius=new CornerRadius(7),BorderBrush=C("#D6D9DF"),Background=C("#F8F9FA"),Cursor=Cursors.Hand,ToolTip=item.Title+"\n"+item.Info()};
   double top=list?heights[0]:(grid?(layoutIndex/cols)*(cardHeight+gap):heights[col]);
   Canvas.SetTop(tileBox,top);Canvas.SetLeft(tileBox,list?margin:margin+col*(tile+gap));Board.Children.Add(tileBox);heights[col]=top+cardHeight+gap;layoutIndex++;
   cards[item.Key]=tileBox;
   tileBox.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;if(e.ClickCount==2){Zoom(item.Key);return;}Pick(item.Key,Keyboard.Modifiers);};
   tileBox.MouseRightButtonDown+=(s,e)=>{e.Handled=true;if(!selection.Contains(item.Key))Pick(item.Key,ModifierKeys.None);if(selection.Contains(item.Key))OpenAiMenu(tileBox);};
   tileBox.MouseEnter+=(s,e)=>{if(!selection.Contains(item.Key))tileBox.BorderBrush=C("#9B8BDC");};
   tileBox.MouseLeave+=(s,e)=>{if(!selection.Contains(item.Key))tileBox.BorderBrush=C("#D6D9DF");};
   BitmapSource b;if(cache.TryGetValue(item.Key,out b))pic.Source=b;else todo.Add(Tuple.Create(item,pic));
  }
  Board.Height=heights.Max()+12;SelectVisual();thumbnails=LoadThumbs(todo,generation);
 }
 static BitmapSource GetThumb(ArtLibrary library,ArtItem item){
  try{return ArtLibrary.Image(library.Thumb(item));}catch{try{return ArtLibrary.Image(library.Original(item));}catch{return null;}}
 }
 volatile int paintId;
 Task thumbnails=Task.FromResult(0);
 void StopPainting(){++paintId;paintDelay.Stop();}
 void ShowGallery(bool visible){
  if(!visible){StopPainting();CancelSmartSearch();}
  foreach(UIElement element in F<Grid>("MainGrid").Children)
   element.Visibility=(element==art)==visible?Visibility.Visible:Visibility.Collapsed;
 }
 async Task LoadThumbs(List<Tuple<ArtItem,Image>> todo,int generation){
  var library=lib;var ui=art.Dispatcher;
  try{
   for(int offset=0;offset<todo.Count;offset+=4){
    if(generation!=paintId||ui.HasShutdownStarted)return;
    var batch=todo.Skip(offset).Take(4).ToList();
    var loads=batch.Select(entry=>Task.Run(()=>Tuple.Create(entry,GetThumb(library,entry.Item1)))).ToArray();
    var results=await Task.WhenAll(loads).ConfigureAwait(false);
    if(generation!=paintId||ui.HasShutdownStarted)return;
    await ui.InvokeAsync(()=>{
     if(generation!=paintId||library!=lib)return;
     foreach(var result in results){
      var entry=result.Item1;var b=result.Item2;
      if(b!=null){
       if(cache.Count>=96)cache.Remove(cache.Keys.First());
       cache[entry.Item1.Key]=b;entry.Item2.Source=b;
      }else if(entry.Item2.Parent is Grid)((Grid)entry.Item2.Parent).Children.Add(new TextBlock{Text="文件不可用",HorizontalAlignment=HorizontalAlignment.Center});
     }
    },DispatcherPriority.Background).Task.ConfigureAwait(false);
   }
  }catch(OperationCanceledException)when(ui.HasShutdownStarted||generation!=paintId){}
   catch(Exception ex){
#if TEST
    throw new InvalidOperationException("Thumbnail regression",ex);
#else
    FaultLog.Record("缩略图",ex);if(!ui.HasShutdownStarted) _=ui.BeginInvoke(new Action(()=>{if(generation==paintId)Tell("缩略图刷新失败，按 F5 重试。"+ex.Message);}));
#endif
   }
 }
 void SelectVisual(){
  foreach(var kv in cards)kv.Value.BorderBrush=selection.Contains(kv.Key)?C("#6650B8"):C("#D6D9DF");
  Btn("AiActions").Content="✦  AI 动作 · 选中 "+selection.Count+" 项";Btn("AiActions").IsEnabled=selection.Count>0&&!aiWorking&&!artWorking;
  Txt("Total").Text=found.Count+" 张素材"+(selection.Count>0?"    ·    已选 "+selection.Count+" 张":"")+"    ·    "+sort;
 }
 List<ArtItem> Picked(){return lib==null?new List<ArtItem>():lib.Items.Where(i=>selection.Contains(i.Key)).ToList();}
 void Pick(string id,ModifierKeys mod){
  if(artWorking||!Flush())return;
  art.Focus();
  if((mod&ModifierKeys.Shift)!=0&&anchor!=""&&found.Any(i=>i.Key==anchor)){
   int i=found.FindIndex(x=>x.Key==anchor),j=found.FindIndex(x=>x.Key==id);
   selection=new HashSet<string>(found.Skip(Math.Min(i,j)).Take(Math.Abs(i-j)+1).Select(x=>x.Key));
  }else{
   if((mod&ModifierKeys.Control)==0)selection.Clear();
   if(!selection.Add(id))selection.Remove(id);anchor=id;
  }
  SelectVisual();Display();if(!showRight){showRight=true;LayoutArt();}
 }


 void Display(){
  var chosen=Picked();bool any=chosen.Count>0;
  Av("NoPick",!any);Av("Fields",any);if(!any){Txt("Detail").Text="素材详情";return;}
  updating=true;editingBatch=chosen.Count>1;
  var it=chosen[0];dirty=false;Btn("Save").Content=editingBatch?"应用到所选图片":"保存更改";
  Av("Single",!editingBatch);Av("More",!editingBatch);Av("Reveal",!editingBatch);Av("BatchHint",editingBatch);
  Txt("Detail").Text=editingBatch?"批量编辑 · "+chosen.Count+" 张":"素材详情";
  Input("NameBox").Text=it.Title;Input("Tags").Text=editingBatch?"":it.Tags;Input("Album").Text=editingBatch?"":string.Join(", ",it.Folders());
  Input("Source").Text=it.Source;Input("Comment").Text=it.Comment;
  rating=editingBatch?-1:it.Rating;DrawStars();
  Btn("Trash").Content=it.Trash?"恢复素材":"移到回收站";
  if(!editingBatch){
   Txt("Info").Text=it.Info();Txt("Origin").Text="原文件  "+it.Original+"\n导入于  "+it.Imported.ToLocalTime().ToString("yyyy.MM.dd  HH:mm");
   BitmapSource thumb;
   if(!cache.TryGetValue(it.Key,out thumb))thumb=GetThumb(lib,it);
   A<Image>("Small").Source=thumb;
   var sw=A<WrapPanel>("Palette");sw.Children.Clear();
   foreach(string color in it.Palette.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){
    var square=new Button{Width=29,Height=23,Margin=new Thickness(0,0,4,3),Background=C(color),Padding=new Thickness(0),ToolTip="点击添加颜色条件；Ctrl + 点击复制色码  "+color,BorderBrush=C("#D6D9DF")};
    square.Click+=(s,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control)CopyText(color,"已复制 "+color);else ToggleSmartColor(color);};sw.Children.Add(square);
   }
  }
  updating=false;
 }
 void DrawStars(){
  var row=A<StackPanel>("Stars");row.Children.Clear();
  for(int i=1;i<=5;i++){
   int v=i;var btn=new Button{FontFamily=new FontFamily("Segoe UI Symbol"),FontSize=17,Foreground=C(v<=rating?"#F7CA78":"#77798F"),Padding=new Thickness(3,0,3,0),Background=Brushes.Transparent,Content=v<=rating?"★":"☆",ToolTip=i+" 星 · 再点一次清空评分"};
   btn.Click+=(s,e)=>SetRating(rating==v?0:v);row.Children.Add(btn);
  }
 }
 void SetRating(int r){rating=r;dirty=true;Btn("Save").Content="保存更改  •";DrawStars();}
 bool Flush(){
  if(!dirty||selection.Count==0||lib==null)return true;
  if(artWorking)return false;
  var label=Input("NameBox").Text.Trim();var albums=ArtItem.Split(Input("Album").Text).Select(ArtItem.Folder).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var tags=ArtItem.Split(Input("Tags").Text);
  try{
   lib.Edit(selection,it=>{
    if(!editingBatch){
     if(label!="")it.Title=label;it.Source=Input("Source").Text.Trim();it.Comment=Input("Comment").Text.Trim();it.Tags=string.Join(", ",tags);
    }else it.Tags=string.Join(", ",it.Labels().Concat(tags).Distinct(StringComparer.OrdinalIgnoreCase));
    if(!editingBatch||albums.Length>0){it.Album=albums.FirstOrDefault()??"";it.AdditionalAlbums=albums.Skip(1).ToList();}
    if(rating>=0)it.Rating=rating;
   });
   var updated=lib.Items.ToDictionary(i=>i.Key);found=found.Select(i=>updated[i.Key]).ToList();dirty=false;MakeNav();Tell("已自动保存到本机。");Btn("Save").Content="保存更改";Schedule();return true;
  }catch(Exception ex){Tell("保存失败："+ex.Message);if(W.IsVisible)MessageBox.Show(W,"无法保存修改。请先检查素材库的写入权限和剩余空间。\n"+ex.Message,"凤凰座A");return false;}
 }
 void TrashArt(){
  if(artWorking||selection.Count==0||!Flush())return;
  bool trash=kind!="回收站";
  try{lib.Edit(selection,it=>it.Trash=trash);MakeNav();UpdateResults();Tell(trash?"已移至图库回收站，可随时恢复。原图未改动。":"已恢复到原有分类。");}
  catch(Exception e){Tell(e.Message);}
 }
 void CopyText(string text,string msg){try{Clipboard.SetText(text);Tell(msg);}catch{Tell("剪贴板正忙，请重试。");}}
 void CopyArt(){
  if(!Flush()||lib==null)return;
  var pics=Picked();if(pics.Count==0)return;
  CopyText(string.Join("\r\n",pics.Select(i=>i.Link(lib.Original(i)))),"已复制 "+pics.Count+" 条本机 Markdown 引用，可粘贴到笔记。");
 }
 void OpenComparePreview(){
  if(lib==null)return;var items=Picked().Where(it=>File.Exists(lib.Thumb(it))).Take(12).ToList();
  if(items.Count==0){Tell("先选中要对照预览的素材。最多同时对照 12 项。");return;}
  var library=lib;var window=new Window{Owner=W,Title="凤凰座A · 素材对照 · "+items.Count+" 项",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(Math.Max(780,W.ActualWidth*.86),1500),Height=Math.Min(Math.Max(560,W.ActualHeight*.82),1100),MinWidth=640,MinHeight=440,Background=C("#F3F4F6")};
  var root=new DockPanel{Margin=new Thickness(12)};window.Content=root;var bar=new DockPanel{Margin=new Thickness(2,0,2,10)};DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
  var title=new TextBlock{Text="并排对照 · "+items.Count+" 项",FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=C("#202124"),VerticalAlignment=VerticalAlignment.Center};bar.Children.Add(title);
  var pin=new CheckBox{Content="窗口置顶",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,5,0)};DockPanel.SetDock(pin,Dock.Right);bar.Children.Add(pin);pin.Checked+=(s,e)=>window.Topmost=true;pin.Unchecked+=(s,e)=>window.Topmost=false;
  var wrap=new WrapPanel{Margin=new Thickness(2)};root.Children.Add(new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  var images=new List<Image>();foreach(var item in items){var pic=new Image{Stretch=Stretch.Uniform,Width=260,Height=190};RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);var stack=new StackPanel();stack.Children.Add(new Border{Child=pic,Background=C("#FFFFFF"),CornerRadius=new CornerRadius(6),Padding=new Thickness(4)});stack.Children.Add(new TextBlock{Text=item.Title,Foreground=C("#202124"),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,6,2,0)});stack.Children.Add(new TextBlock{Text=item.Info(),Foreground=C("#62666D"),FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,3,2,2)});var card=new Border{Child=stack,Width=278,Margin=new Thickness(5),Padding=new Thickness(6),BorderThickness=new Thickness(1),BorderBrush=C("#D6D9DF"),CornerRadius=new CornerRadius(8),Background=C("#F8F9FA"),Cursor=Cursors.Hand,ToolTip="双击打开大图预览"};card.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Zoom(item.Key);};wrap.Children.Add(card);images.Add(pic);}
  window.Loaded+=(s,e)=>LoadCompareThumbnails(window,library,items,images);window.Show();
 }
 async void LoadCompareThumbnails(Window window,ArtLibrary library,List<ArtItem> items,List<Image> images){
  var loads=items.Select(it=>Task.Run(()=>GetThumb(library,it))).ToArray();BitmapSource[] bitmaps;
  try{bitmaps=await Task.WhenAll(loads);}catch{Tell("对照预览读取缩略图失败，请重试。");return;}
  if(!window.IsVisible||library!=lib)return;
  for(int i=0;i<bitmaps.Length&&i<images.Count;i++)images[i].Source=bitmaps[i];
  if(bitmaps.All(bitmap=>bitmap==null))Tell("对照预览没有可用缩略图，请检查素材库文件。");
 }
}