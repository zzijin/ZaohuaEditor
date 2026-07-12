using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZaohuaEditor.GUI.Services;

/// <summary>
/// 通过 GitHub Releases API 检查应用更新的服务。
/// </summary>
public class UpdateService
{
    private static readonly HttpClient _httpClient = new();
    private static readonly Version CurrentVersion = GetCurrentVersion();
    private const string GitHubReleasesUrl = "https://api.github.com/repos/zzijin/ZaohuaEditor/releases";
    private static readonly string IgnoredVersionFile = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, "Config", "ignored_version.txt");

    static UpdateService()
    {
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ZaohuaEditor/1.0");
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    /// <summary>
    /// 返回当前应用版本的显示字符串（例如 "v1.0.0"）。
    /// </summary>
    public string GetCurrentVersionString() => $"v{CurrentVersion}";

    /// <summary>最近一次检查的状态文字，供 AboutPage 读取。</summary>
    public string LastCheckStatus { get; private set; } = "";
    /// <summary>每次检查完成后触发（无论是否有更新），方便 UI 实时更新状态。</summary>
    public event Action? CheckCompleted;

    /// <summary>读取已忽略的版本号。</summary>
    public static Version? GetIgnoredVersion()
    {
        try
        {
            if (File.Exists(IgnoredVersionFile))
            {
                var text = File.ReadAllText(IgnoredVersionFile).Trim();
                if (Version.TryParse(text, out var v)) return v;
            }
        }
        catch { }
        return null;
    }

    /// <summary>写入被忽略的版本号。</summary>
    public static void SetIgnoredVersion(Version version)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(IgnoredVersionFile)!);
            File.WriteAllText(IgnoredVersionFile, version.ToString());
        }
        catch { }
    }

    /// <summary>
    /// 异步查询 GitHub Releases 检查是否有新版本。
    /// 永远不会抛出异常——所有错误都包含在 <see cref="CheckResult.ErrorMessage"/> 中。
    /// </summary>
    public async Task<CheckResult> CheckForUpdateAsync()
    {
        var result = await CheckForUpdateCoreAsync();
        CheckCompleted?.Invoke();
        return result;
    }

    private async Task<CheckResult> CheckForUpdateCoreAsync()
    {
        try
        {
            var json = await _httpClient.GetStringAsync(GitHubReleasesUrl);
            var releases = JsonSerializer.Deserialize<GitHubRelease[]>(json);
            var latestRelease = releases?.FirstOrDefault(r => !r.Draft && !r.Prerelease);
            var latestTag = latestRelease?.TagName;
            var releaseNotes = latestRelease?.Body ?? "";
            var assets = latestRelease?.Assets?.Select(a => new ReleaseAsset(a.Name, a.DownloadUrl, a.Size)).ToList();
            if (string.IsNullOrEmpty(latestTag))
            {
                LastCheckStatus = $"已是最新版本 ({GetCurrentVersionString()})";
                return new CheckResult(false, null, null, null, null);
            }

            var latestVersion = ParseVersionTag(latestTag);
            if (latestVersion is null)
                return new CheckResult(false, null, $"无法解析版本标签: {latestTag}", null, null);

            if (latestVersion.CompareTo(CurrentVersion) > 0)
            {
                var ignored = GetIgnoredVersion();
                if (ignored != null && latestVersion.CompareTo(ignored) <= 0)
                {
                    LastCheckStatus = $"已忽略版本 v{latestVersion} (忽略版本: v{ignored})";
                    return new CheckResult(false, null, null, null, null);
                }
                LastCheckStatus = $"发现新版本 v{latestVersion}";
                return new CheckResult(true, latestVersion, null, releaseNotes, assets);
            }

            LastCheckStatus = $"已是最新版本 ({GetCurrentVersionString()})";
            return new CheckResult(false, null, null, null, null);
        }
        catch (HttpRequestException ex)
        {
            LastCheckStatus = ex.Message;
            return new CheckResult(false, null, $"网络请求失败: {ex.Message}", null, null);
        }
        catch (JsonException ex)
        {
            LastCheckStatus = ex.Message;
            return new CheckResult(false, null, $"解析响应失败: {ex.Message}", null, null);
        }
        catch (TaskCanceledException)
        {
            LastCheckStatus = "请求超时";
            return new CheckResult(false, null, "请求超时，请检查网络连接", null, null);
        }
        catch (Exception ex)
        {
            LastCheckStatus = ex.Message;
            return new CheckResult(false, null, $"检查更新失败: {ex.Message}", null, null);
        }
    }

    private static Version GetCurrentVersion()
    {
        var assembly = Assembly.GetEntryAssembly()!;
        var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (infoVersion is not null && Version.TryParse(infoVersion, out var parsed))
            return parsed;
        return assembly.GetName().Version ?? new Version(1, 0, 0);
    }

    private static Version? ParseVersionTag(string tag)
    {
        // 先尝试简单方式：去掉前缀 v/V 后直接解析
        var cleaned = tag.TrimStart('v', 'V');
        if (Version.TryParse(cleaned, out var v))
            return v;

        // 再尝试用正则提取版本号模式（处理 v1.0.0-alpha、release-1.2.3 等格式）
        var match = System.Text.RegularExpressions.Regex.Match(tag, @"(\d+\.\d+(?:\.\d+)?(?:\.\d+)?)");
        if (match.Success && Version.TryParse(match.Groups[1].Value, out v))
            return v;

        return null;
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string TagName { get; set; } = "";
        [JsonPropertyName("body")]
        public string Body { get; set; } = "";
        [JsonPropertyName("assets")]
        public List<GitHubAsset> Assets { get; set; } = [];
        [JsonPropertyName("draft")]
        public bool Draft { get; set; }
        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";
        [JsonPropertyName("browser_download_url")]
        public string DownloadUrl { get; set; } = "";
        [JsonPropertyName("size")]
        public long Size { get; set; }
    }
}

/// <summary>
/// 更新检查结果。
/// </summary>
public record ReleaseAsset(string Name, string DownloadUrl, long Size);
public record CheckResult(bool HasUpdate, Version? LatestVersion, string? ErrorMessage, string? ReleaseNotes, List<ReleaseAsset>? Assets);
