using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

internal class Connection {
 public static string CheckHost(string host){
  try{
   var request=(HttpWebRequest)WebRequest.Create("https://"+host+"/");
   request.Method="HEAD"; request.Timeout=8500; request.ReadWriteTimeout=8500;
   request.AllowAutoRedirect=false;request.UseDefaultCredentials=false;request.KeepAlive=false;
   using(var r=(HttpWebResponse)request.GetResponse())return "HTTPS 已连接 · HTTP "+(int)r.StatusCode;
  }catch(WebException e){
   using(var r=e.Response as HttpWebResponse){
    if(r!=null)return (r.StatusCode==HttpStatusCode.ProxyAuthenticationRequired?"代理要求身份验证":"收到响应，需看问答结果")+" · HTTP "+(int)r.StatusCode;
   }
   var so=e.GetBaseException() as System.Net.Sockets.SocketException;
   if(so!=null)return "套接字错误 "+so.ErrorCode+" · "+so.SocketErrorCode;
   if(e.Status==WebExceptionStatus.TrustFailure)return "证书信任验证未通过";
   if(e.Status==WebExceptionStatus.SecureChannelFailure)return "TLS 安全通道建立失败";
   return "连接未完成 · "+e.Status;
  }catch(Exception e){return "检测失败 · "+e.GetType().Name;}
 }
 internal static bool Matches(string reply,string code,string file){
  return !string.IsNullOrWhiteSpace(reply)&&reply.IndexOf(code,StringComparison.OrdinalIgnoreCase)>=0&&
   System.Text.RegularExpressions.Regex.IsMatch(reply.Replace(code,""),@"(?<!\d)5\s*盒")&&reply.Contains(file);
 }
 public static string CheckAnswer(CancellationToken token){
  var code="M-"+Guid.NewGuid().ToString("N").Substring(0,10).ToUpperInvariant();
  var n=new Note("月岛画展彩排","虚构测试记录。月岛画展彩排的作品编号是 "+code+"。颜料共 9 盒，发出 4 盒。");
  var db=new Vault();db.All.Add(n);db.All.Add(new Note("橡树","空白。"));
  string q="月岛画展彩排的作品编号是什么？还剩几盒颜料？按“编号，剩余数字盒，来源文件名.md和行号”简短回答，盒数用阿拉伯数字紧接盒字。";
  var pieces=db.Select(q,null);
  if(pieces.Count!=1||pieces[0].Note!=n)return "未通过 · 本地检索异常";
  var timer=Stopwatch.StartNew();
  try{
   var result=Cloud.Run(Cloud.Prompt(q,"",pieces),token);
   var elapsed=timer.Elapsed.TotalSeconds.ToString("0.0")+" 秒";
   if(!Matches(result,code,n.Rel))return "有回复，但编号、余量或出处未全部匹配 · "+elapsed;
   return "通过 · "+code+"，剩余 5 盒，引用 "+n.Rel+" · "+elapsed;
  }catch(OperationCanceledException){return "已取消";}
   catch(Exception e){
    if(e.Message.Contains("错误 5"))return "本地访问被拒绝（错误 5）。请检查 Codex 的目录权限。";
    if(e.Message.Contains("登录已失效"))return "登录未通过，请检查 Codex 登录。";
    if(e.Message.Contains("找不到 Codex"))return "未找到本机 Codex 客户端。";
    if(e.Message.Contains("额度"))return "账户暂时没有可用额度。";
    if(e.Message.Contains("超时"))return "等待模型回复超时。";
    if(e.Message.Contains("不兼容"))return "Codex 客户端参数不兼容。";
    return "未收到有效答案 · "+e.GetType().Name;
   }
 }
 public static bool Report(string text){
  try{
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarNotes");
   Directory.CreateDirectory(root);
   File.WriteAllText(Path.Combine(root,"connection.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"    凤凰座A 2.0.4\r\n"+text);
   return true;
  }catch{return false;}
 }
}
partial class Shell{
 void Diagnostics(){
  if(artWorking||busy){Tell("请在导入或问答结束后再检测。");return;}
  var win=new Window{Title="凤凰座A  ·  连接检测",Owner=W,Width=600,Height=495,MinWidth=515,MinHeight=452,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=C("#1E1F29"),FontFamily=W.FontFamily,FontSize=14};
  var layout=new DockPanel{Margin=new Thickness(25,21,25,21)}; win.Content=layout;
  Func<string,double,string,TextBlock> txt=(str,size,color)=>new TextBlock{Text=str,Foreground=C(color),FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
  var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);layout.Children.Add(head);
  head.Children.Add(txt("云端连接检测",22,"#F6F5FF"));
  head.Children.Add(txt("检测会连接微软和 ChatGPT，使用一条虚构笔记向 Codex 提问一次。不会发送你的笔记、图片或聊天记录，也不会修改系统设置。",13,"#C0BFDA"));
  var foot=new StackPanel();DockPanel.SetDock(foot,Dock.Bottom);layout.Children.Add(foot);
  var state=txt("点击开始后，最长约需 3 分钟。",12,"#B5B4D0");foot.Children.Add(state);
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};foot.Children.Add(row);
  Func<string,Button> button=label=>new Button{Content=label,Style=(Style)art.FindResource(typeof(Button)),Background=C("#393A4D"),Foreground=Brushes.White,Margin=new Thickness(10,0,0,0),Padding=new Thickness(17,8,17,8)};
  var done=button("关闭");var run=button("开始检测");run.Background=C("#725DDB");row.Children.Add(done);row.Children.Add(run);
  var box=new StackPanel();layout.Children.Add(new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  string[] names={"Microsoft  ·  TLS 1.2","ChatGPT  ·  TLS 1.2","凤凰座A  ·  云端问答"};
  var entries=new List<TextBlock>();
  foreach(var name in names){
   var line=txt(name,12,"#ABA7D9");line.Margin=new Thickness(0,9,0,3);box.Children.Add(line);
   var val=txt("待检测",14,"#ECEBFD");box.Children.Add(val);entries.Add(val);
  }
  CancellationTokenSource cancelTest=null;
  done.Click+=(s,e)=>win.Close();win.Closed+=(s,e)=>{if(cancelTest!=null)cancelTest.Cancel();};
  run.Click+=(s,e)=>RunUi("连接检测",async ()=>{
   if(cancelTest!=null)return;
   cancelTest=new CancellationTokenSource();var token=cancelTest.Token;
   run.IsEnabled=false;done.Content="取消并关闭";state.Text="正在验证连接和随机编号…";
   foreach(var entry in entries)entry.Text="检测中…";
   try{
    var saved=ServicePointManager.SecurityProtocol;
    try{
     ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
     var hosts=new[]{"www.microsoft.com","chatgpt.com"};
     var tasks=hosts.Select(h=>Task.Run(()=>Connection.CheckHost(h))).ToArray();
     var results=await Task.WhenAll(tasks);if(token.IsCancellationRequested)return;
     for(int j=0;j<2;j++)entries[j].Text=results[j];
    }finally{ServicePointManager.SecurityProtocol=saved;}
    var answer=await Task.Run(()=>Connection.CheckAnswer(token));if(token.IsCancellationRequested)return;
    entries[2].Text=answer;entries[2].Foreground=C(answer.StartsWith("通过")?"#93EACB":"#FFD197");
    var body=string.Join("\r\n",names.Select((n,i)=>n+"  "+entries[i].Text));
    state.Text=Connection.Report(body)?"结果仅保存在本机 %LOCALAPPDATA%\\StarNotes\\connection.txt":"检测完成。未能保存本地结果，可截图保留。";
   }catch(Exception ex){if(!token.IsCancellationRequested)state.Text="检测未完成 · "+ex.GetType().Name;}
   finally{cancelTest.Dispose();cancelTest=null;if(win.IsVisible){run.IsEnabled=true;run.Content="重新检测";done.Content="关闭";}}
  });
  win.ShowDialog();
 }
}
