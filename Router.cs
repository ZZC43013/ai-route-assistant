using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Windows.Data;
partial class Router {
 RoutingViewModel viewModel;
 readonly Dictionary<string,AppRowViewModel> appStatus=new();
 Window w;Forms.NotifyIcon tray;bool quitting,testing,options;int retries;string notice;
 T Get<T>(string n) where T:class{return (T)w.FindName(n);}
 TextBlock L(string n){return Get<TextBlock>(n);}
 Button B(string n){return Get<Button>(n);}
 TextBox Box(string n){return Get<TextBox>(n);}
 static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 void Alert(string s){MessageBox.Show(w,s,"AI 分流助手");}
 void Safe(Action f){try{f();}catch(Exception ex){Alert(ex.GetBaseException().Message);}}
 void Click(string name,Action f){B(name).Click+=delegate{Safe(f);};}
 void Show(){w.Show();w.WindowState=WindowState.Normal;w.Activate();}
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 Router(bool test,bool start=false){
 testing=test;
 using(var s=typeof(Router).Assembly.GetManifestResourceStream("Main.xaml"))w=(Window)System.Windows.Markup.XamlReader.Load(s);
 viewModel=new RoutingViewModel(()=>{
  foreach(var route in monitors.Values)route.ResetCheck();
  notice=null;Check();
 });
 w.DataContext=viewModel;
 var frame=Get<FrameworkElement>("frame");frame.MaxHeight=Math.Max(320,SystemParameters.WorkArea.Height-64);frame.MaxWidth=SystemParameters.WorkArea.Width-20;
 if(!test){
 Directory.CreateDirectory(data);
 if(File.Exists(pref)){
   try{p=Read(pref);}
   catch(Exception ex){
    string backup=pref+"."+Guid.NewGuid().ToString("N")+".bak";
    File.Copy(pref,backup);
    p.selected.Clear();
    notice="原配置无法读取，已备份。请重新选择应用或导入配置。";
    MessageBox.Show(notice+"\n"+backup+"\n"+ex.Message,"AI 分流助手");
   }
  }
 tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(self),Text="AI 分流助手",Visible=true,ContextMenuStrip=new Forms.ContextMenuStrip()};
 tray.ContextMenuStrip.Items.Add("打开助手",null,delegate{Show();});
 tray.ContextMenuStrip.Items.Add("停止分流",null,delegate{if(child!=null)Safe(Stop);});
 tray.ContextMenuStrip.Items.Add("退出助手",null,delegate{quitting=true;w.Close();});
 tray.DoubleClick+=delegate{Show();};
 w.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){
 if(!quitting&&p.tray){e.Cancel=true;w.Hide();return;}
 if(busy){e.Cancel=true;quitting=false;Alert("请等待当前操作完成。");return;}
 try{if(child!=null)Stop();}catch(Exception ex){e.Cancel=true;quitting=false;Alert(ex.Message);}};
 w.Closed+=delegate{tray.Dispose();};
 }
 Scan();driver=Driver();
 Box("port").Text=p.port.ToString();
 var boot=Get<CheckBox>("startup");
 boot.IsChecked=Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"AIRoute",null)!=null;
 boot.Click+=delegate{try{using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
 if(boot.IsChecked==true)k.SetValue("AIRoute","\""+self+"\"");else k.DeleteValue("AIRoute",false);}}
 catch(Exception ex){boot.IsChecked=boot.IsChecked!=true;Alert(ex.Message);}};
 var hide=Get<CheckBox>("hide");hide.IsChecked=p.tray;
 hide.Click+=delegate{p.tray=hide.IsChecked==true;Safe(Save);Paint();};
 Box("port").TextChanged+=delegate{Paint();};
 Click("settings",()=>{
  if(options&&DirtyPort()){
   if(MessageBox.Show(w,"端口尚未保存。放弃修改并返回吗？","AI 分流助手",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   Box("port").Text=p.port.ToString();
  }
  options=!options;Paint();
 });
 Click("refresh",()=>{notice=null;Check();});
 Click("action",()=>{retries=0;ActionClick();});
 Click("restart",()=>{if(child!=null&&!busy&&!checking){Stop();retries=0;ActionClick();}});
 Click("scan",()=>{Scan();notice="扫描完成，找到 "+apps.Count(x=>x.Found)+" 个可用应用。";Render();});
 Click("apply",()=>{int port;if(!int.TryParse(Box("port").Text,out port)||port<1||port>65535)throw new Exception("端口范围为 1 至 65535。");var old=p.port;
 try{p.port=port;Save();}catch{p.port=old;throw;}
 Box("port").Text=p.port.ToString();notice=null;Check();});
 Click("import",Import);Click("export",Export);Click("process",Pick);
 Click("add",()=>{var d=new OpenFileDialog{Filter="程序或快捷方式|*.exe;*.lnk",Multiselect=true,DereferenceLinks=false};if(d.ShowDialog(w)==true)AddFiles(d.FileNames);});
 w.AllowDrop=true;
 w.PreviewDragOver+=delegate(object o,DragEventArgs e){e.Effects=child==null&&!busy&&!DirtyPort()&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
 w.PreviewDrop+=delegate(object o,DragEventArgs e){if(child==null&&!busy&&!DirtyPort()&&e.Data.GetDataPresent(DataFormats.FileDrop))Safe(()=>AddFiles((string[])e.Data.GetData(DataFormats.FileDrop)));e.Handled=true;};
 Box("query").TextChanged+=delegate{Render();};
 Get<ComboBox>("category").SelectionChanged+=delegate{Render();};
 Render();
 SetupUpdates(start);
 if(test)return;
 w.Loaded+=async delegate{
   await CheckAsync();
   if(start&&online&&driver&&apps.Any(Chosen)&&child==null&&!busy)ActionClick();
 };
 var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 timer.Tick+=delegate{
 if(child!=null&&child.HasExited){notice="引擎已退出（"+child.ExitCode+"）。请检查驱动、权限和引擎日志。";Stop();}
 if(child!=null&&!ready&&ticks>=15&&!busy&&!checking&&retries==0&&!ReadReady()&&online&&driver){
   retries++;
   Safe(()=>{Stop();ActionClick();});
   return;
  }
  if(child!=null&&!ready&&ticks==18&&!busy){
   notice="引擎未报告就绪，请检查驱动和其他网络过滤软件。";
  }
  if(ticks%5==0&&!busy&&!checking&&driver!=Driver())Check();
 if(++ticks%(child==null?30:10)==0&&!busy&&!checking&&(child!=null||w.IsVisible)&&!Box("port").IsKeyboardFocused&&!DirtyPort())Check();
 if(child!=null){
  if(!ready)ready=ReadReady();
  Paint();
 }
 };timer.Start();w.Closed+=delegate{timer.Stop();};
 }
 bool DirtyPort(){
 int value;
 return !int.TryParse(Box("port").Text,out value)||value!=p.port;
 }
 void Paint(){
 bool running=child!=null, edit=!busy&&!running;
 int n=apps.Count(Chosen);
 L("count").Text="已选 "+n+" 项";
 Get<StackPanel>("main").Visibility=options?Visibility.Collapsed:Visibility.Visible;
 Get<StackPanel>("options").Visibility=options?Visibility.Visible:Visibility.Collapsed;
 B("settings").Content=options?"返回":"设置";
 B("import").IsEnabled=B("apply").IsEnabled=Box("port").IsEnabled=edit&&!checking;
 L("sys").Text="Windows 系统代理"+(Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Internet Settings","ProxyEnable",0))==1?"已开启":"已关闭")+"。助手保留现有系统代理与 DNS 设置。";
 L("endpoint").Text="SOCKS5   127.0.0.1:"+p.port;
 L("driver").Text=driver?"驱动运行中":"驱动未就绪";L("driver").Foreground=Ink(driver?"#087960":"#B15808");
 L("health").Text=checking?"检测中":online?"握手成功":"未连接";L("health").Foreground=Ink(checking?"#64748B":online?"#087960":"#B94231");
 bool dirty=DirtyPort()&&!running;
 B("restart").Visibility=running?Visibility.Visible:Visibility.Collapsed;
 B("restart").IsEnabled=online&&!busy&&!checking&&driver;
 B("refresh").IsEnabled=!checking&&!busy&&!dirty;
 B("export").IsEnabled=!dirty;
 Get<StackPanel>("adds").IsEnabled=edit&&!dirty;
 viewModel.Update(running,ready,online,driver,ticks,monitors.Values);
 foreach(var pair in appStatus){
  if(monitors.TryGetValue(pair.Key,out var monitor)){
   pair.Value.Update(monitor);
  }
 }
 Get<Border>("badge").Background=Ink(viewModel.Healthy?"#DCF6ED":"#E4EAF3");
 L("state").Foreground=Get<System.Windows.Shapes.Ellipse>("lamp").Fill=Ink(viewModel.Healthy?"#087960":"#526480");

 var action=B("action");action.IsEnabled=!dirty&&!busy&&(running||(!checking&&(!driver||!online||n>0)));
 action.Background=Ink(running?"#B53D48":"#2D61DF");
 action.Content=dirty?"请先保存端口":busy?"正在准备组件…":running?"停止分流":!driver?"安装网络驱动":checking?"正在检测…":!online?"重新检测代理":n==0?"请选择应用":"启动分流";
 L("hint").Text=dirty?"请点击「保存并检测」应用新端口。":busy?"正在检查官方组件，首次使用可能需要下载。":notice??(!driver?"首次使用需安装 Windows Packet Filter，安装时可能短暂断网。":!online?"请启动本地 SOCKS5 代理，或在设置中修改端口。":running?"点击「重新验证」清空本轮记录，再让应用建立新连接。仅统计此后通过代理的新请求。":"请关闭全局 TUN。首次启动会检查 ProxiFyre 组件，必要时从 GitHub 下载。");
 L("foot").Text=p.tray?"关闭窗口后留在托盘，右键托盘图标可退出":"关闭窗口时停止分流并退出";
 if(tray!=null)tray.Text="AI 分流助手 · "+viewModel.State;
 }
 readonly Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>();
 ImageSource Icon(string f){
 if(!icons.ContainsKey(f))try{using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(f)){
 icons[f]=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}}catch{return null;}
 return icons[f];
 }
 void Render(){
 Paint();viewModel.Rows.Clear();appStatus.Clear();
 int cat=Get<ComboBox>("category").SelectedIndex;string q=Box("query").Text.Trim();
 L("placeholder").Visibility=q==""?Visibility.Visible:Visibility.Hidden;
 foreach(var e in apps.OrderByDescending(x=>x.Found)){
 if(cat==1&&!Chosen(e)||cat>1&&e.group!=cat||(e.title+" "+e.detail+" "+String.Join(" ",e.files)).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
 var item=new AppRowViewModel(e,Chosen(e),child==null&&!busy,e.Found?Icon(e.files[0]):null,
  value=>{
   p.selected.RemoveAll(x=>x==e.id);
   if(value)p.selected.Add(e.id);
   notice=null;Safe(Save);
   if(cat==1)w.Dispatcher.InvokeAsync(Render);else Paint();
  },()=>{
   p.custom.Remove(e.id);p.selected.RemoveAll(id=>id==e.id);apps.Remove(e);Safe(Save);Render();
  });
 if(Chosen(e))appStatus[e.id]=item;
 viewModel.Rows.Add(item);
 }
 }
}
