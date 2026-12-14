using System;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System.Security.Cryptography;
using System.Text.Json;

// Disposable parent, running as AIRoute.exe in a fresh test directory.
class Router
{
    static void Check(bool ok) { if (!ok) throw new Exception("Update assertion failed"); }
    static async Task<int> Main(string[] args)
    {
        try
        {
            if (args[0] == "--replace") return UpdateWorker.Apply(args);
            if (args[0] == "--updated") return 7; // simulate a failed first launch
            if (args[0] == "--rollback")
            {
                Check(args[2] == "--start");
                File.WriteAllText("rollback.ok", args[1]);
                return 0;
            }
            if (args[0] == "feed")
            {
                var version = args[2];
                var package = File.ReadAllBytes(args[1]);
                string json = JsonSerializer.Serialize(new { tag_name = "v" + version, draft = false, prerelease = false,
                    assets = new[] { new { name = Path.GetFileName(args[1]), size = package.Length,
                        digest = "sha256:" + Convert.ToHexString(SHA256.HashData(package)) } } });
                Check(ReleaseFeed.Parse(json.Replace("v" + version, "v3.1.0")) == null);
                Check(ReleaseFeed.Parse(json.Replace("v" + version, "v2.9.9")) == null);
                try { ReleaseFeed.Parse(json.Replace("\"prerelease\":false", "\"prerelease\":true")); throw new Exception(); }
                catch (InvalidDataException) { }
                var release = ReleaseFeed.Parse(json);
                Check(release.Version.ToString() == version);
                async Task Extract()
                {
                    using var stream = new MemoryStream();
                    await release.Extract(new MemoryStream(package), stream, "candidate.exe", null, CancellationToken.None);
                }
                package[0] ^= 1;
                try { await Extract(); throw new Exception(); } catch (InvalidDataException) { }
                Check(!File.Exists("candidate.exe"));
                package[0] ^= 1;
                await Extract();
                return 0;
            }
            if (args[0] == "live")
            {
                var release = await ReleaseFeed.Latest(CancellationToken.None);
                if (release == null) throw new Exception("No newer release");
                Directory.CreateDirectory("live");
                await release.Fetch("live", null, CancellationToken.None);
                return 0;
            }
            var id = Guid.NewGuid().ToString("N");
            var stage = UpdateWorker.Stage(AppContext.BaseDirectory, id);
            Directory.CreateDirectory(stage);
            var candidate = Path.Combine(stage, "AIRoute.exe");
            bool fail = args[0] == "fail";
            File.Copy(fail ? Environment.ProcessPath : "candidate.exe", candidate);
            if (fail) { using var f = File.Open(candidate, FileMode.Append); f.WriteByte(0); }
            File.WriteAllText("stage.txt", stage);
            await UpdateWorker.Prepare(stage, id, fail);
            return 0;
        }
        catch (Exception e) { File.WriteAllText("error.txt", e.ToString()); return 1; }
    }
}
