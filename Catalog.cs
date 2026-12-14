using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

public class Profile {
 public int format=1, port=7890;
 public bool tray=true;
 public List<string> selected=new List<string>{"desktop","anti"};
 public List<string> custom=new List<string>();
}
class Entry {
 public string id,title,detail;
 public int group;
 public string[] files;
 public bool Found {get{return files.Length>0;}}
}
partial class Router {
 static readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
 local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
 data=Path.Combine(local,"AIRoute","v3"), pref=Path.Combine(data,"profile.json"),
 self=Environment.ProcessPath;
 static class Codec {
  static readonly JsonSerializerOptions options=new(){IncludeFields=true,MaxDepth=12};
  internal static T Deserialize<T>(string text)=>JsonSerializer.Deserialize<T>(text,options);
  internal static string Serialize<T>(T item)=>JsonSerializer.Serialize(item,options);
 }
 Profile p=new Profile();
 List<Entry> apps=new List<Entry>();
 static bool Valid(string f){
 if(String.IsNullOrWhiteSpace(f)||f.Length<7||!Char.IsLetter(f[0])||f[1]!=':'||f[2]!='\\'||f.Substring(2).IndexOfAny(new[]{'*','?',':','/','"','<','>','|'})>=0||!f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||f.Any(Char.IsControl))return false;
 if(f.Length>259||String.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(f)))return false;
 try{if(Path.GetFullPath(f)!=f)return false;}catch(ArgumentException){return false;}catch(NotSupportedException){return false;}catch(PathTooLongException){return false;}
 return !String.Equals(f,self,StringComparison.OrdinalIgnoreCase)
 && !new[]{"proxifyre","clash-win64","mihomo","clash","airoute","clash for windows","sing-box","xray","v2ray"}.Contains(Path.GetFileNameWithoutExtension(f).ToLowerInvariant());
 }
 static Profile Read(string file){
 if(new FileInfo(file).Length>262144)throw new Exception("配置文件过大");
 string body=File.ReadAllText(file); var fields=Codec.Deserialize<Dictionary<string,object>>(body); if(fields==null||!new[]{"format","selected","custom","port","tray"}.All(fields.ContainsKey))throw new Exception("请选择助手导出的完整配置。"); var r=Codec.Deserialize<Profile>(body);
 if(r==null||r.format!=1||r.port<1||r.port>65535||r.custom==null||r.selected==null||r.custom.Count>200||r.selected.Count>250||r.custom.Any(x=>!Valid(x))||r.selected.Any(x=>String.IsNullOrEmpty(x)||x.Length>1024))throw new Exception("配置格式或应用路径无效。");
 r.custom=r.custom.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 r.selected=r.selected.Distinct(StringComparer.OrdinalIgnoreCase).Select(x=>r.custom.FirstOrDefault(f=>String.Equals(f,x,StringComparison.OrdinalIgnoreCase))??x).ToList();
 return r;
 }
 static void Write(string file,Profile profile){
 string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
  File.WriteAllText(tmp,Codec.Serialize(profile));
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void Save(){if(!testing)Write(pref,p);}
 void Preset(string id,string name,string note,int group,params string[] paths){
 apps.Add(new Entry{id=id,title=name,detail=note,group=group,files=paths.Where(x=>Valid(x)&&File.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()});
 }
 static string[] Folders(string path,string pattern){
 try{return Directory.GetDirectories(path,pattern);}catch{return new string[0];}
 }
 static string[] Search(string name){
 return (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Select(x=>x.Trim('"')).Where(x=>x.Length>2&&x[1]==':'&&x[2]=='\\').Select(x=>x.TrimEnd('\\')+"\\"+name).ToArray();
 }
 void Scan(){
 apps.Clear();
 var packages=new List<string>();
 using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")){
 if(key!=null)foreach(var n in key.GetSubKeyNames().Where(x=>x.StartsWith("OpenAI.Codex_")))
 using(var k=key.OpenSubKey(n)){if(k!=null)packages.Add(k.GetValue("PackageRootFolder")+@"\app\");}}
 string programs=local+@"\Programs\",pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+@"\";
 Preset("desktop","Codex","桌面端与后台服务 · 含同包 ChatGPT",2,packages.SelectMany(x=>new[]{x+"ChatGPT.exe",x+"Codex.exe",x+@"resources\codex.exe"}).ToArray());
 Preset("anti","Antigravity","反重力与语言服务",2,programs+@"antigravity\Antigravity.exe",programs+@"antigravity\resources\bin\language_server.exe");
 Preset("vscode","Codex for VS Code","仅扩展的独立 Codex 进程",2,Folders(home+@"\.vscode\extensions","openai.chatgpt-*").SelectMany(x=>Folders(x+@"\bin","windows-*")).Select(x=>x+@"\codex.exe").ToArray());
 Preset("cursor","Cursor","编辑器主程序",2,programs+@"cursor\Cursor.exe",pf+@"Cursor\Cursor.exe");
 Preset("claude","Claude Code","原生 CLI",2,Search("claude.exe").Concat(new[]{home+@"\.local\bin\claude.exe"}).ToArray());
 Preset("ollama","Ollama","模型下载与本地服务",2,Search("ollama.exe").Concat(new[]{programs+@"Ollama\ollama.exe"}).ToArray());
 Preset("windsurf","Windsurf","编辑器主程序",2,programs+@"Windsurf\Windsurf.exe");
 Preset("code","Visual Studio Code","整个编辑器 · 含共享扩展宿主",3,programs+@"Microsoft VS Code\Code.exe",pf+@"Microsoft VS Code\Code.exe");
 Preset("gh","GitHub CLI","GitHub 命令行",3,Search("gh.exe"));
 var git=Search("git.exe").Where(Valid).Where(File.Exists).ToArray();
 Preset("git","Git","命令行及 HTTPS 传输",3,git.Concat(git.SelectMany(x=>new[]{@"..\mingw64\libexec\git-core\git-remote-https.exe",@"..\mingw64\bin\git.exe"}.Select(y=>Path.GetFullPath(Path.Combine(Path.GetDirectoryName(x),y))))).ToArray());
 Preset("unity","Unity Hub","启动器主程序",3,pf+@"Unity Hub\Unity Hub.exe");
 foreach(var path in p.custom)Preset(path,Path.GetFileNameWithoutExtension(path),path,4,path);
 }
 bool Chosen(Entry e){return p.selected.Contains(e.id)&&e.Found;}
 // Stable package matches survive versioned WindowsApps and extension upgrades.
 static IEnumerable<string> Rules(Entry e) => e.id switch {
  "desktop"=>new[]{@"**\WindowsApps\OpenAI.Codex_*\app\ChatGPT.exe",@"**\WindowsApps\OpenAI.Codex_*\app\Codex.exe",@"**\WindowsApps\OpenAI.Codex_*\app\resources\codex.exe"},
  "vscode"=>new[]{home+@"\.vscode\extensions\openai.chatgpt-*\bin\windows-*\codex.exe"},
  _=>e.files
 };
 string Config(bool monitored=false){
  var selected=apps.Where(Chosen).ToList();
  if(selected.Count==0)throw new Exception("请先选择已安装的应用。");
  var proxies=new List<object>();
  var unique=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var e in selected){
   if(e.files.Any(f=>!Valid(f)||!File.Exists(f)))throw new Exception("程序路径变化，请重新扫描。");
   if(e.files.Any(f=>!unique.Add(f)))throw new Exception("多个选择包含同一应用，请取消重复选择。");
   int port=p.port;
   if(monitored){
    var route=new RouteMonitor(port);
    monitors.Add(e.id,route);port=route.Port;
   }
   proxies.Add(new{appNames=Rules(e).ToArray(),includeChildren=false,socks5ProxyEndpoint="127.0.0.1:"+port,supportedProtocols=new[]{"TCP","UDP"},supportedAddressFamilies=new[]{"IPv4","IPv6"}});
  }
  return Codec.Serialize(new {logLevel="Info",bypassLan=true,proxies,excludes=Array.Empty<string>(),dns=new {mode="Direct"}});
 }
}
