using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

class RouteCheck {
 static Type api;
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static object Call(object o,string name,params object[] values){return api.GetMethod(name,flags).Invoke(o,values);}
 static void Log(string text){File.AppendAllText("result.txt",text+Environment.NewLine);}
 static void Check(bool ok,string text){if(!ok)throw new Exception("FAIL "+text);Log("PASS "+text);}
 static int Client(){
  try{using(var c=new TcpClient()){
   if(!c.ConnectAsync("1.1.1.1",443).Wait(6000))return 2;
   c.ReceiveTimeout=900;
   return c.GetStream().ReadByte()==88?0:3;
  }}catch{return 4;}
 }
 static int Run(string file){
  using(var p=Process.Start(new ProcessStartInfo(file,"probe"){UseShellExecute=false,CreateNoWindow=true})){
   if(!p.WaitForExit(9000))throw new Exception("Client timeout");
   return p.ExitCode;
  }
 }
 static int hits;
 static void Respond(TcpClient c){
  using(c){Log("SOCKS accepted");
   c.ReceiveTimeout=2500;
   var s=c.GetStream();var r=new BinaryReader(s);
   if(r.ReadByte()!=5)return;
   r.ReadBytes(r.ReadByte());s.Write(new byte[]{5,0},0,2);
   var packet=r.ReadBytes(10);
   if(BitConverter.ToString(packet)!="05-01-00-01-01-01-01-01-01-BB")return;
   Interlocked.Increment(ref hits);
   var reply=new byte[]{5,0,0,1,127,0,0,1,1,1,88};s.Write(reply,0,reply.Length);
   Thread.Sleep(100);
  }
 }
 [STAThread]static int Main(string[] args){
  if(args.Length>0)return Client();
  try{
   var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
   Task.Run(delegate{while(true){try{Respond(listener.AcceptTcpClient());}catch(SocketException){break;}catch(IOException){}}});
   api=Assembly.LoadFrom("AIRoute.dll").GetType("Router");
   object router=Activator.CreateInstance(api,flags,null,new object[]{true,false},null);
   string folder=Path.GetFullPath("engine");
   api.GetField("dir",flags).SetValue(null,folder);
   api.GetField("exe",flags).SetValue(null,Path.Combine(folder,"ProxiFyre.exe"));
   var profile=api.GetField("p",flags).GetValue(router);
   int port=((IPEndPoint)listener.LocalEndpoint).Port;
   profile.GetType().GetField("port").SetValue(profile,port);
   var list=(System.Collections.IList)profile.GetType().GetField("selected").GetValue(profile);
   string app=Path.GetFullPath("selected.exe");
   list.Clear();list.Add(app);
   Call(router,"Preset",app,"isolated probe",app,4,new[]{app});
   Directory.CreateDirectory(folder);
   Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AIRoute","v3"));
   File.WriteAllText(Path.Combine(folder,"ready.log"),"Local Router instance started successfully");
   Call(null,"Prepare",false);
   Check(!(bool)Call(null,"ReadReady"),"stale log rejected");
   string config=(string)Call(router,"Config",true);
   Check(!config.Contains("codex.exe")&&!config.Contains("Antigravity")&&config.Contains("selected.exe"),"only test client selected");
   Call(router,"Launch",config);
   var engine=(Process)api.GetField("child",flags).GetValue(router);
   try{
    Check(SpinWait.SpinUntil(()=>(bool)Call(null,"ReadReady"),15000),"current engine ready signal");
    var routes=(System.Collections.IDictionary)api.GetField("monitors",flags).GetValue(router);
    object monitor=routes[app];
    Func<bool> verified=()=>(bool)monitor.GetType().GetProperty("Confirmed",flags).GetValue(monitor);
    Check(!verified(),"startup alone is not verified");
    Check(!engine.HasExited,"engine started");
    int result=Run(app);Log("Selected exit="+result+" SOCKS connects="+hits);
    Check(result==0&&hits==1,"selected process received SOCKS marker");
    Check(verified(),"TCP success recorded for selected app");
    monitor.GetType().GetMethod("ResetCheck",flags).Invoke(monitor,null);
    Check(!verified(),"reset discards previous observation");
    Check(Run("control.exe")!=0&&hits==1,"unselected process stayed outside test proxy");
    Check(!verified(),"control never verified");
    Check(Run(app)==0&&hits==2&&verified(),"repeat connection passed");
   }finally{
    try{Call(router,"Stop");}finally{
     var remaining=(Process)api.GetField("child",flags).GetValue(router);
     if(remaining!=null&&!remaining.HasExited){Log("cleanup test engine");remaining.Kill();remaining.WaitForExit();}
    }
   }
   Check(Run(app)!=0&&hits==2,"stopped, no more proxy traffic");
   listener.Stop();return 0;
  }catch(Exception ex){Log(ex.ToString());return 1;}
 }
}
