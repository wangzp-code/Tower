using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class CanvasUIManager
{
    public void SyncCombat(CompleteGameSystem gs, GameManager.PlayerData p)
    {
        // === ParasiteBackground Shader 动态楼层主题 (仅楼层变化时更新 Material) ===
        if (_cBgShaderOverlay != null)
        {
            int floor = GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1;
            if (floor != _cBgShaderFloor)
            {
                _cBgShaderFloor = floor;
                var bgMat = ShaderMaterialManager.Instance != null
                    ? ShaderMaterialManager.Instance.GetFloorBackgroundMat(floor)
                    : null;
                if (bgMat != null) _cBgShaderOverlay.material = bgMat;
            }
        }

        // Player card - name + HP + ATK/DEF + form
        string pName = p.currentFormId=="human" ? CName(p.selectedClass) : MName(p.currentFormId);
        ST(_cPName, pName);
        
        bool isPossessed = p.currentFormId != "human";
        
        if (_cPName) 
            _cPName.color = isPossessed ? new Color(0f, 1f, 0.816f) : ParasiteTowerColorScheme.GetClassPrimaryColor(p.selectedClass);
        
        if (_cPCardOutline)
        {
            if (isPossessed)
            {
                // ★ 降低已附身卡片 Outline 强度 — 之前 0.80 alpha + distance(2,2) 太粗
                _cPCardOutline.effectColor = new Color(0.15f, 0.85f, 0.72f, 0.55f);
                _cPCardOutline.effectDistance = new Vector2(1.5f, 1.5f);
            }
            else
            {
                var cc = ParasiteTowerColorScheme.GetClassPrimaryColor(p.selectedClass);
                _cPCardOutline.effectColor = new Color(cc.r, cc.g, cc.b, 0.40f);
                _cPCardOutline.effectDistance = new Vector2(1, 1);
            }
        }
        
        if (_cPCardBg)
        {
            if (isPossessed)
            {
                // 已禁用呼吸: 固定背景色
                _cPCardBg.color = ParasiteTowerColorScheme.NearBlack;
            }
            else
            {
                _cPCardBg.color = new Color(0.08f, 0.06f, 0.14f, 0.75f);
            }
        }
        float hr=(float)p.hp/Mathf.Max(1,p.maxHp);
        if(_cPHpFill)
        {
            _playerHpDisplay = Mathf.Lerp(_playerHpDisplay, hr, Time.deltaTime * 8f);
            if (Mathf.Abs(_playerHpDisplay - hr) < 0.005f) _playerHpDisplay = hr;
            _cPHpFill.fillAmount=_playerHpDisplay;
            if (_cPHpFill.material != null && _cPHpFill.material.HasProperty("_FillAmount"))
            {
                ShaderMaterialManager.Instance?.UpdateHpBarFill(_cPHpFill, _playerHpDisplay);
                _cPHpFill.color = Color.white; // Shader 忽略此值, 但保持一致
            }
            else
            {
                // 没有 Shader material → 用 Image.color 渲染, 但只在阈值跨限时改, 避免每帧写
                Color targetColor = hr>0.6f?ParasiteTowerColorScheme.HpFillBaseHigh:hr>0.3f?ParasiteTowerColorScheme.HpFillBaseMid:ParasiteTowerColorScheme.HpFillBaseLow;
                if (_pColorDirty || targetColor != _pLastHpColor)
                {
                    _cPHpFill.color = targetColor;
                    _pLastHpColor = targetColor;
                    _pColorDirty = false;
                }
            }
            if (_lastPlayerHp >= 0 && p.hp < _lastPlayerHp)
            {
                int dmgDelta = _lastPlayerHp - p.hp;
                if (dmgDelta >= 1)
                {
                    // 防重入: 停掉上一个 Flash 再开新的
                    if (_pHpFlash != null) { StopCoroutine(_pHpFlash); _pHpFlash = null; }
                    _pHpFlash = StartCoroutine(UIAnimationSystem.Flash(_cPHpFill, Color.white, 0.12f, 1));
                    DamageNumberPool.Instance?.SpawnDamage(dmgDelta, false);
                    ScreenEffectsManager.Instance?.Shake(0.06f, 0.08f);
                    if (_cPCardOutline) StartCoroutine(UIAnimationSystem.DamageShake(_cPCardOutline.transform.parent.GetComponent<RectTransform>(), 0.08f));
                }
            }
            else if (_lastPlayerHp >= 0 && p.hp > _lastPlayerHp)
            {
                int healDelta = p.hp - _lastPlayerHp;
                if (healDelta >= 1)
                {
                    DamageNumberPool.Instance?.SpawnHeal(healDelta);
                    if (_pHpFlash != null) { StopCoroutine(_pHpFlash); _pHpFlash = null; }
                    _pHpFlash = StartCoroutine(UIAnimationSystem.Flash(_cPHpFill, ParasiteTowerColorScheme.HpFillBaseHigh, 0.15f, 1));
                }
            }
        }
        _lastPlayerHp = p.hp;
        ST(_cPHpTxt,$"HP {p.hp}/{p.maxHp}");
        if (_cPStat)
        {
            _cPStat.supportRichText = true;
            int ca = p.attack + Mathf.CeilToInt(p.attackBonus);
            int cd = p.defense + Mathf.CeilToInt(p.defenseBonus);
            string cas = p.attackBonus > 0 ? $"{ca}(+{Mathf.CeilToInt(p.attackBonus)})" : $"{p.attack}";
            string cds = p.defenseBonus > 0 ? $"{cd}(+{Mathf.CeilToInt(p.defenseBonus)})" : $"{p.defense}";
            // ★ DEF 原用 InfoBlue 深底低对比发虚 — 改亮白 + 黑描边 (用户反馈模糊)
            _cPStat.text = $"<color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.DangerOrange)}>ATK {cas}</color>  <color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.White)}>DEF {cds}</color>";
            // 属性提升动画: 检测 ATK/DEF 变化 → 闪绿 + 缩放脉冲
            if (_lastPlayerAtk >= 0 && (_lastPlayerAtk != ca || _lastPlayerDef != cd))
            {
                StartCoroutine(StatChangeFlash(_cPStat, ca > _lastPlayerAtk || cd > _lastPlayerDef));
            }
            _lastPlayerAtk = ca;
            _lastPlayerDef = cd;
        }
        if(_cPTraits != null)
        {
            bool hasTraits = p.traits != null && p.traits.Count > 0 && p.currentFormId != "human";
            if (hasTraits)
                _cPTraits.text = string.Join(" ", p.traits);
            else
                _cPTraits.text = "";
            if (_cPTraitBtn != null) _cPTraitBtn.SetActive(hasTraits);
        }
        if (_cPTypeTags != null)
        {
            string[] pAxes = GetFormAxes(p.currentFormId);
            _cPTypeTags.text = FormatAxesTags(pAxes);
        }
        LoadIcon(_cPIcon, p.currentFormId=="human"?"c_"+p.selectedClass:p.currentFormId);
        
        if (_cPIcon != null)
        {
            if (isPossessed)
            {
                // ★ 图标颜色偏蓝 — 和 PossessRing 青绿色形成分层, 不再一片青
                float pulseBrightness = Mathf.Sin(Time.time * 2f) * 0.08f + 0.92f;
                _cPIcon.color = new Color(0.3f, pulseBrightness * 0.9f, 1f, 1f);
            }
            else
            {
                _cPIcon.color = new Color(1f, 1f, 1f, 1f);
            }
        }
        
        if (_cPossessBadge != null)
        {
            _cPossessBadge.SetActive(true);
        }
        
        if (_cPossessRing != null)
        {
            _cPossessRing.SetActive(isPossessed);
            if (isPossessed)
            {
                var ringImg = _cPossessRing.GetComponent<Image>();
                if (ringImg != null)
                {
                    // ★ 之前 0.5±0.2=0.3~0.7 脉动幅度过大 — PossessRing 变成背景干扰
                    float pulseAlpha = Mathf.Sin(Time.time * 3f) * 0.06f + 0.16f;
                    ringImg.color = new Color(0.15f, 0.85f, 0.72f, pulseAlpha);
                }
            }
        }

        var e=gs.CurrentEnemy;
        if(e!=null)
        {
            // Top bar: combat status (enemy name already on card)
            string topLabel = e.isBoss ? $"BOSS 战" : e.stairGuard ? $"楼梯守卫" : $"F{GameManager.Instance.CurrentFloor} 战斗";
            string descLabel = e.isBoss ? e.name : e.stairGuard ? $"楼梯守卫 · {e.name}" : $"区域{e.zone} · {e.name}";

            // Boss阶段指示器
            if (e.isBoss && BossAIManager.Instance != null && BossAIManager.Instance.IsActiveBoss())
            {
                int phase = BossAIManager.Instance.CurrentPhase;
                int total = BossAIManager.Instance.TotalPhases;
                topLabel = $"BOSS 战 [{phase}/{total}]";
                var phaseConfig = BossAIManager.Instance.GetCurrentPhaseConfig();
                if (phaseConfig != null)
                    descLabel = $"{e.name} · 阶段{phase}";
            }

            ST(_cEnemyTitle, topLabel);
            ST(_cEnemyDesc, descLabel);

            ST(_cEName, e.name);
            if(_cEName) _cEName.color = e.isBoss?ParasiteTowerColorScheme.CriticalRed:e._elite?ParasiteTowerColorScheme.DangerOrange:Gold;
            if (_cECardOutline) {
                Color ec2 = e.isBoss?ParasiteTowerColorScheme.CriticalRed:e._elite?ParasiteTowerColorScheme.DangerOrange:ParasiteTowerColorScheme.GlowRedIntense;
                // 已禁用呼吸: 固定 alpha, boss 0.70 elite 0.55 normal 0.40
                float pulseAlpha = e.isBoss ? 0.70f : e._elite ? 0.55f : 0.40f;
                _cECardOutline.effectColor = new Color(ec2.r, ec2.g, ec2.b, pulseAlpha);
                _cECardOutline.effectDistance = new Vector2(e.isBoss ? 3 : e._elite ? 2 : 1, e.isBoss ? 3 : e._elite ? 2 : 1);
            }
            float er=(float)e.hp/Mathf.Max(1,e.maxHp);
            if(_cEHpFill)
            {
                _enemyHpDisplay = Mathf.Lerp(_enemyHpDisplay, er, Time.deltaTime * 8f);
                if (Mathf.Abs(_enemyHpDisplay - er) < 0.005f) _enemyHpDisplay = er;
                _cEHpFill.fillAmount=_enemyHpDisplay;
                if (_cEHpFill.material != null && _cEHpFill.material.HasProperty("_FillAmount"))
                {
                    ShaderMaterialManager.Instance?.UpdateHpBarFill(_cEHpFill, _enemyHpDisplay);
                    _cEHpFill.color = Color.white;
                }
                else
                {
                    Color targetColor = er>0.6f?new Color(0.9f,0.2f,0.2f):er>0.3f?ParasiteTowerColorScheme.DangerOrange:ParasiteTowerColorScheme.CriticalRed;
                    if (_eColorDirty || targetColor != _eLastHpColor)
                    {
                        _cEHpFill.color = targetColor;
                        _eLastHpColor = targetColor;
                        _eColorDirty = false;
                    }
                }
                if (_lastEnemyHp >= 0 && e.hp < _lastEnemyHp)
                {
                    int eDmgDelta = _lastEnemyHp - e.hp;
                    if (eDmgDelta >= 1)
                    {
                        if (_eHpFlash != null) { StopCoroutine(_eHpFlash); _eHpFlash = null; }
                        _eHpFlash = StartCoroutine(UIAnimationSystem.Flash(_cEHpFill, Color.white, 0.12f, 1));
                        var ecRT = _cEHpFill.transform.parent.GetComponent<RectTransform>();
                        if (ecRT) StartCoroutine(UIAnimationSystem.DamageShake(ecRT, 0.1f));
                        DamageNumberPool.Instance?.SpawnDamage(eDmgDelta, eDmgDelta > 20);
                        ScreenEffectsManager.Instance?.Shake(0.1f, 0.1f);
                    }
                }
            }
            _lastEnemyHp = e.hp;
            ST(_cEHpTxt,$"{e.hp}/{e.maxHp} ({Mathf.RoundToInt(er*100)}%)");
            if (_cEStat) { _cEStat.supportRichText = true; _cEStat.text = $"<color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.DangerOrange)}>ATK {e.atk}</color>  <color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.White)}>DEF {e.def}</color>"; }
            ST(_cETraits, e.traits!=null?string.Join(" ", e.traits):"");
            if (_cETypeTags != null)
            {
                _cETypeTags.text = FormatAxesTags(e.axes);
            }
            var iconTier = e.isBoss ? ThemedIconDisplay.IconTier.Boss
                : e._elite ? ThemedIconDisplay.IconTier.Elite
                : ThemedIconDisplay.IconTier.Normal;
            LoadIcon(_cEIcon, e.id, iconTier);

            // Possess rate — 颜色分级
            float possRate = gs.CalculatePossessChance(e);
            ST(_cRate, $"{Mathf.RoundToInt(possRate*100)}%");
            if (_cRate) _cRate.color = possRate>=0.6f?ParasiteTowerColorScheme.HpFillBaseHigh:possRate>=0.3f?ParasiteTowerColorScheme.HpFillBaseMid:ParasiteTowerColorScheme.HpFillBaseLow;
            if(_cPossFill)
            {
                _cPossFill.fillAmount = Mathf.Clamp01(possRate);
                _cPossFill.color = possRate>=0.6f?new Color(0.10f, 0.78f, 0.62f):possRate>=0.3f?new Color(0.78f, 0.70f, 0.38f):new Color(0.88f, 0.18f, 0.22f);
            }
        }
        // Show last 18 combat log lines (scrollable viewport)
        var log = gs.CombatLog;
        int logCount = log.Count;
        int logStart = Mathf.Max(0, logCount - 18);
        // 复用 StringBuilder (字段 _logSb) — 避免每帧 new 1024 字节
        _logSb.Clear();
        for (int i = logStart; i < logCount; i++)
        {
            string entry = log[i];
            string prefixHex;   // ◆ 图标颜色 — 全部对齐 v3 四主色, 禁止紫色

            if (entry.Contains("寄生") || entry.Contains("附身"))
            {
                if (entry.Contains("成功") || entry.Contains("夺取"))
                    prefixHex = ColorHex(ParasiteTowerColorScheme.HealthGreen);   // 成功 → 生物青
                else if (entry.Contains("失败") || entry.Contains("识破"))
                    prefixHex = ColorHex(ParasiteTowerColorScheme.CriticalRed);   // 失败 → 警示红
                else
                    prefixHex = ColorHex(ParasiteTowerColorScheme.InfoBlue);      // 附身流程 → 信息蓝 (替代原紫色 #aa66ff)
            }
            else if (entry.Contains("攻击") || entry.Contains("伤害") || entry.Contains("暴击") || entry.Contains("遭到"))
            {
                if (entry.Contains("暴击"))
                    prefixHex = ColorHex(ParasiteTowerColorScheme.WarningYellow);  // 暴击 → 警告金
                else if (entry.Contains("受到") || entry.Contains("敌人"))
                    prefixHex = ColorHex(ParasiteTowerColorScheme.CriticalRed);    // 受击 → 警示红
                else
                    prefixHex = ColorHex(new Color(1f, 0.62f, 0.38f));            // 玩家攻击 → 暖橙 (红派生)
            }
            else if (entry.Contains("防御") || entry.Contains("抵挡"))
            {
                prefixHex = ColorHex(ParasiteTowerColorScheme.InfoBlue);          // 防御 → 信息蓝
            }
            else if (entry.Contains("回复") || entry.Contains("恢复") || entry.Contains("治愈") || entry.Contains("再生"))
            {
                prefixHex = ColorHex(ParasiteTowerColorScheme.HealthGreen);       // 回复 → 生物青
            }
            else if (entry.Contains("进化") || entry.Contains("获得") || entry.Contains("解锁") || entry.Contains("完成"))
            {
                prefixHex = ColorHex(ParasiteTowerColorScheme.WarningYellow);     // 奖励 → 警告金
            }
            else if (entry.Contains("污染"))
            {
                prefixHex = ColorHex(new Color(1f, 0.38f, 0.62f));               // 污染 → 警示红派生 (替代原紫色 #cc66ff)
            }
            else if (entry.Contains("技能") || entry.Contains("终极"))
            {
                prefixHex = ColorHex(ParasiteTowerColorScheme.InfoBlue);          // 技能 → 信息蓝
            }
            else
            {
                prefixHex = "#667788";                                             // 默认 → 中性冷石板
            }

            string prefix = $"<color={prefixHex}>◆</color> ";

            // 最新一行: 高亮生物青 (替代纯白 → 避免和面板对比度刺眼)
            if (i == logCount - 1)
                _logSb.Append($"{prefix}<color={ColorHex(ParasiteTowerColorScheme.HealthGreen)}><b>{entry}</b></color>\n");
            else
                _logSb.Append($"{prefix}<color=#bbc4d0>{entry}</color>\n");  // 淡冷灰蓝 (替代原 #9999aa 更易读)
        }
        ST(_cMsg, _logSb.ToString().TrimEnd());
        if (_cMsg) _cMsg.supportRichText = true;
        bool logGrew = logCount > _lastCombatLogCount;
        if (logGrew && _lastCombatLogCount >= 0)
            PlayCombatLogPulse();
        _lastCombatLogCount = logCount;

        // 战斗日志 ScrollRect 尺寸: 只在日志增加或 viewport 尺寸变化时才算 — 避免每帧 ForceUpdateCanvases
        if (_cLogScroll != null && _cLogScroll.content != null && logGrew)
        {
            var contentRT = _cLogScroll.content;
            var msgRT = _cMsg.rectTransform;
            float width = _cLogScroll.viewport != null ? _cLogScroll.viewport.rect.width : 420f;
            if (width <= 1f)
            {
                width = _cLogScroll.GetComponent<RectTransform>()?.rect.width ?? 420f;
            }
            if (width <= 1f) width = 420f;
            msgRT.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Canvas.ForceUpdateCanvases();
            float prefHeight = Mathf.Max(1f, _cMsg.preferredHeight);
            msgRT.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, prefHeight);
            contentRT.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, prefHeight);
            _cLogScroll.verticalNormalizedPosition = 0f;
            _cLogScroll.velocity = Vector2.zero;
            if (gs.CombatLog.Count > 0 && string.IsNullOrEmpty(_cMsg.text.Trim()))
            {
                LogHelper.Warn($"Combat UI log text is empty despite {gs.CombatLog.Count} entries; viewport width={width}");
            }
        }

        // Update form slots
        UpdateCombatFormSlots(gs, p);

        // Bottom HUD bar — 语义化配色
        string resonanceStr = "";
        if (FormResonanceSystem.Instance != null)
        {
            var effects = FormResonanceSystem.Instance.GetAllActiveEffects();
            if (effects.Count > 0)
            {
                var effectLabels = new List<string>();
                foreach (var effect in effects)
                {
                    string valueStr = effect.value >= 1 ? $"{effect.value:F0}" : $"{effect.value * 100:F0}%";
                    effectLabels.Add($"{effect.comboName}({valueStr})");
                }
                resonanceStr = $" · <color=#{ColorUtility.ToHtmlStringRGB(new Color(0f, 0.8f, 1f))}>◈{string.Join(" ", effectLabels)}</color>";
            }
        }
        string pollutionTierInfo = "";
        var pollTier = PollutionPassiveSystem.GetPollutionTier(p.pollution);
        if (p.pollution >= 30f && (pollTier.atkMult != 1f || pollTier.defMult != 1f))
        {
            string atkStr = pollTier.atkMult > 1f ? $"+{Mathf.RoundToInt((pollTier.atkMult - 1f) * 100)}%ATK" : pollTier.atkMult < 1f ? $"{Mathf.RoundToInt((pollTier.atkMult - 1f) * 100)}%ATK" : "";
            string defStr = pollTier.defMult < 1f ? $"{Mathf.RoundToInt((pollTier.defMult - 1f) * 100)}%DEF" : pollTier.defMult > 1f ? $"+{Mathf.RoundToInt((pollTier.defMult - 1f) * 100)}%DEF" : "";
            string bonusStr = "";
            if (!string.IsNullOrEmpty(atkStr)) bonusStr += atkStr;
            if (!string.IsNullOrEmpty(defStr)) bonusStr += (bonusStr.Length > 0 ? " " : "") + defStr;
            if (bonusStr.Length > 0)
            {
                pollutionTierInfo = $" [{bonusStr}]";
            }
        }
        if (_cBtmHud) { _cBtmHud.supportRichText = true; int ba = p.attack + Mathf.CeilToInt(p.attackBonus); int bd = p.defense + Mathf.CeilToInt(p.defenseBonus); string bas = p.attackBonus > 0 ? $"{ba}(+{Mathf.CeilToInt(p.attackBonus)})" : $"{p.attack}"; string bds = p.defenseBonus > 0 ? $"{bd}(+{Mathf.CeilToInt(p.defenseBonus)})" : $"{p.defense}"; _cBtmHud.text = $"<color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.DangerOrange)}>ATK{bas}</color> <color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.InfoBlue)}>◆{bds}</color> <color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.TextPrimary)}>EP:{p.evolutionPoints}</color> <color=#{ColorUtility.ToHtmlStringRGB(Purp)}>DEF{gs.SkillFragments.Count}</color> <color=#{ColorUtility.ToHtmlStringRGB(ParasiteTowerColorScheme.GetPollutionColor(p.pollution/100f))}>辐{p.pollution:F0}%{pollutionTierInfo}</color>{resonanceStr}"; }

        // 战斗面板污染特效 — 与 ScreenEffectsManager 全局特效形成互补
        // 全局特效处理全屏叠加色、暗角、RGB分离、扫描线、Glitch
        // 本地特效处理：面板内径向暗角、脉冲扩散、细密扫描线、面板UI变色
        float pp = p.pollution / 100f;
        bool highPoll = pp >= 0.7f;
        bool extremePoll = pp >= 0.9f;
        float pollPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (1f + pp * 4f));

        // === 面板径向暗角 — 从面板边缘向中心的渐变黑化, 封顶 0.35 ===
        if (_cPollVignette)
        {
            if (pp > 0.6f)   // 之前 0.4 太早
            {
                if (pp <= 0.8f)
                {
                    float vigAlpha = Mathf.Lerp(0.05f, 0.18f, (pp - 0.6f) / 0.2f);
                    _cPollVignette.color = new Color(0.1f, 0.01f, 0f, vigAlpha);
                }
                else if (pp <= 0.95f)
                {
                    float vigAlpha = Mathf.Lerp(0.18f, 0.28f, (pp - 0.8f) / 0.15f);
                    float vigPulse = pollPulse * 0.15f + 0.85f;
                    _cPollVignette.color = new Color(0.55f, 0.02f, 0f, Mathf.Min(vigAlpha * vigPulse, 0.32f));
                }
                else
                {
                    float vigAlpha = Mathf.Lerp(0.28f, 0.35f, (pp - 0.95f) / 0.05f);
                    float vigPulse = pollPulse * 0.15f + 0.85f;
                    float flicker = Mathf.PerlinNoise(Time.time * 12f, 0f) * 0.12f + 0.88f;
                    _cPollVignette.color = new Color(0.65f, 0.02f, 0f, Mathf.Min(vigAlpha * vigPulse * flicker, 0.35f));
                }
            }
            else
            {
                _cPollVignette.color = Color.clear;
            }
        }

        // === 面板脉冲扩散 — 中心向四周, 封顶 0.35 ===
        if (_cPollPulse)
        {
            if (pp > 0.7f)   // 之前 0.5 太早
            {
                if (pp <= 0.85f)
                {
                    float pulseAlpha = Mathf.Lerp(0.04f, 0.12f, (pp - 0.7f) / 0.15f);
                    float pulsePhase = Mathf.Sin(Time.time * (1.5f + pp * 3f)) * 0.2f + 0.8f;
                    _cPollPulse.color = new Color(0.88f, 0f, 0f, pulseAlpha * pulsePhase);
                }
                else if (pp <= 0.97f)
                {
                    float pulseAlpha = Mathf.Lerp(0.15f, 0.28f, (pp - 0.85f) / 0.12f);
                    float pulsePhase = Mathf.Sin(Time.time * (4f + pp * 6f)) * 0.25f + 0.75f;
                    _cPollPulse.color = new Color(0.95f, 0.02f, 0f, Mathf.Min(pulseAlpha * pulsePhase, 0.30f));
                }
                else
                {
                    float pulseAlpha = Mathf.Lerp(0.28f, 0.35f, (pp - 0.97f) / 0.03f);
                    float pulsePhase = Mathf.Sin(Time.time * (8f + pp * 10f)) * 0.3f + 0.7f;
                    float flicker = Mathf.PerlinNoise(Time.time * 18f, 0f) * 0.15f + 0.85f;
                    _cPollPulse.color = new Color(1f, 0.08f * flicker, 0f, Mathf.Min(pulseAlpha * pulsePhase * flicker, 0.35f));
                }
            }
            else
            {
                _cPollPulse.color = Color.clear;
            }
        }

        // === 面板细密扫描线 — 50% 起淡入, 90%+ 加粗滚动, 封顶 0.25 ===
        // 50%-89% 期间是"预警期", 用极低 alpha (≤0.08) 不干扰可读性
        if (_cPollScanlines)
        {
            if (pp >= 0.5f)
            {
                float scanAlpha;
                float scrollY = 0f;
                if (pp < 0.7f)
                {
                    // 50%-70%: 极淡冷石板蓝扫描线 — 暗示"开始不稳" (不是红色!)
                    scanAlpha = Mathf.Lerp(0.015f, 0.04f, (pp - 0.5f) / 0.2f);
                    float glimmer = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
                    _cPollScanlines.color = new Color(0.55f, 0.60f, 0.72f, scanAlpha * glimmer);
                }
                else if (pp < 0.9f)
                {
                    // 70%-90%: 淡红扫描线渐入 — 红色预警开始接管
                    scanAlpha = Mathf.Lerp(0.04f, 0.08f, (pp - 0.7f) / 0.2f);
                    float redT = Mathf.InverseLerp(0.7f, 0.9f, pp);
                    float glimmer = 0.7f + 0.3f * Mathf.Sin(Time.time * 8f);
                    _cPollScanlines.color = new Color(
                        Mathf.Lerp(0.55f, 1f, redT),
                        Mathf.Lerp(0.60f, 0.10f, redT),
                        Mathf.Lerp(0.72f, 0f, redT),
                        scanAlpha * glimmer);
                }
                else if (pp < 0.97f)
                {
                    // 90%-97%: 红扫描线 + 慢速滚动
                    scanAlpha = Mathf.Lerp(0.10f, 0.16f, (pp - 0.9f) / 0.07f);
                    float glitchPhase = Mathf.Sin(Time.time * 10f) * 0.2f + 0.8f;
                    _cPollScanlines.color = new Color(1f, 0.10f, 0f, scanAlpha * glitchPhase);
                    scrollY = Mathf.Repeat(Time.time * 20f, 60f) - 30f;
                }
                else
                {
                    // 97%+: 红扫描线 + 快速滚动 + 噪点闪烁
                    scanAlpha = Mathf.Lerp(0.16f, 0.22f, (pp - 0.97f) / 0.03f);
                    float glitchPhase = Mathf.Sin(Time.time * (12f + pp * 8f)) * 0.2f + 0.8f;
                    float noise = Mathf.PerlinNoise(Time.time * 22f, 0f) * 0.15f + 0.85f;
                    _cPollScanlines.color = new Color(1f, 0.10f + 0.05f * noise, 0f, Mathf.Min(scanAlpha * glitchPhase * noise, 0.25f));
                    float scrollSpeed = (pp - 0.97f) / 0.03f * 50f + 25f;
                    scrollY = Mathf.Repeat(Time.time * scrollSpeed, 80f) - 40f;
                }
                var scanRT = _cPollScanlines.GetComponent<RectTransform>();
                scanRT.offsetMin = new Vector2(0, scrollY);
                scanRT.offsetMax = new Vector2(0, scrollY);
            }
            else
            {
                _cPollScanlines.color = Color.clear;
                var scanRT = _cPollScanlines.GetComponent<RectTransform>();
                scanRT.offsetMin = Vector2.zero;
                scanRT.offsetMax = Vector2.zero;
            }
        }

        // === 面板UI元素变色 — 高污染时边框和标题颜色变化 ===
        if (highPoll)
        {
            if (_cPCardOutline != null)
            {
                float outlineAlpha = extremePoll ? 0.6f + pollPulse * 0.3f : 0.35f + pollPulse * 0.2f;
                _cPCardOutline.effectColor = new Color(1f, 0.1f * (1f - pp), 0.15f * (1f - pp), outlineAlpha);
            }
            if (_cECardOutline != null)
            {
                float outlineAlpha = extremePoll ? 0.7f + pollPulse * 0.25f : 0.4f + pollPulse * 0.2f;
                _cECardOutline.effectColor = new Color(1f, 0.05f * (1f - pp), 0.1f * (1f - pp), outlineAlpha);
            }
            if (_cPName != null)
            {
                _cPName.color = extremePoll
                    ? new Color(1f, 0.3f * pollPulse, 0.3f * pollPulse, 1f)
                    : new Color(1f, 0.6f * (1f - pp), 0.6f * (1f - pp), 1f);
            }
            if (_cEName != null && e != null)
            {
                _cEName.color = extremePoll
                    ? new Color(1f, 0.2f * pollPulse, 0.25f * pollPulse, 1f)
                    : new Color(1f, 0.4f * (1f - pp), 0.45f * (1f - pp), 1f);
            }
        }

        // === 污染脉动下的微抖屏 — 85%+ ===
        if (pp > 0.85f && Time.time - _lastPollShakeTime > (pp > 0.95f ? 0.6f : 1.2f))
        {
            float shakeIntensity;
            float shakeDuration;
            if (pp > 0.95f)
            {
                shakeIntensity = Mathf.Lerp(0.15f, 0.3f, (pp - 0.95f) / 0.05f);
                shakeDuration = 0.35f;
            }
            else
            {
                shakeIntensity = Mathf.Lerp(0.08f, 0.15f, (pp - 0.85f) / 0.1f);
                shakeDuration = 0.2f;
            }
            ScreenEffectsManager.Instance?.Shake(shakeIntensity, shakeDuration);
            _lastPollShakeTime = Time.time;
        }
        
        // Button visibility based on tutorial stage
        int tutStage = gs.TutorialStage;
        bool isTutorialStage0 = tutStage == 0;
        
        // On F1 stage 0: only attack button for rat; attack+possess for dog (after rat killed)
        bool isDogFight = gs.CurrentEnemy != null && gs.CurrentEnemy.id == "dog";
        bool showPossessOnF1 = isTutorialStage0 && GameManager.Instance.CurrentFloor == 1 && p.totalKillsThisRun > 0 && isDogFight;
        
        if (isTutorialStage0 && GameManager.Instance.CurrentFloor == 1 && !showPossessOnF1)
        {
            // 1F新手引导阶段（实验鼠）：只显示攻击按钮
            SA(_cAtkBtn?.gameObject, true);
            SA(_cPossBtn?.gameObject, false);
            SA(_cUltBtn?.gameObject, false);
            SA(_cDefBtn?.gameObject, false);
            SA(_cFleeBtn?.gameObject, false);
        }
        else if (showPossessOnF1)
        {
            // 1F看门犬战斗：显示攻击+附身
            SA(_cAtkBtn?.gameObject, true);
            SA(_cPossBtn?.gameObject, true);
            SA(_cUltBtn?.gameObject, false);
            SA(_cDefBtn?.gameObject, false);
            SA(_cFleeBtn?.gameObject, false);
            
            if (_cPossBtn != null)
            {
                _cPossBtn.interactable = true;
                var possTxt = _cPossBtn.GetComponentInChildren<Text>();
                if (possTxt != null) possTxt.text = "附身";
            }
        }
        else
        {
            // 正常战斗阶段：所有按钮正常显示和逻辑处理
            SA(_cAtkBtn?.gameObject, true);
            
            // 附身按钮
            if (_cPossBtn != null)
            {
                SA(_cPossBtn.gameObject, true);
                
                bool isBroken = p.formBroken;
                bool cantPossess = CompleteGameSystem.Instance != null && !CompleteGameSystem.Instance.CanAcceptNewForm();
                bool disabled = isBroken || cantPossess;
                
                _cPossBtn.interactable = !disabled;
                var possTxt = _cPossBtn.GetComponentInChildren<Text>();
                if (possTxt != null)
                {
                    possTxt.text = isBroken ? "破裂" : cantPossess ? "无法" : "附身";
                    // enabled: 主 accent 青; disabled: 降饱和 slate 灰
                    possTxt.color = disabled
                        ? new Color(0.40f, 0.44f, 0.54f)
                        : ParasiteTowerColorScheme.HealthGreen;
                }
            }
            
            if (_cDefBtn != null) SA(_cDefBtn.gameObject, GameManager.Instance.CurrentFloor >= 2);
            if (_cFleeBtn != null) SA(_cFleeBtn.gameObject, GameManager.Instance.CurrentFloor >= 2);

            // 终极技能按钮
            if (_cUltBtn != null)
            {
                SA(_cUltBtn.gameObject, true);
                var gs2 = CompleteGameSystem.Instance;
                bool ready = gs2 != null && gs2.UltReady;
                _cUltBtn.interactable = ready;
                if (_cUltLabel != null)
                {
                    if (ready)
                    {
                        _cUltLabel.text = "终极技";
                        _cUltLabel.color = ParasiteTowerColorScheme.HealthGreen;
                    }
                    else
                    {
                        _cUltLabel.text = $"终极技\nCD:{gs2.UltCooldown}";
                        _cUltLabel.color = ParasiteTowerColorScheme.MidGray;
                    }
                }

                var ultRT = _cUltBtn.GetComponent<RectTransform>();
                if (ready && !_ultPulsing && ultRT)
                {
                    _ultPulsing = true;
                    _ultPulse = StartCoroutine(UIAnimationSystem.Pulse(ultRT, 1.08f, 1.2f));
                }
                else if (!ready && _ultPulsing)
                {
                    _ultPulsing = false;
                    if (_ultPulse != null) { StopCoroutine(_ultPulse); _ultPulse = null; }
                    if (ultRT) ultRT.localScale = Vector3.one;
                }
            }
        }

        // 战斗中教程面板同步（面板在_root上，需手动同步）
        SyncTutorialPanel(gs);

        // 软提示气泡 - 在所有按钮颜色设置之后调用，确保高亮生效
        SyncSoftHint(gs);
    }

    int _lastFormCount = -1;
    int _lastDeadCount = -1;
    string _lastCurrentForm = "";
    float _tutShowTime;

    void SyncTutorialPanel(CompleteGameSystem gs)
    {
        // 使用Toast软提示模式，隐藏旧的教程面板
        if (_eTutGo != null && _eTutGo.activeSelf)
        {
            SA(_eTutGo, false);
            _tutShowTime = 0;
        }
        // 始终隐藏旧教程箭头
        HideTutorialArrow();
        // 隐藏教程进度条
        if (_tutorialProgressBar != null && _tutorialProgressBar.activeSelf)
        {
            SA(_tutorialProgressBar, false);
        }
    }
    
    // 属性变化动画: 统计文字闪绿/闪红 + 缩放脉冲
    IEnumerator StatChangeFlash(Text statText, bool isGain)
    {
        if (statText == null) yield break;
        var rt = statText.rectTransform;
        Color origColor = statText.color;
        Color flashColor = isGain ? new Color(0.10f, 0.78f, 0.62f, 1f) : new Color(0.88f, 0.18f, 0.22f, 1f);

        // Phase 1: 快速放大 + 闪色 (0.2s)
        float t = 0;
        while (t < 0.2f)
        {
            t += Time.unscaledDeltaTime;
            float p = t / 0.2f;
            float s = Mathf.Lerp(1f, 1.25f, Mathf.Sin(p * Mathf.PI));
            rt.localScale = Vector3.one * s;
            statText.color = Color.Lerp(origColor, flashColor, Mathf.Sin(p * Mathf.PI));
            yield return null;
        }
        rt.localScale = Vector3.one;
        statText.color = origColor;

        // Phase 2: 外发光 Outline 脉冲 (0.4s)
        var outline = statText.GetComponentInParent<Outline>();
        if (outline != null)
        {
            Color origOl = outline.effectColor;
            t = 0;
            while (t < 0.4f)
            {
                t += Time.unscaledDeltaTime;
                float p = t / 0.4f;
                float pulse = Mathf.Sin(p * Mathf.PI);
                outline.effectColor = Color.Lerp(origOl, flashColor, pulse * 0.7f);
                yield return null;
            }
            outline.effectColor = origOl;
        }
    }
    
    void SyncExploreActionButtons(CompleteGameSystem gs)
    {
        if (gs == null) return;
        
        int stage = gs.TutorialStage;
        bool forceTut = gs.ForceTutorial;
        
        SA(_eMenuBtn, true);  // ★ 菜单按钮始终可见 — 任何阶段都要给玩家退出入口
        
        if (!forceTut)
        {
            // ★ 非教程模式: 进化/存档/技能 需附身成功后才显示
            SA(_eEvoBtn, _hasPossessedThisRun);
            SA(_eSaveBtn, _hasPossessedThisRun);
            SA(_eSkillBtn, _hasPossessedThisRun);
            return;
        }
        
        // ★ 教程模式: 按 stage 渐进解锁, 但菜单已在上面无条件显示
        SA(_eEvoBtn, stage >= 1);
        SA(_eSaveBtn, stage >= 2);
        SA(_eSkillBtn, stage >= 3);
    }

    // ============ 探索界面光效脉冲: 玩家光标光晕 + 出口脉冲圈 ============
    System.Collections.IEnumerator PulseExploreMapFX()
    {
        while (true)
        {
            yield return null;

            // 非探索界面: 隐藏所有光晕
            bool inExplore = CompleteGameSystem.Instance != null
                && CompleteGameSystem.Instance.CurrentScreen == CompleteGameSystem.RunScreen.Exploration;

            Vector2Int playerPos = new Vector2Int(-1, -1);
            Vector2Int exitPos = new Vector2Int(-1, -1);
            bool exitDiscovered = false;

            if (inExplore)
            {
                var fs = CompleteGameSystem.Instance?.CurrentFloorState;
                playerPos = fs?.playerPos ?? new Vector2Int(-1, -1);
                exitPos = fs?.exitPos ?? new Vector2Int(-1, -1);
                // ★ 出口未发现时不显示脉冲圈 — 否则橄榄金脉冲透在黑雾上像一颗突兀的椭圆色块
                exitDiscovered = fs?.discovered != null
                    && exitPos.x >= 0 && exitPos.x < 13
                    && exitPos.y >= 0 && exitPos.y < 13
                    && fs.discovered[exitPos.y, exitPos.x];
            }

            // --- 玩家光标光晕 ---
            if (playerPos.x >= 0 && playerPos.y >= 0 && _mapImg[playerPos.y, playerPos.x] != null)
            {
                if (_ePlayerGlow == null)
                {
                    var go = new GameObject("PlayerGlow", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(_mapImg[playerPos.y, playerPos.x].transform, false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.02f, 0.02f);
                    rt.anchorMax = new Vector2(0.98f, 0.98f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    var img = go.GetComponent<Image>();
                    img.sprite = CreateCircleSprite(128);
                    img.color = new Color(0.10f, 0.85f, 0.65f, 0.28f);
                    img.raycastTarget = false;
                    go.transform.SetAsLastSibling();
                    _ePlayerGlow = img;
                }
                else
                {
                    // 位置变化时重设 parent
                    if (playerPos != _lastPlayerGlowPos && _mapImg[playerPos.y, playerPos.x] != null)
                    {
                        _ePlayerGlow.transform.SetParent(_mapImg[playerPos.y, playerPos.x].transform, false);
                        _ePlayerGlow.transform.SetAsLastSibling();
                        _lastPlayerGlowPos = playerPos;
                    }
                    // 已禁用呼吸: 玩家光晕固定 alpha 0.42, scale 1.0
                    _ePlayerGlow.color = new Color(0.10f, 0.85f, 0.65f, 0.42f);
                    var pRT = _ePlayerGlow.rectTransform;
                    pRT.localScale = Vector3.one;
                }
                _ePlayerGlow.gameObject.SetActive(true);
            }
            else if (_ePlayerGlow != null)
            {
                _ePlayerGlow.gameObject.SetActive(false);
            }

            // --- 出口脉冲圈 (2 层) — 仅出口被发现后显示, 与底托/图标/描边的发现门控保持一致 ---
            if (exitDiscovered && exitPos.x >= 0 && exitPos.y >= 0 && _mapImg[exitPos.y, exitPos.x] != null)
            {
                // 第一次: 创建 2 层 CircleSprite
                if (_eExitGlow1 == null || _eExitGlow2 == null)
                {
                    if (_eExitGlow1 == null)
                    {
                        _eExitGlow1 = CreateExitPulseRing();
                    }
                    if (_eExitGlow2 == null)
                    {
                        _eExitGlow2 = CreateExitPulseRing();
                        _eExitGlow2.color = new Color(0.75f, 0.70f, 0.25f, 0.18f);
                    }
                }

                // 位置变化时重设 parent
                if (exitPos != _lastExitGlowPos)
                {
                    if (_mapImg[exitPos.y, exitPos.x] != null)
                    {
                        _eExitGlow1.transform.SetParent(_mapImg[exitPos.y, exitPos.x].transform, false);
                        _eExitGlow1.transform.SetAsLastSibling();
                        _eExitGlow2.transform.SetParent(_mapImg[exitPos.y, exitPos.x].transform, false);
                        _eExitGlow2.transform.SetAsLastSibling();
                        _lastExitGlowPos = exitPos;
                    }
                }

                // 不同相位呼吸 — 更慢更克制
                float t1 = Time.time * 1.8f;
                float t2 = Time.time * 2.6f + 1.5f;
                float p1 = Mathf.Sin(t1) * 0.5f + 0.5f;
                float p2 = Mathf.Sin(t2) * 0.5f + 0.5f;

                // 出口脉冲: 极弱的引导, 不抢眼 — alpha 0.05~0.15
                _eExitGlow1.color = new Color(0.30f, 0.70f, 0.40f, 0.05f + p1 * 0.10f);
                _eExitGlow1.rectTransform.localScale = Vector3.one * (0.92f + p1 * 0.12f);
                _eExitGlow2.color = new Color(0.75f, 0.70f, 0.25f, 0.04f + p2 * 0.08f);
                _eExitGlow2.rectTransform.localScale = Vector3.one * (0.88f + p2 * 0.15f);

                _eExitGlow1.gameObject.SetActive(true);
                _eExitGlow2.gameObject.SetActive(true);
            }
            else
            {
                if (_eExitGlow1 != null) _eExitGlow1.gameObject.SetActive(false);
                if (_eExitGlow2 != null) _eExitGlow2.gameObject.SetActive(false);
            }
        }
    }

    void ShowFloorBanner(int floorId)
    {
        StartCoroutine(AnimateFloorBanner(floorId));
    }

    System.Collections.IEnumerator AnimateFloorBanner(int floorId)
    {
        var theme = ShaderMaterialManager.GetFloorTheme(floorId);

        // 创建横幅 (如果还没)
        if (_floorBanner == null)
        {
            _floorBanner = new GameObject("FloorBanner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _floorBanner.transform.SetParent(_root.transform, false);
            var rt = _floorBanner.GetComponent<RectTransform>();
            // ★ 精品化: 居中窄横条 (52% 宽 × ~67px), 不再整块压在地图上
            rt.anchorMin = new Vector2(0.24f, 0.805f);
            rt.anchorMax = new Vector2(0.76f, 0.875f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            var img = _floorBanner.GetComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.045f, 0.065f, 0.09f, 0.82f);

            _floorBannerCG = _floorBanner.GetComponent<CanvasGroup>();
            _floorBannerCG.alpha = 0f;

            // 底部 1.5px accent 细线 — 唯一的点缀 (TopBar 名字保留, 兼容 Find)
            var topBar = new GameObject("TopBar", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_floorBanner.transform, false);
            var barRT = topBar.GetComponent<RectTransform>();
            barRT.anchorMin = new Vector2(0.10f, 0f);
            barRT.anchorMax = new Vector2(0.90f, 0.08f);
            barRT.offsetMin = Vector2.zero;
            barRT.offsetMax = Vector2.zero;
            topBar.GetComponent<Image>().raycastTarget = false;

            // 横幅文字
            var titleText = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleText.transform.SetParent(_floorBanner.transform, false);
            var tRT = titleText.GetComponent<RectTransform>();
            tRT.anchorMin = new Vector2(0, 0.08f);
            tRT.anchorMax = new Vector2(1, 1f);
            tRT.offsetMin = Vector2.zero;
            tRT.offsetMax = Vector2.zero;
            tRT.pivot = new Vector2(0.5f, 0.5f);

            var txt = titleText.GetComponent<Text>();
            txt.font = F();
            txt.alignment = TextAnchor.MiddleCenter;
            // 单行 + bestFit 自动缩字号, 绝不换行
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 14;
            txt.resizeTextMaxSize = 22;

            _floorBanner.transform.SetAsLastSibling();
        }

        // 设置主题色和文字
        var imgTopBar = _floorBanner.transform.Find("TopBar").GetComponent<Image>();
        var titleTxt = _floorBanner.transform.Find("Title").GetComponent<Text>();

        Color accent = theme.Accent;

        // 底部细线 — accent 色, 克制的点缀
        imgTopBar.color = new Color(accent.r, accent.g, accent.b, 0.55f);
        // 文字 — accent 提亮 25%, 贴合楼层主题; 去掉俗气的全角括号
        titleTxt.text = $"F{floorId} · {theme.Name}";
        titleTxt.color = Color.Lerp(accent, Color.white, 0.25f);
        titleTxt.fontSize = 22;
        titleTxt.fontStyle = FontStyle.Bold;

        // 渐入: 0 -> 1, 0.4s
        _floorBanner.SetActive(true);
        float duration = 0.4f;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            _floorBannerCG.alpha = t / duration;
            yield return null;
        }
        _floorBannerCG.alpha = 1f;

        // 保持显示 2.2s
        yield return new WaitForSeconds(2.2f);

        // 渐出: 1 -> 0, 0.5s
        duration = 0.5f;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            _floorBannerCG.alpha = 1f - t / duration;
            yield return null;
        }
        _floorBannerCG.alpha = 0f;
        _floorBanner.SetActive(false);
    }

    Image CreateExitPulseRing()
    {
        var go = new GameObject("ExitPulse", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = CreateCircleSprite(128);
        img.raycastTarget = false;
        img.color = new Color(0.78f, 0.70f, 0.38f, 0.28f);
        return img;
    }

    void AdjustTutorialPosition(string targetId, string pos)
    {
        HideTutorialArrow();

        var tutRT = _eTutGo.GetComponent<RectTransform>();

        // === 统一用归一化 anchor 坐标 (0~1), 跟 SoftHint 系统一致 ===
        // 旧代码混用 targetWorldPos (绝对像素) / WorldToScreenPoint (物理像素) / offsetMin (local)
        // 三套坐标系 → 气泡和箭头永远对不齐
        // 现在: 全部相对于 _root (SafeArea, ScreenSpace-Overlay Canvas 的唯一参考系)

        if (string.IsNullOrEmpty(targetId))
        {
            tutRT.anchorMin = new Vector2(0.06f, 0.22f);
            tutRT.anchorMax = new Vector2(0.94f, 0.27f);
            tutRT.offsetMin = Vector2.zero;
            tutRT.offsetMax = Vector2.zero;
            return;
        }

        RectTransform targetRT = null;
        GameObject targetObj = GameObject.Find(targetId);
        if (targetObj != null)
            targetRT = targetObj.GetComponent<RectTransform>();

        if (targetRT == null)
        {
            switch(targetId)
            {
                case "btn-possess-bottom": targetRT = _cPossBtn?.GetComponent<RectTransform>(); break;
                case "btn-defend-bottom":  targetRT = _cDefBtn?.GetComponent<RectTransform>();  break;
                case "btn-flee-bottom":    targetRT = _cFleeBtn?.GetComponent<RectTransform>();    break;
                case "btn-attack-bottom":  targetRT = _cAtkBtn?.GetComponent<RectTransform>();     break;
                case "btn-ultimate":       targetRT = _cUltBtn?.GetComponent<RectTransform>();    break;
                case "btn-menu-icon":
                    targetRT = _eMenuBtn?.GetComponent<RectTransform>();
                    break;
                case "pol-badge": case "anchor-bar": case "fslot-0":
                case "dpad-container": case "dpad":
                    targetRT = GetGuideTarget(targetId)?.GetComponent<RectTransform>();
                    break;
            }
        }

        Vector2 center;
        float targetHalfH = 0.04f;
        float targetHalfW = 0.15f;

        if (targetRT != null)
        {
            center = GetAnchorCenterInRoot(targetRT);
            float halfW = (targetRT.anchorMax.x - targetRT.anchorMin.x) * 0.5f;
            float halfH = (targetRT.anchorMax.y - targetRT.anchorMin.y) * 0.5f;
            halfW = Mathf.Max(halfW, 0.04f);
            halfH = Mathf.Max(halfH, 0.025f);
            targetHalfW = halfW; targetHalfH = halfH;
        }
        else
        {
            center = GetFallbackButtonCenter(targetId);
        }

        float bubbleW = 0.88f;
        float bubbleH = 0.06f;
        float gap = 0.01f;

        bool flipAbove = (pos == "top");
        float bottomAnchor, topAnchor;
        bool arrowDown;

        if (flipAbove)
        {
            topAnchor = center.y + targetHalfH + gap;
            bottomAnchor = topAnchor + bubbleH;
            if (bottomAnchor > 0.94f)
            {
                bottomAnchor = center.y - targetHalfH - gap;
                topAnchor = bottomAnchor - bubbleH;
                arrowDown = true;
            }
            else
            {
                arrowDown = false;
            }
        }
        else
        {
            bottomAnchor = center.y - targetHalfH - gap;
            topAnchor = bottomAnchor - bubbleH;
            arrowDown = true;
            if (topAnchor < 0.04f)
            {
                bottomAnchor = center.y + targetHalfH + gap;
                topAnchor = bottomAnchor + bubbleH;
                arrowDown = false;
            }
        }

        tutRT.anchorMin = new Vector2((1f - bubbleW) * 0.5f, bottomAnchor);
        tutRT.anchorMax = new Vector2((1f + bubbleW) * 0.5f, topAnchor);
        tutRT.offsetMin = Vector2.zero;
        tutRT.offsetMax = Vector2.zero;

        if (targetRT != null)
            ShowTutorialArrowNormalized(center, targetHalfH, arrowDown);
    }

    GameObject _tutArrow;

    void ShowTutorialArrowNormalized(Vector2 targetCenter, float targetHalfH, bool arrowDown)
    {
        if (_tutArrow == null)
        {
            _tutArrow = new GameObject("TutorialArrow", typeof(RectTransform), typeof(Image));
            _tutArrow.transform.SetParent(_root, false);
            var rt = _tutArrow.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0, 0);
            rt.sizeDelta = new Vector2(28, 28);

            var img = _tutArrow.GetComponent<Image>();
            img.color = new Color(0f, 1f, 0.816f);

            Texture2D arrowTex = new Texture2D(32, 32);
            Color[] pixels = new Color[32 * 32];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;
            int cx = 16, cy = 16;
            for (int i = 0; i <= 9; i++)
            {
                int x = cx - i; int y = arrowDown ? cy + i : cy - i;
                if (x >= 0 && x < 32 && y >= 0 && y < 32) pixels[y * 32 + x] = Color.white;
                x = cx + i;
                if (x >= 0 && x < 32 && y >= 0 && y < 32) pixels[y * 32 + x] = Color.white;
            }
            arrowTex.SetPixels(pixels); arrowTex.Apply();
            img.sprite = Sprite.Create(arrowTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        }

        _tutArrow.SetActive(true);
        var art = _tutArrow.GetComponent<RectTransform>();
        art.anchorMin = new Vector2(targetCenter.x, targetCenter.y);
        art.anchorMax = new Vector2(targetCenter.x, targetCenter.y);
        art.pivot = new Vector2(0.5f, arrowDown ? 0f : 1f);
        art.anchoredPosition = new Vector2(0, arrowDown ? targetHalfH + 4 : -targetHalfH - 4);
    }

    void HideTutorialArrow()
    {
        if (_tutArrow != null)
        {
            _tutArrow.SetActive(false);
        }
    }

    void SyncSoftHint(CompleteGameSystem gs)
    {
        if (_softHintBubble == null) return;
        
        if (gs.CurrentScreen != CompleteGameSystem.RunScreen.Combat)
        {
            SA(_softHintBubble, false);
            ResetButtonHighlights();
            return;
        }
        
        if (!string.IsNullOrEmpty(gs.ActiveSoftHint))
        {
            SA(_softHintBubble, true);
            ST(_softHintText, gs.ActiveSoftHint);
            
            var hrt = _softHintBubble.GetComponent<RectTransform>();
            _softHintBubble.transform.SetParent(_root, false);
            
            RectTransform targetBtnRT = null;
            string targetId = gs.ActiveSoftHintTarget;
            
            switch(targetId)
            {
                case "attack": targetBtnRT = _cAtkBtn?.GetComponent<RectTransform>(); break;
                case "possess": targetBtnRT = _cPossBtn?.GetComponent<RectTransform>(); break;
                case "ultimate": targetBtnRT = _cUltBtn?.GetComponent<RectTransform>(); break;
                case "defend": targetBtnRT = _cDefBtn?.GetComponent<RectTransform>(); break;
                case "flee": targetBtnRT = _cFleeBtn?.GetComponent<RectTransform>(); break;
            }
            
            Vector2 btnCenter;

            if (targetBtnRT != null && targetBtnRT.gameObject.activeInHierarchy)
            {
                btnCenter = GetAnchorCenterInRoot(targetBtnRT);
            }
            else
            {
                btnCenter = GetFallbackButtonCenter(targetId);
            }

            // bubble 宽度根据消息长度自适应: 最少 0.22 最多 0.40
            float msgLen = gs.ActiveSoftHint != null ? gs.ActiveSoftHint.Length : 8f;
            float bubbleWidth = Mathf.Clamp(0.14f + msgLen * 0.018f, 0.22f, 0.40f);
            float bubbleHeight = 0.08f;
            float offsetAboveButton = 0.025f;
            bool bubbleBelowBtn = false;
            
            float bubbleBottomY = btnCenter.y + bubbleHeight/2 + offsetAboveButton;
            float bubbleTopY = bubbleBottomY + bubbleHeight;
            
            if (bubbleTopY > 0.95f)
            {
                bubbleTopY = btnCenter.y - bubbleHeight/2 - offsetAboveButton;
                bubbleBottomY = bubbleTopY - bubbleHeight;
                bubbleBelowBtn = true;
            }
            
            hrt.anchorMin = new Vector2(btnCenter.x - bubbleWidth, bubbleBottomY);
            hrt.anchorMax = new Vector2(btnCenter.x + bubbleWidth, bubbleTopY);
            hrt.pivot = new Vector2(0.5f, 0);
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            // 边界钳制 — 防止气泡超出屏幕被截断
            float aMinX = hrt.anchorMin.x, aMaxX = hrt.anchorMax.x;
            float aMinY = hrt.anchorMin.y, aMaxY = hrt.anchorMax.y;
            if (aMinX < 0) { aMinX = 0; aMaxX = bubbleWidth * 2; }
            if (aMaxX > 1) { aMaxX = 1; aMinX = 1 - bubbleWidth * 2; }
            if (aMinY < 0) aMinY = 0;
            if (aMaxY > 1) aMaxY = 1;
            hrt.anchorMin = new Vector2(aMinX, aMinY);
            hrt.anchorMax = new Vector2(aMaxX, aMaxY);
            
            // —— 手指引导  ——
            // 直接指向目标按钮中心 (不受 bubble 翻转影响)
            if (_softHintHand != null)
            {
                var handRT = _softHintHand.GetComponent<RectTransform>();
                // 让 hand 挂到 btn 上, 位置在按钮中心
                handRT.SetParent(_root, false);
                // 手指位置 = btnCenter 正上方 40px (bubble 在 btn 上方, 手指从 bubble 底部垂下)
                // 或者: 手指直接覆盖在按钮中心 (引导点击)
                handRT.anchorMin = new Vector2(btnCenter.x, btnCenter.y);
                handRT.anchorMax = new Vector2(btnCenter.x, btnCenter.y);
                handRT.pivot = new Vector2(0.5f, 0.5f);
                // 手指中心点 = btnCenter + 稍偏上让手指看起来在"指向"
                float handOffsetY = bubbleBelowBtn ? 0.05f : 0.02f;  // bubble 在 btn 下方时手指离 btn 更远
                handRT.anchoredPosition = new Vector2(0, handOffsetY * 960);  // canvas 坐标系, 960 是高
                _softHintHand.raycastTarget = false;
                _softHintHand.gameObject.SetActive(true);
                // 手指呼吸动画
                if (_handBreath != null) StopCoroutine(_handBreath);
                _handBreath = StartCoroutine(HandBreathing(handRT));
            }
            
            _softHintBubble.transform.SetAsLastSibling();
            
            ApplyButtonHighlights(gs.ActiveSoftHintTarget);
        }
        else
        {
            SA(_softHintBubble, false);
            if (_softHintHand != null) _softHintHand.gameObject.SetActive(false);
            if (_handBreath != null) { StopCoroutine(_handBreath); _handBreath = null; }
            ResetButtonHighlights();
        }
    }

    // —— 手指引导呼吸动画: scale 脉冲 + alpha 呼吸 ——
    System.Collections.IEnumerator HandBreathing(RectTransform handRT)
    {
        var txt = handRT.GetComponent<Text>();
        float t = 0f;
        while (handRT != null && handRT.gameObject.activeSelf)
        {
            t += Time.deltaTime;
            // Scale: 1.0 → 1.25 → 1.0 (周期 1.4s)
            float s = 1f + 0.25f * Mathf.Sin(t * Mathf.PI * 2f / 1.4f);
            handRT.localScale = new Vector3(s, s, 1f);
            // Alpha: 0.7 → 1.0 → 0.7 (周期 1.8s)
            if (txt != null)
            {
                float a = 0.85f + 0.15f * Mathf.Sin(t * Mathf.PI * 2f / 1.8f);
                var c = txt.color; c.a = a; txt.color = c;
            }
            yield return null;
        }
        _handBreath = null;
    }

    Vector2 GetAnchorCenterInRoot(RectTransform rt)
    {
        float x = (rt.anchorMin.x + rt.anchorMax.x) / 2f;
        float y = (rt.anchorMin.y + rt.anchorMax.y) / 2f;
        
        Transform parent = rt.parent;
        while (parent != null && parent != _root)
        {
            var parentRT = parent as RectTransform;
            if (parentRT == null) break;
            
            float sizeX = parentRT.anchorMax.x - parentRT.anchorMin.x;
            float sizeY = parentRT.anchorMax.y - parentRT.anchorMin.y;
            
            x = parentRT.anchorMin.x + x * sizeX;
            y = parentRT.anchorMin.y + y * sizeY;
            
            parent = parentRT.parent;
        }
        
        return new Vector2(x, y);
    }

    Vector2 GetFallbackButtonCenter(string targetId)
    {
        // Computed from actual button anchors:
        // attack:   anchorMin=(0.03,0.52), anchorMax=(0.33,0.92) → center in Actions
        // possess:  anchorMin=(0.35,0.52), anchorMax=(0.62,0.92) → center in Actions
        // ultimate: anchorMin=(0.68,0.52), anchorMax=(0.97,0.92) → center in Actions
        // defend:   anchorMin=(0.03,0.08), anchorMax=(0.33,0.48) → center in Actions
        // flee:     anchorMin=(0.35,0.08), anchorMax=(0.62,0.48) → center in Actions
        // Actions:  anchorMin=(0,0.06),    anchorMax=(1,0.28)    → in CombatPanel
        // CombatPanel: anchorMin=(0,0),    anchorMax=(1,1)       → in Root
        
        switch(targetId)
        {
            case "attack":   return new Vector2(0.18f, 0.218f);
            case "possess":  return new Vector2(0.485f, 0.218f);
            case "ultimate": return new Vector2(0.825f, 0.218f);
            case "defend":   return new Vector2(0.18f, 0.122f);
            case "flee":     return new Vector2(0.485f, 0.122f);
            default:         return new Vector2(0.5f, 0.218f);
        }
    }

    void ResetButtonHighlights()
    {
        if (_cAtkBtn != null)
        {
            var img = _cAtkBtn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.88f, 0.42f, 0.26f);  // DangerOrange
        }
        if (_cPossBtn != null)
        {
            var img = _cPossBtn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.10f, 0.78f, 0.62f);  // HealthGreen (之前是紫!)
        }
        if (_cDefBtn != null)
        {
            var img = _cDefBtn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.42f, 0.62f, 0.92f);  // InfoBlue
        }
        if (_cFleeBtn != null)
        {
            var img = _cFleeBtn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.52f, 0.56f, 0.68f);  // MidGray
        }
        if (_cUltBtn != null)
        {
            var img = _cUltBtn.GetComponent<Image>();
            if (img != null) img.color = new Color(0.78f, 0.70f, 0.38f);  // WarningYellow
        }
    }

    void ApplyButtonHighlights(string targetId)
    {
        ResetButtonHighlights();
        
        Color dimColor = new Color(0.32f, 0.36f, 0.50f);  // UiDarkStat (之前偏紫 0.3,0.25,0.35)
        
        if (targetId == "attack")
        {
            if (_cAtkBtn != null)
            {
                var img = _cAtkBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(1.0f, 0.55f, 0.35f);  // DangerOrange 亮版
            }
        }
        else if (targetId == "possess")
        {
            if (_cPossBtn != null)
            {
                var img = _cPossBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(0.10f, 0.95f, 0.78f);  // HealthGreen 亮版 (之前是紫!)
            }
        }
        else if (targetId == "defend")
        {
            if (_cDefBtn != null)
            {
                var img = _cDefBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(0.52f, 0.82f, 0.97f);  // InfoBlue 亮版
            }
        }
        else if (targetId == "flee")
        {
            if (_cFleeBtn != null)
            {
                var img = _cFleeBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(0.62f, 0.66f, 0.78f);  // MidGray 亮版
            }
        }
        
        if (targetId == "attack" || targetId == "possess" || targetId == "defend" || targetId == "flee")
        {
            if (_cAtkBtn != null && targetId != "attack")
            {
                var img = _cAtkBtn.GetComponent<Image>();
                if (img != null) img.color = dimColor;
            }
            if (_cPossBtn != null && targetId != "possess")
            {
                var img = _cPossBtn.GetComponent<Image>();
                if (img != null) img.color = dimColor;
            }
            if (_cDefBtn != null && targetId != "defend")
            {
                var img = _cDefBtn.GetComponent<Image>();
                if (img != null) img.color = dimColor;
            }
            if (_cFleeBtn != null && targetId != "flee")
            {
                var img = _cFleeBtn.GetComponent<Image>();
                if (img != null) img.color = dimColor;
            }
            if (_cUltBtn != null)
            {
                var img = _cUltBtn.GetComponent<Image>();
                if (img != null) img.color = dimColor;
            }
        }
    }

    void ApplySoftHintButtonHighlights(CompleteGameSystem gs)
    {
        if (!string.IsNullOrEmpty(gs.ActiveSoftHint))
        {
            ApplyButtonHighlights(gs.ActiveSoftHintTarget);
        }
        else
        {
            ResetButtonHighlights();
        }
    }

    void AdjustSoftHintPosition(string targetId)
    {
        var hrt = _softHintBubble.GetComponent<RectTransform>();
        
        _softHintBubble.transform.SetParent(_root, false);
        
        float targetX = 0.5f;
        float targetY = 0.34f;
        
        switch(targetId)
        {
            case "attack": targetX = 0.16f; break;
            case "possess": targetX = 0.46f; break;
            case "ultimate": targetX = 0.80f; break;
            case "defend": targetX = 0.16f; break;
            case "flee": targetX = 0.46f; break;
        }
        
        hrt.anchorMin = Vector2.zero;
        hrt.anchorMax = Vector2.one;
        hrt.pivot = new Vector2(0.5f, 0);
        hrt.offsetMin = new Vector2(targetX * Screen.width - 140, targetY * Screen.height);
        hrt.offsetMax = new Vector2(targetX * Screen.width + 140, targetY * Screen.height + 40);
    }

    void UpdateCombatFormSlots(CompleteGameSystem gs, GameManager.PlayerData p)
    {
        if (gs == null || p == null || _cFormRow == null)
            return;

        if (p.ownedForms == null)
            return;

        int deadCount = 0;
        if (p.deadForms != null) foreach (var d in p.deadForms) if (d) deadCount++;
        if (p.ownedForms.Count == _lastFormCount && p.currentFormId == _lastCurrentForm && deadCount == _lastDeadCount)
            return;
        _lastFormCount = p.ownedForms.Count;
        _lastDeadCount = deadCount;
        _lastCurrentForm = p.currentFormId;

        for (int i = _cFormRow.childCount - 1; i >= 0; i--)
            DestroyImmediate(_cFormRow.GetChild(i).gameObject);

        foreach (var formId in p.ownedForms)
        {
            bool isCurrent = formId == p.currentFormId;
            int slotIdx = p.ownedForms.IndexOf(formId);
            bool isDead = slotIdx >= 0 && slotIdx < p.deadForms.Count && p.deadForms[slotIdx];
            int resonanceLevel = gs.GetFormResonanceLevel(formId);
            Color resColor = GetResonanceColor(resonanceLevel);

            Color baseColor = isDead
                ? new Color(0.10f, 0.04f, 0.04f, 0.65f)
                : isCurrent
                    ? ParasiteTowerColorScheme.GlowAccent
                    : ParasiteTowerColorScheme.NearBlack;

            var slotGo = new GameObject($"F_{formId}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
            slotGo.transform.SetParent(_cFormRow, false);
            slotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(60, 32);
            slotGo.GetComponent<Image>().color = baseColor;
            
            if (isCurrent)
            {
                var outline = slotGo.GetComponent<Outline>();
                outline.effectColor = new Color(0f, 1f, 0.816f, 0.8f);
                outline.effectDistance = new Vector2(2, 2);
                
                var shadow = slotGo.GetComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0.5f, 0.4f, 0.5f);
                shadow.effectDistance = new Vector2(0, 0);
            }
            else
            {
                var outline = slotGo.GetComponent<Outline>();
                outline.effectColor = Color.clear;
                
                var shadow = slotGo.GetComponent<Shadow>();
                shadow.effectColor = new Color(0, 0, 0, 0.4f);
                shadow.effectDistance = new Vector2(1, -1);
            }

            var iconGo = new GameObject("I", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(slotGo.transform, false);
            var iconRT = iconGo.GetComponent<RectTransform>();
            iconRT.anchorMin = new Vector2(0.04f, 0.06f);
            iconRT.anchorMax = new Vector2(0.50f, 0.94f);
            iconRT.offsetMin = Vector2.zero; iconRT.offsetMax = Vector2.zero;
            iconGo.GetComponent<Image>().preserveAspect = true;
            iconGo.GetComponent<Image>().color = isDead ? new Color(0.3f, 0.15f, 0.15f, 0.5f) : new Color(1,1,1,0.95f);
            LoadIcon(iconGo.GetComponent<Image>(), formId == "human" ? "c_" + p.selectedClass : formId);

            var resGo = new GameObject("Resonance", typeof(RectTransform), typeof(Image));
            resGo.transform.SetParent(slotGo.transform, false);
            var resRT = resGo.GetComponent<RectTransform>();
            resRT.anchorMin = new Vector2(0.74f, 0.56f);
            resRT.anchorMax = new Vector2(0.98f, 0.94f);
            resRT.offsetMin = Vector2.zero; resRT.offsetMax = Vector2.zero;
            resGo.GetComponent<Image>().color = GetResonanceBgColor(resonanceLevel);
            
            var resTxtGo = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            resTxtGo.transform.SetParent(resGo.transform, false);
            Stretch(resTxtGo);
            var resTxt = resTxtGo.GetComponent<Text>();
            resTxt.font = F(); resTxt.fontSize = 8; resTxt.color = resColor; resTxt.alignment = TextAnchor.MiddleCenter;
            resTxt.text = $"★{resonanceLevel}"; resTxt.fontStyle = FontStyle.Bold; resTxt.raycastTarget = false;
            resTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            resTxt.verticalOverflow = VerticalWrapMode.Truncate;
            resTxt.resizeTextForBestFit = true;
            resTxt.resizeTextMinSize = 6; resTxt.resizeTextMaxSize = 8;

            var txtGo = new GameObject("T", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(slotGo.transform, false);
            var txtRT = txtGo.GetComponent<RectTransform>();
            txtRT.anchorMin = new Vector2(0.50f, 0.04f);
            txtRT.anchorMax = new Vector2(0.98f, 0.54f);
            txtRT.offsetMin = Vector2.zero; txtRT.offsetMax = Vector2.zero;
            var t = txtGo.GetComponent<Text>();
            t.font = F();
            t.fontSize = 9;
            t.color = isDead ? new Color(0.35f, 0.12f, 0.12f)
                : isCurrent ? new Color(0.98f, 0.98f, 0.99f) : resColor;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 6; t.resizeTextMaxSize = 9;
            string shortName = formId == "human" ? CName(p.selectedClass) : MName(formId);
            if (shortName.Length > 2) shortName = shortName.Substring(0, 2);
            t.text = isDead ? $"†{shortName}" : isCurrent ? $"<color=#00ffcc>{shortName}</color>" : $"{shortName}";
            t.raycastTarget = false;

            var btn = slotGo.GetComponent<Button>();
            btn.targetGraphic = slotGo.GetComponent<Image>();
            
            if (!isDead)
            {
                var cols = btn.colors;
                cols.normalColor = baseColor;
                cols.highlightedColor = isCurrent ? Color.Lerp(baseColor, new Color(0, 1f, 0.8f), 0.2f)
                    : Color.Lerp(baseColor, resColor, 0.2f);
                cols.pressedColor = Color.Lerp(baseColor, Color.black, 0.2f);
                btn.colors = cols;
            }

            // Click handler - switch form
            if (!isCurrent && !isDead)
            {
                string targetId = formId;
                btn.onClick.AddListener(() => {
                    gs.PlayerSwitchForm(targetId);
                });
            }
            
            if (isDead) 
            {
                btn.interactable = false;
                btn.enabled = false;
            }
        }
    }

    void UpdateExploreFormSlots(CompleteGameSystem gs, GameManager.PlayerData p)
    {
        if (gs == null || p == null || _eFormRow == null)
            return;

        if (p.ownedForms == null)
            return;

        // ★ 本函数每帧由 SyncExplore 调用, 之前无条件 DestroyImmediate + 重建整个形态栏,
        //   导致底部那一栏持续闪烁。改为内容签名变化时才重建。
        var sigSb = new System.Text.StringBuilder();
        for (int i = 0; i < p.ownedForms.Count; i++)
        {
            string fid = p.ownedForms[i];
            bool deadFlag = p.deadForms != null && i < p.deadForms.Count && p.deadForms[i];
            sigSb.Append(fid).Append(deadFlag ? '1' : '0')
                 .Append(gs.GetFormResonanceLevel(fid)).Append(',');
        }
        sigSb.Append('#').Append(p.currentFormId).Append('@').Append(p.selectedClass);
        string sig = sigSb.ToString();
        if (sig == _eFormSlotsSig && _eFormRow.childCount > 0)
            return;
        _eFormSlotsSig = sig;

        for (int i = _eFormRow.childCount - 1; i >= 0; i--)
            DestroyImmediate(_eFormRow.GetChild(i).gameObject);

        foreach (var formId in p.ownedForms)
        {
            bool isCurrent = formId == p.currentFormId;
            int slotIdx = p.ownedForms.IndexOf(formId);
            bool isDead = slotIdx >= 0 && slotIdx < p.deadForms.Count && p.deadForms[slotIdx];
            int resonanceLevel = gs.GetFormResonanceLevel(formId);
            Color resColor = GetResonanceColor(resonanceLevel);

            Color baseColor = isDead
                ? new Color(0.10f, 0.04f, 0.04f, 0.65f)
                : isCurrent
                    ? ParasiteTowerColorScheme.GlowAccent
                    : ParasiteTowerColorScheme.NearBlack;

            var slotGo = new GameObject($"EF_{formId}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
            slotGo.transform.SetParent(_eFormRow, false);
            slotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(60, 32);
            slotGo.GetComponent<Image>().color = baseColor;
            
            if (isCurrent)
            {
                var outline = slotGo.GetComponent<Outline>();
                outline.effectColor = new Color(0f, 1f, 0.816f, 0.8f);
                outline.effectDistance = new Vector2(2, 2);
                
                var shadow = slotGo.GetComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0.5f, 0.4f, 0.5f);
                shadow.effectDistance = new Vector2(0, 0);
            }
            else
            {
                var outline = slotGo.GetComponent<Outline>();
                outline.effectColor = Color.clear;
                
                var shadow = slotGo.GetComponent<Shadow>();
                shadow.effectColor = new Color(0, 0, 0, 0.4f);
                shadow.effectDistance = new Vector2(1, -1);
            }

            var iconGo = new GameObject("I", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(slotGo.transform, false);
            var iconRT = iconGo.GetComponent<RectTransform>();
            iconRT.anchorMin = new Vector2(0.06f, 0.08f);
            iconRT.anchorMax = new Vector2(0.60f, 0.92f);
            iconRT.offsetMin = Vector2.zero; iconRT.offsetMax = Vector2.zero;
            iconGo.GetComponent<Image>().preserveAspect = true;
            iconGo.GetComponent<Image>().color = isDead ? new Color(0.3f, 0.15f, 0.15f, 0.5f) : new Color(1,1,1,0.95f);
            LoadIcon(iconGo.GetComponent<Image>(), formId == "human" ? "c_" + p.selectedClass : formId);

            var resGo = new GameObject("Resonance", typeof(RectTransform), typeof(Image));
            resGo.transform.SetParent(slotGo.transform, false);
            var resRT = resGo.GetComponent<RectTransform>();
            resRT.anchorMin = new Vector2(0.70f, 0.56f);
            resRT.anchorMax = new Vector2(0.98f, 0.94f);
            resRT.offsetMin = Vector2.zero; resRT.offsetMax = Vector2.zero;
            resGo.GetComponent<Image>().color = GetResonanceBgColor(resonanceLevel);
            
            var resTxtGo = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            resTxtGo.transform.SetParent(resGo.transform, false);
            Stretch(resTxtGo);
            var resTxt = resTxtGo.GetComponent<Text>();
            resTxt.font = F(); resTxt.fontSize = 7; resTxt.color = resColor; resTxt.alignment = TextAnchor.MiddleCenter;
            resTxt.text = $"★{resonanceLevel}"; resTxt.fontStyle = FontStyle.Bold; resTxt.raycastTarget = false;
            resTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            resTxt.verticalOverflow = VerticalWrapMode.Truncate;
            resTxt.resizeTextForBestFit = true;
            resTxt.resizeTextMinSize = 5; resTxt.resizeTextMaxSize = 7;

            var txtGo = new GameObject("T", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(slotGo.transform, false);
            var txtRT = txtGo.GetComponent<RectTransform>();
            txtRT.anchorMin = new Vector2(0.60f, 0.04f);
            txtRT.anchorMax = new Vector2(0.98f, 0.54f);
            txtRT.offsetMin = Vector2.zero; txtRT.offsetMax = Vector2.zero;
            var t = txtGo.GetComponent<Text>();
            t.font = F();
            t.fontSize = 8;
            t.color = isDead ? new Color(0.35f, 0.12f, 0.12f)
                : isCurrent ? new Color(0.98f, 0.98f, 0.99f) : resColor;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 5; t.resizeTextMaxSize = 8;
            string shortName = formId == "human" ? CName(p.selectedClass) : MName(formId);
            if (shortName.Length > 2) shortName = shortName.Substring(0, 2);
            t.text = isDead ? $"†{shortName}" : isCurrent ? $"<color=#00ffcc>{shortName}</color>" : $"{shortName}";
            t.raycastTarget = false;

            var btn = slotGo.GetComponent<Button>();
            btn.targetGraphic = slotGo.GetComponent<Image>();
            
            if (!isDead)
            {
                var cols = btn.colors;
                cols.normalColor = baseColor;
                cols.highlightedColor = isCurrent ? Color.Lerp(baseColor, new Color(0, 1f, 0.8f), 0.2f)
                    : Color.Lerp(baseColor, resColor, 0.2f);
                cols.pressedColor = Color.Lerp(baseColor, Color.black, 0.2f);
                btn.colors = cols;
            }

            if (!isCurrent && !isDead)
            {
                string targetId = formId;
                btn.onClick.AddListener(() => {
                    gs.PlayerSwitchForm(targetId);
                });
            }
            
            if (isDead) 
            {
                btn.interactable = false;
                btn.enabled = false;
            }
        }
    }
    
    Color GetResonanceColor(int level)
    {
        switch (level)
        {
            case 2: return new Color(0.5f, 0.9f, 0.5f);
            case 3: return new Color(0.6f, 0.8f, 1f);
            case 4: return new Color(0.9f, 0.6f, 1f);
            case 5: return new Color(1f, 0.7f, 0.4f);
            default: return new Color(0.6f, 0.6f, 0.6f);
        }
    }
    
    Color GetResonanceBgColor(int level)
    {
        switch (level)
        {
            case 2: return new Color(0.08f, 0.3f, 0.08f, 0.85f);
            case 3: return new Color(0.08f, 0.2f, 0.35f, 0.85f);
            case 4: return new Color(0.25f, 0.12f, 0.35f, 0.85f);
            case 5: return new Color(0.35f, 0.15f, 0.12f, 0.85f);
            default: return new Color(0.15f, 0.12f, 0.2f, 0.8f);
        }
    }

    void SyncOver(CompleteGameSystem gs, GameManager.PlayerData p)
    {
        if (_rptBuilt) return;
        _rptBuilt = true;

        var rpt = gs.LastReport;
        if (rpt == null) return;

        // ★ 批次4: 历史最高对比 — 破 maxFloorReached 时显示新纪录横幅
        bool isNewFloorRecord = false;
        int bestFloor = 0;
        var mps = MetaProgressSystem.Instance;
        if (mps != null)
        {
            bestFloor = mps.metaData.maxFloorReached;
            if (rpt.floorsReached > bestFloor)
            {
                isNewFloorRecord = true;
            }
        }
        // 如果 MetaProgress 还没写入 (OnFloorClear 在结算后才调用)，兜底用本地 Report 对比
        if (isNewFloorRecord && _rptNewRecord != null)
            _rptNewRecord.gameObject.SetActive(true);
        else if (_rptNewRecord != null)
            _rptNewRecord.gameObject.SetActive(false);

        // Title based on mode — 去紫化: 胜利用 accent 青, 失败用 CriticalRed
        string modeLabel;
        if (rpt.isVictory)
        {
            modeLabel = rpt.modeName;
            if (_rptTitle) _rptTitle.color = ParasiteTowerColorScheme.HealthGreen;
            ST(_rptSubtitle, $"{rpt.modeName.ToUpper()} · COMPLETE");
        }
        else
        {
            modeLabel = "闯塔终止报告";
            if (_rptTitle) _rptTitle.color = ParasiteTowerColorScheme.CriticalRed;
            ST(_rptSubtitle, $"ASCENT TERMINATED · {rpt.deathCause}");
        }
        ST(_rptTitle, modeLabel);
        // 结算报告入场音 — 胜利上行/失败低鸣, 补齐结算页仪式感
        AudioManager.Instance?.PlaySFX(rpt.isVictory ? "levelUp" : "alert", 0.9f);

        ST(_rptRank, rpt.rank);
        if (_rptRank) _rptRank.color = rpt.rank == "SSS"
            ? ParasiteTowerColorScheme.CriticalRed
            : rpt.rank.StartsWith("S")
                ? ParasiteTowerColorScheme.HealthGreen
                : ParasiteTowerColorScheme.WarningYellow;

        // ★ 批次4: 楼层进度条 — 动态填充 + 历史最高对比文本
        float progress = Mathf.Clamp01((float)rpt.floorsReached / Mathf.Max(1, rpt.maxFloors));
        if (_rptFloorFill != null)
        {
            var fillRT = _rptFloorFill.GetComponent<RectTransform>();
            // 宽度 = wrap宽度 * progress — 用 layout 刷新后设 anchorMax.x
            var parentRT = fillRT.parent as RectTransform;
            if (parentRT != null)
            {
                Canvas.ForceUpdateCanvases();
                float parentW = parentRT.rect.width > 1f ? parentRT.rect.width : 300f;
                fillRT.anchorMax = new Vector2(progress, 0.5f);
                fillRT.offsetMin = new Vector2(2, -3);
                fillRT.offsetMax = new Vector2(2, 3);
            }
        }

        // 楼层数字 + 历史最高对比
        string floorText = rpt.stagesCleared > 0
            ? $"第{rpt.stagesCleared}关 F{rpt.floorsReached}/{rpt.maxFloors}"
            : $"{rpt.floorsReached}/{rpt.maxFloors}";
        if (isNewFloorRecord) floorText += " ★";
        else if (bestFloor > rpt.floorsReached) floorText += $"  (历史最高 F{bestFloor})";
        ST(_rptFloor, floorText);

        ST(_rptPossess, $"{rpt.possessions}");
        ST(_rptKills, $"{rpt.kills}");

        int mins = Mathf.FloorToInt(rpt.survivalSeconds / 60f);
        int secs = Mathf.FloorToInt(rpt.survivalSeconds % 60f);
        ST(_rptTime, $"{mins}分{secs}秒" + (mins < 3 && rpt.isVictory ? " ★" : ""));

        int hostMins = Mathf.FloorToInt(rpt.longestHostSeconds / 60f);
        int hostSecs = Mathf.FloorToInt(rpt.longestHostSeconds % 60f);
        ST(_rptHost, $"{rpt.longestHost}（{hostMins*60+hostSecs}秒）");

        ST(_rptPollution, $"{rpt.maxPollution:F0}%");
        if (_rptPollution) _rptPollution.color = rpt.maxPollution >= 80
            ? ParasiteTowerColorScheme.CriticalRed
            : rpt.maxPollution >= 50
                ? ParasiteTowerColorScheme.WarningYellow
                : ParasiteTowerColorScheme.HealthGreen;

        ST(_rptForm, rpt.finalForm);

        ST(_rptScore, $"SCORE  {rpt.score}");
        ST(_rptEcho, $"ECHO · 残响  +{rpt.echoReward}");

        string[] quotes = {
            "你征服了暗塔，但塔已占据你的灵魂。",
            "每一次闯塔都是一次蜕变。",
            "寄生不是夺取，是你在延续。",
            "暗塔之轮从未停歇。"
        };
        ST(_rptQuote, $"\"{quotes[UnityEngine.Random.Range(0, quotes.Length)]}\"");

        // 构筑回顾
        ST(_rptBuildTier, rpt.pollutionTier);
        ST(_rptBuildForms, $"{rpt.formCount}");
        ST(_rptBuildLegacy, rpt.legacySummary);

        if (_rptShareBtn != null)
        {
            var btn = _rptShareBtn.GetComponent<Button>();
            var img = _rptShareBtn.GetComponent<Image>();
            bool canShare = PosterShareSystem.Instance != null && rpt != null;
            if (btn != null) btn.interactable = canShare;
            if (img != null) img.color = canShare ? ParasiteTowerColorScheme.InfoBlue : ParasiteTowerColorScheme.TextMuted;
        }
    }

    void SyncEnd(CompleteGameSystem gs)
    {
        ST(_enTitle, gs.LastEndingTitle);
        ST(_enSub, gs.LastMessage);
        ST(_enBody, gs.LastEndingText);
    }

    void SyncAltar(CompleteGameSystem gs)
    {
        var a = gs.PendingAltar; if(a==null) return;
        ST(_alAggN, a.aggressiveName); ST(_alAggD, a.aggressiveDesc);
        ST(_alConN, a.conservativeName); ST(_alConD, a.conservativeDesc);
    }

    // ========== UI HELPERS ==========
}