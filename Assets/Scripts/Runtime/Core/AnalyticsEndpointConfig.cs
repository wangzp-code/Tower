using UnityEngine;
using System;
using System.IO;

/// <summary>
/// ★ P0 上报后端配置 — 决定 analytics_events.jsonl 事件流发往哪里.
///
/// 配置优先级（高 → 低）:
///   1. 运行时 API:    AnalyticsEndpointConfig.SetEndpoint(url)   —— 后台远程下发 / 调试热切换
///   2. PlayerPrefs:   "analytics_endpoint"                        —— 持久化的运行时覆盖（同一来源, API 的落盘形态）
///   3. 打包随包配置:  StreamingAssets/analytics_endpoint.json     —— 发行渠道差异化配置（不改代码改 JSON）
///   4. 无配置 → 纯本地模式: 事件只落 analytics_events.jsonl, 不上传
///
/// 用法:
///   开启上报   AnalyticsEndpointConfig.SetEndpoint("https://api.example.com/analytics");
///   关闭上报   AnalyticsEndpointConfig.Disable();
///   现状查询   AnalyticsEndpointConfig.Endpoint / AnalyticsEndpointConfig.IsRemoteEnabled
/// </summary>
public static class AnalyticsEndpointConfig
{
    private static string _endpoint;         // null = 未加载, "" = 明确关闭
    private static bool _loaded;
    private static string _deviceId;         // 设备匿名 GUID（持久化, 服务端用户聚合主键）
    private static string _sessionId;        // 本次运行 GUID（每次冷启动重置）

    private const string EndpointPrefKey = "analytics_endpoint";
    private const string DeviceIdPrefKey = "analytics_device_id";
    private const string StreamingAssetFile = "analytics_endpoint.json";

    /// <summary>当前生效的 endpoint；空字符串 = 纯本地模式（不上报）。</summary>
    public static string Endpoint
    {
        get { EnsureLoaded(); return _endpoint ?? ""; }
    }

    /// <summary>是否处于远程上报模式。</summary>
    public static bool IsRemoteEnabled
    {
        get { return !string.IsNullOrEmpty(Endpoint); }
    }

    /// <summary>设备匿名 GUID（首次运行生成, 持久化; 服务端做设备聚合用）。</summary>
    public static string DeviceId
    {
        get
        {
            EnsureLoaded();
            return _deviceId;
        }
    }

    /// <summary>本次运行会话 GUID（每次冷启动重置, 服务端做 session 切分用）。</summary>
    public static string SessionId
    {
        get
        {
            EnsureLoaded();
            return _sessionId;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        _deviceId = PlayerPrefs.GetString(DeviceIdPrefKey, "");
        if (string.IsNullOrEmpty(_deviceId))
        {
            _deviceId = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(DeviceIdPrefKey, _deviceId);
            PlayerPrefs.Save();
        }

        _sessionId = Guid.NewGuid().ToString("N");

        // 优先级 2: PlayerPrefs（运行时 API 的落盘形态 / 调试覆盖）
        string pref = PlayerPrefs.GetString(EndpointPrefKey, "");
        if (!string.IsNullOrEmpty(pref))
        {
            _endpoint = pref.Trim();
            return;
        }

        // 优先级 3: StreamingAssets 随包配置（渠道包差异化）
        string saPath = Path.Combine(Application.streamingAssetsPath, StreamingAssetFile);
        try
        {
            if (File.Exists(saPath))
            {
                string json = File.ReadAllText(saPath);
                string url = ExtractJsonString(json, "endpoint");
                bool enabled = ExtractJsonBool(json, "enabled", true);
                if (enabled && !string.IsNullOrEmpty(url))
                {
                    _endpoint = url.Trim();
                    return;
                }
            }
        }
        catch { /* 配置缺失/损坏 → 纯本地 */ }

        // 优先级 4: 无配置 → 纯本地模式
        _endpoint = "";
    }

    /// <summary>
    /// 设置/切换上报后端（热生效, 下一个 flush 周期即使用新地址）。
    /// 传 null 或空串 = 关闭远程上报（纯本地模式）。
    /// </summary>
    public static void SetEndpoint(string url)
    {
        _loaded = true;
        _endpoint = (url ?? "").Trim();
        PlayerPrefs.SetString(EndpointPrefKey, _endpoint);
        PlayerPrefs.Save();
        if (!string.IsNullOrEmpty(_endpoint))
        {
            AnalyticsSystem.NotifyEndpointChanged();   // 立即触发一次 flush, 把积压事件送出
        }
    }

    /// <summary>关闭远程上报（事件仍落本地 JSONL, 便于离线诊断）。</summary>
    public static void Disable()
    {
        SetEndpoint("");
    }

    /// <summary>极简 JSON 字符串字段提取（避免引入序列化库）。</summary>
    private static string ExtractJsonString(string json, string key)
    {
        if (string.IsNullOrEmpty(json)) return null;
        string token = "\"" + key + "\"";
        int idx = json.IndexOf(token, StringComparison.Ordinal);
        if (idx < 0) return null;
        int colon = json.IndexOf(':', idx + token.Length);
        if (colon < 0) return null;
        int open = json.IndexOf('"', colon + 1);
        if (open < 0) return null;
        var sb = new System.Text.StringBuilder();
        for (int i = open + 1; i < json.Length; i++)
        {
            char c = json[i];
            if (c == '\\' && i + 1 < json.Length) { sb.Append(json[i + 1]); i++; continue; }
            if (c == '"') break;
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool ExtractJsonBool(string json, string key, bool fallback)
    {
        if (string.IsNullOrEmpty(json)) return fallback;
        string token = "\"" + key + "\"";
        int idx = json.IndexOf(token, StringComparison.Ordinal);
        if (idx < 0) return fallback;
        int colon = json.IndexOf(':', idx + token.Length);
        if (colon < 0) return fallback;
        string rest = json.Substring(colon + 1, Math.Min(json.Length - colon - 1, 12)).TrimStart();
        if (rest.StartsWith("true", StringComparison.OrdinalIgnoreCase)) return true;
        if (rest.StartsWith("false", StringComparison.OrdinalIgnoreCase)) return false;
        return fallback;
    }
}
