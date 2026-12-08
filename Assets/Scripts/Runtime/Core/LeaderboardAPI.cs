using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityWebRequest = UnityEngine.Networking.UnityWebRequest;
using System.Threading.Tasks;

public class LeaderboardAPI : SingletonBase<LeaderboardAPI>
{
    // ═══════════════════════════════════════════════════════════════════════
    // ★ TODO: 上线前必须替换这个占位域名!
    //   把下面两处 "https://YOUR-API-DOMAIN-HERE.com" 改成你的真实生产 API 地址
    //   Release 构建硬编码, 玩家不能再用 PlayerPrefs 改 baseUrl 指自己的假服务器
    //   Editor/Development 版仍允许 PlayerPrefs("PT_API_BASE") 覆盖方便开发调试
    // ═══════════════════════════════════════════════════════════════════════
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const string PROD_BASE = "https://YOUR-API-DOMAIN-HERE.com";
#else
    private const string PROD_BASE = "https://YOUR-API-DOMAIN-HERE.com";
#endif

    // ★ Salt — 客户端算 checksum 时加的盐, 防止玩家伪造 run
    private const string RUN_CHECKSUM_SALT = "PARA_ASSEMBLY_V1_RUN";

    protected override void Awake()
    {
        base.Awake();
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        // ★ Release 构建启动时检查 — 占位域名会让所有网络请求 404, 必须一眼看到
        if (PROD_BASE.Contains("YOUR-API-DOMAIN-HERE"))
        {
            Debug.LogError("╔══════════════════════════════════════════════════════════╗\n" +
                           "║  ★★★ 紧急警告 ★★★                                        ║\n" +
                           "║  LeaderboardAPI.PROD_BASE 还是占位域名!                    ║\n" +
                           "║  上线前必须替换成真实生产 API 地址, 否则所有排行榜/昵称     ║\n" +
                           "║  校验/Run 提交都会失败。                                   ║\n" +
                           "║  文件位置: Assets/Scripts/Runtime/Core/LeaderboardAPI.cs   ║\n" +
                           "╚══════════════════════════════════════════════════════════╝");
        }
#endif
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }

