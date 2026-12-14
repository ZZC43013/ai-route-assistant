using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

internal static class RouteMonitorSelfTest {
    static void Assert(bool ok){if(!ok)throw new Exception("Route verification self test failed");}
    internal static void Run()=>Test().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
    static async Task Test(){
        using var mock=new TcpListener(IPAddress.Loopback,0);
        mock.Start();
        using var monitor=new RouteMonitor(((IPEndPoint)mock.LocalEndpoint).Port);
        using var other=new RouteMonitor(((IPEndPoint)mock.LocalEndpoint).Port);
        var view=new RoutingViewModel(()=>{});
        view.Update(true,true,true,true,8,[monitor]);
        Assert(!view.Healthy && !monitor.Confirmed);
        foreach(byte status in new byte[]{5,0,0}){
            using var app=new TcpClient();
            await app.ConnectAsync(IPAddress.Loopback,monitor.Port);
            var a=app.GetStream();
            await a.WriteAsync(new byte[]{5,1,0});
            using var proxy=await mock.AcceptTcpClientAsync();
            var b=proxy.GetStream();
            await b.ReadExactlyAsync(new byte[3]);
            await b.WriteAsync(new byte[]{5,0});
            await a.ReadExactlyAsync(new byte[2]);
            Assert(!monitor.Confirmed);
            await a.WriteAsync(new byte[]{5,1,0,1,127,0,0,1,1,1});
            await b.ReadExactlyAsync(new byte[10]);
            await b.WriteAsync(new byte[]{5,status,0,1,127,0,0,1,1,1});
            await a.ReadExactlyAsync(new byte[10]);
            for(int i=0;i<50 && !monitor.Failed && !monitor.Confirmed;i++)await Task.Delay(10);
            Assert(!other.Confirmed && monitor.Confirmed==(status==0)&&monitor.Failed==(status!=0));
            if(status==0){
                await a.WriteAsync(new byte[]{16});
                var data=new byte[1];await b.ReadExactlyAsync(data);Assert(data[0]==16);
                await b.WriteAsync(new byte[]{19});
                await a.ReadExactlyAsync(data);Assert(data[0]==19);
            }
            view.Update(true,true,true,true,8,[monitor]);
            Assert(view.Healthy==(status==0));
            monitor.ResetCheck();Assert(!monitor.Confirmed && !monitor.Failed);
        }
    }
}
