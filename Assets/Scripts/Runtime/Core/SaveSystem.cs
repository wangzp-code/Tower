using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class SaveSystem : SingletonBase<SaveSystem>
{
    /// <summary>存档损坏事件 — 参数是 slotIndex（损坏的存档槽位）。UI 层可订阅提示用户。</summary>
    public event Action<int> OnSaveCorrupted;

    // ★ 存档损坏通知去重 — 同一损坏档会被 GetSaveInfo/LoadSaveData/Load 多个入口先后读到,
    //   每次都 Invoke 会让主菜单弹出多个相同提示; 同一 slot 10 秒内只通知一次
    readonly Dictionary<int, float> _corruptNotifyAt = new Dictionary<int, float>();
    void NotifySaveCorrupted(int slotIndex)
    {
        float now = Time.realtimeSinceStartup;
        if (_corruptNotifyAt.TryGetValue(slotIndex, out float last) && now - last < 10f) return;
        _corruptNotifyAt[slotIndex] = now;
        try { OnSaveCorrupted?.Invoke(slotIndex); } catch { }
    }

    private const string SAVE_FOLDER = "Saves";
    private const int MAX_SAVE_SLOTS = 3;
    public const int CURRENT_SAVE_VERSION = 1;

    #region Serializable Dictionary Helpers
    private static List<SerializableKVP_StringInt> DictToList(Dictionary<string, int> dict)
    {
        if (dict == null) return new List<SerializableKVP_StringInt>();
        var list = new List<SerializableKVP_StringInt>(dict.Count);
        foreach (var kvp in dict)
            list.Add(new SerializableKVP_StringInt { key = kvp.Key, value = kvp.Value });
        return list;
    }

    private static Dictionary<string, int> ListToDict(List<SerializableKVP_StringInt> list)
    {
        var dict = new Dictionary<string, int>();
        if (list == null) return dict;
        foreach (var kvp in list)
            dict[kvp.key] = kvp.value;
        return dict;
    }

    private static List<SerializableKVP_StringBool> DictBoolToList(Dictionary<string, bool> dict)
    {
        if (dict == null) return new List<SerializableKVP_StringBool>();
        var list = new List<SerializableKVP_StringBool>(dict.Count);
        foreach (var kvp in dict)
            list.Add(new SerializableKVP_StringBool { key = kvp.Key, value = kvp.Value });
        return list;
    }

    private static Dictionary<string, bool> ListToBoolDict(List<SerializableKVP_StringBool> list)
    {
        var dict = new Dictionary<string, bool>();
        if (list == null) return dict;
        foreach (var kvp in list)
            dict[kvp.key] = kvp.value;
        return dict;
    }
    #endregion

    #region Save Data Classes
    #endregion

    private float autoSaveInterval = 30f;
    private float lastAutoSaveTime;
    private bool _dirty;
    private Coroutine _autoSaveCoroutine;

    // ★ 存档 checksum 计算用 Salt — 和 LeaderboardAPI 分开避免互相复用
    private const string SAVE_CHECKSUM_SALT = "PARA_ASSEMBLY_V1_SAVE";
    private const string TUTORIAL_CHECKSUM_SALT = "PARA_ASSEMBLY_V1_TUTORIAL";

    /// <summary>
    /// tutorial.dat 是单行文本 — 格式: "True|a1b2c3d4" 或 "False|1234abcd"
    /// 旧档 (没有 | 分隔符) 没有 hash, Load 时跳过校验向后兼容。
    /// </summary>
    private static string ComputeTutorialHash(bool completed)
    {
        string payload = completed ? "True" : "False";
        var bytes = System.Text.Encoding.UTF8.GetBytes(payload + "|" + TUTORIAL_CHECKSUM_SALT);
        uint hash = 2166136261u;
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= 16777619u;
        }
        return hash.ToString("x8");
    }

    /// <summary>
    /// 对 SaveData 算一个简单 checksum — 先把 checksum 字段置 0 再序列化,
    /// 避免 checksum 自己参与计算导致恒等。
    /// 玩家改 JSON 任何字段都会导致 checksum 不匹配。
    /// 用 FNV-1a 32 位 (4294967295 hash 空间, 碰撞概率远低于简单 GetHashCode)。
    /// </summary>
    private static uint ComputeSaveChecksum(SaveData data)
    {
        if (data == null) return 0;
        // 临时清 checksum 再序列化 — checksum 本身不能参与 hash
        long orig = data.checksum;
        data.checksum = 0;
        string json = JsonUtility.ToJson(data);
        data.checksum = orig;

        var bytes = System.Text.Encoding.UTF8.GetBytes(json + "|" + SAVE_CHECKSUM_SALT);
        uint hash = 2166136261u;
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= 16777619u;
        }
        return hash;
    }

    /// <summary>
    /// 通用 checksum 计算 — 用于 AnchorSaveData / MetaProgressSaveData 等独立 JSON 文件。
    /// strategyAction 负责临时把目标对象的 checksum 字段清 0（避免 self-hash），
    /// 我们序列化后再恢复原始值。
    /// </summary>
    private static uint ComputeGenericChecksum<T>(T data, System.Func<T, long> getChecksum, System.Action<T, long> setChecksum)
    {
        if (data == null) return 0;
        long orig = getChecksum(data);
        setChecksum(data, 0);
        string json = JsonUtility.ToJson(data);
        setChecksum(data, orig);

        var bytes = System.Text.Encoding.UTF8.GetBytes(json + "|" + SAVE_CHECKSUM_SALT);
        uint hash = 2166136261u;
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= 16777619u;
        }
        return hash;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (_autoSaveCoroutine != null)
        {
            StopCoroutine(_autoSaveCoroutine);
            _autoSaveCoroutine = null;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (_autoSaveCoroutine != null)
        {
            StopCoroutine(_autoSaveCoroutine);
            _autoSaveCoroutine = null;
        }
    }

    #region Public Methods
    public void AutoSave()
    {
        Save(0);
    }

    /// <summary>
    /// Mark save data as dirty so the next auto-save cycle will persist it.
    /// </summary>
    public void MarkDirty()
    {
        _dirty = true;
    }

    /// <summary>
    /// 取消尚未落盘的自动存档。注销/清档前必须调用。
    /// AutoSaveCoroutine 会 yield 一帧后才写盘, 若不清掉, 注销后下一帧会把旧的
    /// PlayerData 重新写回 save_0.json, 导致"清档不干净"。
    /// </summary>
    public void CancelPendingAutoSave()
    {
        if (_autoSaveCoroutine != null)
        {
            StopCoroutine(_autoSaveCoroutine);
            _autoSaveCoroutine = null;
        }
        _dirty = false;
    }

    public bool Save(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MAX_SAVE_SLOTS)
        {

            return false;
        }

        try
        {
            var saveData = CreateSaveData();
            // ★ 存档完整性校验 — 把 checksum 写入 SaveData, 之后序列化它会跟其他字段一起落盘
            saveData.checksum = ComputeSaveChecksum(saveData);
            var json = JsonUtility.ToJson(saveData, true);
            var path = GetSavePath(slotIndex);

            EnsureSaveDirectory();
            AtomicWrite(path, json);

            _dirty = false;

            EventBus.Emit(EventTypes.GameSaved);
            return true;
        }
        catch (Exception e)
        {
            Analytics.Exception(e);
            return false;
        }
    }

    public bool Load(int slotIndex)
    {
        var path = GetSavePath(slotIndex);

        try
        {
            string json = SafeReadFile(path);
            if (json == null)
            {

                return false;
            }

            var saveData = JsonUtility.FromJson<SaveData>(json);
            // ★ 存档完整性校验 — checksum=0 是旧档 (向后兼容), 跳过验证
            if (saveData.checksum != 0)
            {
                uint actual = ComputeSaveChecksum(saveData);
                if ((uint)saveData.checksum != actual)
                {
                    LogHelper.Warn($"[SaveSystem.Load] slot {slotIndex} checksum mismatch (expected={saveData.checksum:X8}, actual={actual:X8}) — 存档被篡改, 拒绝加载");
                    NotifySaveCorrupted(slotIndex);
                    return false;
                }
            }
            saveData = MigrateSaveData(saveData);
            ApplySaveData(saveData);


            EventBus.Emit(EventTypes.GameLoaded);
            return true;
        }
        catch (Exception e)
        {
            Analytics.Exception(e);
            return false;
        }
    }

    // Returns save data for the specified slot
    public SaveData GetSaveInfo(int slotIndex)
    {
        var path = GetSavePath(slotIndex);

        try
        {
            string json = SafeReadFile(path);
            if (json == null) return null;
            var data = JsonUtility.FromJson<SaveData>(json);
            // ★ 存档完整性校验
            if (data.checksum != 0)
            {
                uint actual = ComputeSaveChecksum(data);
                if ((uint)data.checksum != actual)
                {
                    LogHelper.Warn($"[SaveSystem.GetSaveInfo] slot {slotIndex} checksum mismatch — 存档被篡改");
                    NotifySaveCorrupted(slotIndex);
                    return null;
                }
            }
            return data;
        }
        catch (Exception ex)
        {
            // 存档文件损坏 / JSON 反序列化失败 — 上报 Analytics + 通知 UI 层
            LogHelper.Warn($"[SaveSystem.GetSaveInfo] slot {slotIndex} corrupted: {ex.Message}");
            Analytics.Exception(ex);
            NotifySaveCorrupted(slotIndex);
            return null;
        }
    }

    public bool HasSave(int slotIndex)
    {
        var path = GetSavePath(slotIndex);
        return File.Exists(path);
    }

    public SaveData LoadSaveData(int slotIndex)
    {
        var path = GetSavePath(slotIndex);
        try
        {
            string json = SafeReadFile(path);
            if (json == null) return null;
            var data = JsonUtility.FromJson<SaveData>(json);
            // ★ 存档完整性校验
            if (data.checksum != 0)
            {
                uint actual = ComputeSaveChecksum(data);
                if ((uint)data.checksum != actual)
                {
                    LogHelper.Warn($"[SaveSystem.LoadSaveData] slot {slotIndex} checksum mismatch — 存档被篡改");
                    NotifySaveCorrupted(slotIndex);
                    return null;
                }
            }
            return MigrateSaveData(data);
        }
        catch (Exception ex)
        {
            // 同上 — 存档损坏
            LogHelper.Warn($"[SaveSystem.LoadSaveData] slot {slotIndex} corrupted: {ex.Message}");
            Analytics.Exception(ex);
            NotifySaveCorrupted(slotIndex);
            return null;
        }
    }

    public bool DeleteSave(int slotIndex)
    {
        var path = GetSavePath(slotIndex);
        bool deleted = false;
        if (File.Exists(path))
        {
            File.Delete(path);
            deleted = true;
        }
        string bakPath = path + ".bak";
        if (File.Exists(bakPath))
        {
            File.Delete(bakPath);
        }
        return deleted;
    }

    /// <summary>
    /// 彻底清空所有存档相关数据 — 注销账号专用。
    /// 与 GuestAuthManager.Logout 里的 Directory.Delete 双重保险:
    ///   1. 停自动存档协程 + 清脏标记
    ///   2. 遍历 Saves 目录删所有文件 (.json/.bak/.tmp/.dat)
    ///   3. 验证 save_0.json 和 .bak 真的不存在
    /// </summary>
    public void ClearAllSaveData()
    {
        // 停自动存档
        CancelPendingAutoSave();

        try
        {
            string dir = Path.Combine(Application.persistentDataPath, SAVE_FOLDER);
            if (!Directory.Exists(dir))
            {
                LogHelper.Debug("[SaveSystem.ClearAll] Saves 目录不存在, 无需清理");
                return;
            }

            // 1. 先删所有文件 (包括 .bak / .tmp / .json / .dat)
            int fileCount = 0;
            foreach (var f in Directory.GetFiles(dir))
            {
                try
                {
                    File.Delete(f);
                    fileCount++;
                }
                catch (Exception ex)
                {
                    LogHelper.Warn($"[SaveSystem.ClearAll] 删文件失败 {Path.GetFileName(f)}: {ex.Message}");
                    // 写空壳兜底 — 让 SafeReadFile 读到 checksum=0 或 JSON 解析失败
                    try { File.WriteAllText(f, "{\"checksum\":0}"); } catch { }
                }
            }
            LogHelper.Debug($"[SaveSystem.ClearAll] 已删 {fileCount} 个文件");

            // 2. 删整个目录
            try
            {
                Directory.Delete(dir, true);
                LogHelper.Debug("[SaveSystem.ClearAll] Saves 目录已删除 ✓");
            }
            catch (Exception ex)
            {
                LogHelper.Warn($"[SaveSystem.ClearAll] Directory.Delete 失败: {ex.Message} — 已清空文件内容兜底");
            }

            // 3. 终极验证
            string save0 = GetSavePath(0);
            string save0bak = save0 + ".bak";
            if (File.Exists(save0) || File.Exists(save0bak))
            {
                LogHelper.Warn("[SaveSystem.ClearAll] ⚠ save_0.json 或 .bak 仍然存在! 强制删除");
                try { File.Delete(save0); } catch { }
                try { File.Delete(save0bak); } catch { }
            }
            LogHelper.Debug($"[SaveSystem.ClearAll] 验证: save_0.json={File.Exists(save0)}, .bak={File.Exists(save0bak)}");
        }
        catch (Exception ex)
        {
            LogHelper.Warn($"[SaveSystem.ClearAll] 异常: {ex.Message}");
        }
    }
    #endregion

    #region Achievement Save Methods
    public void SaveAchievements(Dictionary<string, bool> unlocked, Dictionary<string, int> progress)
    {
        try
        {
            var path = GetAchievementPath();
            EnsureSaveDirectory();

            var data = new AchievementSaveData
            {
                unlockedAchievements = new List<string>(unlocked.Keys).ToArray(),
                achievementProgress = new int[0]
            };

            // ★ 完整性校验
            data.checksum = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);
            AtomicWrite(path, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {

        }
    }

    public void LoadAchievements(out Dictionary<string, bool> unlocked, out Dictionary<string, int> progress)
    {
        unlocked = new Dictionary<string, bool>();
        progress = new Dictionary<string, int>();

        var path = GetAchievementPath();
        string json = SafeReadFile(path);
        if (json == null) return;

        try
        {
            var data = JsonUtility.FromJson<AchievementSaveData>(json);

            // ★ 完整性校验 — checksum=0 是旧档跳过
            if (data.checksum != 0)
            {
                uint actual = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);
                if ((uint)data.checksum != actual)
                {
                    LogHelper.Warn("[LoadAchievements] checksum mismatch — achievements.json 被篡改, 忽略");
                    return;
                }
            }

            foreach (string id in data.unlockedAchievements)
            {
                unlocked[id] = true;
            }
        }
        catch (Exception e)
        {

        }
    }

    public void SaveTutorialCompleted(bool completed)
    {
        try
        {
            var path = GetTutorialPath();
            EnsureSaveDirectory();
            // ★ 完整性校验 — 单行文本拼 hash, 玩家改文件后 hash 不匹配
            AtomicWrite(path, completed.ToString() + "|" + ComputeTutorialHash(completed));
        }
        catch (Exception e)
        {

        }
    }

    public bool LoadTutorialCompleted()
    {
        var path = GetTutorialPath();
        string content = SafeReadFile(path);
        if (content == null) return false;

        try
        {
            // ★ 完整性校验 — 旧档没有 "|" 分隔符时跳过
            int sepIdx = content.IndexOf('|');
            if (sepIdx < 0)
            {
                // 旧档无 hash, 直接解析兼容
                return bool.Parse(content);
            }

            string boolStr = content.Substring(0, sepIdx);
            string hash = content.Substring(sepIdx + 1);
            if (ComputeTutorialHash(bool.Parse(boolStr)) != hash)
            {
                LogHelper.Warn("[LoadTutorialCompleted] hash mismatch — tutorial.dat 被篡改, 重置为未完成");
                return false;
            }
            return bool.Parse(boolStr);
        }
        catch
        {
            return false;
        }
    }

    private string GetAchievementPath()
    {
        return Path.Combine(Application.persistentDataPath, SAVE_FOLDER, "achievements.json");
    }

    private string GetTutorialPath()
    {
        return Path.Combine(Application.persistentDataPath, SAVE_FOLDER, "tutorial.dat");
    }

    private string GetAnchorPath()
    {
        return Path.Combine(Application.persistentDataPath, SAVE_FOLDER, "anchors.json");
    }

    private string GetMetaProgressPath()
    {
        return Path.Combine(Application.persistentDataPath, SAVE_FOLDER, "meta_progress.json");
    }
    #endregion

    #region Anchor Save Methods
    public void SaveAnchorData(List<AnchorSystem.AnchorData> anchors)
    {
        try
        {
            var path = GetAnchorPath();
            EnsureSaveDirectory();

            var data = new AnchorSaveData
            {
                floors = anchors.Select(a => a.floor).ToArray(),
                activated = anchors.Select(a => a.activated).ToArray(),
                used = anchors.Select(a => a.used).ToArray()
            };

            // ★ 完整性校验 — 跟 SaveData 同 Salt, 但 checksum 字段独立算
            data.checksum = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);

            AtomicWrite(path, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {

        }
    }

    public List<AnchorSystem.AnchorData> LoadAnchorData()
    {
        var path = GetAnchorPath();
        string json = SafeReadFile(path);
        if (json == null) return null;

        try
        {
            var data = JsonUtility.FromJson<AnchorSaveData>(json);

            // ★ 完整性校验 — checksum=0 是旧档 (向后兼容), 跳过
            if (data.checksum != 0)
            {
                uint actual = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);
                if ((uint)data.checksum != actual)
                {
                    LogHelper.Warn("[LoadAnchorData] checksum mismatch — anchors.json 被篡改, 忽略");
                    return null;
                }
            }

            // ★ 长度一致性保护 — 玩家改 JSON 可能搞坏数组长度
            int len = data.floors.Length;
            if (data.activated.Length != len || data.used.Length != len)
            {
                LogHelper.Warn("[LoadAnchorData] anchor arrays length mismatch — 数据损坏");
                return null;
            }

            var anchors = new List<AnchorSystem.AnchorData>();
            for (int i = 0; i < len; i++)
            {
                anchors.Add(new AnchorSystem.AnchorData
                {
                    floor = data.floors[i],
                    activated = data.activated[i],
                    used = data.used[i]
                });
            }
            return anchors;
        }
        catch (Exception e)
        {

            return null;
        }
    }
    #endregion

    #region MetaProgress Save Methods
    public bool SaveMetaProgress(MetaProgressSystem.MetaData metaData)
    {
        try
        {
            var path = GetMetaProgressPath();
            EnsureSaveDirectory();

            var data = new MetaProgressSaveData
            {
                totalGamesPlayed = metaData.totalGamesPlayed,
                totalFloorsCleared = metaData.totalFloorsCleared,
                totalKills = metaData.totalKills,
                totalEvoPointsEarned = metaData.totalEvoPointsEarned,
                maxFloorReached = metaData.maxFloorReached,
                maxPollution = metaData.maxPollution,
                deaths = metaData.deaths,
                possessions = metaData.possessions,
                achievementsUnlocked = metaData.achievementsUnlocked,
                endingsAchieved = metaData.endingsAchieved.ToArray(),
                traitsUnlocked = metaData.traitsUnlocked.ToArray(),
                monstersEncountered = metaData.monstersEncountered.ToArray(),
                currentRun = metaData.currentRun,
                noDeathRuns = metaData.noDeathRuns,
                perfectRuns = metaData.perfectRuns,
                classLevelKeys = metaData.classLevel.Keys.ToArray(),
                classLevelValues = metaData.classLevel.Values.ToArray(),
                formBondKeys = metaData.formBond.Keys.ToArray(),
                formBondValues = metaData.formBond.Values.ToArray(),
                newGamePlus = metaData.newGamePlus,
                ngpLevel = metaData.ngpLevel,
                maxExpeditionStage = metaData.maxExpeditionStage,
                expeditionFullClears = metaData.expeditionFullClears
            };

            // ★ 完整性校验 — 先算 checksum 再序列化, 防止 meta_progress.json 被玩家改
            data.checksum = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);
            AtomicWrite(path, JsonUtility.ToJson(data, true));
            return true;
        }
        catch (Exception ex)
        {
            LogHelper.Warn($"[SaveMetaProgress] Save failed: {ex.Message}");
            return false;
        }
    }

    public MetaProgressSystem.MetaData? LoadMetaProgress()
    {
        var path = GetMetaProgressPath();
        string json = SafeReadFile(path);
        if (json == null) return null;

        try
        {
            var data = JsonUtility.FromJson<MetaProgressSaveData>(json);

            // ★ 完整性校验 — checksum=0 是旧档 (向后兼容), 跳过
            if (data.checksum != 0)
            {
                uint actual = ComputeGenericChecksum(data, d => d.checksum, (d, v) => d.checksum = v);
                if ((uint)data.checksum != actual)
                {
                    LogHelper.Warn("[LoadMetaProgress] checksum mismatch — meta_progress.json 被篡改, 忽略");
                    return null;
                }
            }

            // ★ 基本 sanity check — 玩家改 JSON 可能写成负数或极端大值
            if (data.totalGamesPlayed < 0 || data.totalGamesPlayed > 99999) data.totalGamesPlayed = 0;
            if (data.maxFloorReached < 0 || data.maxFloorReached > 9999) data.maxFloorReached = 0;

            var metaData = new MetaProgressSystem.MetaData
            {
                totalGamesPlayed = data.totalGamesPlayed,
                totalFloorsCleared = data.totalFloorsCleared,
                totalKills = data.totalKills,
                totalEvoPointsEarned = data.totalEvoPointsEarned,
                maxFloorReached = data.maxFloorReached,
                maxPollution = data.maxPollution,
                deaths = data.deaths,
                possessions = data.possessions,
                achievementsUnlocked = data.achievementsUnlocked,
                endingsAchieved = new List<string>(data.endingsAchieved ?? new string[0]),
                traitsUnlocked = new List<string>(data.traitsUnlocked ?? new string[0]),
                monstersEncountered = new List<string>(data.monstersEncountered ?? new string[0]),
                currentRun = data.currentRun,
                noDeathRuns = data.noDeathRuns,
                perfectRuns = data.perfectRuns,
                classLevel = new Dictionary<string, int>(),
                formBond = new Dictionary<string, int>(),
                newGamePlus = data.newGamePlus,
                ngpLevel = data.ngpLevel,
                maxExpeditionStage = data.maxExpeditionStage,
                expeditionFullClears = data.expeditionFullClears
            };

            if (data.classLevelKeys != null && data.classLevelValues != null)
            {
                for (int i = 0; i < data.classLevelKeys.Length && i < data.classLevelValues.Length; i++)
                {
                    metaData.classLevel[data.classLevelKeys[i]] = data.classLevelValues[i];
                }
            }

            if (data.formBondKeys != null && data.formBondValues != null)
            {
                for (int i = 0; i < data.formBondKeys.Length && i < data.formBondValues.Length; i++)
                {
                    metaData.formBond[data.formBondKeys[i]] = data.formBondValues[i];
                }
            }

            return metaData;
        }
        catch (Exception ex)
        {
            LogHelper.Warn($"[LoadMetaProgress] JSON parse failed: {ex.Message}");
            return null;
        }
    }
    #endregion

    #region Private Methods - Save/Load Core

    private SaveData CreateSaveData()
    {
        var gm = GameManager.Instance;
        var p = gm.Player;

        return new SaveData
        {
            version = CURRENT_SAVE_VERSION,
            saveTimeStr = DateTime.Now.ToString("o"),
            gameMode = gm.CurrentMode.ToString(),
            currentFloor = gm.CurrentFloor,
            currentStage = gm.CurrentStage,
            challengeModId = CompleteGameSystem.Instance?.ActiveChallengeModifier?.id,
            expeditionData = gm.ExpeditionData != null ? new ExpeditionRunDataSave
            {
                currentStage = gm.ExpeditionData.currentStage,
                chosenBuffs = gm.ExpeditionData.chosenBuffs?.ToArray() ?? new string[0],
                permAtkBonus = gm.ExpeditionData.permAtkBonus,
                permDefBonus = gm.ExpeditionData.permDefBonus,
                permMaxHpBonus = gm.ExpeditionData.permMaxHpBonus,
                permRegenBonus = gm.ExpeditionData.permRegenBonus,
                startEpBonus = gm.ExpeditionData.startEpBonus,
                possessRateBonus = gm.ExpeditionData.possessRateBonus
            } : null,
            player = new PlayerSaveData
            {
                level = p.level,
                hp = p.hp,
                maxHp = p.maxHp,
                attack = p.attack,
                defense = p.defense,
                pollution = p.pollution,
                selectedClass = p.selectedClass,
                currentForm = p.currentFormId,

                tutorialStage = CompleteGameSystem.Instance?.TutorialStage ?? 0,
                forceTutorial = CompleteGameSystem.Instance?.ForceTutorial ?? false,

                baseMaxHp = p.baseMaxHp,
                baseAttack = p.baseAttack,
                baseDefense = p.baseDefense,
                classFogRadius = p.classFogRadius,

                possessionBonus = p.possessionBonus,
                evolutionPoints = p.evolutionPoints,
                rebirthCount = p.rebirthCount,
                formSlots = p.formSlots,
                collapseResistCharges = p.collapseResistCharges,
                deathReviveCharges = p.deathReviveCharges,
                noDeathRun = p.noDeathRun,

                switchShieldTurns = (int)p.switchShieldTurns,
                switchCooldownTurns = p.switchCooldownTurns,
                defendCountThisCombat = p.defendCountThisCombat,
                switchCountThisCombat = p.switchCountThisCombat,
                possessionCountThisRun = p.possessionCountThisRun,
                totalKillsThisRun = p.totalKillsThisRun,
                turnsInCombat = p.turnsInCombat,
                defendedLastTurn = p.defendedLastTurn,
                formBroken = p.formBroken,

                monstersKilled = p.monstersKilled,
                totalDamageDealt = p.totalDamageDealt,

                runStartTime = p.runStartTime,
                maxPollutionReached = p.maxPollutionReached,
                longestFormId = p.longestFormId,
                longestFormDuration = p.longestFormDuration,
                currentFormStartTime = p.currentFormStartTime,
                runNumber = p.runNumber,

                hasBloodMoon = p.hasBloodMoon,
                tempRegenCombat = p.tempRegenCombat,
                permRegen = p.permRegen,
                extraRevive = p.extraRevive,
                deathBlast = p.deathBlast,
                hasRevived = p.hasRevived,
                formBondCount = p.formBondCount,

                attackBonus = p.attackBonus,
                defenseBonus = p.defenseBonus,
                regenPerTurn = p.regenPerTurn,
                poisonChance = p.poisonChance,
                lifesteal = p.lifesteal,
                critRate = p.critRate,
                dodgeRate = p.dodgeRate,

                seenMonsterTypes = p.seenMonsterTypes != null ? p.seenMonsterTypes.ToArray() : new string[0],
                deadForms = p.deadForms != null ? p.deadForms.ToArray() : new bool[0],
                traits = p.traits != null ? p.traits.ToArray() : new string[0],

                formResonanceLevels = DictToList(p.formResonanceLevels),
                formHpMap = DictToList(p.formHpMap),
                formBondCounts = DictToList(p.formBondCounts),
                formSlotLevels = DictToList(p.formSlotLevels),
                storyFlags = DictBoolToList(p.storyFlags),
                evolution = DictToList(p.evolution),

                legacyJson = LegacyManager.Instance?.SerializeLegacies() ?? ""
            },
            assembly = BioAssemblySystem.Instance?.CaptureAssemblyState(),
            inventory = new InventorySaveData
            {
                ownedForms = p.ownedForms != null ? p.ownedForms.ToArray() : new string[0],
                equippedFragments = p.equippedFragments != null ? p.equippedFragments.ToArray() : new string[0],
                gold = p.gold,
                fragments = p.fragments
            },
            progress = new ProgressSaveData
            {
                highestFloor = gm.MaxFloor,
                totalWins = 0,
                totalPlays = 1,
                unlockedForms = new string[0],
                unlockedSkills = new string[0]
            },
            achievements = new AchievementSaveData
            {
                unlockedAchievements = new string[0],
                achievementProgress = new int[0]
            },
            floorState = SaveFloorState()
        };
    }

    private FloorStateSave SaveFloorState()
    {
        var gs = CompleteGameSystem.Instance;
        if (gs == null || gs.CurrentFloorState == null) return null;

        var fs = gs.CurrentFloorState;
        var floorSave = new FloorStateSave
        {
            floor = fs.floor,
            zone = fs.zone,
            playerPosX = fs.playerPos.x,
            playerPosY = fs.playerPos.y,
            exitPosX = fs.exitPos.x,
            exitPosY = fs.exitPos.y,
            stepsTaken = fs.stepsTaken,
            discoveredCells = new List<string>(),
            walkableCells = new List<string>(),
            actions = new List<ExploreActionSave>(),
            shortModeTimer = gs.ShortModeTimer,
            shortModeTimerActive = gs.ShortModeTimerActive
        };

        for (int y = 0; y < fs.discovered.GetLength(0); y++)
            for (int x = 0; x < fs.discovered.GetLength(1); x++)
                if (fs.discovered[y, x])
                    floorSave.discoveredCells.Add($"{x},{y}");

        for (int y = 0; y < fs.walkable.GetLength(0); y++)
            for (int x = 0; x < fs.walkable.GetLength(1); x++)
                if (fs.walkable[y, x])
                    floorSave.walkableCells.Add($"{x},{y}");

        foreach (var kvp in fs.actions)
        {
            var actionSave = new ExploreActionSave
            {
                posX = kvp.Key.x,
                posY = kvp.Key.y,
                type = (int)kvp.Value.type,
                title = kvp.Value.title,
                description = kvp.Value.description,
                consumed = kvp.Value.consumed
            };

            if (kvp.Value.monster != null)
            {
                var m = kvp.Value.monster;
                actionSave.monster = new MonsterRuntimeSave
                {
                    id = m.id,
                    name = m.name,
                    hp = m.hp,
                    maxHp = m.maxHp,
                    atk = m.atk,
                    def = m.def,
                    zone = m.zone,
                    isBoss = m.isBoss,
                    traits = m.traits ?? new string[0],
                    axes = m.axes ?? new string[0],
                    possessBaseChance = m.possessBaseChance,
                    colorHex = ColorUtility.ToHtmlStringRGBA(m.color),
                    stairGuard = m.stairGuard
                };
            }

            floorSave.actions.Add(actionSave);
        }

        return floorSave;
    }

    private void ApplySaveData(SaveData data)
    {
        var gm = GameManager.Instance;
        var pd = data.player;

        gm.CurrentMode = ParseGameMode(data.gameMode);
        gm.CurrentFloor = data.currentFloor;
        gm.CurrentStage = data.currentStage > 0 ? data.currentStage : 1;

        // 恢复挑战词条
        if (!string.IsNullOrEmpty(data.challengeModId) && CompleteGameSystem.Instance != null)
        {
            CompleteGameSystem.Instance.RestoreChallengeModifier(data.challengeModId);
        }

        if (data.expeditionData != null)
        {
            gm.ExpeditionData = new ExpeditionRunData
            {
                currentStage = data.expeditionData.currentStage,
                chosenBuffs = data.expeditionData.chosenBuffs != null
                    ? new List<string>(data.expeditionData.chosenBuffs) : new List<string>(),
                permAtkBonus = data.expeditionData.permAtkBonus,
                permDefBonus = data.expeditionData.permDefBonus,
                permMaxHpBonus = data.expeditionData.permMaxHpBonus,
                permRegenBonus = data.expeditionData.permRegenBonus,
                startEpBonus = data.expeditionData.startEpBonus,
                possessRateBonus = data.expeditionData.possessRateBonus
            };
        }
        else
        {
            gm.ExpeditionData = null;
        }

        var p = gm.Player;

        // Core stats
        p.level = pd.level;
        p.hp = pd.hp;
        p.maxHp = pd.maxHp;
        p.attack = pd.attack;
        p.defense = pd.defense;
        p.pollution = pd.pollution;
        p.selectedClass = pd.selectedClass;
        if (p.selectedClass.StartsWith("t_")) p.selectedClass = p.selectedClass.Substring(2);
        p.currentFormId = pd.currentForm ?? "human";

        // Tutorial
        var gs = CompleteGameSystem.Instance;
        if (gs != null)
        {
            gs.AdvanceTutorialStage(pd.tutorialStage);
            gs.SetForceTutorial(pd.forceTutorial);
        }

        // Base stats
        p.baseMaxHp = pd.baseMaxHp > 0 ? pd.baseMaxHp : 100;
        p.baseAttack = pd.baseAttack > 0 ? pd.baseAttack : 10;
        p.baseDefense = pd.baseDefense > 0 ? pd.baseDefense : 5;
        p.classFogRadius = pd.classFogRadius > 0 ? pd.classFogRadius : 5;

        // Progression
        p.possessionBonus = pd.possessionBonus;
        p.evolutionPoints = pd.evolutionPoints;
        p.rebirthCount = pd.rebirthCount;
        p.formSlots = pd.formSlots > 0 ? pd.formSlots : 3;
        p.collapseResistCharges = pd.collapseResistCharges;
        p.deathReviveCharges = pd.deathReviveCharges;
        p.noDeathRun = pd.noDeathRun;

        // Combat counters
        p.switchShieldTurns = pd.switchShieldTurns;
        p.switchCooldownTurns = pd.switchCooldownTurns;
        p.defendCountThisCombat = pd.defendCountThisCombat;
        p.switchCountThisCombat = pd.switchCountThisCombat;
        p.possessionCountThisRun = pd.possessionCountThisRun;
        p.totalKillsThisRun = pd.totalKillsThisRun;
        p.turnsInCombat = pd.turnsInCombat;
        p.defendedLastTurn = pd.defendedLastTurn;
        p.formBroken = pd.formBroken;

        // Death report
        p.monstersKilled = pd.monstersKilled;
        p.totalDamageDealt = pd.totalDamageDealt;

        // Run statistics
        p.runStartTime = pd.runStartTime;
        p.maxPollutionReached = pd.maxPollutionReached;
        p.longestFormId = pd.longestFormId ?? "";
        p.longestFormDuration = pd.longestFormDuration;
        p.currentFormStartTime = pd.currentFormStartTime;
        p.runNumber = pd.runNumber;

        // Extra fields
        p.hasBloodMoon = pd.hasBloodMoon;
        p.tempRegenCombat = pd.tempRegenCombat;
        p.permRegen = pd.permRegen;
        p.extraRevive = pd.extraRevive;
        p.deathBlast = pd.deathBlast;
        p.hasRevived = pd.hasRevived;
        p.formBondCount = pd.formBondCount;

        // 战斗属性加成（新存档存了、旧存档缺省时 Unity JsonUtility 给 0，刚好合理）
        p.attackBonus = pd.attackBonus;
        p.defenseBonus = pd.defenseBonus;
        p.regenPerTurn = pd.regenPerTurn;
        p.poisonChance = pd.poisonChance;
        p.lifesteal = pd.lifesteal;
        p.critRate = pd.critRate;
        p.dodgeRate = pd.dodgeRate;   // ★ 旧存档缺省给 0, 下次器官操作 ApplyStatsToPlayer 重推恢复

        // Lists
        p.ownedForms = new List<string>(data.inventory.ownedForms ?? new string[] { "human" });
        p.equippedFragments = new List<string>(data.inventory.equippedFragments ?? new string[0]);
        p.gold = data.inventory.gold;
        p.fragments = data.inventory.fragments;
        p.seenMonsterTypes = new List<string>(pd.seenMonsterTypes ?? new string[0]);
        p.deadForms = new List<bool>(pd.deadForms ?? new bool[0]);
        p.traits = new List<string>(pd.traits ?? new string[0]);

        // Dictionaries
        p.formResonanceLevels = ListToDict(pd.formResonanceLevels);
        p.formHpMap = ListToDict(pd.formHpMap);
        p.formBondCounts = ListToDict(pd.formBondCounts);
        p.formSlotLevels = ListToDict(pd.formSlotLevels);
        p.storyFlags = ListToBoolDict(pd.storyFlags);
        p.evolution = ListToDict(pd.evolution);

        // Restore legacy abilities
        if (!string.IsNullOrEmpty(pd.legacyJson))
            LegacyManager.Instance?.RestoreLegacies(pd.legacyJson);

        // ★ 恢复器官拼装状态 (槽 + 推送缓存校准) — 必须在污染恢复(L983)之后, 腐败共生 combo 依赖污染值;
        //   旧档 assembly=null → 槽空 + 缓存 0, 与旧行为一致
        BioAssemblySystem.Instance?.RestoreAssemblyState(data.assembly);

        // Restore floor state
        if (data.floorState != null)
        {
            RestoreFloorState(data.floorState);
        }
    }

    private void RestoreFloorState(FloorStateSave fs)
    {
        var gs = CompleteGameSystem.Instance;
        if (gs == null) return;

        var floorState = new FloorRuntime
        {
            floor = fs.floor,
            zone = fs.zone,
            playerPos = new Vector2Int(fs.playerPosX, fs.playerPosY),
            exitPos = new Vector2Int(fs.exitPosX, fs.exitPosY),
            stepsTaken = fs.stepsTaken,
            discovered = new bool[13, 13],
            walkable = new bool[13, 13],
            actions = new Dictionary<Vector2Int, ExploreAction>()
        };

        // ★ 恢复 Short 模式倒计时 (旧档 shortModeTimerActive=false → 不恢复, 保持默认 900 行为)
        if (fs.shortModeTimerActive && fs.shortModeTimer > 0f)
            gs.RestoreShortModeTimer(fs.shortModeTimer);

        foreach (var cell in fs.discoveredCells ?? new List<string>())
        {
            var parts = cell.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
            {
                if (x >= 0 && x < 13 && y >= 0 && y < 13)
                    floorState.discovered[y, x] = true;
            }
        }

        foreach (var cell in fs.walkableCells ?? new List<string>())
        {
            var parts = cell.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
            {
                if (x >= 0 && x < 13 && y >= 0 && y < 13)
                    floorState.walkable[y, x] = true;
            }
        }

        foreach (var actionSave in fs.actions ?? new List<ExploreActionSave>())
        {
            var pos = new Vector2Int(actionSave.posX, actionSave.posY);
            var action = new ExploreAction
            {
                type = (ExploreActionType)actionSave.type,
                title = actionSave.title,
                description = actionSave.description,
                consumed = actionSave.consumed
            };

            if (actionSave.monster != null)
            {
                var m = actionSave.monster;
                Color color = Color.white;
                if (!string.IsNullOrEmpty(m.colorHex))
                    ColorUtility.TryParseHtmlString("#" + m.colorHex, out color);

                action.monster = new MonsterRuntime
                {
                    id = m.id,
                    name = m.name,
                    hp = m.hp,
                    maxHp = m.maxHp,
                    atk = m.atk,
                    def = m.def,
                    zone = m.zone,
                    isBoss = m.isBoss,
                    traits = m.traits,
                    axes = m.axes,
                    possessBaseChance = m.possessBaseChance,
                    color = color,
                    stairGuard = m.stairGuard
                };
            }

            floorState.actions[pos] = action;
        }

        gs.SetFloorState(floorState);
    }
    #endregion

    #region Version Migration
    private static readonly string[] VERSION_MIGRATION_NOTES = new string[]
    {
        "v1: Initial version",
        "v2: Added form resonance and boss kill tracking",
        "v3: Added corruption skill runtime persistence",
    };

    private SaveData MigrateSaveData(SaveData data)
    {
        if (data == null) return null;
        if (data.version >= CURRENT_SAVE_VERSION) return data;

        LogHelper.Debug($"[SaveSystem] Migrating save data from v{data.version} to v{CURRENT_SAVE_VERSION}...");

        if (data.version < 1)
        {
            data.version = 1;
        }

        if (data.version < 2)
        {
            if (data.player != null)
            {
                if (data.player.formResonanceLevels == null)
                {
                    data.player.formResonanceLevels = new List<SerializableKVP_StringInt>();
                }
                if (data.player.formHpMap == null)
                {
                    data.player.formHpMap = new List<SerializableKVP_StringInt>();
                }
                if (data.player.formBondCounts == null)
                {
                    data.player.formBondCounts = new List<SerializableKVP_StringInt>();
                }
                if (data.player.formSlotLevels == null)
                {
                    data.player.formSlotLevels = new List<SerializableKVP_StringInt>();
                }
            }
            if (data.progress != null)
            {
                if (data.progress.unlockedForms == null)
                {
                    data.progress.unlockedForms = new string[0];
                }
                if (data.progress.unlockedSkills == null)
                {
                    data.progress.unlockedSkills = new string[0];
                }
            }
            if (data.achievements != null)
            {
                if (data.achievements.unlockedAchievements == null)
                {
                    data.achievements.unlockedAchievements = new string[0];
                }
                if (data.achievements.achievementProgress == null)
                {
                    data.achievements.achievementProgress = new int[0];
                }
            }
            data.version = 2;
            LogHelper.Debug("[SaveSystem] Migrated to v2: Added form resonance and boss kill tracking");
        }

        if (data.version < 3)
        {
            if (data.player != null)
            {
                if (data.player.storyFlags == null)
                {
                    data.player.storyFlags = new List<SerializableKVP_StringBool>();
                }
                if (data.player.evolution == null)
                {
                    data.player.evolution = new List<SerializableKVP_StringInt>();
                }
            }
            if (data.achievements != null && data.achievements.unlockedAchievements != null)
            {
                var list = new List<string>(data.achievements.unlockedAchievements);
                data.achievements.unlockedAchievements = list.ToArray();
            }
            data.version = 3;
            LogHelper.Debug("[SaveSystem] Migrated to v3: Added corruption skill persistence");
        }

        data.version = CURRENT_SAVE_VERSION;
        LogHelper.Debug($"[SaveSystem] Migration complete. Version: v{data.version}");

        return data;
    }
    #endregion

    #region Atomic Write / Safe Read
    /// <summary>
    /// Writes data atomically: write to .tmp, backup old to .bak, rename .tmp to target.
    /// </summary>
    private void AtomicWrite(string path, string content)
    {
        string tempPath = path + ".tmp";
        string bakPath = path + ".bak";

        // 1. Write to temporary file
        File.WriteAllText(tempPath, content);

        // 2. Backup existing file
        if (File.Exists(path))
        {
            File.Copy(path, bakPath, true);
        }

        // 3. Replace target with temp (File.Move does not overwrite on all platforms)
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        File.Move(tempPath, path);
    }

    /// <summary>
    /// Reads a file; if it does not exist or is corrupt, tries the .bak backup.
    /// Returns null if neither is available.
    /// </summary>
    private string SafeReadFile(string path)
    {
        // Try primary file
        if (File.Exists(path))
        {
            try
            {
                string content = File.ReadAllText(path);
                if (!string.IsNullOrEmpty(content))
                    return content;
            }
            catch (Exception e)
            {

            }
        }

        // Try backup
        string bakPath = path + ".bak";
        if (File.Exists(bakPath))
        {
            try
            {
                string content = File.ReadAllText(bakPath);
                if (!string.IsNullOrEmpty(content))
                {

                    try { File.Copy(bakPath, path, true); } catch { }
                    return content;
                }
            }
            catch (Exception e)
            {

            }
        }

        return null;
    }
    #endregion

    #region Path Helpers
    private string GetSavePath(int slotIndex)
    {
        return Path.Combine(Application.persistentDataPath, SAVE_FOLDER, $"save_{slotIndex}.json");
    }

    private void EnsureSaveDirectory()
    {
        var dir = Path.Combine(Application.persistentDataPath, SAVE_FOLDER);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private GameMode ParseGameMode(string mode)
    {
        if (Enum.TryParse<GameMode>(mode, out var result))
        {
            return result;
        }
        return GameMode.Classic;
    }
    #endregion

    #region Auto-Save (Coroutine)
    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPlaying())
        {
            if (Time.time - lastAutoSaveTime > autoSaveInterval)
            {
                _dirty = true;
            }

            if (_dirty && _autoSaveCoroutine == null)
            {
                _autoSaveCoroutine = StartCoroutine(AutoSaveCoroutine());
            }
        }
    }

    private IEnumerator AutoSaveCoroutine()
    {
        // Yield one frame so we never block Update
        yield return null;

        try
        {
            Save(0);
            lastAutoSaveTime = Time.time;
        }
        catch (Exception e)
        {

        }

        _autoSaveCoroutine = null;
    }
    #endregion
}
