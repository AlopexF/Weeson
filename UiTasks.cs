using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

internal static class FaultLog {
 static readonly object gate=new object();
 internal static string Record(string where,Exception ex){
  try{
   lock(gate){
#if TEST
    string dir=Environment.CurrentDirectory;
#else
    string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarNotes");
#endif
    Directory.CreateDirectory(dir);
    var path=Path.Combine(dir,"errors.log");
    var entry=DateTimeOffset.Now.ToString("o")+"  "+typeof(FaultLog).Assembly.GetName().Version+"  "+where+Environment.NewLine;
    for(int i=0;i<4&&ex!=null;i++,ex=ex.InnerException)
     entry+=ex.GetType().FullName+"  "+ex.HResult.ToString("X8")+Environment.NewLine+ex.StackTrace+Environment.NewLine;
    if(File.Exists(path)&&new FileInfo(path).Length>512000)File.WriteAllText(path,entry);
    else File.AppendAllText(path,entry);
    return path;
   }
  }catch{return "";}
 }
}
partial class Shell {
 volatile bool closed;
 void RunUi(string action, Func<Task> work){
  var dispatcher=W.Dispatcher;
  if(closed||dispatcher.HasShutdownStarted)return;
  if(dispatcher.CheckAccess()&&SynchronizationContext.Current is DispatcherSynchronizationContext)
   _=GuardUi(action,work);
  else
   _=dispatcher.InvokeAsync(new Action(()=>{if(!closed) _=GuardUi(action,work);}));
 }
 async Task GuardUi(string action,Func<Task> work){
  try{await work();}
  catch(OperationCanceledException)when(closed||W.Dispatcher.HasShutdownStarted){}
  catch(Exception ex){
   var log=FaultLog.Record(action,ex);
   if(closed||W.Dispatcher.HasShutdownStarted)return;
   var message=action+"未完成。"+(log==""?"请重试。":"错误记录已存到 "+log);
   if(art.Visibility==Visibility.Visible)Tell(message);else Status(message);
  }
 }
}
