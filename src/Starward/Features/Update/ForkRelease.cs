using Starward.Setup.Core;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Update;

internal sealed class ForkRelease : ReleaseInfoDetail
{
    internal const string Releases = "https://github.com/DarkAssassin48/Starward/releases";
    private const string Api = "https://api.github.com/repos/DarkAssassin48/Starward";
    private const string VersionPattern = @"([0-9]+\.[0-9]+\.[0-9]+)";
    private readonly string _tag;
    internal string Page => $"{Releases}/tag/{_tag}";
    internal string Notes { get; }

    private ForkRelease(JsonElement release, Architecture arch)
    {
        _tag = release.GetProperty("tag_name").GetString() ?? "";
        var tag = Regex.Match(_tag, @"\Av" + VersionPattern + @"(?:\.([1-9][0-9]*))?-fix-mod\z");
        if (!tag.Success || release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("This is not a stable Starward fork release.");

        string revision = tag.Groups[2].Success ? tag.Groups[2].Value : "1";
        Version = $"{tag.Groups[1].Value}-fork.{revision}";
        Notes = release.GetProperty("body").GetString() ?? "";
        BuildTime = release.GetProperty("published_at").GetDateTimeOffset();
        Architecture = arch;
        InstallType = InstallType.Portable;
        string platform = arch switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => throw new PlatformNotSupportedException()
        };
        string version = _tag[1..^"-fix-mod".Length];
        string name = $"Starward_{version}_fix_mod_{platform}.zip";
        var asset = release.GetProperty("assets").EnumerateArray().SingleOrDefault(a => a.GetProperty("name").GetString() == name);
        PackageUrl = $"{Releases}/download/{_tag}/{name}";
        if (asset.ValueKind != JsonValueKind.Object || asset.GetProperty("state").GetString() != "uploaded" ||
            asset.GetProperty("browser_download_url").GetString() != PackageUrl)
            throw new InvalidDataException($"Missing or invalid package: {name}");

        PackageSize = asset.GetProperty("size").GetInt64();
        string digest = asset.GetProperty("digest").GetString() ?? "";
        if (PackageSize is <= 0 or > 536870912 || !Regex.IsMatch(digest, @"\Asha256:[a-fA-F0-9]{64}\z"))
            throw new InvalidDataException($"Invalid package size or SHA-256: {name}");
        PackageHash = digest[7..];
    }

    internal static async Task<ForkRelease> LatestAsync(HttpClient client, Architecture arch, CancellationToken token)
    {
        using var release = JsonDocument.Parse(await client.GetByteArrayAsync($"{Api}/releases/latest", token));
        return new ForkRelease(release.RootElement, arch);
    }

    internal async Task InstallAsync(HttpClient client, string currentDir, Action<long> progress, CancellationToken token)
    {
        var current = new DirectoryInfo(currentDir);
        string root = current.Parent!.FullName;
        string pointer = Path.Combine(root, "version.ini");
        string active = (await File.ReadAllTextAsync(pointer, token)).Trim();
        if (!File.Exists(Path.Combine(root, "Starward.exe")) || !current.Name.StartsWith("app-build.", StringComparison.Ordinal)
            || active != "version=" + current.Name[4..])
            throw new InvalidDataException("This is not the active portable Starward fork.");

        // GitHub's target_commitish can be a SHA. Check ancestry, not the label on the release.
        using var compare = JsonDocument.Parse(await client.GetByteArrayAsync($"{Api}/compare/main...{_tag}?per_page=1", token));
        if (compare.RootElement.GetProperty("status").GetString() is not ("behind" or "identical"))
            throw new InvalidDataException("The release tag is not on main.");
        string sha = compare.RootElement.GetProperty("merge_base_commit").GetProperty("sha").GetString() ?? "";
        if (!Regex.IsMatch(sha, @"\A[0-9a-f]{40}\z"))
            throw new InvalidDataException("Invalid release commit.");

        string staging = Path.Combine(root, $".fork-update-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(30));
            using var response = await client.GetAsync(PackageUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            await using var package = new FileStream(Path.Combine(staging, "package.zip"), FileMode.CreateNew,
                FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (package.Position + read > PackageSize)
                    throw new InvalidDataException("Unexpected update size.");
                hash.AppendData(buffer, 0, read);
                await package.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
                progress(package.Position);
            }
            if (package.Position != PackageSize || !hash.GetHashAndReset().SequenceEqual(Convert.FromHexString(PackageHash)))
                throw new InvalidDataException("Update failed SHA-256 verification.");

            package.Position = 0;
            string payload = Path.Combine(staging, "payload");
            using var archive = new ZipArchive(package, ZipArchiveMode.Read);
            if (archive.Entries.Count > 20000 || archive.Entries.Sum(e => e.Length) > (2L << 30))
                throw new InvalidDataException("Invalid update archive.");
            await archive.ExtractToDirectoryAsync(payload, token);
            string build = $"build.{sha[..7]}";
            string folder = "app-" + build;
            string app = Path.Combine(payload, folder);
            string ini = Path.Combine(payload, "version.ini");
            if ((await File.ReadAllTextAsync(ini, token)).Trim() != "version=" + build ||
                !MatchesPlatform(Path.Combine(payload, "Starward.exe")) ||
                !MatchesPlatform(Path.Combine(app, "Starward.exe")) ||
                !MatchesPlatform(Path.Combine(app, "coreclr.dll")) ||
                FileVersionInfo.GetVersionInfo(Path.Combine(app, "Starward.dll")).ProductVersion != Version)
                throw new InvalidDataException("Package does not match the release.");

            // Only ship these root files. Keep config.ini, games, databases and all other data in place.
            string[] files = ["LICENSE", "RELEASE_NOTES.md", "windows-11-widgets.md",
                "Install-StarwardForkWidgets.bat", "Register-StarwardForkWidgets.ps1", "Starward.exe"];
            if (files.Any(name => !File.Exists(Path.Combine(payload, name))))
                throw new InvalidDataException("Incomplete portable package.");

            token.ThrowIfCancellationRequested();
            string target = Path.Combine(root, folder);
            Directory.Move(app, target);
            try
            {
                foreach (string file in files)
                    File.Move(Path.Combine(payload, file), Path.Combine(root, file), overwrite: true);
                // Commit last: the current executable is never modified while running.
                File.Move(ini, pointer, overwrite: true);
            }
            catch
            {
                Directory.Move(target, app);
                throw;
            }
            try { File.WriteAllText(Path.Combine(current.FullName, ".fork-retired"), build); }
            catch (IOException) { /* Keeping a previous version is safe. */ }
            catch (UnauthorizedAccessException) { }
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private bool MatchesPlatform(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        return pe.PEHeaders.CoffHeader.Machine == (Architecture == Architecture.Arm64 ? Machine.Arm64 : Machine.Amd64);
    }
}
