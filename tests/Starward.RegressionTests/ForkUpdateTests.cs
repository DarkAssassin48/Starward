using Starward.Features.Update;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Starward.RegressionTests;

internal static class ForkUpdateTests
{
    private const string Api = "https://api.github.com/repos/DarkAssassin48/Starward";
    private const string Tag = "v0.19.6.2-fix-mod";
    private const string Name = "Starward_0.19.6.2_fix_mod_arm64.zip";
    private const string Url = $"{ForkRelease.Releases}/download/{Tag}/{Name}";

    public static IEnumerable<(string, Func<Task>)> Cases()
    {
        yield return ("Fork release: revision, platform and URL", async () =>
        {
            using var client = new HttpClient(new GitHub(""));
            var release = await ForkRelease.LatestAsync(client, Architecture.Arm64, default);
            Check.Equal("0.19.6-fork.2", release.Version);
            Check.Equal(Url, release.PackageUrl);
        });
        foreach (string mode in new[] { "draft", "preview", "wrong platform", "wrong URL", "missing hash", "other branch", "tampered", "unsafe path" })
        {
            yield return ($"Fork release: reject {mode}", () => Reject(mode));
        }
    }

    private static async Task Reject(string mode)
    {
        using var client = new HttpClient(new GitHub(mode));
        string root = Directory.CreateTempSubdirectory("fork-tests-").FullName;
        try
        {
            string active = Directory.CreateDirectory(Path.Combine(root, "app-build.1111111")).FullName;
            File.WriteAllText(Path.Combine(root, "Starward.exe"), "launcher");
            File.WriteAllText(Path.Combine(root, "version.ini"), "version=build.1111111");
            File.WriteAllText(Path.Combine(root, "config.ini"), "data");
            try
            {
                var arch = mode == "wrong platform" ? Architecture.X64 : Architecture.Arm64;
                var release = await ForkRelease.LatestAsync(client, arch, default);
                await release.InstallAsync(client, active, _ => { }, default);
                throw new InvalidOperationException("Accepted invalid update.");
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                Check.Equal("version=build.1111111", File.ReadAllText(Path.Combine(root, "version.ini")));
                Check.Equal("data", File.ReadAllText(Path.Combine(root, "config.ini")));
                Check.Equal("launcher", File.ReadAllText(Path.Combine(root, "Starward.exe")));
                Check.Equal(1, Directory.GetDirectories(root).Length);
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private sealed class GitHub(string mode) : HttpMessageHandler
    {
        private readonly byte[] _zip = MakeZip();

        private static byte[] MakeZip()
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                zip.CreateEntry("../config.ini");
            return stream.ToArray();
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string json = request.RequestUri!.AbsoluteUri switch
            {
                $"{Api}/releases/latest" => JsonSerializer.Serialize(new
                {
                    tag_name = Tag, draft = mode == "draft", prerelease = mode == "preview",
                    body = "Test", published_at = DateTimeOffset.UtcNow,
                    assets = new[] { new {
                        name = Name, size = _zip.Length, state = "uploaded",
                        digest = mode == "missing hash" ? "" : "sha256:" + Convert.ToHexString(SHA256.HashData(_zip)),
                        browser_download_url = mode == "wrong URL" ? "https://example.org/" + Name : Url
                    } }
                }),
                $"{Api}/compare/main...{Tag}?per_page=1" when mode is "other branch" or "tampered" or "unsafe path" =>
                    JsonSerializer.Serialize(new { status = mode == "other branch" ? "diverged" : "identical",
                        merge_base_commit = new { sha = new string('a', 40) } }),
                Url when mode is "tampered" or "unsafe path" => "",
                _ => throw new InvalidOperationException("Unexpected request: " + request.RequestUri)
            };
            HttpContent content = json.Length > 0 ? new StringContent(json, Encoding.UTF8, "application/json")
                : new ByteArrayContent(mode == "tampered" ? new byte[_zip.Length] : _zip);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
