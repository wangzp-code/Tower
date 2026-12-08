using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using BioAssembly;

public partial class CompleteGameSystem
{
    public void Move(Vector2Int dir)
    {
        if (CurrentFloorState == null) return;
        // 地图数据约定: y=0 是屏幕顶部, y=12 是底部 (row-0-top)
        // Unity Vector2Int.up = (0,1) 是 y+1, 跟数据约定相反 → 取反
        dir = new Vector2Int(dir.x, -dir.y);
        var target = CurrentFloorState.playerPos + dir;

        if (target.x < 0 || target.x >= MapSize || target.y < 0 || target.y >= MapSize) return;
        if (!CurrentFloorState.walkable[target.y, target.x])
        {
            StorySystem.Instance?.CheckHiddenStory("wall_bump");
            return;
        }

        // 在更新位置之前，先检查目标位置是否有需要处理的事件
        // 这样可以防止玩家穿过怪物
        if (CurrentFloorState.actions.TryGetValue(target, out var action) && !action.consumed)
        {
            // 新手引导：检查是否按顺序进行
            if (ForceTutorial && GameManager.Instance.CurrentFloor == 1 && action.type == ExploreActionType.Monster)
            {
                if (TutorialStage == 0 && action.monster.id != "rat" && GameManager.Instance.Player.totalKillsThisRun == 0)
                {
                    LastMessage = "先去攻击那只虚弱实验鼠！了解战斗基础操作";
                    AddCombatLog("<color=#ff8c00>⚠ 请先攻击前方的虚弱实验鼠，了解战斗基础操作</color>");
                    return;
                }
                if (TutorialStage == 0 && action.monster.id != "dog" && GameManager.Instance.Player.totalKillsThisRun > 0)
                {
                    LastMessage = "去附身那只看门犬！学习核心机制";
                    AddCombatLog("<color=#ff8c00>⚠ 请去附身看门犬，学习核心附身机制</color>");
                    return;
                }
            }
        }

        CurrentFloorState.playerPos = target;
        CurrentFloorState.stepsTaken++;
        AudioManager.Instance?.PlaySFX("move");
        CheckTutorial("move");

        // 再生之地/饥饿沼泽：每步回复 HP
        if (ActiveSignature != null && ActiveSignature.regenPerStep > 0)
        {
            var rp = GameManager.Instance.Player;
            int regen = Mathf.Max(1, Mathf.RoundToInt(rp.maxHp * ActiveSignature.regenPerStep));
            rp.hp = Mathf.Min(rp.maxHp, rp.hp + regen);
        }

        // 毒雾弥漫：每步+污染
        if (ActiveSignature != null && ActiveSignature.polPerStep > 0)
        {
            PollutionSystem.Instance?.GainPollution(ActiveSignature.polPerStep);
        }

        // 污染风暴：每10步+5污染
        if (ActiveSignature != null && ActiveSignature.id == "pollutionStorm")
        {
            _polStormSteps++;
            if (_polStormSteps >= 10)
            {
                _polStormSteps = 0;
                PollutionSystem.Instance?.GainPollution(5);
                AddCombatLog("污染风暴 — 污染+5");
            }
        }

        // 黑暗降临：视野缩小
        int effectiveRadius = GameManager.Instance.Player.classFogRadius;
        if (ActiveSignature != null && ActiveSignature.fogRadius > 0)
            effectiveRadius = ActiveSignature.fogRadius;
        if (ActiveChallengeModifier != null && ActiveChallengeModifier.fog)
            effectiveRadius = Mathf.Max(1, effectiveRadius - 1);
        RevealAround(target, effectiveRadius);

        if (CurrentFloorState.actions.TryGetValue(target, out var targetAction) && !targetAction.consumed)
        {
            // 和平区：怪物不拦路，但记录位置以便玩家主动攻击
            if (ActiveSignature != null && ActiveSignature.peacefulMonsters
                && targetAction.type == ExploreActionType.Monster && targetAction.monster != null)
            {
                LastMessage = $"DEF {targetAction.monster.name} 不具敌意。";
                _peacefulMonsterPos = target;
            }
            else
            {
                ResolveExploreAction(targetAction, target);
                _peacefulMonsterPos = null;
            }
        }
        else if (target == CurrentFloorState.exitPos)
        {
            // ForceTutorial 只拦 S0 未完成就下楼（必须先学会移动+攻击）
            // F1 之后不再强制附身才能下楼 — 附身是可选路线，给玩家自由
            if (ForceTutorial && TutorialStage < 1 && CurrentFloorState.floor == 1)
            {
                LastMessage = "先击败一只怪物再下楼 — 熟悉战斗";
                AddCombatLog("<color=#ff8c00>➤ 先在本层完成一次战斗再下楼</color>");
                return;
            }
            bool allGuardsDefeated = CheckAllFloorGuardsDefeated();
            if (!allGuardsDefeated)
            {
                LastMessage = "楼梯守卫仍在坚守！清除所有守卫才能前进。";
                AddCombatLog("<color=#ff8c00>⚠ 楼梯守卫仍在坚守！</color>");
                return;
            }
            AdvanceFloor();
        }

        DismissTutorial("move");
        TickMonsterAI();
        GameManager.Instance.NotifyPlayerStatsChanged();
        StorySystem.Instance?.CheckHiddenStory("move");
    }

