using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows;

partial class Router {
 const string zip="ProxiFyre-v2.10.0-x64.zip",msi="Windows.Packet.Filter.3.6.2.1.x64.msi";
 static string dir=Path.Combine(data,"engine-2.10.0"),exe=Path.Combine(dir,"ProxiFyre.exe");
 Process child;bool busy,checking,online,driver;int ticks;
 static bool Driver(){using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ndisrd"))return k!=null;}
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
 if(!File.Exists(file)){
 string url="https://github.com/wiresock/"+(install?"ndisapi/releases/download/v3.6.2/":"proxifyre/releases/download/v2.10.0/")+name;
 string tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
 try{
 using(var web=new WebClient()){web.Headers[HttpRequestHeader.UserAgent]="AIRoute/3.0";web.DownloadFile(url,tmp);}
 if(Hash(tmp)!=expected)throw new Exception("下载校验失败，请检查网络。");
 File.Move(tmp,file);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}}
 if(Hash(file)!=expected)throw new Exception("依赖包校验失败，请移走后重试 "+file);
 if(!install){
 Directory.CreateDirectory(dir);
 using(var archive=ZipFile.OpenRead(file))foreach(var item in archive.Entries){
 if(item.Name!=item.FullName||String.IsNullOrEmpty(item.Name))throw new Exception("压缩包目录异常");
 item.ExtractToFile(Path.Combine(dir,item.Name),true);}
 }
 return file;
 }
 async void Check(){
 if(checking||busy)return;
 checking=true;driver=Driver();Paint();
 online=await Task.Run(()=>Probe(p.port));checking=false;Paint();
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
 string cfg=setup?null:Config();
 string file=await Task.Run(()=>Prepare(setup));
 if(setup){Process.Start(new ProcessStartInfo(file){UseShellExecute=true});return;}
 if(!await Task.Run(()=>Probe(p.port))){online=false;throw new Exception("代理已断开，请重新检测。");}
 Launch(cfg);
 ticks=0;notice=null;
 }catch(Exception ex){Alert(ex.Message);}
 finally{busy=false;Render();}
 }
 void Launch(string cfg){
 if(Process.GetProcessesByName("ProxiFyre").Length>0)throw new Exception("已有分流引擎运行。");
 File.WriteAllText(Path.Combine(dir,"app-config.json"),cfg);
 child=Process.Start(new ProcessStartInfo(exe,"--allow-not-admin"){WorkingDirectory=dir,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden});
 if(child==null)throw new Exception("无法启动 ProxiFyre。");
 }
 [DllImport("kernel32.dll")]static extern bool AttachConsole(uint id);
 [DllImport("kernel32.dll")]static extern bool FreeConsole();
 [DllImport("kernel32.dll")]static extern bool SetConsoleCtrlHandler(IntPtr h,bool add);
 [DllImport("kernel32.dll")]static extern bool GenerateConsoleCtrlEvent(uint kind,uint group);
 void Stop(){
 if(child!=null&&!child.HasExited){
 if(AttachConsole((uint)child.Id)){try{SetConsoleCtrlHandler(IntPtr.Zero,true);GenerateConsoleCtrlEvent(0,0);child.WaitForExit(6000);}finally{FreeConsole();}}
 if(!child.HasExited)throw new Exception("引擎仍在运行，请重试或手动关闭本助手启动的 ProxiFyre。");
 }
 if(child!=null)child.Dispose();child=null;Render();
 }
}
