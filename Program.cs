using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
partial class Router {
 void Preview(string name){
 var panel=Get<FrameworkElement>("panel");panel.Measure(new Size(568,1200));panel.Arrange(new Rect(panel.DesiredSize));panel.UpdateLayout();
 var img=new RenderTargetBitmap(1136,(int)Math.Ceiling(panel.ActualHeight*2),192,192,PixelFormats.Pbgra32);img.Render(panel);
 var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var s=File.Create(name))png.Save(s);
 }
 static void Require(bool test,string reason){if(!test)throw new Exception(reason);}
 static void Test(){
 RouteMonitorSelfTest.Run();
 var r=new Router(true);r.online=Probe(7890);r.Render();r.Preview("preview.png");
 r.options=true;r.Paint();r.Preview("settings.png");r.options=false;
 r.Box("port").Text="65536";
 Require(r.DirtyPort()&&!r.B("action").IsEnabled&&!r.B("refresh").IsEnabled,"unsaved port must block old endpoint");
 r.Box("port").Text="7890";
 Require(!r.DirtyPort(),"port reset");
 r.p.selected.Clear();bool refused=false;try{r.Config();}catch{refused=true;}Require(refused,"empty selection");
 Require(!Valid(@"C:\Apps\*.exe")&&!Valid(@"\\host\share\tool.exe")&&!Valid(@"C:\Apps\..\x.exe"),"unsafe path");
 string path=Path.Combine(Environment.SystemDirectory,"where.exe");
 if(File.Exists("shortcut-test.lnk"))Require(String.Equals(Resolve(Path.GetFullPath("shortcut-test.lnk")),path,StringComparison.OrdinalIgnoreCase),"shortcut");r.AddFiles(new[]{path,path});Require(r.p.custom.Count==1,"custom app");
 r.p.selected.Add(path);r.p.selected.Add(path);r.p.port=18790;Write("example-test.json",r.p);
 var copy=Read("example-test.json");Require(copy.port==18790&&copy.custom.Single()==path&&copy.selected.Single()==path,"profile");
 foreach(string body in new[]{"{}", "null", "{bad", Codec.Serialize(new Profile{port=65536}),Codec.Serialize(new Profile{custom=new System.Collections.Generic.List<string>{@"C:\malformed\*.exe"}})}){
  File.WriteAllText("reject-test.json",body);bool rejected=false;
  try{Read("reject-test.json");}catch{rejected=true;}
  Require(rejected,"invalid import");
 }
 File.WriteAllText("rule-test.json",r.Config());Require(r.Config().Contains("18790"),"port");
 r.p=new Profile();r.Scan();File.WriteAllLines("detected.txt",r.apps.Where(x=>x.Found).Select(x=>x.id));
 if(r.apps.Any(r.Chosen))File.WriteAllText("default-test.json",r.Config());
 }
 [STAThread]static int Main(string[] args){
 try{
 if(args.Length>0 && args[0]=="--replace")return UpdateWorker.Apply(args);
 if(args.Contains("--test")){Test();return 0;}
 if(args.Contains("--smoke")){
 var app=new Application();var r=new Router(true);r.w.Opacity=0;r.w.ShowInTaskbar=false;r.w.ShowActivated=false;
 r.w.ContentRendered+=delegate{r.B("settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Require(r.options,"settings");r.w.Close();};
 return app.Run(r.w);}
 bool first;using(var mutex=new Mutex(true,@"Local\AI_Router_Codex_Antigravity",out first)){
 if(!first){MessageBox.Show("已有助手正在运行。切换版本请先退出旧版，若已隐藏请双击托盘图标。","AI 分流助手");return 0;}
 var app=new Application();return app.Run(new Router(false,args.Contains("--start")).w);}
 }catch(Exception ex){if(args.Length>0)File.WriteAllText("test-error.txt",ex.ToString());else MessageBox.Show(ex.Message,"AI 分流助手");return 1;}
 }
}
