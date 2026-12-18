using System;using System.IO;using System.Reflection;using System.Windows;using System.Windows.Threading;using System.Windows.Controls;using System.Collections;using System.Threading.Tasks;using System.Threading;using System.Diagnostics;
class Check{
 [STAThread] public static int Main(string[] args){
 try{
 var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
 var asm=Assembly.LoadFrom(args[0]);var type=asm.GetType("Shell");
 if(type.GetMethod("TestArt")!=null)throw new Exception("test build");
 var shell=Activator.CreateInstance(type,Activator.CreateInstance(asm.GetType("Vault")));
 var w=(Window)type.GetField("W").GetValue(shell);
 const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 Func<string,object> field=k=>type.GetField(k,flags).GetValue(shell);
 w.ShowInTaskbar=false;w.Opacity=0;w.Show();
 type.GetMethod("GalleryStart").Invoke(shell,null);w.UpdateLayout();
 type.GetMethod("OpenLibrary",flags).Invoke(shell,new object[]{args[1],false});
 var timer=Stopwatch.StartNew();
 Action pump=()=>{var frame=new DispatcherFrame();w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);Thread.Sleep(10);if(timer.ElapsedMilliseconds>8500)throw new Exception("timeout");};
 do{pump();}while(timer.ElapsedMilliseconds<550||!((Task)field("thumbnails")).IsCompleted||((IDictionary)field("cache")).Count!=25);
 ((Task)field("thumbnails")).GetAwaiter().GetResult();
 var cards=(IDictionary)field("cards");if(cards.Count!=25)throw new Exception("count");
 foreach(Border card in cards.Values)if(((Image)((Grid)card.Child).Children[0]).Source==null)throw new Exception("image");
 var file=Path.Combine(Path.GetDirectoryName(args[1]),"source","新素材.png");
 var import=type.GetMethod("ImportFiles",flags);
 var task=Task.Run(()=>import.Invoke(shell,new object[]{new[]{file},null}));
 if(!w.Title.Contains("凤凰座A"))throw new Exception("window title");var art=(Grid)field("art");var notice=(TextBlock)art.FindName("Notice");
 do{pump();}while(!task.IsCompleted||(bool)field("artWorking")||!notice.Text.Contains("重复 1"));
 task.GetAwaiter().GetResult();
 ((IDictionary)field("cache")).Clear();type.GetMethod("RenderWall",flags).Invoke(shell,null);
 w.Close();var job=(Task)field("thumbnails");while(!job.IsCompleted)pump();job.GetAwaiter().GetResult();
 if(w.IsVisible)throw new Exception("close");app.Shutdown();
 Console.WriteLine("PASS production: 25 thumbnails visible, worker import, reload and close");return 0;
 }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
 }
}
