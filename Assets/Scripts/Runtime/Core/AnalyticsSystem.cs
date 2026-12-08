using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;

public class AnalyticsSystem : SingletonBase<AnalyticsSystem>
{

    private string _logFilePath;
    private Queue<LogEntry> _logQueue = new Queue<LogEntry>();
    private bool _isProcessing = false;

    // ===== P0 双写层: JSONL 事件持久化 + 批量上报 =====
    private string _eventsFilePath;
    private float _flushTimer;
    private bool _flushing;
    private const float FlushInterval = 60f;      // 定时上报间隔
    private const int MaxBatchSize = 50;          // 单批最大事件条数
    private const string EventsFileName = "analytics_events.jsonl";
    // endpoint 配置统一走 AnalyticsEndpointConfig（同 key "analytics_endpoint", 兼容 PlayerPrefs 覆盖）

    [Serializable]
    public class LogEntry
    {
        public string timestamp;
        public LogLevel level;
        public string category;
        public string message;
        public string stackTrace;
        public string userInfo;
    }

    public enum LogLevel
    {
        Debug,
        Info,
        Warning,
        Error,
        Fatal
    }

    protected override void Awake()
    {
        base.Awake();
        Initialize();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (this == Instance)
        {
            Application.logMessageReceived -= OnLogMessageReceived;
            System.AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            ProcessLogQueue();
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (this == Instance)
        {
            Application.logMessageReceived -= OnLogMessageReceived;
            System.AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        }
    }

    private void Initialize()
    {
        _logFilePath = Path.Combine(Application.persistentDataPath, "game_logs.txt");
        _eventsFilePath = Path.Combine(Application.persistentDataPath, EventsFileName);

        Application.logMessageReceived += OnLogMessageReceived;
        System.AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        WriteLog(LogLevel.Info, "System", "AnalyticsSystem initialized", null);

        // ★ P0: 开机补传 — 上次崩溃/强杀遗留的 pending 事件
        StartCoroutine(FlushWhenReady());
    }

    private System.Collections.IEnumerator FlushWhenReady()
    {
        yield return null;   // 等一帧, 避免与场景加载竞争
        FlushUpload();
    }

    private void OnUnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        // ★ P0 埋点: unhandled crash — 进程可能终止, 依赖下次启动 FlushWhenReady 补传
        try
        {
            var ex = e.ExceptionObject as Exception;
            var dict = new Dictionary<string, object>
            {
                { "type", "unhandled" },
                { "msg", ex != null ? ex.Message : (e.ExceptionObject?.ToString() ?? "unknown") },
                { "scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name },
                { "terminating", e.IsTerminating }
            };
            if (Instance != null) Instance.WriteEventJson("crash", dict);
            else WriteEventJsonStatic("crash", dict);
        }
        catch { /* 崩溃处理内绝不抛二次异常 */ }
    }

    private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        LogLevel level = LogLevel.Debug;
        switch (type)
        {
            case LogType.Error: level = LogLevel.Error; break;
            case LogType.Warning: level = LogLevel.Warning; break;
            case LogType.Log: level = LogLevel.Info; break;
            case LogType.Assert: level = LogLevel.Error; break;
            case LogType.Exception: level = LogLevel.Fatal; break;
        }

        WriteLog(level, "Unity", condition, stackTrace);

        // ★ P0 埋点: unity_exception — 未捕获 Unity 异常 (LogType.Error 高频, 不上报避免打爆)
        if (type == LogType.Exception)
        {
            try
            {
                var dict = new Dictionary<string, object>
                {
                    { "type", "unity_exception" },
                    { "msg", condition != null ? condition.Substring(0, Math.Min(condition.Length, 256)) : "unknown" },
                    { "scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name }
                };
                if (Instance != null) Instance.WriteEventJson("crash", dict);
                else WriteEventJsonStatic("crash", dict);
            }
            catch { }
        }
    }

    public static void TrackEvent(string eventName, Dictionary<string, object> parameters = null)
    {
        // ★ P0 双写: JSONL 持久化（先于日志, Instance 未就绪时也用静态兜底, 启动早期事件不丢）
        if (Instance != null)
        {
            Instance.WriteEventJson(eventName, parameters);
        }
        else
        {
            WriteEventJsonStatic(eventName, parameters);
        }

        if (Instance == null) return;

        StringBuilder sb = new StringBuilder();
        sb.Append(eventName);

        if (parameters != null && parameters.Count > 0)
        {
            sb.Append(" {");
            foreach (var kvp in parameters)
            {
                sb.Append($"{kvp.Key}={kvp.Value}, ");
            }
            sb.Remove(sb.Length - 2, 2);
            sb.Append("}");
        }

        Instance.WriteLog(LogLevel.Info, "Event", sb.ToString(), null);
    }

    public static void TrackError(string errorMessage, string stackTrace = null)
    {
        if (Instance == null) return;
        Instance.WriteLog(LogLevel.Error, "Error", errorMessage, stackTrace);
    }

    public static void TrackException(Exception ex)
    {
        if (Instance == null || ex == null) return;
        
        string message = $"{ex.GetType().Name}: {ex.Message}";
        Instance.WriteLog(LogLevel.Fatal, "Exception", message, ex.StackTrace);
    }

    public static void TrackGameState(string state, Dictionary<string, object> data = null)
    {
        if (Instance == null) return;
        
        StringBuilder sb = new StringBuilder();
        sb.Append($"State: {state}");
        
        if (data != null && data.Count > 0)
        {
            sb.Append(" | ");
            foreach (var kvp in data)
            {
                sb.Append($"{kvp.Key}={kvp.Value}, ");
            }
            sb.Remove(sb.Length - 2, 2);
        }
        
        Instance.WriteLog(LogLevel.Info, "GameState", sb.ToString(), null);
    }

    // ==================== P0 双写层: JSONL 事件 + 批量上报 ====================

    private void WriteEventJson(string eventName, Dictionary<string, object> parameters)
    {
        if (string.IsNullOrEmpty(_eventsFilePath)) return;
        try
        {
            File.AppendAllText(_eventsFilePath, BuildEventLine(eventName, parameters) + "\n", Encoding.UTF8);
        }
        catch { /* 埋点绝不影响游戏 */ }
    }

    private static void WriteEventJsonStatic(string eventName, Dictionary<string, object> parameters)
    {
        try
        {
            string path = Path.Combine(Application.persistentDataPath, EventsFileName);
            File.AppendAllText(path, BuildEventLine(eventName, parameters) + "\n", Encoding.UTF8);
        }
        catch { }
    }

    private static string BuildEventLine(string eventName, Dictionary<string, object> parameters)
    {
        var sb = new StringBuilder(160);
        sb.Append("{\"t\":\"").Append(DateTime.UtcNow.ToString("o")).Append('"');
        sb.Append(",\"e\":\"").Append(JsonEscape(eventName)).Append('"');
        if (parameters != null)
        {
            foreach (var kvp in parameters)
            {
                sb.Append(",\"").Append(JsonEscape(kvp.Key)).Append("\":");
                AppendJsonValue(sb, kvp.Value);
            }
        }
        sb.Append('}');
        return sb.ToString();
    }

    private static void AppendJsonValue(StringBuilder sb, object v)
    {
        if (v == null) { sb.Append("null"); return; }
        switch (v)
        {
            case bool b: sb.Append(b ? "true" : "false"); break;
            case int i: sb.Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture)); break;
            case long l: sb.Append(l.ToString(System.Globalization.CultureInfo.InvariantCulture)); break;
            case float f: sb.Append(f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); break;
            case double d: sb.Append(d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); break;
            default: sb.Append('"').Append(JsonEscape(v.ToString())).Append('"'); break;
        }
    }

    private static string JsonEscape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length + 8);
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    /// <summary>配置热切换后立即触发一次 flush（AnalyticsEndpointConfig.SetEndpoint 回调）。</summary>
    public static void NotifyEndpointChanged()
    {
        if (Instance != null) Instance.FlushUpload();
    }

    /// <summary>批量上报: 读取 pending JSONL → 信封包装 → POST → 成功后清空已发送部分。失败保留文件, 下次 flush 重试。</summary>
    private void FlushUpload()
    {
        if (_flushing) return;
        if (!AnalyticsEndpointConfig.IsRemoteEnabled) return;   // 纯本地模式: 事件只落 JSONL 不上传

        try
        {
            if (!File.Exists(_eventsFilePath)) return;
            string[] all = File.ReadAllLines(_eventsFilePath, Encoding.UTF8);
            var valid = all.Where(l => !string.IsNullOrEmpty(l)).ToArray();
            if (valid.Length == 0) return;

            int n = Math.Min(valid.Length, MaxBatchSize);
            string[] batch = valid.Take(n).ToArray();
            string[] remaining = valid.Skip(n).ToArray();

            string endpoint = AnalyticsEndpointConfig.Endpoint;
            string envelope = BuildEnvelope(batch);

            _flushing = true;
            StartCoroutine(PostBatchCo(endpoint, envelope, remaining));
        }
        catch { _flushing = false; }
    }

    /// <summary>事件信封: 公共字段（设备/会话/版本）+ 事件数组 — 服务端聚合的主键来源。</summary>
    private static string BuildEnvelope(string[] events)
    {
        var sb = new StringBuilder(256 + events.Length * 96);
        sb.Append("{\"device_id\":\"").Append(AnalyticsEndpointConfig.DeviceId).Append('"');
        sb.Append(",\"session_id\":\"").Append(AnalyticsEndpointConfig.SessionId).Append('"');
        sb.Append(",\"app_ver\":\"").Append(Application.version).Append('"');
        sb.Append(",\"platform\":\"").Append(Application.platform).Append('"');
        sb.Append(",\"sent_at\":\"").Append(DateTime.UtcNow.ToString("o")).Append('"');
        sb.Append(",\"events\":[");
        for (int i = 0; i < events.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(events[i]);   // 每行已是完整 JSON 对象
        }
        sb.Append("]}");
        return sb.ToString();
    }

    private System.Collections.IEnumerator PostBatchCo(string endpoint, string body, string[] remaining)
    {
        bool ok = false;
        using (var req = new UnityEngine.Networking.UnityWebRequest(endpoint, "POST"))
        {
            req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;
            yield return req.SendWebRequest();
#if UNITY_2020_1_OR_NEWER
            ok = req.result == UnityEngine.Networking.UnityWebRequest.Result.Success;
#else
            ok = !req.isNetworkError && !req.isHttpError;
#endif
        }
        _flushing = false;

        if (ok)
        {
            try
            {
                // 原子清空已发送部分: 写 tmp + Replace
                string tmp = _eventsFilePath + ".tmp";
                File.WriteAllText(tmp, remaining.Length > 0 ? string.Join("\n", remaining) + "\n" : "", Encoding.UTF8);
                if (File.Exists(_eventsFilePath)) File.Delete(_eventsFilePath);
                File.Move(tmp, _eventsFilePath);
            }
            catch { }
        }
        // 失败: pending 文件原样保留, 下次 flush 重试
    }

    private void WriteLog(LogLevel level, string category, string message, string stackTrace)
    {
        var entry = new LogEntry
        {
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
            level = level,
            category = category,
            message = message,
            stackTrace = stackTrace,
            userInfo = GetUserInfo()
        };
        
        _logQueue.Enqueue(entry);
        
        if (!_isProcessing)
        {
            ProcessLogQueue();
        }
    }

    private string GetUserInfo()
    {
        try
        {
            var player = GameManager.Instance?.Player;
            if (player != null)
            {
                return $"Class={player.selectedClass}, Floor={GameManager.Instance.CurrentFloor}, HP={player.hp}/{player.maxHp}";
            }
        }
        catch { }
        
        return "Unknown";
    }

    private void ProcessLogQueue()
    {
        _isProcessing = true;
        
        try
        {
            using (var writer = new StreamWriter(_logFilePath, true, Encoding.UTF8))
            {
                while (_logQueue.Count > 0)
                {
                    var entry = _logQueue.Dequeue();
                    string line = $"[{entry.timestamp}] [{entry.level}] [{entry.category}] {entry.message} | User:{entry.userInfo}";
                    writer.WriteLine(line);
                    
                    if (!string.IsNullOrEmpty(entry.stackTrace))
                    {
                        writer.WriteLine($"Stack Trace: {entry.stackTrace}");
                    }
                }
            }
        }
        catch (Exception e)
        {
            LogHelper.Error($"Failed to write log: {e.Message}");
        }
        
        _isProcessing = false;
        
        TrimLogFile();
    }

    private void TrimLogFile()
    {
        try
        {
            FileInfo fileInfo = new FileInfo(_logFilePath);
            if (fileInfo.Exists && fileInfo.Length > 10 * 1024 * 1024)
            {
                string backupPath = _logFilePath + ".bak";
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }
                File.Move(_logFilePath, backupPath);
            }
        }
        catch { }
    }

    public static string GetLogFilePath()
    {
        return Instance?._logFilePath ?? string.Empty;
    }

    public static List<LogEntry> GetRecentLogs(int count = 100)
    {
        if (Instance == null) return new List<LogEntry>();
        
        List<LogEntry> logs = new List<LogEntry>();
        
        try
        {
            if (File.Exists(Instance._logFilePath))
            {
                var lines = File.ReadAllLines(Instance._logFilePath, Encoding.UTF8);
                for (int i = Math.Max(0, lines.Length - count * 2); i < lines.Length; i += 2)
                {
                    if (i < lines.Length)
                    {
                        var line = lines[i];
                        if (!string.IsNullOrEmpty(line))
                        {
                            logs.Add(ParseLogLine(line));
                        }
                    }
                }
            }
        }
        catch { }
        
        return logs;
    }

    private static LogEntry ParseLogLine(string line)
    {
        try
        {
            int idx1 = line.IndexOf('[');
            int idx2 = line.IndexOf(']', idx1);
            string timestamp = line.Substring(idx1 + 1, idx2 - idx1 - 1);
            
            idx1 = line.IndexOf('[', idx2 + 1);
            idx2 = line.IndexOf(']', idx1);
            string levelStr = line.Substring(idx1 + 1, idx2 - idx1 - 1);
            
            idx1 = line.IndexOf('[', idx2 + 1);
            idx2 = line.IndexOf(']', idx1);
            string category = line.Substring(idx1 + 1, idx2 - idx1 - 1);
            
            string message = line.Substring(idx2 + 2);
            
            return new LogEntry
            {
                timestamp = timestamp,
                level = (LogLevel)Enum.Parse(typeof(LogLevel), levelStr),
                category = category,
                message = message
            };
        }
        catch
        {
            return new LogEntry { message = line };
        }
    }

    private void Update()
    {
        // ★ P0: 定时批量上报（60s 兜底——ColorOS 强杀等场景 OnApplicationFocus 不触发）
        _flushTimer += Time.deltaTime;
        if (_flushTimer >= FlushInterval)
        {
            _flushTimer = 0f;
            FlushUpload();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // ★ P0: 退后台立即上报（单局时长波动大, 这是最高价值的 flush 时机）
        if (!hasFocus) FlushUpload();
    }

    protected override void OnApplicationQuit()
    {
        base.OnApplicationQuit();
        ProcessLogQueue();
        FlushUpload();
        WriteLog(LogLevel.Info, "System", "Application quit", null);
    }
}

public static class Analytics
{
    public static void Track(string eventName, params (string, object)[] parameters)
    {
        var dict = parameters.ToDictionary(p => p.Item1, p => p.Item2);
        AnalyticsSystem.TrackEvent(eventName, dict);
    }

    public static void Error(string message, string stackTrace = null)
    {
        AnalyticsSystem.TrackError(message, stackTrace);
    }

    public static void Exception(Exception ex)
    {
        AnalyticsSystem.TrackException(ex);
    }

    public static void GameState(string state, params (string, object)[] data)
    {
        var dict = data.ToDictionary(p => p.Item1, p => p.Item2);
        AnalyticsSystem.TrackGameState(state, dict);
    }
}