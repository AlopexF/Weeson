using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("凤凰座A · 个人知识库")]
[assembly:AssemblyProduct("凤凰座A")]
[assembly:AssemblyVersion("2.4.7.0")]
[assembly:AssemblyFileVersion("2.4.7.0")]
[assembly:AssemblyInformationalVersion("2.4.7")]

partial class Shell {
 public Window W; Vault db; Note current; bool one,busy,chat=true,loading;
 TextBox search,question,body;ListBox notes;StackPanel messages;
 CancellationTokenSource cancel;
 readonly List<string> history=new List<string>();
 T F<T>(string n) where T:class {return (T)W.FindName(n);}
 Button B(string n){return F<Button>(n);}
 TextBlock T(string n){return F<TextBlock>(n);}
 void On(string n,Action a){B(n).Click+=(s,e)=>a();}
 static Brush C(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 void Visible(string name,bool yes){F<UIElement>(name).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
 void Status(string s){T("Status").Text=s;T("Status").ToolTip=s;Visible("Status",s!="");}
 public Shell(Vault d){
  db=d;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))W=(Window)XamlReader.Load(stream);
  WindowChrome.SetWindowChrome(W,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
  W.Width=Math.Min(W.Width,SystemParameters.WorkArea.Width-16);W.Height=Math.Min(W.Height,SystemParameters.WorkArea.Height-16);
  W.StateChanged+=(s,e)=>{B("Max").Content=W.WindowState==WindowState.Maximized?"\uE923":"\uE922";((Border)W.Content).Padding=new Thickness(W.WindowState==WindowState.Maximized?7:0);};
  foreach(string id in new[]{"Brand","Top"})F<FrameworkElement>(id).MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Toggle();else if(e.LeftButton==MouseButtonState.Pressed)W.DragMove();};
  On("Min",()=>W.WindowState=WindowState.Minimized);On("Max",Toggle);On("Close",()=>W.Close());
  W.Closing+=(s,e)=>{if(cancel!=null)cancel.Cancel();};
  search=F<TextBox>("Search");question=F<TextBox>("Question");body=F<TextBox>("Body");notes=F<ListBox>("Notes");messages=F<StackPanel>("Messages");
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(190)};
  timer.Tick+=(s,e)=>{timer.Stop();Fill();};
  search.TextChanged+=(s,e)=>{bool empty=search.Text.Length==0;Visible("SearchHint",empty);Visible("Keys",empty);Visible("ClearSearch",!empty);timer.Stop();timer.Start();};
  question.TextChanged+=(s,e)=>Visible("Hint",question.Text.Length==0);
  On("ClearSearch",()=>{search.Clear();search.Focus();});
  notes.SelectionChanged+=(s,e)=>{if(notes.SelectedItem!=null)Read((Note)((ListBoxItem)notes.SelectedItem).Tag);};
  notes.PreviewMouseLeftButtonUp+=(s,e)=>{var li=ItemsControl.ContainerFromElement(notes,e.OriginalSource as DependencyObject) as ListBoxItem;if(li!=null)Read((Note)li.Tag);};
  On("AskTab",()=>{View(true);question.Focus();});
  On("ReadTab",()=>{if(current!=null)Read(current);else if(notes.Items.Count>0)notes.SelectedIndex=0;else Status("暂时没有可阅读的笔记。");});
  On("WorkspaceSwitch",()=>OpenWorkspaceMenu(B("WorkspaceSwitch")));
  On("Open",()=>{if(current==null||current.File==null)return;try{Process.Start(new ProcessStartInfo("obsidian://open?path="+Uri.EscapeDataString(current.File)){UseShellExecute=true});}catch{MessageBox.Show(W,"无法启动 Obsidian，请检查安装状态。","凤凰座A");}});
  On("OnNote",()=>{one=true;View(true);Scope();question.Focus();});
  On("Scope",()=>{if(current==null){Status("先从左侧选择笔记，再点「就这篇提问」。");return;}one=!one;Scope();Status("");});
  On("NewChat",Reset);On("Refresh",()=>Reload(db.Root,false));
  On("Choose",()=>{using(var dlg=new Forms.FolderBrowserDialog{Description="选择带有 .obsidian 文件夹的仓库",ShowNewFolderButton=false,SelectedPath=db.Root}){
    if(dlg.ShowDialog()==Forms.DialogResult.OK)Reload(dlg.SelectedPath,true);
  }});
  On("Summary",()=>Suggest("请概括所选笔记的核心观点，列出三条重点并注明出处。"));
  On("Connect",()=>Suggest("请比较这些笔记中有联系的观点，指出共识和分歧，并列出依据。"));
  On("Quiz",()=>Suggest("请根据笔记出三道复习题，文末附参考答案和出处。"));
  On("Preview",Preview);On("Send",Send);
  On("Copy",()=>{
   if(loading||busy)return;
   if(question.Text.Trim().Length==0){Status("先输入问题，再复制提问和相关片段。");question.Focus();return;}
   var parts=Parts();if(parts.Count==0){Status("没有可复制的文字。");return;}
   try{Clipboard.SetText(Cloud.Prompt(question.Text.Trim(),History(),parts));Status("已复制问题与 "+parts.Count+" 个片段，可粘贴到 ChatGPT。");}catch{Status("剪贴板正在使用，请稍后重试。");}
  });
  InitArt();
  W.PreviewKeyDown+=(s,e)=>{
   if(art.Visibility==Visibility.Visible){ArtKeys(e);return;}
   if(e.Key==Key.F5&&!busy){Reload(db.Root,false);e.Handled=true;}
   if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Enter&&chat&&!busy){Send();e.Handled=true;}
   if(e.Key==Key.Escape&&!busy){if(!chat)View(true);else if(search.IsKeyboardFocusWithin)search.Clear();}
  };
  View(true);Status("");SetRoot();Scope();W.SizeChanged+=(s,e)=>Scope();
 }
 void Toggle(){W.WindowState=W.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void SetRoot(){T("Root").Text=db.Root;T("Root").ToolTip=db.Root;}
 public void Reload(string path,bool switched){RunUi("加载笔记",()=>ReloadCore(path,switched));} async Task ReloadCore(string path,bool switched){
  if(busy||loading)return;
  loading=true;Status("正在读取笔记…");B("Choose").IsEnabled=B("Refresh").IsEnabled=false;
  var fresh=new Vault{Root=path,Demo=db.Demo};
  try{
   await Task.Run(()=>fresh.Load());if(closed)return;
   string file=current==null?null:current.File;db=fresh;SetRoot();
   if(switched){Reset();search.Clear();}
   current=db.All.FirstOrDefault(n=>n.File!=null&&n.File==file);
   if(current==null){one=false;View(true);}else if(!chat)Read(current);
   Fill();Scope();Status(db.Skipped>0?"有 "+db.Skipped+" 项过大或无法读取。":"");
  }catch(Exception ex){View(true);Status(ex.Message);}
  finally{loading=false;if(!closed)B("Choose").IsEnabled=B("Refresh").IsEnabled=true;}
 }
 void Scope(){
  T("ScopeText").Text=one&&current!=null?"单篇 · "+current.Name:"全库检索  ⇄";
  B("Scope").MaxWidth=Math.Max(145,Math.Min(400,W.ActualWidth-640));
  T("Intro").Text=one&&current!=null?"本次提问只检索选中的笔记":"从左侧选一篇笔记，或直接向整个仓库提问";
 }
 void View(bool ask){
  chat=ask;Visible("Reader",!ask);Visible("Chat",ask);Visible("Compose",ask);Visible("NewChat",ask);
  T("WorkspaceName").Text=ask?"云端问答":"笔记阅读";T("WorkspaceHeader").Text=ask?"云端问答":"笔记阅读";
  foreach(string name in new[]{"AskTab","ReadTab"}){
    bool active=(name=="AskTab")==ask;
    B(name).Foreground=C(active?"#6650B8":"#70747C");B(name).Background=C(active?"#E5E7EB":"Transparent");
  }
 }
 void OpenWorkspaceMenu(Button anchor){
  var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Background=C("#F8F9FA"),Foreground=C("#202124"),BorderBrush=C("#C8CCD3"),Padding=new Thickness(5)};
  var itemStyle=new Style(typeof(MenuItem));itemStyle.Setters.Add(new Setter(Control.ForegroundProperty,C("#202124")));itemStyle.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(12,9,24,9)));itemStyle.Setters.Add(new Setter(Control.TemplateProperty,WorkspaceMenuItemTemplate()));menu.Resources.Add(typeof(MenuItem),itemStyle);
  foreach(string option in new[]{"素材库","云端问答","笔记阅读"}){var item=new MenuItem{Header=option,Padding=new Thickness(12,9,24,9),Foreground=C("#202124"),Background=Brushes.Transparent,FontSize=13};item.Click+=(s,e)=>SwitchWorkspace(option);menu.Items.Add(item);}
  anchor.ContextMenu=menu;menu.IsOpen=true;
 }
 ControlTemplate WorkspaceMenuItemTemplate(){var template=new ControlTemplate(typeof(MenuItem));var border=new FrameworkElementFactory(typeof(Border));border.Name="Surface";border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(MenuItem.HeaderProperty));content.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);content.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);border.AppendChild(content);template.VisualTree=border;var highlight=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};highlight.Setters.Add(new Setter(Border.BackgroundProperty,C("#D6D9DF"),"Surface"));template.Triggers.Add(highlight);return template;}
 void SwitchWorkspace(string target){
  if(target=="素材库"){GalleryStart();return;}
  if(artWorking||aiWorking||!Flush())return;
  ShowGallery(false);if(!started){started=true;Reload(db.Root,false);}
  if(target=="云端问答"){View(true);question.Focus();return;}
  if(current!=null)Read(current);else if(notes.Items.Count>0)notes.SelectedIndex=0;else{View(false);Status("暂时没有可阅读的笔记。");}
 }
 void Reset(){if(busy)return;history.Clear();messages.Children.Clear();Visible("Welcome",true);Visible("Stream",false);one=false;Scope();Status("");View(true);question.Clear();question.Focus();}
 public void Fill(){
  notes.Items.Clear();var items=db.Search(search.Text);bool filter=search.Text.Trim()!="";
  T("Count").Text=(filter?"搜索结果":"最近更新")+"   ·   "+items.Count+(items.Count>250?"（显示 250）":"");
  foreach(var n in items.Take(250)){
   var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});grid.ColumnDefinitions.Add(new ColumnDefinition());
   var icon=new TextBlock{Text="\uE8A5",FontFamily=new FontFamily("Segoe MDL2 Assets"),Foreground=C("#6650B8"),Margin=new Thickness(0,4,0,0),FontSize=15};
   var desc=new StackPanel();
   desc.Children.Add(new TextBlock{Text=n.Name,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=C("#202124"),FontSize=14});
   desc.Children.Add(new TextBlock{Text=n.Date.ToString("yyyy.MM.dd")+"   ·   "+n.Text.Length.ToString("N0")+" 字符",Foreground=C("#62666D"),FontSize=11.5,Margin=new Thickness(0,6,0,0)});
   grid.Children.Add(icon);Grid.SetColumn(desc,1);grid.Children.Add(desc);
   notes.Items.Add(new ListBoxItem{Content=grid,Tag=n,ToolTip=n.Rel});
  }
  if(items.Count==0)notes.Items.Add(new ListBoxItem{Content=filter?"没有找到匹配的笔记":"没有 Markdown 笔记",IsHitTestVisible=false,IsEnabled=false,Foreground=C("#62666D")});
 }
 public void Read(Note n){
  if(n==null)return;current=n;View(false);Scope();T("Heading").Text=n.Name;T("Heading").ToolTip=n.Rel;
  T("Meta").Text=n.Date.ToString("yyyy.MM.dd")+" 更新    ·    "+n.Text.Length.ToString("N0")+" 字符    ·    只读预览";
  body.Text=n.Text;body.ScrollToHome();
  string term=search.Text.Trim().Split(' ')[0];
  if(term.Length>0){
   string displayed=body.Text;int at=Vault.Pos(displayed,term);
   if(at>=0)body.Dispatcher.BeginInvoke(new Action(()=>{if(current!=n||body.Text.Length<at+term.Length)return;body.Select(at,term.Length);int line=body.GetLineIndexFromCharacterIndex(at);if(line>=0)body.ScrollToLine(Math.Max(0,line-2));}),DispatcherPriority.ContextIdle);
  }
 }
 void Suggest(string s){question.Text=s;question.Focus();question.CaretIndex=s.Length;}
 List<Piece> Parts(){return db.Select(question.Text.Trim(),one?current:null);}
 string History(){var h=string.Join("\n",history.Skip(Math.Max(0,history.Count-4)));return h.Length>4000?h.Substring(h.Length-4000):h;}
 void Preview(){
  if(loading)return;var picks=Parts();
  if(picks.Count==0){Status("没有可供提问的文字。");return;}
  var box=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(22),FontSize=14,BorderThickness=new Thickness(0),Text=Cloud.Prompt(question.Text.Trim(),History(),picks)};
  new Window{Owner=W,Title="发送预览 · "+picks.Count+" 个片段 · 关闭后可修改问题",Width=680,Height=Math.Min(610,W.ActualHeight-30),Content=box,WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog();
 }
 void Bubble(string text,bool user,List<Piece> picks=null){
  Visible("Stream",true);Visible("Welcome",false);
  var st=new StackPanel();
  var box=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=15,Foreground=C("#202124"),IsReadOnlyCaretVisible=false};
  TextBlock.SetLineHeight(box,25);st.Children.Add(box);
  if(picks!=null){
   var links=new WrapPanel{Margin=new Thickness(0,14,0,0)};
   foreach(var piece in picks.GroupBy(x=>x.Note).Select(x=>x.First())){
    var captured=piece;
    var b=new Button{Content=new TextBlock{Text=piece.Note.Name,MaxWidth=165,TextTrimming=TextTrimming.CharacterEllipsis},ToolTip="查看本次提供的笔记 · "+piece.Note.Rel,Background=C("#E5E7EB"),Foreground=C("#5D4BB3"),Margin=new Thickness(0,0,5,5)};
    b.Click+=(s,e)=>{Read(captured.Note);body.UpdateLayout();if(body.LineCount>0)body.ScrollToLine(Math.Min(body.LineCount-1,captured.Line-1));};links.Children.Add(b);
   }
   st.Children.Add(new TextBlock{Text="本次提供的笔记",FontSize=12,Foreground=C("#62666D"),Margin=new Thickness(0,14,0,-5)});st.Children.Add(links);
  }
  messages.Children.Add(new Border{Child=st,Background=C(user?"#E5E7EB":"#FFFFFF"),CornerRadius=new CornerRadius(14),BorderBrush=C("#D6D9DF"),BorderThickness=new Thickness(1),Padding=new Thickness(17,13,17,13),Margin=user?new Thickness(64,1,0,15):new Thickness(0,0,14,18),HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Stretch});
  F<ScrollViewer>("Stream").ScrollToEnd();
 }
 void Busy(bool v){
  busy=v;question.IsReadOnly=v;
  foreach(var k in new[]{"NewChat","Refresh","Choose","Scope","Preview","OnNote","Copy"})B(k).IsEnabled=!v;
  B("Send").Content=v?"停止":"发送  ↑";
 }
 void Send(){RunUi("笔记问答",SendCore);} async Task SendCore(){
  if(busy){cancel.Cancel();return;}
  if(loading)return;string q=question.Text.Trim();
  if(q.Length==0){Status("请先输入问题。");question.Focus();return;}
  var picks=Parts();if(picks.Count==0){Status("没有可用片段，请先选择有文字的笔记。");return;}
  string prompt=Cloud.Prompt(q,History(),picks);
  cancel=new CancellationTokenSource();var token=cancel.Token;
  Busy(true);Bubble(q,true);question.Clear();Status("正在询问 Codex  ·  "+picks.Count+" 个片段");
  try{
   string answer=await Task.Run(()=>Cloud.Run(prompt,token));
   if(closed)return;token.ThrowIfCancellationRequested();Bubble(answer,false,picks);history.Add("问："+q);history.Add("答："+answer);Status("");
  }catch(Exception e){
   if(closed)return;Bubble(token.IsCancellationRequested?"已停止本次问答。":e.Message,false);
   question.Text=q;Status("问题已保留，可以重试或点击「复制提问」粘贴到 ChatGPT。");
  }finally{if(!closed)Busy(false);cancel.Dispose();cancel=null;}
 }
