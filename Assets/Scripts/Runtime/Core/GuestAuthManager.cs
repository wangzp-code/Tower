using UnityEngine;
using System;
using System.IO;

public class GuestAuthManager : SingletonBase<GuestAuthManager>
{

    [Serializable]
    public class GuestProfile
    {
        public string guestId;
        public string nickname;
        public int loginCount;
        public string firstLoginTime;
        public string lastLoginTime;
    }

    public GuestProfile Profile { get; private set; }
    public bool IsLoggedIn => Profile != null;

    protected override void Awake()
    {
        base.Awake();
        TryAutoLogin();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }

    void TryAutoLogin()
    {
        string path = GetProfilePath();
        if (File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                Profile = JsonUtility.FromJson<GuestProfile>(json);
                Profile.loginCount++;
                Profile.lastLoginTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                SaveProfile();
            }
            catch
            {
                Profile = null;
            }
        }
    }

    public const int MAX_NICKNAME_BYTES = 24;

    public void GuestLogin(string customNickname = null)
    {
        int id = UnityEngine.Random.Range(100000, 999999);
        string nick = string.IsNullOrEmpty(customNickname) ? $"寄生体{id}" : TruncateByBytes(customNickname.Trim(), MAX_NICKNAME_BYTES);
        Profile = new GuestProfile
        {
            guestId = id.ToString(),
            nickname = nick,
            loginCount = 1,
            firstLoginTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            lastLoginTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };
        SaveProfile();
    }

    public void UpdateNickname(string newNick)
    {
        if (Profile == null) return;
        Profile.nickname = TruncateByBytes(newNick.Trim(), MAX_NICKNAME_BYTES);
        SaveProfile();
    }

    static string TruncateByBytes(string s, int maxBytes)
    {
        if (string.IsNullOrEmpty(s)) return s;
        int bytes = 0;
        for (int i = 0; i < s.Length; i++)
        {
            bytes += s[i] > 127 ? 3 : 1;
            if (bytes > maxBytes) return s.Substring(0, i);
        }
        return s;
    }

    public void Logout()
    {
        LogHelper.Debug($"[GuestAuthManager.Logout] 开始注销, persistentDataPath={Application.persistentDataPath}");
        Profile = null;

        // 0. 先取消自动存档 — AutoSaveCoroutine yield 一帧后才写盘,
        //    若不清掉, 注销后下一帧会把旧的 PlayerData 重新写回 save_0.json
        SaveSystem.Instance?.CancelPendingAutoSave();

        // 0.5 清空内存中的锚点 (AnchorSystem.OnNewGame 从未被调用,
        //     否则注销后下次激活锚点会把旧锚点写回 anchors.json)
        AnchorSystem.Instance?.ClearAllAnchors();

        // 1. 删存档目录 — Directory.Delete 可能因 AtomicWrite 文件句柄未释放抛 IOException,
        //    这里加 3 次重试 + 兜底"覆盖成空壳" (让 GetSaveInfo 返回 null)
        string dir = Path.Combine(Application.persistentDataPath, "Saves");
        bool dirGone = false;

        // 1a. 主路径: 删整个目录, 重试 3 次
        for (int retry = 0; retry < 3 && !dirGone; retry++)
        {
            if (!Directory.Exists(dir)) { dirGone = true; break; }
            try
            {
                Directory.Delete(dir, true);
                dirGone = !Directory.Exists(dir);
                if (dirGone) LogHelper.Debug($"[GuestAuthManager.Logout] Saves 目录已删除 (retry={retry})");
            }
            catch (Exception e)
            {
                LogHelper.Warn($"[GuestAuthManager.Logout] Directory.Delete 失败(retry={retry}): {e.Message}");
                System.Threading.Thread.Sleep(50);  // 给文件句柄一点释放时间
            }
        }

        // 1b. 兜底: 目录删不掉 → 逐个强制清空文件内容, 让 GetSaveInfo 返回 null
        if (!dirGone && Directory.Exists(dir))
        {
            LogHelper.Warn("[GuestAuthManager.Logout] 目录删不掉, 改用强制覆盖清空");
            try
            {
                foreach (var f in Directory.GetFiles(dir))
                {
                    try
                    {
                        // 写一个 checksum=0 的空 JSON — GetSaveInfo 读到后 player=null / currentFloor=0 → hasSave=false
                        File.WriteAllText(f, "{\"checksum\":0}");
                    }
                    catch (Exception ex) { LogHelper.Warn($"[GuestAuthManager.Logout] 覆盖 {Path.GetFileName(f)} 失败: {ex.Message}"); }
                }
                // 覆盖后再试删一次
                try { Directory.Delete(dir, true); dirGone = !Directory.Exists(dir); } catch { }
            }
            catch (Exception e) { LogHelper.Warn($"[GuestAuthManager.Logout] 遍历文件失败: {e.Message}"); }
        }

        // 1c. 最后验证 — 如果 save_0.json 还存在, 打 Error 让 Unity 里一眼看到
        string save0 = Path.Combine(dir, "save_0.json");
        if (File.Exists(save0))
            LogHelper.Warn("[GuestAuthManager.Logout] save_0.json 仍然存在! 可能被其他进程锁定");
        else
            LogHelper.Debug("[GuestAuthManager.Logout] 验证: save_0.json 不存在 ✓");

        // ═══ 清理所有 PlayerPrefs — 新号必须是白纸一张 ═══

        // 1. 原有日常/存档类清理
        PlayerPrefs.DeleteKey("pt_daily_last_date");
        PlayerPrefs.DeleteKey("pt_daily_login_days");
        PlayerPrefs.DeleteKey("pt_daily_last_claim");
        PlayerPrefs.DeleteKey("pt_meta_echoes");
        PlayerPrefs.DeleteKey("pt_save_classic");
        PlayerPrefs.DeleteKey("pt_save_short");
        PlayerPrefs.DeleteKey("pt_save_expedition");
        PlayerPrefs.DeleteKey("pt_affinity");
        PlayerPrefs.DeleteKey("pt_achievements");
        PlayerPrefs.DeleteKey("pt_endings");
        PlayerPrefs.DeleteKey("PT_UID");
        PlayerPrefs.DeleteKey("PT_NICKNAME");

        // 2. 渐进解锁系统核心 — 注销后新号必须从零开始
        PlayerPrefs.DeleteKey("FirstRunComplete");
        PlayerPrefs.DeleteKey("pt_short_runs_total");
        PlayerPrefs.DeleteKey("pt_migration_v1");

        // 3. ModuleUnlockSystem 全部解锁状态（枚举遍历，避免漏键）
        foreach (Module m in Enum.GetValues(typeof(Module)))
            PlayerPrefs.DeleteKey("pt_unlock_" + m.ToString());

        // 4. MetaProgressSystem 渐进解锁 + 通关计数
        PlayerPrefs.DeleteKey("pt_feature_unlocked_v1");
        foreach (GameMode gm in Enum.GetValues(typeof(GameMode)))
            PlayerPrefs.DeleteKey("pt_mode_clears_" + gm.ToString());

        // 5. 新手引导完成状态 + 首次介绍/起源故事弹窗（key 按 mode / floor 动态生成，必须遍历清）
        PlayerPrefs.DeleteKey("tutorial_completed");
        foreach (GameMode gm in Enum.GetValues(typeof(GameMode)))
            PlayerPrefs.DeleteKey("IntroShown_" + gm.ToString());
        for (int floor = 1; floor <= 200; floor++)
            PlayerPrefs.DeleteKey("OriginStoryShown_" + floor);

        // 6. 祭坛/锚定等长期 meta 数据
        PlayerPrefs.DeleteKey("pt_altar_hp");
        PlayerPrefs.DeleteKey("pt_altar_atk");
        PlayerPrefs.DeleteKey("pt_altar_form_slot");
        PlayerPrefs.DeleteKey("pt_altar_evo_rate");

        // 7. 商店购买解锁的职业（按职业 id 动态存 key）
        string[] classIds = { "titan", "swarm", "ghost", "blood", "mech" };
        foreach (var classId in classIds)
            PlayerPrefs.DeleteKey("pt_class_" + classId + "_purchased");

        // 8. 个性化设置（头像选择）
        PlayerPrefs.DeleteKey("pt_selected_avatar_class");

        PlayerPrefs.Save();

        // ═══ 通知各管理器重置内存状态 ═══

        // ModuleUnlockSystem — 重置内存中的解锁状态（InitializeDefaultUnlocks 只留 MainMenu + ShortMode）
        if (ModuleUnlockSystem.Instance != null)
            ModuleUnlockSystem.Instance.ResetAllUnlocks();

        // MetaProgressSystem — 重置成就/结局/渐进解锁全部 meta
        if (MetaProgressSystem.Instance != null)
            MetaProgressSystem.Instance.ResetProgress();

        // TutorialManager — 重置新手引导进度
        if (TutorialManager.Instance != null)
            TutorialManager.Instance.ResetTutorialProgress();

        // 9. 清空内存中的运行状态 — 否则主菜单顶部栏会残留旧角色的能级/进化点
        //    (SyncMenuPlayerBar 会读 GameManager.Player.evolutionPoints)
        var gameManager = GameManager.Instance;
        if (gameManager != null)
        {
            gameManager.ExpeditionData = null;
            gameManager.CurrentMode = GameMode.Short;
            gameManager.CurrentFloor = 1;
            gameManager.CurrentStage = 1;
            gameManager.CreateNewPlayer();
        }

        // ═══ 最终兜底: 调 SaveSystem.ClearAllSaveData() 彻底清所有存档文件 ═══
        // Logout 上面的 Directory.Delete 可能因文件锁失败, 这里再清一次 .bak/.tmp/原子写残留
        SaveSystem.Instance?.ClearAllSaveData();
    }

    void SaveProfile()
    {
        if (Profile == null) return;
        string dir = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string json = JsonUtility.ToJson(Profile, true);
        File.WriteAllText(GetProfilePath(), json);
    }

    string GetProfilePath()
    {
        return Path.Combine(Application.persistentDataPath, "Saves", "guest_profile.json");
    }
}
