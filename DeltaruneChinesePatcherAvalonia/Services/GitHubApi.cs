using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// GitHub API 服务：贡献者列表、补丁 Release、安装器 Release、补丁下载。
/// 对应 Godot 版的 github_api 相关逻辑。
/// </summary>
public static class GitHubApi
{
    static readonly HttpClient Http = CreateClient();

    public static string ApiBase { get; set; } = "https://api.github.com";

    public static string PatcherVersion { get; set; } = "1.0.0";

    static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/107.0.0.0 Safari/537.36");
        return client;
    }

    /// <summary>请求 JSON 并解析为 JsonElement。</summary>
    static async Task<JsonElement?> GetJsonAsync(string url)
    {
        try
        {
            var text = await Http.GetStringAsync(url);
            return JsonDocument.Parse(text).RootElement.Clone();
        }
        catch (Exception exc)
        {
            LogService.Log("HTTP request failed: " + url + " (" + exc.Message + ")", LogLevel.Exception);
            return null;
        }
    }

    /// <summary>获取贡献者列表，返回 "name, name, ..."。</summary>
    public static async Task<string> GetContributorsAsync()
    {
        try
        {
            var json = await GetJsonAsync(ApiBase + "/repos/SheepYhangCN/DeltaruneChinesePatcherAvalonia/contributors");
            if (json == null || json.Value.ValueKind != JsonValueKind.Array) return "";
            var names = json.Value.EnumerateArray()
                .Select(a => a.TryGetProperty("login", out var l) ? l.GetString() ?? "" : "")
                .Where(n => n.Length > 0);
            return string.Join(", ", names);
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when requesting contributors: " + exc, LogLevel.Exception);
            return "";
        }
    }

    /// <summary>获取补丁（DeltaruneChinese）最新 Release，返回原始 JSON 元素。</summary>
    public static async Task<JsonElement?> GetPatchLatestAsync()
    {
        return await GetJsonAsync(ApiBase + "/repos/gm3dr/DeltaruneChinese/releases/latest");
    }

    /// <summary>获取安装器（DeltaruneChinesePatcher）最新 Release。</summary>
    public static async Task<JsonElement?> GetPatcherLatestAsync()
    {
        return await GetJsonAsync(ApiBase + "/repos/SheepYhangCN/DeltaruneChinesePatcherAvalonia/releases/latest");
    }

    /// <summary>
    /// 下载 Release 中的补丁资源到安装器目录。
    /// 返回 (文件名, 下载大小, 成功与否)。progress 回调用于 UI 更新。
    /// </summary>
    public static async Task<(string fileName, long size, bool success)> DownloadPatchAsync(
        JsonElement release, bool demo, Action<long, long>? progress = null)
    {
        var os = GamePathFinder.OsName.ToLower();
        string? url = null;
        string? assetName = null;
        long size = 0;

        if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "").ToLower() : "";
                if (!name.StartsWith("patch_", StringComparison.Ordinal)) continue;
                if (!name.Contains(os, StringComparison.Ordinal)) continue;
                var isDemo = name.Contains("demo", StringComparison.Ordinal);
                if (demo != isDemo) continue;

                url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                assetName = asset.TryGetProperty("name", out var an) ? an.GetString() : null;
                size = asset.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                break;
            }
        }

        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(assetName))
        {
            return ("", 0, false);
        }

        var tempFile = "_downloadingtemp_" + assetName;
        var fullPath = AppPaths.GetGameDirPath(tempFile);
        LogService.Log("Downloading " + url + " to " + fullPath);

        try
        {
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var bodyStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var buffer = new byte[4096];
            long totalRead = 0;
            int bytesRead;
            while ((bytesRead = await bodyStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                totalRead += bytesRead;
                progress?.Invoke(totalRead, size);
                if (size > 0 && totalRead >= size) break;
            }
            progress?.Invoke(totalRead, size);
            return (assetName, totalRead, true);
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when updating patch: " + exc, LogLevel.Exception);
            try { File.Delete(fullPath); } catch { }
            return ("", 0, false);
        }
    }
}