#if TEST
 public void Capture(string file){
  W.Width=1120;W.Height=756;
  var root=(FrameworkElement)W.Content;root.Measure(new Size(1120,756));root.Arrange(new Rect(0,0,1120,756));root.UpdateLayout();
  var bmp=new RenderTargetBitmap(1120,756,96,96,PixelFormats.Pbgra32);bmp.Render(root);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(file))encoder.Save(f);
 }
 public void TestChat(){
  View(true);Bubble("日语里的「ので」和「のに」有什么区别？",true);
  Bubble("「ので」表示原因，回答“为什么”。「のに」表示逆接，强调实际结果出乎预料。\n\n例如「雨が降っているのに、傘を持っていない。」意为“明明下着雨，却没带伞”。",false,db.Select("ので",db.All[0]));
  Capture("conversation.png");
 }
 public void Icon(){
  string xml=File.ReadAllText("Shell.xaml");
  int a=xml.IndexOf("<Canvas Width=\"48\"");int b=xml.IndexOf("</Canvas>",a);
  var canvas=(Canvas)XamlReader.Parse(xml.Substring(a,b-a+9).Replace("<Canvas ","<Canvas xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "));
  var outer=new Viewbox{Child=canvas};outer.Measure(new Size(256,256));outer.Arrange(new Rect(0,0,256,256));outer.UpdateLayout();
  var bmp=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);bmp.Render(outer);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var mem=new MemoryStream()){png.Save(mem);using(var w=new BinaryWriter(File.Create("star.ico"))){
   w.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});w.Write((int)mem.Length);w.Write(22);w.Write(mem.ToArray());
  }}
 }
 public void TestVisible(){
  W.ShowInTaskbar=false;W.Opacity=0;W.Show();W.UpdateLayout();
  if(!W.IsLoaded||W.ActualWidth<850)throw new Exception("Window failed to load");
  W.Close();
 }
