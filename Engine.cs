using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows;

partial class Router {
 const string zip="ProxiFyre-v2.10.0-x64.zip",msi="Windows.Packet.Filter.3.6.2.1.x64.msi";
 static string dir=Path.Combine(data,"engine-3.1-2.10.0"),exe=Path.Combine(dir,"ProxiFyre.exe");
 Process child;bool busy,checking,online,driver;int ticks;
 readonly Dictionary<string,RouteMonitor> monitors=new();
 bool ready;
 EngineLifetime lifetime;
 static bool Driver(){
  try{using var driver=new System.ServiceProcess.ServiceController("ndisrd");return driver.Status==System.ServiceProcess.ServiceControllerStatus.Running;}
  catch(InvalidOperationException){return false;}
 }
 static readonly HttpClient downloads=new(){Timeout=TimeSpan.FromMinutes(2)};
 static string ReadinessFile=>Path.Combine(dir,"ready.log");
 static bool ReadReady(){
  try{
   using var s=new FileStream(ReadinessFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   using var reader=new StreamReader(s);
   return reader.ReadToEnd().Contains("Local Router instance started successfully",StringComparison.Ordinal);
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 void CloseMonitors(){
  foreach(var route in monitors.Values)route.Dispose();
  monitors.Clear();ready=false;
 }
 static bool Probe(int port){
 try{using(var c=new TcpClient()){
 if(!c.ConnectAsync("127.0.0.1",port).Wait(1600))return false;
 c.ReceiveTimeout=1800;var s=c.GetStream();s.Write(new byte[]{5,1,0},0,3);
 return s.ReadByte()==5&&s.ReadByte()==0;}}catch{return false;}
 }
 static string Hash(string file){using(var s=File.OpenRead(file))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");}
 static string Prepare(bool install){
 string name=install?msi:zip, file=Path.Combine(data,name);
 string expected=install?"9C388C0B7F189F7FA98720BAE2CAECF7D64F30910838B80B438ECF8956B8502C":"52A1EA31F771CC8ACA89D736410B49024ADF97F4E82E22EE0096E8AF5E688944";
 string offline=Path.Combine(AppContext.BaseDirectory,"offline",name);
 if(File.Exists(offline))file=offline;
 if(!File.Exists(file)){
 Directory.CreateDirectory(data);
 string url="https://github.com/wiresock/"+(install?"ndisapi/releases/download/v3.6.2/":"proxifyre/releases/download/v2.10.0/")+name;
 string tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
 try{
 using(var source=downloads.GetStreamAsync(url).GetAwaiter().GetResult())
 using(var dest=File.Create(tmp))source.CopyTo(dest);
 if(Hash(tmp)!=expected)throw new Exception("下载校验失败，请检查网络。");
 File.Move(tmp,file);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}}
 if(Hash(file)!=expected)throw new Exception("依赖包校验失败，请移走后重试 "+file);
 if(!install){
 Directory.CreateDirectory(dir);
 using(var archive=ZipFile.OpenRead(file))foreach(var item in archive.Entries){
 if(item.Name!=item.FullName||String.IsNullOrEmpty(item.Name))throw new Exception("压缩包目录异常");
 item.ExtractToFile(Path.Combine(dir,item.Name),true);}
 File.Delete(ReadinessFile);
 File.WriteAllText(Path.Combine(dir,"NLog.config"),"""
 <nlog xmlns="http://www.nlog-project.org/schemas/NLog.xsd" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <targets>
   <target name="ready" xsi:type="File" fileName="${basedir}/ready.log" layout="${message}"/>
   <target name="errors" xsi:type="File" fileName="${basedir}/logs/logfile.txt" archiveAboveSize="1048576" maxArchiveFiles="2"/>
  </targets>
  <rules>
   <logger name="*" minlevel="Warn" writeTo="errors"/>
   <logger name="*" minlevel="Info" writeTo="ready">
    <filters defaultAction="Ignore">
     <when condition="contains('${message}', 'Local Router instance started successfully')" action="Log"/>
    </filters>
   </logger>
  </rules>
 </nlog>
 """);
 }
 return file;
 }
 async void Check(){await CheckAsync();}
 async Task CheckAsync(){
 if(checking||busy)return;
 checking=true;driver=Driver();Paint();
 bool wasOnline=online;
 online=await Task.Run(()=>Probe(p.port));checking=false;
 if(!online||!wasOnline)foreach(var route in monitors.Values)route.ResetCheck();
 Paint();
 }
 async void ActionClick(){
 if(busy||(checking&&child==null))return;
 if(child!=null){Safe(Stop);return;}
 if(DirtyPort())return;
 if(driver&&!online){Check();return;}
 busy=true;Render();
 try{
 bool setup=!Driver();
 if(setup&&MessageBox.Show(w,"将使用官方 Windows Packet Filter 驱动安装包。安装可能短暂断网或需要重启，退出后驱动仍会保留。继续吗？","安装网络驱动",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
 if(!setup&&Process.GetProcessesByName("ProxiFyre").Length>0)throw new Exception("已有分流引擎运行，请先退出旧版或其他 ProxiFyre 实例。");
 if(!setup) {
   var old=apps.Where(Chosen).Select(x=>x.id).ToArray();
   Scan();
   if(old.Any(id=>!apps.Any(x=>x.id==id&&Chosen(x))))throw new Exception("应用路径已变化，已重新扫描，请检查选择。");
  }
 string file=await Task.Run(()=>Prepare(setup));
 if(setup){Process.Start(new ProcessStartInfo(file){UseShellExecute=true});return;}
 if(!await Task.Run(()=>Probe(p.port))){online=false;throw new Exception("代理已断开，请重新检测。");}
 Launch(Config(true));
 ticks=0;notice=null;
 }catch(Exception ex){if(child==null)CloseMonitors();Alert(ex.Message);}
 finally{busy=false;Render();}
 }
 void Launch(string cfg){
 if(Process.GetProcessesByName("ProxiFyre").Length>0)throw new Exception("已有分流引擎运行。");
 File.WriteAllText(Path.Combine(dir,"app-config.json"),cfg);
 child=Process.Start(new ProcessStartInfo(exe,"--allow-not-admin"){WorkingDirectory=dir,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden});
 if(child==null)throw new Exception("无法启动 ProxiFyre。");
 try{lifetime=new EngineLifetime(child);}
 catch{
  if(!child.HasExited)child.Kill();
  child.Dispose();child=null;
  throw;
 }
 }
 [DllImport("kernel32.dll")]static extern bool AttachConsole(uint id);
 [DllImport("kernel32.dll")]static extern bool FreeConsole();
 [DllImport("kernel32.dll")]static extern bool SetConsoleCtrlHandler(IntPtr h,bool add);
 [DllImport("kernel32.dll")]static extern bool GenerateConsoleCtrlEvent(uint kind,uint group);
 void Stop(){
 if(child!=null&&!child.HasExited){
 if(AttachConsole((uint)child.Id)){try{SetConsoleCtrlHandler(IntPtr.Zero,true);GenerateConsoleCtrlEvent(0,0);child.WaitForExit(6000);}finally{FreeConsole();}}
 if(!child.HasExited){
   lifetime?.Dispose();
   if(!child.WaitForExit(2000))throw new Exception("引擎仍在运行，请稍后重试。");
  }
 }
 lifetime?.Dispose();lifetime=null;
 if(child!=null)child.Dispose();child=null;CloseMonitors();Render();
 }
}
