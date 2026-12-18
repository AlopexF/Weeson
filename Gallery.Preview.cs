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
 void Zoom(string id){
  if(artWorking||aiWorking||!Flush())return;
  var images=found.ToList();
  int index=images.FindIndex(i=>i.Key==id);if(index<0)return;
  var frame=new Window{Owner=W,Title="凤凰座A · 大图预览",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=W.ActualWidth*.93,Height=W.ActualHeight*.92,Background=C("#F3F4F6"),MinWidth=520,MinHeight=420,ShowInTaskbar=true};
  var dock=new DockPanel();var strip=new DockPanel{Margin=new Thickness(13,9,13,9)};
  DockPanel.SetDock(strip,Dock.Bottom);dock.Children.Add(strip);
  var label=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Foreground=C("#202124"),TextTrimming=TextTrimming.CharacterEllipsis,FontSize=14};
  var buttons=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(buttons,Dock.Right);strip.Children.Add(buttons);strip.Children.Add(label);
  var scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
  var picture=new Image{Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
  var annotationLayer=new Canvas{Background=Brushes.Transparent,IsHitTestVisible=false};var media=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};media.Children.Add(picture);media.Children.Add(annotationLayer);
  dock.Children.Add(scroll);scroll.Content=media;frame.Content=dock;
  double factor=1;int generation=0,gifIndex=0;bool previewClosed=false,annotationMode=false,actualSize=false;GifClip gifClip=null;
  Action fit=null;var gifTimer=new DispatcherTimer();
  Action stopGif=()=>{gifTimer.Stop();if(gifClip!=null){gifClip.Dispose();gifClip=null;}gifIndex=0;};
  gifTimer.Tick+=(s,e)=>{if(gifClip==null)return;gifIndex=(gifIndex+1)%gifClip.FrameCount;picture.Source=gifClip.Frame(gifIndex);fit();gifTimer.Interval=gifClip.Delay(gifIndex);};
  Button playButton=null;
  Action toggleGif=()=>{if(gifClip==null||gifClip.FrameCount<2)return;if(gifTimer.IsEnabled){gifTimer.Stop();playButton.Content="播放 GIF";}else{gifTimer.Interval=gifClip.Delay(gifIndex);gifTimer.Start();playButton.Content="暂停 GIF";}};
  fit=()=>{
   if(picture.Source==null)return;
   var ratio=Math.Min(Math.Max(1,scroll.ActualWidth-26)/picture.Source.Width,Math.Max(1,scroll.ActualHeight-26)/picture.Source.Height);
   double zoom=actualSize?1:factor;picture.Width=picture.Source.Width*ratio*zoom;picture.Height=picture.Source.Height*ratio*zoom;
   media.Width=picture.Width;media.Height=picture.Height;annotationLayer.Width=picture.Width;annotationLayer.Height=picture.Height;
  };
  Action<ArtItem> drawAnnotations=null;drawAnnotations=it=>{
   annotationLayer.Children.Clear();if(it==null||annotationLayer.Width<=0||annotationLayer.Height<=0)return;
   for(int markIndex=0;markIndex<it.Annotations.Count;markIndex++){
    int captured=markIndex;var mark=it.Annotations[markIndex];
    var pin=new Border{Width=25,Height=25,CornerRadius=new CornerRadius(13),Background=C("#6650B8"),BorderBrush=Brushes.White,BorderThickness=new Thickness(2),ToolTip=mark.Text,Child=new TextBlock{Text=(markIndex+1).ToString(),Foreground=Brushes.White,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
    Canvas.SetLeft(pin,Math.Max(0,Math.Min(annotationLayer.Width-25,mark.X*annotationLayer.Width-12)));Canvas.SetTop(pin,Math.Max(0,Math.Min(annotationLayer.Height-25,mark.Y*annotationLayer.Height-12)));
    var menu=new ContextMenu{Background=C("#F8F9FA"),Foreground=C("#202124"),BorderBrush=C("#D6D9DF")};
    var edit=new MenuItem{Header="编辑标注",Padding=new Thickness(8,5,14,5)};edit.Click+=(s,e)=>{string text=PromptAnnotation("编辑标注",mark.Text);if(text==null)return;SaveAnnotation(images,drawAnnotations,it.Key,captured,text,mark.X,mark.Y,false);};menu.Items.Add(edit);
    var remove=new MenuItem{Header="删除标注",Padding=new Thickness(8,5,14,5)};remove.Click+=(s,e)=>{if(MessageBox.Show(frame,"删除这条图片标注？","删除标注",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)SaveAnnotation(images,drawAnnotations,it.Key,captured,"",mark.X,mark.Y,true);};menu.Items.Add(remove);pin.ContextMenu=menu;annotationLayer.Children.Add(pin);
   }
  };
  annotationLayer.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(!annotationMode||e.OriginalSource!=annotationLayer)return;var p=e.GetPosition(annotationLayer);
   if(p.X<0||p.Y<0||p.X>annotationLayer.Width||p.Y>annotationLayer.Height)return;
   string text=PromptAnnotation("添加图片标注","");if(text==null)return;
   var current=images[index];SaveAnnotation(images,drawAnnotations,current.Key,-1,text,p.X/annotationLayer.Width,p.Y/annotationLayer.Height,false);e.Handled=true;
  };
  Button annotateButton=null;
  Slider zoomSlider=null;TextBlock zoomText=null;
  Action<double> setZoom=value=>{actualSize=false;factor=Math.Max(.25,Math.Min(4,value));if(zoomSlider!=null&&Math.Abs(zoomSlider.Value-factor)>.001)zoomSlider.Value=factor;if(zoomText!=null)zoomText.Text=Math.Abs(factor-1)<.01?"适应":Math.Round(factor*100)+"%";fit();};
  Func<int,Task> loadPreview=async delta=>{
   index=(index+delta+images.Count)%images.Count;int seq=++generation;var it=images[index];factor=1;actualSize=false;if(zoomText!=null)zoomText.Text="适应";if(zoomSlider!=null)zoomSlider.Value=1;
   annotationMode=false;annotationLayer.IsHitTestVisible=false;if(annotateButton!=null)annotateButton.Content="添加标注";
   stopGif();if(playButton!=null){playButton.IsEnabled=false;playButton.Content="播放 GIF";}
   picture.Source=null;label.Text=(index+1)+" / "+images.Count+"    "+it.Title+"    "+it.Info();
   try{
    if(String.Equals(it.Ext,".gif",StringComparison.OrdinalIgnoreCase)){
     var clip=await Task.Run(()=>new GifClip(lib.Original(it)));
     if(previewClosed||generation!=seq){clip.Dispose();return;}
     gifClip=clip;gifIndex=0;picture.Source=clip.Frame(0);label.Text+=("    GIF · "+clip.FrameCount+" 帧");fit();drawAnnotations(lib.Items.FirstOrDefault(x=>x.Key==it.Key));
     if(playButton!=null&&clip.FrameCount>1){playButton.IsEnabled=true;playButton.Content="暂停 GIF";gifTimer.Interval=clip.Delay(0);gifTimer.Start();}
    }else{var img=await Task.Run(()=>ArtLibrary.Image(lib.Original(it),4096));if(previewClosed||generation!=seq)return;picture.Source=img;fit();drawAnnotations(lib.Items.FirstOrDefault(x=>x.Key==it.Key));}
   }
   catch{if(generation==seq)label.Text="无法打开副本，请检查素材库。";}
  };
  Action<int> go=delta=>RunUi("预览图片",()=>loadPreview(delta));
  Func<string,Action,Button> btn=(txt,act)=>{var b=new Button{Content=txt,Style=(Style)art.FindResource(typeof(Button)),Margin=new Thickness(3,0,0,0)};b.Click+=(s,e)=>act();buttons.Children.Add(b);return b;};
  annotateButton=btn("添加标注",()=>{annotationMode=!annotationMode;annotationLayer.IsHitTestVisible=annotationMode;annotationLayer.Cursor=annotationMode?Cursors.Cross:Cursors.Arrow;annotateButton.Content=annotationMode?"完成标注":"添加标注";});
  playButton=btn("播放 GIF",toggleGif);playButton.IsEnabled=false;
  btn("‹",()=>go(-1));btn("›",()=>go(1));btn("－",()=>setZoom(factor/1.25));btn("适应窗口",()=>setZoom(1));btn("＋",()=>setZoom(factor*1.25));
  var topmost=new CheckBox{Content="置顶",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,4,0),ToolTip="将此预览窗口保持在其他窗口上方"};topmost.Checked+=(s,e)=>frame.Topmost=true;topmost.Unchecked+=(s,e)=>frame.Topmost=false;buttons.Children.Add(topmost);
  zoomSlider=new Slider{Minimum=.25,Maximum=4,Value=1,Width=96,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,2,0),ToolTip="以适应窗口尺寸为基准，缩放 25% 到 400%"};buttons.Children.Add(zoomSlider);zoomText=new TextBlock{Text="适应",VerticalAlignment=VerticalAlignment.Center,Foreground=C("#34363A"),MinWidth=38};buttons.Children.Add(zoomText);
  zoomSlider.ValueChanged+=(s,e)=>{if(!previewClosed){actualSize=false;factor=zoomSlider.Value;zoomText.Text=Math.Abs(factor-1)<.01?"适应":Math.Round(factor*100)+"%";fit();}};
  btn("关闭",frame.Close);
  frame.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)frame.Close();else if(e.Key==Key.Left)go(-1);else if(e.Key==Key.Right)go(1);else if(e.Key==Key.Space){actualSize=!actualSize;if(!actualSize)setZoom(1);else zoomText.Text="原尺寸";fit();e.Handled=true;return;}else return;e.Handled=true;};
  Point gestureStart=new Point();bool gestureActive=false;
  frame.PreviewMouseRightButtonDown+=(s,e)=>{if(e.OriginalSource is Button||e.OriginalSource is Slider)return;gestureStart=e.GetPosition(frame);gestureActive=true;};
  frame.PreviewMouseRightButtonUp+=(s,e)=>{if(!gestureActive)return;gestureActive=false;Point end=e.GetPosition(frame);double dx=end.X-gestureStart.X,dy=end.Y-gestureStart.Y;if(Math.Abs(dx)<42&&Math.Abs(dy)<42)return;if(Math.Abs(dx)>Math.Abs(dy))go(dx>0?-1:1);else setZoom(factor*(dy<0?1.2:1/1.2));e.Handled=true;};
  scroll.SizeChanged+=(s,e)=>fit();scroll.PreviewMouseWheel+=(s,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control){setZoom(factor*(e.Delta>0?1.2:1/1.2));e.Handled=true;}};
  frame.Loaded+=(s,e)=>{frame.Activate();go(0);};frame.Closed+=(s,e)=>{previewClosed=true;generation++;stopGif();};frame.Show();frame.Activate();
 }
 string PromptAnnotation(string title,string initial){
  var dialog=new Window{Owner=W,Title=title,Width=440,Height=220,MinWidth=380,MinHeight=190,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=C("#F3F4F6"),FontFamily=W.FontFamily};
  var root=new DockPanel{Margin=new Thickness(18)};dialog.Content=root;var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);
  var text=new TextBox{Text=initial,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=500,MinHeight=90,Padding=new Thickness(9)};root.Children.Add(text);
  var cancel=new Button{Content="取消",Margin=new Thickness(0,10,8,0)};cancel.Click+=(s,e)=>dialog.DialogResult=false;buttons.Children.Add(cancel);
  string result=null;var save=new Button{Content="保存标注",Margin=new Thickness(0,10,0,0),Background=C("#6650B8"),Foreground=Brushes.White,BorderBrush=C("#6650B8")};save.Click+=(s,e)=>{if(String.IsNullOrWhiteSpace(text.Text)){MessageBox.Show(dialog,"请填写标注内容。","图片标注");return;}result=text.Text.Trim();dialog.DialogResult=true;};buttons.Children.Add(save);
  return dialog.ShowDialog()==true?result:null;
 }
 void SaveAnnotation(List<ArtItem> images,Action<ArtItem> redraw,string itemKey,int markIndex,string text,double x,double y,bool remove){
  if(lib==null||String.IsNullOrWhiteSpace(itemKey))return;
  try{
   lib.Edit(new HashSet<string>{itemKey},it=>{
    if(remove){if(markIndex>=0&&markIndex<it.Annotations.Count)it.Annotations.RemoveAt(markIndex);}
    else if(markIndex<0){if(it.Annotations.Count<500)it.Annotations.Add(new ArtAnnotation{X=Math.Max(0,Math.Min(1,x)),Y=Math.Max(0,Math.Min(1,y)),Text=text.Trim()});}
    else if(markIndex<it.Annotations.Count){it.Annotations[markIndex].Text=text.Trim();it.Annotations[markIndex].X=Math.Max(0,Math.Min(1,x));it.Annotations[markIndex].Y=Math.Max(0,Math.Min(1,y));}
   });
   var updated=lib.Items.FirstOrDefault(it=>it.Key==itemKey);if(updated==null)return;
   int i=images.FindIndex(it=>it.Key==itemKey);if(i>=0)images[i]=updated;
   found=found.Select(it=>it.Key==itemKey?updated:it).ToList();
   redraw(updated);
   Tell(remove?"已删除图片标注。":"图片标注已保存到图库。");
  }catch(Exception ex){MessageBox.Show(W,"保存标注失败："+ex.Message,"凤凰座A");}
 }
 sealed class GifClip:IDisposable{
  readonly System.Drawing.Image image;readonly System.Drawing.Imaging.FrameDimension dimension;readonly int[] delays;
  public readonly int FrameCount;
  public GifClip(string path){
   var loaded=System.Drawing.Image.FromFile(path);image=loaded;
   try{
    var dimensions=image.FrameDimensionsList;dimension=dimensions.Length==0?System.Drawing.Imaging.FrameDimension.Time:new System.Drawing.Imaging.FrameDimension(dimensions[0]);
    FrameCount=Math.Max(1,image.GetFrameCount(dimension));delays=Enumerable.Repeat(100,FrameCount).ToArray();
    try{var property=image.GetPropertyItem(0x5100);for(int i=0;i<FrameCount&&i*4+3<property.Value.Length;i++){int delay=BitConverter.ToInt32(property.Value,i*4)*10;if(delay>0)delays[i]=Math.Max(20,Math.Min(10000,delay));}}
    catch{}
   }catch{loaded.Dispose();throw;}
  }
  public TimeSpan Delay(int frame){return TimeSpan.FromMilliseconds(delays[Math.Max(0,Math.Min(FrameCount-1,frame))]);}
  public BitmapSource Frame(int frame){
   image.SelectActiveFrame(dimension,frame);int width=image.Width,height=image.Height;double scale=Math.Min(1d,1280d/Math.Max(width,height));
   int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
   using(var bitmap=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
    using(var graphics=System.Drawing.Graphics.FromImage(bitmap)){graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;graphics.DrawImage(image,new System.Drawing.Rectangle(0,0,w,h),0,0,width,height,System.Drawing.GraphicsUnit.Pixel);}
    IntPtr handle=bitmap.GetHbitmap();try{var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());source.Freeze();return source;}finally{DeleteObject(handle);}
   }
  }
  public void Dispose(){image.Dispose();}
 }
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
}