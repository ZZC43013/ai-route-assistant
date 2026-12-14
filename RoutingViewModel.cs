using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;

internal sealed class UiCommand(Action run, Func<bool> allowed) : ICommand {
    public bool CanExecute(object parameter)=>allowed();
    public void Execute(object parameter)=>run();
    public event EventHandler CanExecuteChanged;
    public void Refresh()=>CanExecuteChanged?.Invoke(this,EventArgs.Empty);
}

internal sealed class RoutingViewModel : INotifyPropertyChanged {
    public event PropertyChangedEventHandler PropertyChanged;
    private readonly UiCommand check;
    private bool canVerify;
    private string state="",details="";
    public string State {get=>state;private set=>Set(ref state,value);}
    public string Details {get=>details;private set=>Set(ref details,value);}
    public ICommand Verify=>check;
    public System.Collections.ObjectModel.ObservableCollection<AppRowViewModel> Rows {get;}=new();
    public bool Healthy {get;private set;}
    public RoutingViewModel(Action verify) {check=new(verify,()=>canVerify);}
    void Set(ref string field,string value,[CallerMemberName]string key=null){
        if(field==value)return;
        field=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(key));
    }
    public void Update(bool running,bool ready,bool online,bool driver,int elapsed,ICollection<RouteMonitor> routes){
        Healthy=false;
        canVerify=running&&ready&&online&&driver;
        check.Refresh();
        var good=routes.Count(r=>r.Confirmed);
        var failed=routes.Count(r=>r.Failed);
        if(!running){State="未启动";Details="启动后可验证所选应用的新 TCP 连接。";return;}
        if(!driver||!online){State="连接异常";Details=!driver?"驱动未运行，请检查安装或重启 Windows。":"本地 SOCKS5 无响应，请恢复代理后重新验证。";return;}
        if(!ready){State=elapsed<15?"正在启动":"就绪超时";Details="等待引擎报告已启动。长时间没有响应请停止并检查驱动。";return;}
        if(failed!=0){State="代理异常";Details=$"有 {failed} 项最近一次代理协商失败，请查看应用列表。";return;}
        if(good==0){State="等待联网";Details="请让目标应用发起新请求。已有长连接需要重新连接。";return;}
        Healthy=good==routes.Count;
        State=Healthy?"已验证":"部分已验证";
        Details=$"{good}/{routes.Count} 项已获 SOCKS5 接受。仅验证新 TCP 连接，不代表业务请求成功。";
    }
}
