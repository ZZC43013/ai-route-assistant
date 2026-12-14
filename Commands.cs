using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using Microsoft.Win32;
partial class Router {
 static string Resolve(string path){
 if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
 if(path.StartsWith(@"\\")||!File.Exists(path))throw new Exception("请使用本地快捷方式。");
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 path=(string)shell.CreateShortcut(path).TargetPath;
 }
 if(!Valid(path)||!File.Exists(path))throw new Exception("仅支持有效的本地 EXE 或指向它的快捷方式。请选择具体应用，避免代理自身。");
 return path;
 }
 void AddFiles(string[] files){
 if(busy||child!=null||DirtyPort())return;
 var paths=files.Select(Resolve).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 var existing=new HashSet<string>(apps.SelectMany(x=>x.files).Concat(p.custom),StringComparer.OrdinalIgnoreCase);
 if(paths.Count(x=>!existing.Contains(x))+p.custom.Count>200)throw new Exception("自定义应用上限为 200 项。");
 foreach(var path in paths){
 var old=apps.FirstOrDefault(x=>String.Equals(x.id,path,StringComparison.OrdinalIgnoreCase)||x.files.Contains(path,StringComparer.OrdinalIgnoreCase));
 if(old!=null){notice="应用已在列表中："+old.title;continue;}
 p.custom.Add(path);Preset(path,Path.GetFileNameWithoutExtension(path),path,4,path);
 notice="已添加 "+Path.GetFileName(path)+"，请确认路径并打开右侧开关。";}
 if(paths.Length==0)return;options=false;Save();Get<ComboBox>("category").SelectedIndex=0;Box("query").Text=paths.Length==1?Path.GetFileName(paths.Last()):"";Render();
 }
 void Pick(){
 var paths=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
 foreach(var proc in Process.GetProcesses())using(proc)try{
 var f=proc.MainModule.FileName;if(Valid(f)&&File.Exists(f))paths.Add(f);
 }catch{}
 var dialog=new Window{Title="选择运行中的应用",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=520,Height=Math.Min(510,SystemParameters.WorkArea.Height-60),FontFamily=w.FontFamily};
 var panel=new DockPanel{Margin=new Thickness(16)};dialog.Content=panel;
 var input=new TextBox{Padding=new Thickness(8),FontSize=14,Margin=new Thickness(0,0,0,10)};
 var ok=new Button{Content="添加所选进程",Padding=new Thickness(10),Margin=new Thickness(0,10,0,0),IsDefault=true};
 DockPanel.SetDock(input,Dock.Top);DockPanel.SetDock(ok,Dock.Bottom);panel.Children.Add(input);panel.Children.Add(ok);
 var list=new ListBox();panel.Children.Add(list);
 Action filter=()=>{list.Items.Clear();foreach(var f in paths.OrderBy(x=>Path.GetFileName(x)))if(f.IndexOf(input.Text,StringComparison.OrdinalIgnoreCase)>=0)
 list.Items.Add(new ListBoxItem{Content=Path.GetFileName(f)+"    ·    "+f,ToolTip=f,Tag=f,Padding=new Thickness(5)});};
 input.TextChanged+=delegate{filter();};filter();
 ok.Click+=delegate{if(list.SelectedItem!=null)dialog.DialogResult=true;};
 list.MouseDoubleClick+=delegate{if(list.SelectedItem!=null)dialog.DialogResult=true;};
 if(dialog.ShowDialog()==true)AddFiles(new[]{(string)((ListBoxItem)list.SelectedItem).Tag});
 }
 void Export(){
 var d=new SaveFileDialog{Filter="JSON|*.json",FileName="AI-Route.json"};
 if(d.ShowDialog(w)==true){Write(d.FileName,p);notice="配置已导出，分享前请检查本机路径。";Paint();}
 }
 void Import(){
 var d=new OpenFileDialog{Filter="JSON|*.json"};if(d.ShowDialog(w)!=true)return;
 var next=Read(d.FileName);
 if(MessageBox.Show(w,"将替换现有应用选择、端口和托盘设置。\n自定义应用 "+next.custom.Count+" 项，端口 "+next.port+"。请在启动前核对已选应用。","导入配置",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
 Write(pref,next);p=next;Scan();Box("port").Text=p.port.ToString();Get<CheckBox>("hide").IsChecked=p.tray;
 options=false;Box("query").Clear();Get<ComboBox>("category").SelectedIndex=1;
 notice="已导入，未找到的应用不会生效。请检查已选列表。";Render();Check();
 }
}
