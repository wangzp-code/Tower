using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    public bool CanEvolve()
    {
        var player = GameManager.Instance.Player;
        if (!EvolutionData.Trees.TryGetValue(player.selectedClass, out var tree)) return false;
        if (EvolutionLevel >= tree.Count) return false;
        return player.evolutionPoints >= tree[EvolutionLevel].epCost;
    }

    public void Evolve()
    {
        if (!CanEvolve()) return;
        var player = GameManager.Instance.Player;
        if (!EvolutionData.Trees.TryGetValue(player.selectedClass, out var tree)) return;
        var node = tree[EvolutionLevel];
        player.evolutionPoints -= node.epCost;
        node.apply?.Invoke(player);
        EvolutionLevel++;
        // ★ P0 埋点: evolve — EP 经济节奏 / 进化渗透率
        Analytics.Track("evolve",
            ("class", player.selectedClass),
            ("level", EvolutionLevel),
            ("node", node.name),
            ("ep_cost", node.epCost),
            ("ep_left", player.evolutionPoints),
            ("floor", CurrentFloorState?.floor ?? 1));
        AudioManager.Instance?.PlaySFX("evolve");
        AudioManager.Instance?.PlaySFX("levelUp");
        LastMessage = $"进化 Lv{EvolutionLevel}: {node.name} — {node.description}";
        AddCombatLog($"进化解锁: {node.name}");

        // 进化联动提示
        int maxLeg = LegacyManager.Instance?.GetMaxLegacies() ?? 2;
        AddCombatLog($"<color=#aaddff>遗产槽位: {maxLeg}</color>");

        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    private int GetEvolutionCost()
    {
        var player = GameManager.Instance.Player;
        if (!EvolutionData.Trees.TryGetValue(player.selectedClass, out var tree)) return 9999;
        if (EvolutionLevel >= tree.Count) return 9999;
        return tree[EvolutionLevel].epCost;
    }

    private void AdvanceFloor()
    {
        AudioManager.Instance?.PlaySFX("floorDown");
        GameManager.Instance.CurrentFloor++;
        int floor = GameManager.Instance.CurrentFloor;
        int maxFloor = GameManager.Instance.MaxFloor;
        MetaProgressSystem.Instance?.OnFloorClear(floor);
        TutorialManager.Instance?.OnFloorEnter(floor);

        // 到达最大层 → 通关
        if (floor > maxFloor)
        {
            GameManager.Instance.CurrentFloor = maxFloor;

            if (GameManager.Instance.CurrentMode == GameMode.Expedition
                && GameManager.Instance.CurrentStage < GameManager.Instance.MaxStage)
            {
                GenerateStageTransition();
                CurrentScreen = RunScreen.StageTransition;
                return;
            }

            GenerateRunReport(true, "通关");
            CurrentScreen = RunScreen.GameOver;
            GameManager.Instance.ChangeState(GameManager.GameState.GameOver);
            return;
        }

        PollutionSystem.Instance.ReducePollution(GetFloorAdvancePollutionDecay());

        var player = GameManager.Instance.Player;

        // 职业每层被动
        ClassAbilityData.ApplyPassivePerFloor(player, EvolutionLevel);

        GenerateFloor(floor);

        var curveParams = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor, GameManager.Instance.CurrentStage);
        if (curveParams.pollutionPerFloor > 0f)
        {
            PollutionSystem.Instance.GainPollution(curveParams.pollutionPerFloor);
        }

        string waveText = ModeFloorCurves.GetWaveTransitionText(GameManager.Instance.CurrentMode, GameManager.Instance.CurrentFloor);
        LastMessage = waveText != null
            ? $"第 {GameManager.Instance.CurrentFloor} 层 — {waveText}"
            : $"你进入第 {GameManager.Instance.CurrentFloor} 层。";

        if (!string.IsNullOrEmpty(CurrentFloorSignature))
            LastMessage += $" [{CurrentFloorSignature}]";

        AchievementManager.Instance?.UpdateProgress("floor10", GameManager.Instance.CurrentFloor);
        AchievementManager.Instance?.UpdateProgress("floor25", GameManager.Instance.CurrentFloor);
        AchievementManager.Instance?.UpdateProgress("floor50", GameManager.Instance.CurrentFloor);

        // 策略提示检查
        string hint = StrategyHints.Check(player, floor, player.pollution);
        if (!string.IsNullOrEmpty(hint)) AddCombatLog(hint);

        // 自动存档
        SaveSystem.Instance?.AutoSave();

        // 教程触发
        if (player.pollution >= 30f)
        {
            // ★ 批次10: trigger 名对齐 TutorialStep.firstPollution30
            CheckTutorial("firstPollution30");
            if (!IsSoftHintShown("hint_pollution_30"))
            {
                MarkSoftHintShown("hint_pollution_30");
                AddCombatLog("<color=#ff6600>辐 污染觉醒(30%+)：ATK×1.1 / DEF×1.0。污染越高攻击越强、防御越脆！</color>");
            }
        }

        // ═══════════════════════════════════════════════════════
        // 渐进式教程阶段推进 — 每关只给 1-2 个新机制, 不叠加
        // F1:  S0 移动+攻击
        // F2:  S1 附身+QTE+防御+逃跑 (战术基础)
        // F3:  S2 拆器官+身体槽+查看 (BioAssembly 核心)
        // F4:  S3 Combo+污染+进化点
        // F5:  S4 终极+锚定+商店+签名 (分 Floor 触发, 不一次倒)
        // ═══════════════════════════════════════════════════════

        // S2: F3 开拼装系统
        if (floor >= 3 && TutorialStage < 2)
        {
            AdvanceTutorialStage(2);
        }
        // S3: F4 开 Combo + 污染 + 进化
        if (floor >= 4 && TutorialStage < 3)
        {
            AdvanceTutorialStage(3);
            // ★ 批次10: trigger 名对齐 TutorialStep.firstPollution30 (兜底, 若污染 30% 已触发过会被去重跳过)
            CheckTutorial("firstPollution30");
            CheckTutorial("evoHint");
        }
        // S4: F5 只推进 stage, 各引导在进入对应楼层时单独触发
        if (floor >= 5 && TutorialStage < 4)
        {
            AdvanceTutorialStage(4);
        }

        // — 特定楼层的专属引导触发 (每次只给 1-2 个, 不叠加) —
        if (floor == 1 && TutorialStage == 0)
        {
            CheckTutorial("move");
        }
        if (floor == 2 && TutorialStage >= 1)
        {
            // F2 进入第一战之前 → 先给防御/逃跑 2 个战术引导
            CheckTutorial("defendHint");
            CheckTutorial("fleeHint");
        }
        if (floor == 3 && TutorialStage >= 2)
        {
            // F3: 查看地图怪物属性引导
            CheckTutorial("inspect");
        }
        // ★ 批次10: evoHint 之前完全没有触发点 → 第一次 Stage 3 推进时触发
        if (floor == 4 && TutorialStage >= 3)
        {
            CheckTutorial("evoHint");
        }
        if (floor == 5 && TutorialStage >= 4)
        {
            // F5: 终极技能 (此时已 ready)
            CheckTutorial("ultReady");
        }
        // ★ 祭坛引导只在当前楼层真是祭坛时弹 (F6 兜底原版不看楼层类型 — 若 F6 没刷祭坛,
        //   弹出的引导无处实践且被标记已显示, 玩家之后真正遇到祭坛反而不再提示)
        if (floor == 6 && TutorialStage >= 4 && HasFeature(FeatureFlag.Altars)
            && StageGateUnlocked(StageGates.Anchor)   // ★ 投放节奏: 锚点第 3 轮解锁, 前期不弹引导
            && SpecialFloorSystem.Instance != null
            && SpecialFloorSystem.Instance.GetSpecialFloorType(floor) == SpecialFloorSystem.SpecialFloorType.Altar)
        {
            CheckTutorial("anchorHint");
        }
        if (floor == 7 && TutorialStage >= 4 && StageGateUnlocked(StageGates.Shop))   // ★ 投放节奏: 商店第 2 轮解锁
        {
            CheckTutorial("shop");
        }
        if (floor >= 8 && TutorialStage >= 4 && HasFeature(FeatureFlag.FloorSignature))
        {
            CheckTutorial("signature");
        }

        if (IsBossFloor(GameManager.Instance.CurrentFloor))
        {
            LastMessage = $"💀 BOSS层！";
        }

        // 远征固定抉择事件
        if (GameManager.Instance.CurrentMode == GameMode.Expedition)
        {
            if (floor == 8)
            {
                PendingAltar = new AltarData.AltarPair
                {
                    id = 100, aggressiveName = "污染注入", aggressiveDesc = "+25%污染，获得一个稀有腐蚀遗产",
                    applyAggressive = p => {
                        PollutionSystem.Instance?.GainPollution(25f);
                        var candidates = LegacyManager.Instance?.ExtractLegaciesFromForm(p.currentFormId);
                        if (candidates != null && candidates.Count > 0)
                        {
                            var leg = candidates[0];
                            leg.rarity = 2;
                            leg.isMutated = true;
                            LegacyManager.Instance.AddLegacy(leg);
                        }
                    },
                    conservativeName = "ATK 净化仪式", conservativeDesc = "-15%污染",
                    applyConservative = p => {
                        PollutionSystem.Instance?.ReducePollution(15f);
                    }
                };
                ShowingAltar = true;
                if (!IsSoftHintShown("hint_altar")) { MarkSoftHintShown("hint_altar"); AddCombatLog("<color=#ffcc00>◆ 祭坛抉择：两个选项各有利弊，选择影响本局走向</color>"); }
                LastMessage = "远征转折点 — 污染分叉抉择！";
                AddCombatLog("<color=#ffcc00>闪 第8层：你面临一个关键抉择...</color>");
            }
            else if (floor == 15)
            {
                PendingAltar = new AltarData.AltarPair
                {
                    id = 101, aggressiveName = "ATK 全力一搏", aggressiveDesc = "污染→85%，ATK翻倍至Boss战",
                    applyAggressive = p => {
                        PollutionSystem.Instance?.SetPollutionTo(85f);
                        p.attack *= 2;
                        p.baseAttack *= 2;
                    },
                    conservativeName = "DEF 稳健通关", conservativeDesc = "回复50%HP，污染→30%，防御+50%",
                    applyConservative = p => {
                        p.hp = Mathf.Min(p.maxHp, p.hp + p.maxHp / 2);
                        PollutionSystem.Instance?.SetPollutionTo(30f);
                        p.defense = Mathf.RoundToInt(p.defense * 1.5f);
                        p.baseDefense = Mathf.RoundToInt(p.baseDefense * 1.5f);
                    }
                };
                ShowingAltar = true;
                if (!IsSoftHintShown("hint_altar")) { MarkSoftHintShown("hint_altar"); AddCombatLog("<color=#ffcc00>◆ 祭坛抉择：两个选项各有利弊，选择影响本局走向</color>"); }
                LastMessage = "最终抉择 — 决定你的通关策略！";
                AddCombatLog("<color=#ff006e>闪 第15层：Boss前的最终抉择...</color>");
            }
        }



        // 短局F3：无遗产时赠送免费遗产（但别和 FormReplaced 触发的面板重复）
        if (GameManager.Instance.CurrentMode == GameMode.Short && floor == 3
            && LegacyManager.Instance != null && LegacyManager.Instance.GetLegacyCount() == 0
            && !LegacyManager.Instance.HasPendingLegacySelection)
        {
            var candidates = LegacyManager.Instance.ExtractLegaciesFromForm(player.currentFormId);
            if (candidates != null && candidates.Count > 0)
            {
                AddCombatLog("<color=#ffcc00>闪 寄生记忆觉醒！从当前形态中感知到遗产...</color>");
                AddCombatLog("<color=#aaaaff>   遗产是旧形态留下的被动能力，选一个装备</color>");
                PollutionSystem.Instance?.GainPollution(5f);
                LegacyManager.Instance.HasPendingLegacySelection = true;
                EventBus.Emit(EventTypes.LegacySelection, candidates, player.currentFormId);
            }
        }

        // 短局F4：有≥2形态但从未触发共鸣时强制触发保底共鸣
        if (GameManager.Instance.CurrentMode == GameMode.Short && floor == 4
            && player.ownedForms.Count >= 2
            && FormResonanceSystem.Instance != null
            && FormResonanceSystem.Instance.GetAllActiveEffects().Count == 0)
        {
            AddCombatLog("<color=#00ccff>◈ 形态共鸣觉醒！切换形态时触发了共鸣效果！</color>");
            ForceResonanceTrigger();
        }

        EventBus.Emit<int>(EventTypes.FloorEntered, floor);

        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    void ForceResonanceTrigger()
    {
        var player = GameManager.Instance.Player;
        if (player.ownedForms.Count < 2) return;

        string currentForm = player.currentFormId;
        string otherForm = player.ownedForms.FirstOrDefault(f => f != currentForm && f != "human");

        if (!string.IsNullOrEmpty(otherForm))
        {
            AddCombatLog($"<color=#00ccff>◈ 强制共鸣测试：从 {GetDisplayName(currentForm)} 切换到 {GetDisplayName(otherForm)}</color>");
            FormResonanceSystem.Instance?.OnFormSwitch(currentForm, otherForm);
            CanvasUIManager.Instance?.ShowFlashBanner("形态共鸣！切换形态获得增益！", new Color(0f, 0.8f, 1f), 2f);
        }
    }

    private void GenerateStageTransition()
    {
        var player = GameManager.Instance.Player;
        int stage = GameManager.Instance.CurrentStage;
        StageKills = player.totalKillsThisRun;
        StageTime = Time.time - player.runStartTime;

        MetaProgressSystem.Instance?.OnExpeditionStageCleared(stage);

        var pool = new List<ExpeditionRewardOption>(AllExpeditionRewards);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            var tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
        }
        PendingStageRewards = new[] { pool[0], pool[1] };

        LastMessage = $"第 {stage} 关 通关！选择跨关奖励";
        AddCombatLog($"<color=#00ffcc>★ 第 {stage} 关通关！选择一项永久奖励进入下一关</color>");

        // ★ 投放节奏: 轮末预告下一关解锁的系统 — 制造期待感 (docs/系统投放节奏表.md 步骤4)
        string preview = StageGatePreview(stage + 1);
        if (!string.IsNullOrEmpty(preview))
        {
            AddCombatLog($"<color=#ffee88>▸ 第 {stage + 1} 关将解锁: {preview}</color>");
            CanvasUIManager.Instance?.ShowFlashBanner($"第 {stage + 1} 关解锁: {preview}", new Color(1f, 0.9f, 0.5f), 2.4f);
        }
    }

    public void ApplyExpeditionReward(string rewardId)
    {
        var data = GameManager.Instance.ExpeditionData;
        if (data == null) return;

        data.chosenBuffs.Add(rewardId);
        switch (rewardId)
        {
            case "atk": data.permAtkBonus += 3; break;
            case "def": data.permDefBonus += 2; break;
            case "hp":  data.permMaxHpBonus += 15; break;
            case "pol": data.permRegenBonus += 1f; break;
            case "ep":  data.startEpBonus += 20; break;
            case "pos": data.possessRateBonus += 0.05f; break;
        }

        GameManager.Instance.AdvanceExpeditionStage();

        LegacyManager.Instance?.Initialize();
        LegacyManager.Instance?.SubscribeHooks();

        EvolutionLevel = 0;
        _shownSoftHints.Clear();
        CombatLog.Clear();
        LastCombatMessage = "";
        CurrentEnemy = null;
        CurrentFloorState = null;

        int newStage = GameManager.Instance.CurrentStage;
        AddCombatLog($"<color=#00ffcc>══ 第 {newStage} 关开始 ══</color>");
        LastMessage = $"第 {newStage} 关 — 深入裂隙";

        GenerateFloor(1);
        CurrentScreen = RunScreen.Exploration;
        PendingStageRewards = null;

        SaveSystem.Instance?.AutoSave();
        GameManager.Instance.NotifyPlayerStatsChanged();
    }

    public bool IsBossFloor(int floor)
    {
        // 委托给 ModeFloorCurves（正确按模式区分：Short=maxFloor, Expedition=每5层, Classic=每10层）
        return ModeFloorCurves.IsBossFloor(GameManager.Instance.CurrentMode, floor, GameManager.Instance.MaxFloor);
    }

    public void RevealMonsters()
    {
        if (CurrentFloorState == null) return;
        int revealed = 0;
        foreach (var kvp in CurrentFloorState.actions)
        {
            if (kvp.Value.type == ExploreActionType.Monster && !kvp.Value.consumed)
            {
                var pos = kvp.Key;
                if (pos.y >= 0 && pos.y < CurrentFloorState.discovered.GetLength(0)
                    && pos.x >= 0 && pos.x < CurrentFloorState.discovered.GetLength(1))
                {
                    CurrentFloorState.discovered[pos.y, pos.x] = true;
                    revealed++;
                }
            }
        }
        if (revealed > 0)
            AddCombatLog($"<color=#a040f0>★ 遗产发动：感知到 {revealed} 个敌人的位置</color>");
    }

    private void GenerateFloor(int floor)
    {
        AudioManager.Instance?.PlaySFX("floorUp");
        int zone = GetZoneForFloor(floor, GameManager.Instance.CurrentMode);
        CurrentFloorState = new FloorRuntime
        {
            floor = floor,
            zone = zone,
            discovered = new bool[MapSize, MapSize],
            walkable = new bool[MapSize, MapSize],
            playerPos = new Vector2Int(2, 6),
            exitPos = new Vector2Int(10, 6),
            actions = new Dictionary<Vector2Int, ExploreAction>(),
            decorations = new Dictionary<Vector2Int, MapDecoration>(),
            stepsTaken = 0
        };

        _fragDropCount = 0;

        GenerateRoomsAndCorridors(floor);

        CurrentFloorState.walkable[1, 6] = true;
        CurrentFloorState.walkable[11, 6] = true;

        RevealAround(CurrentFloorState.playerPos, 3);
        ApplyFloorSignature();
        SeedFloorActions(zone, floor);
        GenerateDecorations(zone, floor);
        EventBus.Emit(EventTypes.FloorChanged, floor);
        GameManager.Instance.NotifyPlayerStatsChanged();

        // Call special floor system
        SpecialFloorSystem.Instance?.AssignSpecialFloor(floor);
        SpecialFloorSystem.Instance?.OnEnterFloor(floor);

        // 短模式楼层类型逻辑
        if (GameManager.Instance.CurrentMode == GameMode.Short)
        {
            var floorType = ModeFloorCurves.GetShortModeFloorType(floor);
            if (floorType == ModeFloorCurves.FloorType.Rest)
            {
                SpecialFloorSystem.Instance?.ForceSpecialFloor(floor, SpecialFloorSystem.SpecialFloorType.Rest);
            }
        }

        // Check for story events
        StorySystem.Instance?.CheckStoryTrigger(floor);
        StorySystem.Instance?.CheckHiddenStory("floor_enter");

        // Check for anchor system
        AnchorSystem.Instance?.OnFloorEnter(floor);
    }

    private void GenerateRoomsAndCorridors(int floor)
    {
        // Initialize all tiles: border = wall, inner = floor
        for (int y = 0; y < MapSize; y++)
        {
            for (int x = 0; x < MapSize; x++)
            {
                if (x == 0 || y == 0 || x == MapSize - 1 || y == MapSize - 1)
                    CurrentFloorState.walkable[y, x] = false;
                else
                    CurrentFloorState.walkable[y, x] = true;
            }
        }

        // Random inner walls (3-6 walls)
        int wallCount = 3 + UnityEngine.Random.Range(0, 4);
        
        // Protected zones: spawn point, stairs, and their adjacent cells
        HashSet<string> protectedCells = new HashSet<string>();
        int[][] protectedPositions = new int[][] { new int[] { 2, 6 }, new int[] { 10, 6 } };
        foreach (var pos in protectedPositions)
        {
            int px = pos[0], py = pos[1];
            for (int ddx = -1; ddx <= 1; ddx++)
            {
                for (int ddy = -1; ddy <= 1; ddy++)
                {
                    if (Mathf.Abs(ddx) + Mathf.Abs(ddy) <= 1)
                    {
                        protectedCells.Add((px + ddx) + "," + (py + ddy));
                    }
                }
            }
        }

        for (int w = 0; w < wallCount; w++)
        {
            int wx = 2 + UnityEngine.Random.Range(0, 9);
            int wy = 2 + UnityEngine.Random.Range(0, 9);
            if (protectedCells.Contains(wx + "," + wy)) continue;
            CurrentFloorState.walkable[wy, wx] = false;
        }

        // Ensure connectivity
        EnsureConnectivity();
    }

    private void EnsureConnectivity()
    {
        HashSet<string> reachable = FloodFill(6, 6);

        // Ensure stairs are reachable
        int[][] targets = new int[][] { new int[] { 10, 6 }, new int[] { 2, 6 } };
        foreach (var target in targets)
        {
            int tx = target[0], ty = target[1];
            if (reachable.Contains(tx + "," + ty)) continue;
            
            // Punch through corridor along y=6
            int x0 = Mathf.Min(6, tx);
            int x1 = Mathf.Max(6, tx);
            for (int cx = x0; cx <= x1; cx++)
            {
                if (!CurrentFloorState.walkable[6, cx])
                {
                    CurrentFloorState.walkable[6, cx] = true;
                    reachable.Add(cx + ",6");
                }
            }
        }

        // Convert unreachable isolated cells to walls
        for (int yy = PlayerMin; yy <= PlayerMax; yy++)
        {
            for (int xx = PlayerMin; xx <= PlayerMax; xx++)
            {
                if (CurrentFloorState.walkable[yy, xx] && !reachable.Contains(xx + "," + yy))
                {
                    CurrentFloorState.walkable[yy, xx] = false;
                }
            }
        }
    }

    private HashSet<string> FloodFill(int sx, int sy)
    {
        HashSet<string> visited = new HashSet<string>();
        Queue<int[]> queue = new Queue<int[]>();
        queue.Enqueue(new int[] { sx, sy });
        visited.Add(sx + "," + sy);

        int[][] directions = new int[][] { new int[] { 0, 1 }, new int[] { 0, -1 }, new int[] { 1, 0 }, new int[] { -1, 0 } };

        while (queue.Count > 0)
        {
            int[] current = queue.Dequeue();
            int cx = current[0], cy = current[1];

            foreach (var dir in directions)
            {
                int nx = cx + dir[0], ny = cy + dir[1];
                string key = nx + "," + ny;

                if (nx >= PlayerMin && ny >= PlayerMin && nx <= PlayerMax && ny <= PlayerMax && 
                    !visited.Contains(key) && CurrentFloorState.walkable[ny, nx])
                {
                    visited.Add(key);
                    queue.Enqueue(new int[] { nx, ny });
                }
            }
        }

        return visited;
    }

    private Vector2Int PickOpenCell(HashSet<Vector2Int> used)
    {
        for (int attempts = 0; attempts < 100; attempts++)
        {
            int x = UnityEngine.Random.Range(2, 11);
            int y = UnityEngine.Random.Range(2, 11);
            var pos = new Vector2Int(x, y);
            if (CurrentFloorState.walkable[y, x] && !used.Contains(pos))
                return pos;
        }
        return new Vector2Int(5, 5);
    }

    private void GenerateDecorations(int zone, int floor)
    {
        var floorState = CurrentFloorState;
        if (floorState == null || floorState.decorations == null) return;

        int decorCount = 6 + UnityEngine.Random.Range(0, 5);
        
        for (int i = 0; i < decorCount; i++)
        {
            int x, y;
            if (i < 3)
            {
                x = floorState.playerPos.x + UnityEngine.Random.Range(-4, 5);
                y = floorState.playerPos.y + UnityEngine.Random.Range(-4, 5);
            }
            else
            {
                x = UnityEngine.Random.Range(1, 12);
                y = UnityEngine.Random.Range(1, 12);
            }
            
            x = Mathf.Clamp(x, PlayerMin, PlayerMax);
            y = Mathf.Clamp(y, PlayerMin, PlayerMax);
            
            var pos = new Vector2Int(x, y);
            if (!floorState.walkable[y, x]) continue;
            if (floorState.actions.ContainsKey(pos)) continue;
            if (floorState.decorations.ContainsKey(pos)) continue;
            if (floorState.exitPos == pos) continue;
            if (floorState.playerPos == pos) continue;
            
            bool tooClose = false;
            foreach (var existingPos in floorState.decorations.Keys)
            {
                if (Mathf.Abs(existingPos.x - pos.x) + Mathf.Abs(existingPos.y - pos.y) < 3)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            
            MapDecoration decor = GenerateRandomDecoration(zone, floor);
            floorState.decorations[pos] = decor;
        }
        
        GenerateRiver(zone);
    }
    


    private MapDecoration GenerateRandomDecoration(int zone, int floor)
    {
        float rand = UnityEngine.Random.value;
        DecorationType type;
        string icon;
        Color color;
        bool isAnimated;
        float animSpeed;

        float pollution = GameManager.Instance.Player?.pollution ?? 0f;
        float pollFactor = pollution / 100f;

        switch (zone)
        {
            case 1:
                if (rand < 0.2f)
                {
                    type = DecorationType.Mountain;
                    icon = "▲";
                    color = new Color(0.7f, 0.6f, 0.5f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.35f)
                {
                    type = DecorationType.River;
                    icon = "~";
                    color = new Color(0.3f, 0.5f, 0.9f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else if (rand < 0.55f)
                {
                    type = DecorationType.BrokenMachine;
                    icon = "@";
                    color = new Color(0.8f, 0.8f, 0.9f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.75f)
                {
                    type = DecorationType.Growth;
                    icon = "+";
                    color = new Color(0.3f, 0.9f, 0.5f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else
                {
                    type = DecorationType.Hologram;
                    icon = "*";
                    color = new Color(0.4f, 0.85f, 1f);
                    isAnimated = true;
                    animSpeed = 2.5f;
                }
                break;

            case 2:
                if (rand < 0.2f)
                {
                    type = DecorationType.Mountain;
                    icon = "▲";
                    color = new Color(0.5f, 0.5f, 0.4f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.35f)
                {
                    type = DecorationType.River;
                    icon = "~";
                    color = new Color(0.25f, 0.45f, 0.85f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else if (rand < 0.5f)
                {
                    type = DecorationType.Fungus;
                    icon = "%";
                    color = new Color(0.9f, 0.4f, 0.95f);
                    isAnimated = true;
                    animSpeed = 1.8f;
                }
                else if (rand < 0.65f)
                {
                    type = DecorationType.Bioluminescence;
                    icon = "^";
                    color = new Color(0.3f, 1f, 0.75f);
                    isAnimated = true;
                    animSpeed = 3.5f;
                }
                else if (rand < 0.85f)
                {
                    type = DecorationType.Growth;
                    icon = "&";
                    color = new Color(0.25f, 0.95f, 0.5f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else
                {
                    type = DecorationType.ToxicPuddle;
                    icon = "$";
                    color = new Color(0.4f, 0.9f, 0.35f);
                    isAnimated = true;
                    animSpeed = 1.5f;
                }
                break;

            case 3:
                if (rand < 0.2f)
                {
                    type = DecorationType.Mountain;
                    icon = "▲";
                    color = new Color(0.6f, 0.5f, 0.45f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.35f)
                {
                    type = DecorationType.River;
                    icon = "~";
                    color = new Color(0.2f, 0.4f, 0.8f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else if (rand < 0.5f)
                {
                    type = DecorationType.Crystal;
                    icon = "^";
                    color = new Color(1f, 0.5f, 0.95f);
                    isAnimated = true;
                    animSpeed = 3f;
                }
                else if (rand < 0.65f)
                {
                    type = DecorationType.ToxicPuddle;
                    icon = "$";
                    color = new Color(0.5f, 0.95f, 0.3f);
                    isAnimated = true;
                    animSpeed = 1.2f;
                }
                else if (rand < 0.8f)
                {
                    type = DecorationType.Fungus;
                    icon = "%";
                    color = new Color(1f, 0.3f, 0.7f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else
                {
                    type = DecorationType.Bioluminescence;
                    icon = "^";
                    color = new Color(0.5f, 0.85f, 1f);
                    isAnimated = true;
                    animSpeed = 4f;
                }
                break;

            case 4:
                if (rand < 0.2f)
                {
                    type = DecorationType.Mountain;
                    icon = "▲";
                    color = new Color(0.55f, 0.5f, 0.4f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.35f)
                {
                    type = DecorationType.River;
                    icon = "~";
                    color = new Color(0.35f, 0.55f, 0.95f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else if (rand < 0.55f)
                {
                    type = DecorationType.Hologram;
                    icon = "*";
                    color = new Color(0.95f, 0.6f, 1f);
                    isAnimated = true;
                    animSpeed = 3f;
                }
                else if (rand < 0.75f)
                {
                    type = DecorationType.BrokenMachine;
                    icon = "@";
                    color = new Color(0.65f, 0.7f, 0.9f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else
                {
                    type = DecorationType.Crystal;
                    icon = "^";
                    color = new Color(0.5f, 0.8f, 1f);
                    isAnimated = true;
                    animSpeed = 2.5f;
                }
                break;

            case 5:
            default:
                if (rand < 0.2f)
                {
                    type = DecorationType.Mountain;
                    icon = "▲";
                    color = new Color(0.7f, 0.6f, 0.55f);
                    isAnimated = false;
                    animSpeed = 0;
                }
                else if (rand < 0.35f)
                {
                    type = DecorationType.River;
                    icon = "~";
                    color = new Color(0.4f, 0.6f, 1f);
                    isAnimated = true;
                    animSpeed = 2f;
                }
                else if (rand < 0.55f)
                {
                    type = DecorationType.Crystal;
                    icon = "^";
                    color = new Color(1f, 0.6f, 0.9f);
                    isAnimated = true;
                    animSpeed = 3.5f;
                }
                else if (rand < 0.75f)
                {
                    type = DecorationType.Hologram;
                    icon = "*";
                    color = new Color(0.9f, 0.8f, 1f);
                    isAnimated = true;
                    animSpeed = 3.2f;
                }
                else
                {
                    type = DecorationType.Bioluminescence;
                    icon = "^";
                    color = new Color(0.6f, 0.95f, 1f);
                    isAnimated = true;
                    animSpeed = 4.5f;
                }
                break;
        }

        if (pollFactor > 0.5f)
        {
            color.r += (1 - color.r) * pollFactor * 0.3f;
            color.g -= color.g * pollFactor * 0.2f;
        }

        return new MapDecoration
        {
            type = type,
            icon = icon,
            color = color,
            isAnimated = isAnimated,
            animationSpeed = animSpeed
        };
    }

    private void GenerateRiver(int zone)
    {
        var floorState = CurrentFloorState;
        if (floorState == null) return;

        if (UnityEngine.Random.value > 0.15f) return;

        bool horizontal = UnityEngine.Random.value > 0.5f;
        int fixedCoord = UnityEngine.Random.Range(4, 9);
        int start = UnityEngine.Random.Range(3, 7);
        int end = UnityEngine.Random.Range(start + 2, start + 5);

        for (int i = start; i <= end; i++)
        {
            int x = horizontal ? i : fixedCoord;
            int y = horizontal ? fixedCoord : i;

            var pos = new Vector2Int(x, y);
            if (!floorState.walkable[y, x]) continue;
            if (floorState.actions.ContainsKey(pos)) continue;
            if (floorState.decorations.ContainsKey(pos)) continue;
            if (floorState.exitPos == pos) continue;
            if (floorState.playerPos == pos) continue;

            floorState.decorations[pos] = new MapDecoration
            {
                type = DecorationType.River,
                icon = "~",
                color = new Color(0.3f, 0.6f, 1f),
                isAnimated = true,
                animationSpeed = 2f
            };
        }
    }

    private Vector2Int FindNearbyOpenCell(Vector2Int center)
    {
        // 在玩家周围1-2格找空位放碎片
        int[] dx = {1, -1, 0, 0, 1, -1, 1, -1, 2, -2, 0, 0};
        int[] dy = {0, 0, 1, -1, 1, -1, -1, 1, 0, 0, 2, -2};
        for (int i = 0; i < dx.Length; i++)
        {
            int nx = center.x + dx[i];
            int ny = center.y + dy[i];
            if (nx < PlayerMin || nx > PlayerMax || ny < PlayerMin || ny > PlayerMax) continue;
            if (!CurrentFloorState.walkable[ny, nx]) continue;
            var pos = new Vector2Int(nx, ny);
            if (!CurrentFloorState.actions.ContainsKey(pos) || CurrentFloorState.actions[pos].consumed)
                return pos;
        }
        return center;
    }

    private void SeedFloorActions(int zone, int floor)
    {
        var used = new HashSet<Vector2Int> { CurrentFloorState.playerPos, CurrentFloorState.exitPos };

        if (floor != 1)
        {
            int preExitX = CurrentFloorState.exitPos.x;
            int preExitY = CurrentFloorState.exitPos.y;
            var preGuardPositions = new Vector2Int[]
            {
                new Vector2Int(preExitX - 1, preExitY),
                new Vector2Int(preExitX, preExitY - 1),
                new Vector2Int(preExitX, preExitY + 1)
            };
            foreach (var gp in preGuardPositions)
            {
                if (gp.x >= PlayerMin && gp.x <= PlayerMax && gp.y >= PlayerMin && gp.y <= PlayerMax)
                    used.Add(gp);
            }
        }

        if (floor == 1)
        {
            IsInTutorial = true;
            SeedTutorialFloor(used);
            return;
        }

        IsInTutorial = false;

        int exitX = CurrentFloorState.exitPos.x;
        int exitY = CurrentFloorState.exitPos.y;

        // 1. 怪物（原版：5+floor(floor/5)，上限15）
        int monsterCount = GetMonsterCountForModeFloor(floor, GameManager.Instance.CurrentMode);
        bool bossFloor = ModeFloorCurves.IsBossFloor(GameManager.Instance.CurrentMode, floor, GameManager.Instance.MaxFloor);

        for (int i = 0; i < monsterCount; i++)
        {
            Vector2Int pos = PickOpenCell(used);
            bool isBoss = bossFloor && i == monsterCount - 1;
            var monster = CreateMonsterForFloor(zone, floor, isBoss);
            InitMonsterAI(monster, pos);
            CurrentFloorState.actions[pos] = new ExploreAction
            {
                type = ExploreActionType.Monster,
                title = monster.name,
                description = string.Join(" / ", monster.traits ?? Array.Empty<string>()),
                monster = monster
            };
            used.Add(pos);
        }

        // 短局F2保底：插入一个zone2强敌作为附身目标
        if (GameManager.Instance.CurrentMode == GameMode.Short && floor == 2)
        {
            var zone2Pool = GameDataImporter.MonsterDefinitions
                .Where(m => m.zone == 2 && !m.boss).ToList();
            if (zone2Pool.Count > 0)
            {
                var pick = zone2Pool[UnityEngine.Random.Range(0, zone2Pool.Count)];
                var curve = ModeFloorCurves.GetParams(GameMode.Short, floor);
                float rnd = 0.8f + UnityEngine.Random.value * 0.4f;
                Vector2Int pos = PickOpenCell(used);
                var elite = new MonsterRuntime
                {
                    id = pick.id, name = $"★{pick.name}",
                    hp = Mathf.Max(20, Mathf.RoundToInt(pick.hp * curve.hpMult * rnd)),
                    maxHp = Mathf.Max(20, Mathf.RoundToInt(pick.hp * curve.hpMult * rnd)),
                    atk = Mathf.Max(3, Mathf.RoundToInt(pick.atk * curve.atkMult * rnd)),
                    def = Mathf.Max(1, pick.def),
                    zone = pick.zone, isBoss = false, traits = pick.traits, axes = pick.axes,
                    color = new Color(1f, 0.85f, 0.2f),
                    possessBaseChance = 0.75f
                };
                InitMonsterAI(elite, pos);
                CurrentFloorState.actions[pos] = new ExploreAction
                {
                    type = ExploreActionType.Monster, title = elite.name,
                    description = "强力目标 — 值得附身", monster = elite
                };
                used.Add(pos);
                
                // 首局F2：附身后安排一场爽战——用较弱敌人让玩家体验新身体的强大
                bool isFirstRun = PlayerPrefs.GetInt("FirstRunComplete", 0) == 0;
                if (isFirstRun)
                {
                    var easyPool = GameDataImporter.MonsterDefinitions
                        .Where(m => m.zone == 1 && !m.boss && m.id != "dog").ToList();
                    if (easyPool.Count > 0)
                    {
                        var easyPick = easyPool[UnityEngine.Random.Range(0, easyPool.Count)];
                        Vector2Int easyPos = PickOpenCell(used);
                        var easyMonster = new MonsterRuntime
                        {
                            id = easyPick.id, name = $"DEF{easyPick.name}",
                            hp = Mathf.Max(15, Mathf.RoundToInt(easyPick.hp * 0.5f)),
                            maxHp = Mathf.Max(15, Mathf.RoundToInt(easyPick.hp * 0.5f)),
                            atk = Mathf.Max(3, Mathf.RoundToInt(easyPick.atk * 0.6f)),
                            def = Mathf.Max(1, Mathf.RoundToInt(easyPick.def * 0.5f)),
                            zone = easyPick.zone, isBoss = false, traits = easyPick.traits, 
                            axes = easyPick.axes,
                            color = new Color(0.6f, 0.8f, 1f),
                            possessBaseChance = 0.4f
                        };
                        InitMonsterAI(easyMonster, easyPos);
                        CurrentFloorState.actions[easyPos] = new ExploreAction
                        {
                            type = ExploreActionType.Monster, title = easyMonster.name,
                            description = "弱小敌人 — 测试新身体", monster = easyMonster
                        };
                        used.Add(easyPos);
                    }
                }
            }
        }

        // 2. 楼梯守卫（原版逻辑：从已生成的怪物中选择离楼梯最近的作为守卫）
        // 守卫数量：F1:3个, F2-F5:1个, F6-F10:2个, F11+:3个（上限）
        int wantGuards = floor == 1 ? 3 : Mathf.Min(3, 1 + floor / 5);
        var guardSpots = new Vector2Int[]
        {
            new Vector2Int(exitX - 1, exitY),      // (9,6)
            new Vector2Int(exitX, exitY - 1),      // (10,5)
            new Vector2Int(exitX, exitY + 1),      // (10,7)
            new Vector2Int(exitX - 1, exitY - 1),  // (9,5)
            new Vector2Int(exitX - 1, exitY + 1),  // (9,7)
            new Vector2Int(exitX - 2, exitY),      // (8,6)
            new Vector2Int(exitX - 2, exitY - 1),  // (8,5)
            new Vector2Int(exitX - 2, exitY + 1)   // (8,7)
        };
        
        // 收集所有非Boss、非守卫的怪物，按离楼梯距离排序
        var guardCandidates = new List<Tuple<Vector2Int, MonsterRuntime>>();
        foreach (var kvp in CurrentFloorState.actions)
        {
            if (kvp.Value.type == ExploreActionType.Monster && 
                kvp.Value.monster != null && 
                !kvp.Value.monster.isBoss && 
                !kvp.Value.monster.stairGuard)
            {
                guardCandidates.Add(Tuple.Create(kvp.Key, kvp.Value.monster));
            }
        }
        guardCandidates.Sort((a, b) => 
        {
            int distA = Mathf.Abs(a.Item1.x - exitX) + Mathf.Abs(a.Item1.y - exitY);
            int distB = Mathf.Abs(b.Item1.x - exitX) + Mathf.Abs(b.Item1.y - exitY);
            return distA.CompareTo(distB);
        });

        int guardsAssigned = 0;
        int spotUsed = 0;
        foreach (var candidate in guardCandidates)
        {
            if (guardsAssigned >= wantGuards) break;

            Vector2Int monsterPos = candidate.Item1;
            MonsterRuntime monster = candidate.Item2;

            // 为守卫找一个楼梯附近的空位
            Vector2Int? assignedSpot = null;
            for (int si = spotUsed; si < guardSpots.Length; si++)
            {
                Vector2Int spot = guardSpots[si];
                if (spot.x < PlayerMin || spot.x > PlayerMax || spot.y < PlayerMin || spot.y > PlayerMax) continue;
                if (!CurrentFloorState.walkable[spot.y, spot.x]) continue;
                
                bool occupied = false;
                foreach (var kvp in CurrentFloorState.actions)
                {
                    if (kvp.Key == spot) { occupied = true; break; }
                }
                if (!occupied)
                {
                    assignedSpot = spot;
                    spotUsed = si + 1;
                    break;
                }
            }

            if (assignedSpot.HasValue)
                {
                    // 从原位置移除怪物
                    CurrentFloorState.actions.Remove(monsterPos);
                    used.Remove(monsterPos);

                    // 将怪物移动到守卫位置
                    monster.stairGuard = true;
                    monster.name = $"DEF{monster.name}";
                    
                    InitMonsterAI(monster, assignedSpot.Value);
                    
                    // 在 InitMonsterAI 之后升级属性（原版逻辑：主动攻击、警戒等级提升、检测范围扩大）
                    // 必须在 InitMonsterAI 之后设置，因为 InitMonsterAI 会覆盖这些值
                    monster.aiType = MonsterAIType.Aggressive;
                    monster.alertLevel = 2;
                    monster.detectRange = Mathf.Max(monster.detectRange, 6);
                    
                    CurrentFloorState.actions[assignedSpot.Value] = new ExploreAction
                    {
                        type = ExploreActionType.Monster,
                        title = monster.name,
                        description = "楼梯守卫",
                        monster = monster
                    };
                    used.Add(assignedSpot.Value);
                    guardsAssigned++;
                }
        }

        // 如果没有足够的候选怪物，直接生成守卫（原版回退逻辑）
        if (guardsAssigned < wantGuards)
        {
            var guardTypes = GameDataImporter.MonsterDefinitions
                .Where(m => m.zone == zone && !m.boss)
                .Select(m => m.id).ToList();
            if (guardTypes.Count == 0)
                guardTypes = GameDataImporter.MonsterDefinitions.Where(m => !m.boss).Select(m => m.id).ToList();

            for (int i = guardsAssigned; i < wantGuards; i++)
            {
                Vector2Int? assignedSpot = null;
                for (int si = spotUsed; si < guardSpots.Length; si++)
                {
                    Vector2Int spot = guardSpots[si];
                    if (spot.x < PlayerMin || spot.x > PlayerMax || spot.y < PlayerMin || spot.y > PlayerMax) continue;
                    if (!CurrentFloorState.walkable[spot.y, spot.x]) CurrentFloorState.walkable[spot.y, spot.x] = true;
                    
                    bool occupied = false;
                    foreach (var kvp in CurrentFloorState.actions)
                    {
                        if (kvp.Key == spot) { occupied = true; break; }
                    }
                    if (!occupied)
                    {
                        assignedSpot = spot;
                        spotUsed = si + 1;
                        break;
                    }
                }

                if (assignedSpot.HasValue)
                {
                    string gid = guardTypes[i % guardTypes.Count];
                    var gdef = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == gid);
                    if (string.IsNullOrEmpty(gdef.id)) continue;

                    var curveP = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, floor, GameManager.Instance.CurrentStage);
                    var guard = new MonsterRuntime
                        {
                            id = gid,
                            name = $"DEF{gdef.name}",
                            hp = Mathf.RoundToInt(gdef.hp * curveP.hpMult * 0.7f),
                            maxHp = Mathf.RoundToInt(gdef.hp * curveP.hpMult * 0.7f),
                            atk = Mathf.RoundToInt(gdef.atk * curveP.atkMult * 0.8f),
                            def = gdef.def,
                            zone = gdef.zone,
                            isBoss = false,
                            traits = gdef.traits,
                            color = gdef.color,
                            possessBaseChance = 0.6f,
                            stairGuard = true
                        };
                    InitMonsterAI(guard, assignedSpot.Value);
                    
                    // 在 InitMonsterAI 之后升级属性（原版逻辑：主动攻击、警戒等级提升、检测范围扩大）
                    // 必须在 InitMonsterAI 之后设置，因为 InitMonsterAI 会覆盖这些值
                    guard.aiType = MonsterAIType.Aggressive;
                    guard.alertLevel = 2;
                    guard.detectRange = Mathf.Max(guard.detectRange, 6);
                    CurrentFloorState.actions[assignedSpot.Value] = new ExploreAction
                    {
                        type = ExploreActionType.Monster,
                        title = guard.name,
                        description = "楼梯守卫",
                        monster = guard
                    };
                    used.Add(assignedSpot.Value);
                    guardsAssigned++;
                }
            }
        }

        if (guardsAssigned > 0 && !IsSoftHintShown("hint_guard"))
        {
            MarkSoftHintShown("hint_guard");
            AddCombatLog("<color=#ffcc00>◆ 击败楼梯守卫才能进入下一层</color>");
        }

        // 3. 祭坛（高阶抉择：新手局关闭）
        if (HasFeature(FeatureFlag.Altars) && floor % 5 == 0 && !bossFloor)
        {
            Vector2Int altarPos = PickOpenCell(used);
            CurrentFloorState.actions[altarPos] = new ExploreAction
            {
                type = ExploreActionType.Event,
                title = "🕯️ 祭坛",
                description = "净化/诅咒/祝福"
            };
            used.Add(altarPos);
        }

        // 4. 事件房（原版：40%概率）
        if (UnityEngine.Random.value < 0.4f && !bossFloor)
        {
            Vector2Int eventPos = PickOpenCell(used);
            CurrentFloorState.actions[eventPos] = new ExploreAction
            {
                type = ExploreActionType.Event,
                title = "异质事件",
                description = "菌膜、残响或污染结晶"
            };
            used.Add(eventPos);
        }

        // 5. 资源房（原版：50%概率）
        if (UnityEngine.Random.value < 0.5f && !bossFloor)
        {
            Vector2Int resPos = PickOpenCell(used);
            CurrentFloorState.actions[resPos] = new ExploreAction
            {
                type = ExploreActionType.Event,
                title = "资源室",
                description = "EP或金币"
            };
            used.Add(resPos);
        }

        // 7. 特殊楼层图块 (由 SpecialFloorSystem 分配的 Rest/Treasure/Trap/Mystery/BossRush)
        var sfType = SpecialFloorSystem.Instance?.GetSpecialFloorType(floor) ?? SpecialFloorSystem.SpecialFloorType.None;
        if (sfType == SpecialFloorSystem.SpecialFloorType.Rest
            || sfType == SpecialFloorSystem.SpecialFloorType.Treasure
            || sfType == SpecialFloorSystem.SpecialFloorType.Trap
            || sfType == SpecialFloorSystem.SpecialFloorType.Mystery)
        {
            Vector2Int sfPos = PickOpenCell(used);
            CurrentFloorState.actions[sfPos] = new ExploreAction
            {
                type = ExploreActionType.Event,
                title = SpecialFloorSystem.Instance.GetSpecialFloorName(floor),
                description = ""
            };
            used.Add(sfPos);
        }
        else if (HasFeature(FeatureFlag.WaveDefense) && sfType == SpecialFloorSystem.SpecialFloorType.BossRush)
        {
            Vector2Int brPos = PickOpenCell(used);
            CurrentFloorState.actions[brPos] = new ExploreAction
            {
                type = ExploreActionType.Event,
                title = "ATK 波次挑战",
                description = "连续击败多波敌人"
            };
            used.Add(brPos);
        }

        // 8. 签名对怪物的即时效果（原版 onEnter 直接改怪物属性）
        if (ActiveSignature != null)
        {
            // 单挑：选ATK最高的怪物，其他全移除，属性×3
            if (ActiveSignature.isDuel)
            {
                MonsterRuntime best = null;
                Vector2Int bestPos = Vector2Int.zero;
                var toRemove = new List<Vector2Int>();
                foreach (var kvp in CurrentFloorState.actions)
                {
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null)
                    {
                        if (best == null || kvp.Value.monster.atk > best.atk)
                        {
                            if (best != null) toRemove.Add(bestPos);
                            best = kvp.Value.monster;
                            bestPos = kvp.Key;
                        }
                        else
                        {
                            toRemove.Add(kvp.Key);
                        }
                    }
                }
                foreach (var pos in toRemove)
                {
                    CurrentFloorState.actions[pos] = new ExploreAction { consumed = true };
                }
                if (best != null)
                {
                    best.maxHp *= 3; best.hp = best.maxHp; best.atk *= 3; best.def *= 3;
                    best.name = "精英 " + best.name; best._elite = true;
                    best.color = new Color(1f, 0.3f, 0.1f);
                }
            }

            // 巨人化：原版 onEnter 直接改活怪物的 HP×2 和 ATK×1.5
            if (ActiveSignature.hpMult > 0 || ActiveSignature.atkMult > 0)
            {
                float hm = ActiveSignature.hpMult > 0 ? ActiveSignature.hpMult : 1f;
                float am = ActiveSignature.atkMult > 0 ? ActiveSignature.atkMult : 1f;
                if (hm != 1f || am != 1f)
                {
                    foreach (var kvp in CurrentFloorState.actions)
                    {
                        if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null)
                        {
                            var m = kvp.Value.monster;
                            m.maxHp = Mathf.RoundToInt(m.maxHp * hm);
                            m.hp = Mathf.RoundToInt(m.hp * hm);
                            m.atk = Mathf.FloorToInt(m.atk * am);
                        }
                    }
                }
            }

            // 毒雾/污染风暴：怪物 ATK 乘以系数
            if (ActiveSignature.monsterAtkMult > 0 && ActiveSignature.monsterAtkMult < 1f)
            {
                foreach (var kvp in CurrentFloorState.actions)
                {
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null)
                        kvp.Value.monster.atk = Mathf.Max(1, Mathf.FloorToInt(kvp.Value.monster.atk * ActiveSignature.monsterAtkMult));
                }
            }

            // 小人国：怪物 HP÷2，数量翻倍
            if (ActiveSignature.monsterHpHalf)
            {
                // 先 HP÷2
                foreach (var kvp in CurrentFloorState.actions)
                {
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null)
                    {
                        kvp.Value.monster.maxHp = Mathf.Max(1, kvp.Value.monster.maxHp / 2);
                        kvp.Value.monster.hp = Mathf.Min(kvp.Value.monster.hp, kvp.Value.monster.maxHp);
                    }
                }
                // 克隆怪物
                var clones = new List<KeyValuePair<Vector2Int, ExploreAction>>();
                foreach (var kvp in CurrentFloorState.actions)
                {
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null && !kvp.Value.monster.isBoss)
                    {
                        Vector2Int clonePos = PickOpenCell(used);
                        var orig = kvp.Value.monster;
                        var clone = new MonsterRuntime
                        {
                            id = orig.id + "_clone", name = orig.name, hp = orig.hp, maxHp = orig.maxHp,
                            atk = orig.atk, def = orig.def, zone = orig.zone, isBoss = false,
                            traits = orig.traits, axes = orig.axes, color = orig.color,
                            possessBaseChance = orig.possessBaseChance, _elite = orig._elite,
                            _ambush = false, _possessWindowUsed = false, _breakWindowDone = false
                        };
                        clones.Add(new KeyValuePair<Vector2Int, ExploreAction>(clonePos, new ExploreAction
                        {
                            type = ExploreActionType.Monster, title = clone.name,
                            description = string.Join(" / ", clone.traits ?? Array.Empty<string>()), monster = clone
                        }));
                        used.Add(clonePos);
                    }
                }
                foreach (var c in clones) CurrentFloorState.actions[c.Key] = c.Value;
            }

            // 猎杀令：选定悬赏目标
            if (ActiveSignature.id == "bountyHunt")
            {
                var alive = new List<MonsterRuntime>();
                foreach (var kvp in CurrentFloorState.actions)
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null && !kvp.Value.monster.isBoss)
                        alive.Add(kvp.Value.monster);
                if (alive.Count > 0)
                {
                    var target = alive[UnityEngine.Random.Range(0, alive.Count)];
                    BountyTargetId = target.id;
                    BountyTargetName = target.name;
                    AddCombatLog($"巨 猎杀令: 击杀 {target.name} 奖励500EP!");
                }
            }

            // 审判：按ATK从弱到强排序
            if (ActiveSignature.id == "judgment")
            {
                var alive = new List<MonsterRuntime>();
                foreach (var kvp in CurrentFloorState.actions)
                    if (kvp.Value.type == ExploreActionType.Monster && kvp.Value.monster != null)
                        alive.Add(kvp.Value.monster);
                alive.Sort((a, b) => a.atk.CompareTo(b.atk));
                _judgmentKillOrder = new List<string>();
                foreach (var m in alive) _judgmentKillOrder.Add(m.id);
                _judgmentKillIdx = 0;
                if (alive.Count > 0) AddCombatLog(" 审判: 从弱到强击杀可获得额外EP!");
            }
        }
    }

    private void SeedTutorialFloor(HashSet<Vector2Int> used)
    {
        // 教程走廊：玩家(6,6) -> 楼梯(10,6)
        int playerY = CurrentFloorState.playerPos.y;
        int exitX = CurrentFloorState.exitPos.x;
        int playerX = CurrentFloorState.playerPos.x;

        // 确保走廊是通的（沿y=6的水平通道）
        for (int x = playerX + 1; x <= exitX; x++)
        {
            CurrentFloorState.walkable[playerY, x] = true;
        }

        // 扫描玩家东侧可走的路径
        List<int> path = new List<int>();
        for (int cx = playerX + 1; cx < MapSize; cx++)
        {
            if (CurrentFloorState.walkable[playerY, cx])
                path.Add(cx);
        }

        // 1. 虚弱实验鼠 - 路径首格（紧邻玩家，先打一只学操作）
        int ratX = path.Count > 0 ? path[0] : playerX + 1;
        Vector2Int ratPos = new Vector2Int(ratX, playerY);
        
        // 强制鼠位置为地板
        CurrentFloorState.walkable[ratPos.y, ratPos.x] = true;
        
        var rat = CreateTutorialMonster("rat", 15, 15, -5, -1, "#8b4513");
        CurrentFloorState.actions[ratPos] = new ExploreAction
        {
            type = ExploreActionType.Monster,
            title = rat.name,
            description = string.Join(" / ", rat.traits ?? Array.Empty<string>()),
            monster = rat
        };
        used.Add(ratPos);

        // 2. 看门犬 - 路径中段，附身后玩家在此位置，需向东打通楼梯口
        // 确保狗在鼠的后面，且距离至少2格，同时不超过exitX-2（给守卫留位置）
        int minDogX = ratX + 2;
        int maxDogX = exitX - 2;
        int dogX = Math.Clamp(minDogX + 1, minDogX, maxDogX);
        
        Vector2Int dogPos = new Vector2Int(dogX, playerY);
        
        // 强制狗位置为地板
        CurrentFloorState.walkable[dogPos.y, dogPos.x] = true;
        
        int dogHp = 1;
        var dog = CreateTutorialMonster("dog", dogHp, 80, 0, 0, null);
        CurrentFloorState.actions[dogPos] = new ExploreAction
        {
            type = ExploreActionType.Monster,
            title = dog.name,
            description = string.Join(" / ", dog.traits ?? Array.Empty<string>()),
            monster = dog
        };
        used.Add(dogPos);

        // 3. 楼梯守卫 - 守住楼梯口，3个（原版：(9,6)直接挡路，(10,5)(10,7)侧翼）
        var guardPositions = new List<Vector2Int>
        {
            new Vector2Int(exitX - 1, playerY),      // (9,6) 直接挡路
            new Vector2Int(exitX, playerY - 1),      // (10,5) 侧翼
            new Vector2Int(exitX, playerY + 1)       // (10,7) 侧翼
        };

        // 强制守卫位置为地板（教学保证可放置）
        foreach (var pos in guardPositions)
        {
            if (pos.y >= 0 && pos.y < MapSize && pos.x >= 0 && pos.x < MapSize)
            {
                CurrentFloorState.walkable[pos.y, pos.x] = true;
            }
        }

        // 获取zone-1的怪物类型（排除rat和dog）
        var guardTypes = GameDataImporter.MonsterDefinitions
            .Where(m => m.zone == 1 && !m.boss && m.id != "rat" && m.id != "dog")
            .Select(m => m.id)
            .ToList();

        int gPlaced = 0;
        foreach (var guardPos in guardPositions)
        {
            // 跳过已被占用的位置
            if (guardPos.x == ratPos.x && guardPos.y == ratPos.y) continue;
            if (guardPos.x == dogPos.x && guardPos.y == dogPos.y) continue;
            if (used.Any(u => u.x == guardPos.x && u.y == guardPos.y)) continue;
            if (guardPos.x < 0 || guardPos.x >= MapSize || guardPos.y < 0 || guardPos.y >= MapSize) continue;

            string guardType = guardTypes[gPlaced % guardTypes.Count];
            var guardDef = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == guardType);
            if (guardDef.Equals(default)) continue;

            // 守卫属性削弱：HP 60% / ATK 70%（适配看门犬玩家）
            int guardHp = Mathf.Max(8, Mathf.RoundToInt(guardDef.hp * 0.6f));
            int guardAtk = Mathf.Max(2, Mathf.RoundToInt(guardDef.atk * 0.7f));

            var guard = new MonsterRuntime
            {
                id = guardType,
                name = $"守卫·{guardDef.name}",
                hp = guardHp,
                maxHp = guardHp,
                atk = guardAtk,
                def = guardDef.def,
                zone = guardDef.zone,
                isBoss = false,
                traits = guardDef.traits,
                axes = guardDef.axes,
                color = guardDef.color,
                possessBaseChance = 0.6f,
                phaseIndex = 0,
                stairGuard = true
            };

            CurrentFloorState.actions[guardPos] = new ExploreAction
            {
                type = ExploreActionType.Monster,
                title = guard.name,
                description = string.Join(" / ", guard.traits ?? Array.Empty<string>()),
                monster = guard
            };
            used.Add(guardPos);
            gPlaced++;
        }
    }

    private bool IsValidPosition(Vector2Int pos, HashSet<Vector2Int> used)
    {
        if (pos.x < PlayerMin || pos.x > PlayerMax || pos.y < PlayerMin || pos.y > PlayerMax) return false;
        if (!CurrentFloorState.walkable[pos.y, pos.x]) return false;
        if (used.Contains(pos)) return false;
        return true;
    }

    private MonsterRuntime CreateTutorialMonster(string id, int hp, int maxHp, int atkMod, int defMod, string colorHex)
    {
        var def = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == id);
        if (def.Equals(default))
        {
            return new MonsterRuntime { id = id, name = id, hp = hp, maxHp = maxHp > 0 ? maxHp : hp };
        }

        int finalHp = hp > 0 ? hp : def.hp;
        int finalMaxHp = maxHp > 0 ? maxHp : def.hp;

        Color finalColor = def.color;
        if (!string.IsNullOrEmpty(colorHex))
        {
            ColorUtility.TryParseHtmlString(colorHex, out finalColor);
        }

        int finalDef = def.def + defMod;
        
        return new MonsterRuntime
        {
            id = def.id,
            name = def.name,
            hp = finalHp,
            maxHp = finalMaxHp,
            atk = def.atk + atkMod,
            def = finalDef,
            zone = def.zone,
            isBoss = def.boss,
            traits = def.traits,
            axes = def.axes,
            color = finalColor,
            possessBaseChance = 0.6f,
            phaseIndex = 0,
            _intent = null,
            _intentAtkBuff = 0f,
            _stunned = false,
            _netStunTurns = 0,
            _ambush = false, // 教程怪物不伏击
            _elite = false,
            _possessWindowUsed = false,
            _breakWindowDone = false
        };
    }

    private MonsterRuntime CreateMonsterForFloor(int zone, int floor, bool forceBoss)
    {
        // 最终层Boss：零号容器
        if (forceBoss && floor == GameManager.Instance.MaxFloor && BossAIManager.Instance != null)
        {
            var zeroBoss = BossAIManager.Instance.CreateZeroContainerBoss(floor);
            if (zeroBoss != null) return zeroBoss;
        }

        var pool = GameDataImporter.MonsterDefinitions
            .Where(m => forceBoss ? m.boss && m.zone == zone : !m.boss && m.zone == zone)
            .ToList();
        if (pool.Count == 0)
        {
            pool = GameDataImporter.MonsterDefinitions.Where(m => forceBoss ? m.boss : !m.boss).ToList();
        }

        var baseDef = pool[UnityEngine.Random.Range(0, pool.Count)];
        var curve = ModeFloorCurves.GetParams(GameManager.Instance.CurrentMode, floor, GameManager.Instance.CurrentStage);

        // Elite check from curve params
        bool isElite = !forceBoss && floor >= 5 && UnityEngine.Random.value < curve.eliteRate;

        float eliteMult = isElite ? 1.6f : 1f;
        float eliteAtkMult = isElite ? 1.4f : 1f;
        string name = baseDef.name;
        if (isElite) name = "精英 " + name;

        // 原项目公式: mHp = Math.max(20, Math.floor(pHp * _curve.hpScale * (0.8 + Math.random() * 0.4)))
        // mAtk = Math.max(3, Math.floor(pAtk * _curve.atkScale * (0.8 + Math.random() * 0.4)))
        float randomMult = 0.8f + UnityEngine.Random.value * 0.4f;
        int monsterHp = Mathf.Max(20, Mathf.RoundToInt(baseDef.hp * curve.hpMult * randomMult * eliteMult));
        int monsterAtk = Mathf.Max(3, Mathf.RoundToInt(baseDef.atk * curve.atkMult * randomMult * eliteAtkMult));
        int monsterMaxHp = monsterHp;
        // DEF 也走 curve.atkMult（之前是独立线性 floorDefMult = 1 + floor×0.18，后期完全碾压玩家）
        // zone 1~5 原始怪物的 DEF/ATK 比例是稳定的，让两者共用曲线就能保持比例
        int monsterDef = Mathf.Max(1, Mathf.RoundToInt(baseDef.def * curve.atkMult * randomMult));
        if (isElite) monsterDef = Mathf.RoundToInt(monsterDef * 1.3f);

        // Tutorial: 看门犬教程阶段 — 正常 HP 让玩家多打几轮, 有机会触发附身
        if (IsInTutorial && floor == 1 && baseDef.id == "dog")
        {
            monsterHp = Mathf.Max(monsterHp, 60);
            monsterMaxHp = monsterHp;
            monsterAtk = Mathf.Min(monsterAtk, 6); // 教程里怪也别太凶
        }

        return new MonsterRuntime
        {
            id = baseDef.id,
            name = name,
            hp = monsterHp,
            maxHp = monsterMaxHp,
            atk = monsterAtk,
            def = monsterDef,
            zone = baseDef.zone,
            isBoss = baseDef.boss,
            traits = baseDef.traits,
            axes = baseDef.axes,
            color = isElite ? new Color(1f, 0.85f, 0.2f) : baseDef.color,
            possessBaseChance = 0.6f,
            phaseIndex = 0,
            _intent = null,
            _intentAtkBuff = 0f,
            _stunned = false,
            _netStunTurns = 0,
            _ambush = UnityEngine.Random.value < 0.1f,
            _elite = isElite,
            _possessWindowUsed = false,
            _breakWindowDone = false
        };
    }

    private void InitMonsterAI(MonsterRuntime m, Vector2Int pos)
    {
        m.x = pos.x;
        m.y = pos.y;
        m.prevX = pos.x;
        m.prevY = pos.y;
        m.homeX = pos.x;
        m.homeY = pos.y;
        m.hasInitializedAI = true;

        // ★ 套装强度动态补偿: 玩家激活套装 ΣpowerTier 越高, 怪物 HP/ATK 按档加成.
        //   分层: 3 件套=初级成型(tier 2), 4 件套=进阶(tier 3), 5 件终极套(tier 4, 可叠小件至 5+).
        //   系数 (hp +6%/档, atk +5%/档, Σtier 上限 8): 终极套玩家 (tier 5-8) 怪 +30-48% HP —
        //   套装爽点保留, 打怪压力同步上升, 防止数值滚雪球单方面碾压.
        var bas = BioAssemblySystem.Instance;
        if (bas != null)
        {
            int tier = Mathf.Min(8, bas.ComboPowerTier());
            if (tier > 0)
            {
                float hpMul = 1f + 0.06f * tier;
                float atkMul = 1f + 0.05f * tier;
                m.hp = Mathf.Max(10, Mathf.RoundToInt(m.hp * hpMul));
                m.maxHp = Mathf.Max(m.hp, Mathf.RoundToInt(m.maxHp * hpMul));
                m.atk = Mathf.Max(1, Mathf.RoundToInt(m.atk * atkMul));
            }
        }

        // ★ 投放节奏: 第 1 轮 Boss = 教学检定战, HP/ATK 放宽 15% (新手建立信心, docs/系统投放节奏表.md 步骤4)
        if (m.isBoss && (GameManager.Instance?.CurrentStage ?? 1) <= 1)
        {
            m.hp = Mathf.Max(10, Mathf.RoundToInt(m.hp * 0.85f));
            m.maxHp = Mathf.Max(m.hp, Mathf.RoundToInt(m.maxHp * 0.85f));
            m.atk = Mathf.Max(1, Mathf.RoundToInt(m.atk * 0.85f));
        }

        var template = new MonsterTemplate
        {
            id = m.id, name = m.name, hp = m.hp, atk = m.atk, def = m.def,
            zone = m.zone, boss = m.isBoss, color = m.color,
            traits = m.traits != null ? new System.Collections.Generic.List<string>(m.traits) : new System.Collections.Generic.List<string>(),
            axes = m.axes != null ? new System.Collections.Generic.List<string>(m.axes) : new System.Collections.Generic.List<string>()
        };
        m.aiType = MonsterAISystem.GetMonsterAI(template);
        m.detectRange = MonsterAISystem.GetMonsterDetectRange(template);
    }

    private void TickMonsterAI()
    {
        if (CurrentFloorState == null || CurrentScreen != RunScreen.Exploration) return;
        var playerPos = CurrentFloorState.playerPos;
        var toMove = new System.Collections.Generic.List<(Vector2Int oldPos, ExploreAction action)>();

        foreach (var kvp in CurrentFloorState.actions)
        {
            if (kvp.Value.type != ExploreActionType.Monster || kvp.Value.consumed) continue;
            var m = kvp.Value.monster;
            if (m == null || !m.hasInitializedAI) continue;
            if (m.isTutorialPinned || m.stairGuard) continue;

            int dist = Mathf.Abs(playerPos.x - m.x) + Mathf.Abs(playerPos.y - m.y);

            switch (m.aiType)
            {
                case MonsterAIType.Idle:
                    break;
                case MonsterAIType.Patrol:
                    if (dist <= m.detectRange)
                        toMove.Add((kvp.Key, kvp.Value));
                    break;
                case MonsterAIType.Aggressive:
                    if (dist <= m.detectRange + 2)
                        toMove.Add((kvp.Key, kvp.Value));
                    break;
                case MonsterAIType.Ambush:
                    if (dist <= 2)
                        toMove.Add((kvp.Key, kvp.Value));
                    break;
            }
        }

        foreach (var (oldPos, action) in toMove)
        {
            var m = action.monster;
            int oldX = m.x, oldY = m.y;
            MonsterAISystem.MoveMonsterToward(m, playerPos.x, playerPos.y);

            if (m.x != oldX || m.y != oldY)
            {
                var newPos = new Vector2Int(m.x, m.y);
                if (!CurrentFloorState.walkable[m.y, m.x] ||
                    CurrentFloorState.actions.ContainsKey(newPos))
                {
                    m.x = oldX; m.y = oldY;
                    m.prevX = oldX; m.prevY = oldY;
                    continue;
                }
                CurrentFloorState.actions.Remove(oldPos);
                CurrentFloorState.actions[newPos] = action;
            }
        }
    }

    private float GetEnemyScaleForFloor(int floor, GameMode mode)
    {
        return ModeFloorCurves.GetParams(mode, floor, GameManager.Instance.CurrentStage).hpMult;
    }

    private int GetZoneForFloor(int floor, GameMode mode)
    {
        return ModeFloorCurves.GetZone(mode, floor);
    }

    private int GetMonsterCountForModeFloor(int floor, GameMode mode)
    {
        return ModeFloorCurves.GetParams(mode, floor, GameManager.Instance.CurrentStage).monsterCount;
    }

}