#endif
}

class Program{
 [STAThread] public static int Main(string[] args){
  if(args.Any(a=>a=="--mcp"))return EagleMcp.RunStdio();
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>FaultLog.Record("未处理异常",e.ExceptionObject as Exception);
  bool test=false;
  try{
#if TEST
   if(args.Length>0&&args[0]=="--gallery-test"){test=true;return Shell.TestArt();}
   test=args.Length>0&&args[0]=="--self-test";
   if(test){
    var app=new Application();var d=new Vault{Demo=true};d.Load();var ui=new Shell(d);
    ui.Fill();ui.Capture("preview.png");
    if(d.Search("ので").Count!=1||d.Search("no-such-note").Count!=0)throw new Exception("Demo search failed");
    if(!d.Select("日语语法",null).Any(p=>p.Note==d.All[0])||d.Select("构图",d.All[0]).Any(p=>p.Note!=d.All[0]))throw new Exception("selection failed");
    ui.Read(d.All[0]);ui.Capture("reader.png");ui.TestChat();
    if(File.Exists("Shell.xaml"))ui.Icon();
    var real=new Vault();real.Load();
    var result="Notes="+real.All.Count+"; skipped="+real.Skipped+"; matches="+real.Search("花店").Count+"; "+Cloud.Run("",CancellationToken.None,true);
    File.WriteAllText("test-result.txt",result);
    if(args.Contains("cloud")){
      var fake=d.Select("ので",d.All[0]);string prompt=Cloud.Prompt("模拟连接测试，只回复 ので。","",fake);
      try{File.AppendAllText("test-result.txt","\nCloud: "+Cloud.Run(prompt,CancellationToken.None));}catch(Exception ex){File.AppendAllText("test-result.txt","\nCloud: "+ex.Message);}
    }
    if(args.Contains("window"))ui.TestVisible();
    return 0;
   }
#endif
   var application=new Application();var shell=new Shell(new Vault());
   shell.W.Loaded+=(s,e)=>shell.GalleryStart();
   application.Run(shell.W);return 0;
  }catch(Exception ex){if(test)File.WriteAllText("test-error.txt",ex.ToString());else {string path=FaultLog.Record("主窗口",ex);MessageBox.Show("凤凰座A遇到错误，已停止本次操作。\n"+ex.GetType().Name+(path.Length>0?"\n错误记录保存于 "+path:""),"凤凰座A 2.4.7");}return 1;}
 }
}