    private bool CheckAllFloorGuardsDefeated()
    {
        // 检查所有标记为楼梯守卫的怪物是否都已被击败（原版：检查所有 _stairGuard 怪物）
        foreach (var action in CurrentFloorState.actions.Values)
        {
            if (action.type == ExploreActionType.Monster && 
                !action.consumed &&
                action.monster != null &&
                action.monster.stairGuard) // 只检查标记为楼梯守卫的怪物
            {
                return false; // 还有守卫存活
            }
        }
        
        return true; // 所有守卫都被击败
    }

    public void ExploreCurrentTile()
    {
        if (CurrentFloorState == null) return;
        var pos = CurrentFloorState.playerPos;

        if (CurrentFloorState.actions.TryGetValue(pos, out var action) && !action.consumed)
        {
            ResolveExploreAction(action, pos);
        }
    }

    private void RevealAround(Vector2Int center, int radius)
    {
        if (CurrentFloorState == null) return;
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                int nx = center.x + dx;
                int ny = center.y + dy;
                if (nx >= 0 && nx < MapSize && ny >= 0 && ny < MapSize)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) <= radius)
                        CurrentFloorState.discovered[ny, nx] = true;
                }
            }
        }
    }

    private void ResolveExploreAction(ExploreAction action, Vector2Int pos)
    {
        switch (action.type)
        {
            case ExploreActionType.Monster:
                bool combatStarted = StartCombat(action.monster);
                if (combatStarted)
                {
                    action.consumed = true;
                    LastMessage = $"遭遇 {action.monster.name}。";
                }
                break;
            case ExploreActionType.Event:
                action.consumed = true;
                if (action.title != null && action.title.Contains("波次挑战"))
                    StartWaveDefense();
                else
                {
                    CanvasUIManager.Instance?.ShowPickupAnimation("", pos);
                    StartCoroutine(DelayedTriggerEvent(action));
                }
                break;
            case ExploreActionType.Fragment:
                action.consumed = true;
                CanvasUIManager.Instance?.ShowPickupAnimation("", pos);
                AudioManager.Instance?.PlaySFX("pickup");
                StartCoroutine(DelayedTriggerFragment());
                break;
        }
    }
    
    System.Collections.IEnumerator DelayedTriggerEvent(ExploreAction action)
    {
        yield return new WaitForSeconds(0.6f);
        TriggerSpecialFloorOrEvent(action);
    }
    
    System.Collections.IEnumerator DelayedTriggerFragment()
    {
        yield return new WaitForSeconds(0.6f);
        TriggerFragmentChoice();
    }

    private void TriggerSpecialFloorOrEvent(ExploreAction action)
    {
        var sfType = SpecialFloorSystem.Instance?.GetSpecialFloorType(GameManager.Instance.CurrentFloor)
                     ?? SpecialFloorSystem.SpecialFloorType.None;

        if (action.title != null && sfType != SpecialFloorSystem.SpecialFloorType.None)
        {
            var p = GameManager.Instance.Player;
            switch (sfType)
            {
                case SpecialFloorSystem.SpecialFloorType.Rest:
                    int healAmount = Mathf.FloorToInt(p.maxHp * 0.3f);
                    p.hp = Mathf.Min(p.maxHp, p.hp + healAmount);
                    LastMessage = $"DEF 休息回复 {healAmount} HP";
                    return;
                case SpecialFloorSystem.SpecialFloorType.Treasure:
                    int floor = GameManager.Instance.CurrentFloor;
                    int ep = 50 + floor * 10 + UnityEngine.Random.Range(0, 51);
                    p.evolutionPoints += ep;
                    LastMessage = $"DEF 发现宝藏！+{ep}EP";
                    return;
                case SpecialFloorSystem.SpecialFloorType.Trap:
                    int damage = Mathf.FloorToInt(p.maxHp * 0.15f);
                    p.hp = Mathf.Max(1, p.hp - damage);
                    LastMessage = $"⚠️ 触发陷阱！受到 {damage} 点伤害";
                    ScreenEffectsManager.Instance?.FlashDamage();
                    if (p.hp <= 0) { OnPlayerDefeated(); return; }
                    return;
                case SpecialFloorSystem.SpecialFloorType.Mystery:
                    TriggerMysteryRoom();
                    return;
            }
        }

        var floorEventMgr = FloorEventManager.Instance;
        if (floorEventMgr != null && !floorEventMgr.HasActiveEvent())
        {
            var floorEvent = floorEventMgr.TryTriggerEvent(GameManager.Instance.CurrentFloor);
            if (floorEvent != null)
            {
                AddCombatLog($"<color=#ffd700> 发现物品：{floorEvent.name}</color>");
                CanvasUIManager.Instance?.ShowFloorEventPanel();
                return;
            }
        }
        else if (floorEventMgr != null && floorEventMgr.HasActiveEvent())
        {
            CanvasUIManager.Instance?.ShowFloorEventPanel();
            return;
        }

        TriggerRandomEvent();
    }

    private void TriggerMysteryRoom()
    {
        var p = GameManager.Instance.Player;
        int rand = UnityEngine.Random.Range(0, 6);
        switch (rand)
        {
            case 0:
                int heal = Mathf.FloorToInt(p.maxHp * 0.25f);
                p.hp = Mathf.Min(p.maxHp, p.hp + heal);
                LastMessage = $"★ 神秘祝福！回复 {heal} HP";
                break;
            case 1:
                p.attack += 2; p.defense += 2;
                LastMessage = "神秘力量！攻击+2 防御+2";
                break;
            case 2:
                p.evolutionPoints += 100;
                LastMessage = "ATK 神秘馈赠！+100EP";
                break;
            case 3:
                PollutionSystem.Instance?.GainPollution(15f);
                LastMessage = "[辐] 神秘腐蚀！污染+15%";
                break;
            case 4:
                int dmg = Mathf.FloorToInt(p.maxHp * 0.2f);
                p.hp = Mathf.Max(1, p.hp - dmg);
                LastMessage = $"巨 神秘攻击！受到 {dmg} 点伤害";
                break;
            case 5:
                int bonusEp = UnityEngine.Random.Range(80, 160);
                p.evolutionPoints += bonusEp;
                LastMessage = $"ATK 神秘宝箱！获得 {bonusEp} EP";
                break;
        }
    }

    private void TriggerRandomEvent()
    {
        float roll = UnityEngine.Random.value;
        float trapChance = 0.2f;

        if (roll < trapChance)
        {
            int damage = Mathf.RoundToInt(GameManager.Instance.Player.maxHp * 0.1f);
            GameManager.Instance.Player.hp -= damage;
            GameManager.Instance.Player.hp = Mathf.Max(0, GameManager.Instance.Player.hp);
            LastMessage = $"踩到陷阱！受到 {damage} 点伤害。";
            ScreenEffectsManager.Instance?.FlashDamage();
            if (GameManager.Instance.Player.hp <= 0)
            {
                OnPlayerDefeated();
                return;
            }
        }
        else if (roll < trapChance + 0.15f)
        {
            int bonusEp = 10 + GameManager.Instance.CurrentFloor * 3;
            GameManager.Instance.Player.evolutionPoints += bonusEp;
            LastMessage = $"发现进化能量！获得 {bonusEp} EP。";
        }
        else if (roll < trapChance + 0.25f)
        {
            int heal = Mathf.RoundToInt(GameManager.Instance.Player.maxHp * 0.15f);
            GameManager.Instance.Player.hp = Mathf.Min(GameManager.Instance.Player.maxHp, GameManager.Instance.Player.hp + heal);
            LastMessage = $"找到治疗者！回复 {heal} HP。";
        }
        else
        {
            LastMessage = "这一带什么都没有...";
        }

        GameManager.Instance.NotifyPlayerStatsChanged();
    }

}