using System;
using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

// Each selected application has its own loopback endpoint. Only the SOCKS5
// negotiation is parsed. No destination or application payload is logged.
internal sealed class RouteMonitor : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource lifetime = new();
    private readonly int upstream;
    private readonly object gate = new();
    private static readonly SemaphoreSlim slots = new(1024);
    private int open, completed, baseline;
    private string failure;
    private DateTime last;
    internal int Port { get; }
    internal bool Confirmed { get { lock (gate) return completed > baseline && failure == null; } }
    internal bool Failed { get { lock (gate) return failure != null; } }
    internal void ResetCheck() { lock (gate) {baseline = completed; failure = null;} }
    internal string Status {
        get { lock (gate) {
            if (failure != null) return failure;
            if (completed == baseline) return open > 0 ? "已有连接，请触发新请求" : "等待新 TCP 连接";
            return $"已通过代理 · {last:HH:mm:ss} · 活跃 {open}";
        }}
    }
    internal RouteMonitor(int port) {
        upstream = port;
        listener.Start(256);
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        if (Port == port) {listener.Stop();throw new IOException("本地代理端口冲突");}
        _ = Accept(lifetime.Token);
    }
    private async Task Accept(CancellationToken ct) {
        try {
            while (!ct.IsCancellationRequested) {
                var incoming = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                if (!slots.Wait(0)) {
                    incoming.Dispose();
                    lock(gate) failure="本地连接数已达上限";
                    continue;
                }
                _ = Relay(incoming,ct);
            }
        } catch(Exception e) when(e is SocketException or OperationCanceledException or ObjectDisposedException) {
            if(!ct.IsCancellationRequested) lock(gate) failure="本地监听异常，请重启分流";
        }
    }
    private static async Task<byte[]> Read(NetworkStream s,int size,CancellationToken ct) {
        var data=new byte[size];
        await s.ReadExactlyAsync(data,ct).ConfigureAwait(false);
        return data;
    }
    private static async Task<byte[]> Packet(NetworkStream stream,CancellationToken ct) {
        byte[] header=await Read(stream,4,ct);
        if(header[0]!=5 || header[2]!=0)throw new InvalidDataException();
        byte[] length=header[3]==3?await Read(stream,1,ct):Array.Empty<byte>();
        int n=header[3] switch {1=>4,4=>16,3=>length[0],_=>throw new InvalidDataException()};
        return [..header,..length,..await Read(stream,n+2,ct)];
    }
    private static async Task Copy(TcpClient source,TcpClient target,CancellationToken ct) {
        await source.GetStream().CopyToAsync(target.GetStream(),16384,ct).ConfigureAwait(false);
        try { target.Client.Shutdown(SocketShutdown.Send); } catch(SocketException){}
    }
    private async Task Relay(TcpClient source,CancellationToken stop) {
        bool counted=false;
        try {
            using(source)
            using(var remote=new TcpClient(AddressFamily.InterNetwork))
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop)){
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                var ct=timeout.Token;
                source.NoDelay=remote.NoDelay=true;
                var client=source.GetStream();
                var hello=await Read(client,2,ct);
                if(hello[0]!=5 || Array.IndexOf(await Read(client,hello[1],ct),(byte)0)<0)return;
                await remote.ConnectAsync(IPAddress.Loopback,upstream,ct);
                var server=remote.GetStream();
                await server.WriteAsync(new byte[]{5,1,0},ct);
                var auth=await Read(server,2,ct);
                await client.WriteAsync(auth,ct);
                if(auth[0]!=5 || auth[1]!=0)throw new IOException();
                var req=await Packet(client,ct);
                if(req[1]!=1&&req[1]!=3)return;
                await server.WriteAsync(req,ct);
                var reply=await Packet(server,ct);
                await client.WriteAsync(reply,ct);
                if(reply[1]!=0){
                    if(req[1]==1)lock(gate) failure="代理拒绝 TCP 请求 · "+reply[1];
                    return;
                }
                // UDP ASSOCIATE leaves its datagrams on the upstream relay.
                // It must never count as a verified TCP request.
                if(req[1]==1)lock(gate){
                    open++;completed++;last=DateTime.Now;failure=null;counted=true;
                }
                timeout.CancelAfter(Timeout.Infinite);
                var a=Copy(source,remote,ct);
                var b=Copy(remote,source,ct);
                var first=await Task.WhenAny(a,b);
                timeout.CancelAfter(first.IsFaulted ? 1 : 30000);
                await Task.WhenAll(a,b);
            }
        } catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException or InvalidDataException) {
            if(!counted&&!stop.IsCancellationRequested)lock(gate)failure="代理协商失败，请检查上游";
        } finally {
            if(counted)lock(gate)open--;
            slots.Release();
        }
    }
    public void Dispose(){lifetime.Cancel();listener.Stop();lifetime.Dispose();}
}
