using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

internal sealed record ReleaseFeed(Version Version, Uri Url, long Size, string Digest)
{
    internal static readonly Version Current = new(typeof(Router).Assembly.GetName().Version.ToString(3));
    const string Repo = "ZZC43013/ai-route-assistant";
    static readonly HttpClient Http = new() { MaxResponseContentBufferSize = 1024 * 1024 };

    static ReleaseFeed() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("AIRoute/" + Current);

    internal static async Task<ReleaseFeed> Latest(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(18));
        return Parse(await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", limit.Token));
    }

    internal static ReleaseFeed Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString();
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean() ||
            tag is not ['v', ..] || !Version.TryParse(tag[1..], out var v) ||
            v.Build < 0 || v.Revision >= 0 || tag != "v" + v)
            throw new InvalidDataException("发布版本无效。");
        if (v <= Current) return null;
        var name = $"AIRoute-{v}-win-x64-Portable.zip";
        var asset = root.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name);
        var digest = asset.GetProperty("digest").GetString();
        var size = asset.GetProperty("size").GetInt64();
        if (digest?.Length != 71 || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
            !digest[7..].All(Uri.IsHexDigit) || size is <= 0 or > 268435456)
            throw new InvalidDataException("缺少有效的发布包校验信息。");
        return new(v, new Uri($"https://github.com/{Repo}/releases/download/{tag}/{name}"), size, digest[7..]);
    }

    internal async Task Fetch(string folder, IProgress<int> progress, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(8));
        using var response = await Http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        response.EnsureSuccessStatusCode();
        using var input = await response.Content.ReadAsStreamAsync(limit.Token);
        using var file = new FileStream(Path.Combine(folder, "package.zip"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        await Extract(input, file, Path.Combine(folder, "AIRoute.exe"), progress, limit.Token);
    }

    internal async Task Extract(Stream input, Stream archive, string path, IProgress<int> progress, CancellationToken token)
    {
        byte[] buffer = new byte[81920];
        int previous = -1;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int n;
        while ((n = await input.ReadAsync(buffer, token)) > 0)
        {
            if (archive.Position + n > Size) throw new InvalidDataException("更新包长度异常。");
            hash.AppendData(buffer, 0, n);
            await archive.WriteAsync(buffer.AsMemory(0, n), token);
            int pct = (int)(100 * archive.Position / Size);
            if (pct != previous) progress?.Report(previous = pct);
        }
        if (archive.Length != Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新包 SHA-256 校验失败。");
        archive.Position = 0;
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, true);
        var exe = zip.Entries.Single(e => e.FullName == "AIRoute.exe");
        if (exe.Length is <= 0 or > 314572800) throw new InvalidDataException("程序大小异常。");
        exe.ExtractToFile(path);
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.ProductName != "AI 分流助手" || new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) != Version)
            throw new InvalidDataException("程序版本与发布版本不匹配。");
    }
}
