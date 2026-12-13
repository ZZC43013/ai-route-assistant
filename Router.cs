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
[assembly:System.Reflection.AssemblyVersion("3.0.0.0")]
partial class Router {
 Window w;Forms.NotifyIcon tray;bool quitting,testing,options;string notice;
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
 Router(bool test){
 testing=test;
 using(var s=typeof(Router).Assembly.GetManifestResourceStream("Main.xaml"))w=(Window)System.Windows.Markup.XamlReader.Load(s);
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
 Click("action",ActionClick);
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
 if(test)return;
 w.Loaded+=delegate{Check();};
 var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 timer.Tick+=delegate{
 if(child!=null&&child.HasExited){notice="引擎已退出（"+child.ExitCode+"）。请检查驱动、权限和引擎日志。";Stop();}
 if(driver!=Driver()&&!busy&&!checking)Check();
 if(++ticks%30==0&&!busy&&!checking&&w.IsVisible&&!Box("port").IsKeyboardFocused&&!DirtyPort())Check();
 if(ticks==5)Paint();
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
 L("driver").Text=driver?"驱动已注册":"缺少驱动";L("driver").Foreground=Ink(driver?"#087960":"#B15808");
 L("health").Text=checking?"检测中":online?"握手成功":"未连接";L("health").Foreground=Ink(checking?"#64748B":online?"#087960":"#B94231");
 bool dirty=DirtyPort()&&!running;
 B("refresh").IsEnabled=!checking&&!busy&&!dirty;
 B("export").IsEnabled=!dirty;
 Get<StackPanel>("adds").IsEnabled=edit&&!dirty;
 Get<Border>("badge").Background=Ink(running?"#DCF6ED":"#E4EAF3");
 L("state").Foreground=Get<System.Windows.Shapes.Ellipse>("lamp").Fill=Ink(running?"#087960":"#526480");
 L("state").Text=running?(ticks<5?"正在启动":"引擎运行中"):"未启动";
 var action=B("action");action.IsEnabled=!dirty&&!busy&&(running||(!checking&&(!driver||!online||n>0)));
 action.Background=Ink(running?"#B53D48":"#2D61DF");
 action.Content=dirty?"请先保存端口":busy?"正在准备组件…":running?"停止分流":!driver?"安装网络驱动":checking?"正在检测…":!online?"重新检测代理":n==0?"请选择应用":"启动分流";
 L("hint").Text=dirty?"请点击「保存并检测」应用新端口。":busy?"正在检查官方组件，首次使用可能需要下载。":notice??(!driver?"首次使用需安装 Windows Packet Filter，安装时可能短暂断网。":!online?"请启动本地 SOCKS5 代理，或在设置中修改端口。":running?"请在应用内确认联网结果。修改列表前请先停止分流。":"请关闭全局 TUN。首次启动会检查 ProxiFyre 组件，必要时从 GitHub 下载。");
 L("foot").Text=p.tray?"关闭窗口后留在托盘，右键托盘图标可退出":"关闭窗口时停止分流并退出";
 if(tray!=null)tray.Text="AI 分流助手 · "+L("state").Text;
 }
 readonly Dictionary<string,ImageSource> icons=new Dictionary<string,ImageSource>();
 ImageSource Icon(string f){
 if(!icons.ContainsKey(f))try{using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(f)){
 icons[f]=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}}catch{return null;}
 return icons[f];
 }
 void Render(){
 Paint();var list=Get<StackPanel>("rows");list.Children.Clear();
 int cat=Get<ComboBox>("category").SelectedIndex;string q=Box("query").Text.Trim();
 L("placeholder").Visibility=q==""?Visibility.Visible:Visibility.Hidden;
 foreach(var e in apps.OrderByDescending(x=>x.Found)){
 if(cat==1&&!Chosen(e)||cat>1&&e.group!=cat||(e.title+" "+e.detail+" "+String.Join(" ",e.files)).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
 if(list.Children.Count>0)list.Children.Add(new Border{Height=1,Background=Ink("#EDF1F6"),Margin=new Thickness(16,0,16,0)});
 var row=new DockPanel();
 if(e.group==4){
 var del=new Button{Content="移除",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),FontSize=12,IsEnabled=child==null&&!busy};
 del.Click+=delegate{p.custom.Remove(e.id);p.selected.RemoveAll(id=>id==e.id);apps.Remove(e);Safe(Save);Render();};
 DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);}
 var content=new StackPanel{Orientation=Orientation.Horizontal};
 var icon=e.Found?Icon(e.files[0]):null;
 var tile=new Border{Width=32,Height=32,CornerRadius=new CornerRadius(9),Background=Ink("#EDF2FC"),Margin=new Thickness(0,0,14,0)};
 if(icon==null||e.id=="git"||e.id=="gh"||e.id=="vscode")tile.Child=new TextBlock{Text=e.id=="vscode"?"{ }":e.id=="git"?"git":e.id=="gh"?"gh":e.title.Substring(0,1).ToUpper(),FontSize=14,FontWeight=FontWeights.Bold,Foreground=Ink("#4167AA"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 else tile.Child=new Image{Source=icon,Width=27,Height=27};
 content.Children.Add(tile);
 var title=new StackPanel{Width=e.group==4?270:320};
 title.Children.Add(new TextBlock{Text=e.title,FontWeight=FontWeights.SemiBold,FontSize=15,TextTrimming=TextTrimming.CharacterEllipsis});
 title.Children.Add(new TextBlock{Text=(e.Found?"":"未检测到  ·  ")+e.detail,FontSize=12,Margin=new Thickness(0,3,0,0),Foreground=Ink("#62718A"),TextTrimming=TextTrimming.CharacterEllipsis});
 content.Children.Add(title);
 var cb=new CheckBox{Content=content,IsChecked=Chosen(e),IsEnabled=e.Found&&child==null&&!busy,ToolTip=e.Found?String.Join("\n",e.files):e.detail,Opacity=e.Found?1:0.65};
 System.Windows.Automation.AutomationProperties.SetName(cb,e.title);
 cb.Click+=delegate{p.selected.RemoveAll(x=>x==e.id);if(cb.IsChecked==true)p.selected.Add(e.id);notice=null;Safe(Save);if(cat==1)Render();else Paint();};
 row.Children.Add(cb);list.Children.Add(row);
 }
 if(list.Children.Count==0)list.Children.Add(new TextBlock{Text="暂无匹配应用，可用右上方按钮添加。",HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,80,0,0),Foreground=Ink("#62718A")});
 }
}
