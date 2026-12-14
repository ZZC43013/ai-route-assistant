using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

internal sealed class AppRowViewModel : INotifyPropertyChanged {
    public event PropertyChangedEventHandler PropertyChanged;
    readonly Entry app;
    readonly Action<bool> changed;
    bool selected;
    string status;
    string color="#62718A";
    public string Title=>app.title;
    public string Tip=>app.Found ? string.Join(Environment.NewLine,app.files):app.detail;
    public string Caption=>status;
    public string Color=>color;
    public bool Editable {get;}
    public bool Available=>app.Found && Editable;
    public bool Selected {
        get=>selected;
        set{if(!Available||selected==value)return;selected=value;changed(value);}
    }
    public Visibility Custom=>app.group==4?Visibility.Visible:Visibility.Collapsed;
    public int Width=>app.group==4?270:320;
    public ImageSource Icon {get;}
    public string Initial=>Icon!=null?"":app.id switch {"git"=>"git","gh"=>"gh","vscode"=>"{ }",_=>Title[..1].ToUpperInvariant()};
    public ICommand Remove {get;}
    public AppRowViewModel(Entry entry,bool active,bool editable,ImageSource icon,Action<bool> change,Action remove) {
        app=entry;selected=active;Editable=editable;changed=change;
        Icon=app.id is "git" or "gh" or "vscode"?null:icon;
        Remove=new UiCommand(remove,()=>Editable);
        status=(entry.Found?"":"未检测到 · ")+entry.detail;
    }
    public void Update(RouteMonitor monitor){
        var next=monitor.Status;
        var tone=monitor.Failed?"#B94231":monitor.Confirmed?"#087960":"#62718A";
        if(status==next&&tone==color)return;
        status=next;color=tone;
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Caption)));
        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Color)));
    }
}