    private string GetBase()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var overrideBase = PlayerPrefs.GetString("PT_API_BASE", "");
        if (!string.IsNullOrEmpty(overrideBase)) return overrideBase.TrimEnd('/');
#endif
        return PROD_BASE;
    }

    /// <summary>
    /// 对 RunData 核心字段算一个简单 checksum — 后端可以重算比对,
    /// 防止玩家直接 curl 伪造 /api/v1/runs 请求污染榜单。
    /// 纯客户端 Salt 不是加密, 但足够挡住大多数普通篡改。
    /// </summary>
    private static uint ComputeRunChecksum(RunData run)
    {
        if (run == null) return 0;
        var sb = new StringBuilder(256);
        sb.Append(run.uid ?? "").Append('|')
          .Append(run.mode ?? "").Append('|')
          .Append(run.playerClass ?? "").Append('|')
          .Append(run.floor).Append('|')
          .Append(run.score).Append('|')
          .Append(run.seed ?? "").Append('|')
          .Append(run.version ?? "").Append('|')
          .Append(RUN_CHECKSUM_SALT);
        // 用纯 managed 的 FNV-1a hash (32 位) — 无外部依赖
        uint hash = 2166136261u;
        foreach (char c in sb.ToString())
        {
            hash ^= (byte)c;
            hash *= 16777619u;
        }
        return hash;
    }

    public async Task<LeaderboardResponse> FetchLeaderboard(string type, string period = null, string cls = null, int limit = 50)
    {
        string baseUrl = GetBase();
        if (string.IsNullOrEmpty(baseUrl))
            throw new Exception("No API base configured");

        string url = $"{baseUrl}/api/v1/leaderboard?type={type}&limit={limit}";
        if (!string.IsNullOrEmpty(period))
            url += $"&period={period}";
        if (!string.IsNullOrEmpty(cls))
            url += $"&class={cls}";

        using (var request = UnityWebRequest.Get(url))
        {
            request.timeout = 6;
            var operation = request.SendWebRequest();

            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"HTTP {request.responseCode}");

            string json = request.downloadHandler.text;
            try
            {
                return JsonUtility.FromJson<LeaderboardResponse>(json);
            }
            catch
            {
                var response = new LeaderboardResponse();
                try
                {
                    var wrapper = JsonUtility.FromJson<RowsWrapper>(json);
                    response.rows = wrapper.rows;
                }
                catch
                {
                    response.rows = JsonHelper.FromJsonArray<LeaderboardRow>(json);
                }
                return response;
            }
        }
    }

    [Serializable]
    class RowsWrapper
    {
        public List<LeaderboardRow> rows;
    }

    public async Task<PlayerLeaderboardData> FetchMyLeaderboard(string uid)
    {
        string baseUrl = GetBase();
        if (string.IsNullOrEmpty(baseUrl))
            throw new Exception("No API base configured");

        string url = $"{baseUrl}/api/v1/me?uid={UnityWebRequest.EscapeURL(uid)}";

        using (var request = UnityWebRequest.Get(url))
        {
            request.timeout = 6;
            var operation = request.SendWebRequest();

            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"HTTP {request.responseCode}");

            return JsonUtility.FromJson<PlayerLeaderboardData>(request.downloadHandler.text);
        }
    }

    public async Task<(bool ok, string reason)> CheckNickname(string name, string uid = null)
    {
        string baseUrl = GetBase();
        if (string.IsNullOrEmpty(baseUrl))
            return (false, "offline");

        string url = $"{baseUrl}/api/v1/nickname/check?name={UnityWebRequest.EscapeURL(name ?? "")}";
        if (!string.IsNullOrEmpty(uid))
            url += $"&uid={UnityWebRequest.EscapeURL(uid)}";

        using (var request = UnityWebRequest.Get(url))
        {
            request.timeout = 6;
            var operation = request.SendWebRequest();

            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                return (false, $"http {request.responseCode}");

            var response = JsonUtility.FromJson<NicknameCheckResponse>(request.downloadHandler.text);
            return (response.available, response.reason);
        }
    }

    public async Task<(bool ok, string nickname, string reason)> ClaimNickname(string uid, string name)
    {
        string baseUrl = GetBase();
        if (string.IsNullOrEmpty(baseUrl))
            return (false, "", "offline");

        string url = $"{baseUrl}/api/v1/nickname/claim";
        var body = JsonUtility.ToJson(new { uid = uid, nickname = name });

        using (var request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(body);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 6;

            var operation = request.SendWebRequest();
            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                return (false, "", $"http {request.responseCode}");

            var response = JsonUtility.FromJson<NicknameClaimResponse>(request.downloadHandler.text);
            if (request.responseCode == 200)
                return (true, response.nickname, "");
            return (false, "", response.error);
        }
    }

    public async Task SubmitRun(RunData run)
    {
        string baseUrl = GetBase();
        if (string.IsNullOrEmpty(baseUrl))
            throw new Exception("No API base configured");

        string url = $"{baseUrl}/api/v1/runs";
        string body = JsonUtility.ToJson(run);
        string checksum = ComputeRunChecksum(run).ToString("x8");

        using (var request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(body);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            // ★ 请求签名 header — 后端可重算比对, 防止 curl 直接伪造榜单
            request.SetRequestHeader("X-Run-Checksum", checksum);
            request.SetRequestHeader("X-Client-Version", run?.version ?? "0.0.0");
            request.timeout = 10;

            var operation = request.SendWebRequest();
            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"HTTP {request.responseCode}");
        }
    }

    public bool HasAPI()
    {
        return !string.IsNullOrEmpty(GetBase());
    }
}

[Serializable]
public class LeaderboardResponse
{
    public List<LeaderboardRow> rows;
}

[Serializable]
public class LeaderboardRow
{
    public int rank;
    public string rating;
    public int score;
    public int floor;
    public float duration;
    public string nickname;
    public string uid;
}

[Serializable]
public class PlayerLeaderboardData
{
    public string nickname;
    public List<PlayerBoardEntry> boards;
}

[Serializable]
public class PlayerBoardEntry
{
    public string type;
    public string sub;
    public int rank;
    public int total;
    public int percentile;
    public int bestScore;
    public float bestDur;
}

[Serializable]
public class NicknameCheckResponse
{
    public bool available;
    public string reason;
}

[Serializable]
public class NicknameClaimResponse
{
    public string nickname;
    public string error;
}

[Serializable]
public class RunData
{
    public string uid;
    public string nickname;
    public string mode;
    public string playerClass;
    public int floor;
    public int score;
    public float duration;
    public string rating;
    public int pollution;
    public int possessions;
    public int kills;
    public string seed;
    public string version;
}