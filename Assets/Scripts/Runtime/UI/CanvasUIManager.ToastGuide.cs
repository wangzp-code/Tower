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
    public void ShowToast(string message, float duration = 2f)
    {
        if (string.IsNullOrEmpty(message)) return;
        // ★ 提示统一 (用户反馈"两个顶部提示同时出现、下面的被遮住"):
        //   Toast 容器 anchor(0.5,0.90) 与 FlashBanner(y=-96) 几乎同位, 且 Toast 弹出会淡入 0.7 全屏黑幕
        //   并因后创建而盖住 FlashBanner — 现全部转发进 FlashBanner 串行队列, 全局只有一个顶部提示在显示
        ShowFlashBanner(message, Color.white, duration);
    }
    // ShowToastLegacy 旧黑幕 Toast 已删除 — 与 FlashBanner 同位并发互相遮挡, 全部统一走 FlashBanner 串行队列

    void EnsureToastContainer()
    {
        if (_toastContainer != null) return;

        // 黑幕遮罩 — 默认隐藏, 显示 Toast 时淡入
        var curtainGo = new GameObject("ToastCurtain", typeof(RectTransform), typeof(Image));
        curtainGo.transform.SetParent(_root, false);
        var curtainRT = curtainGo.GetComponent<RectTransform>();
        curtainRT.anchorMin = Vector2.zero;
        curtainRT.anchorMax = Vector2.one;
        curtainRT.offsetMin = Vector2.zero;
        curtainRT.offsetMax = Vector2.zero;
        var curtainImg = curtainGo.GetComponent<Image>();
        curtainImg.color = new Color(0f, 0f, 0f, 0.7f);
        curtainImg.raycastTarget = false;
        curtainGo.SetActive(false);
        _toastCurtain = curtainGo;

        _toastContainer = new GameObject("ToastContainer", typeof(RectTransform));
        _toastContainer.transform.SetParent(_root, false);
        _toastContainer.layer = _root.gameObject.layer;
        _toastContainerRT = _toastContainer.GetComponent<RectTransform>();
        // 顶部 (F1 战斗标题正下方), 居中显示
        _toastContainerRT.anchorMin = new Vector2(0.5f, 0.90f);
        _toastContainerRT.anchorMax = new Vector2(0.5f, 0.90f);
        _toastContainerRT.pivot = new Vector2(0.5f, 0.5f);
        _toastContainerRT.sizeDelta = new Vector2(0, 0);

        var vlg = _toastContainer.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 8;
        vlg.padding = new RectOffset(0, 0, 5, 5);

        var cg = _toastContainer.AddComponent<CanvasGroup>();
        cg.alpha = 1f;
    }

    // ★ 批次6: 探索↔战斗切换淡黑幕 — fade in 0.18s + 停顿 0.05s + fade out 0.18s
    System.Collections.IEnumerator AnimateScreenFade()
    {
        if (_transBlack == null) yield break;
        _transBlack.gameObject.SetActive(true);
        float durIn = 0.18f, durOut = 0.18f, hold = 0.05f;
        float t;
        // fade in
        t = 0;
        while (t < durIn)
        {
            t += Time.unscaledDeltaTime;
            float e = 1f - Mathf.Pow(1f - t / durIn, 3f);
            var c = _transBlack.color; c.a = e; _transBlack.color = c;
            yield return null;
        }
        // hold
        yield return new WaitForSecondsRealtime(hold);
        // fade out
        t = 0;
        while (t < durOut)
        {
            t += Time.unscaledDeltaTime;
            float e = Mathf.Pow(1f - t / durOut, 3f);
            var c = _transBlack.color; c.a = e; _transBlack.color = c;
            yield return null;
        }
        var reset = _transBlack.color; reset.a = 0f; _transBlack.color = reset;
        _transBlack.gameObject.SetActive(false);
    }

    // ★ 批次9: 通用面板入场 — alpha 0→1 + scale fromScale→1, ease-out cubic
    System.Collections.IEnumerator PanelEntrance(GameObject panel, float dur, float fromScale)
    {
        if (panel == null) yield break;
        var cg = panel.GetComponent<CanvasGroup>();
        if (cg == null) cg = panel.AddComponent<CanvasGroup>();
        var rt = panel.GetComponent<RectTransform>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;
        rt.localScale = new Vector3(fromScale, fromScale, 1f);
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            float e = 1f - Mathf.Pow(1f - p, 3f);  // ease-out cubic
            cg.alpha = e;
            float s = Mathf.Lerp(fromScale, 1f, e);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        cg.alpha = 1f;
        cg.blocksRaycasts = true;
        cg.interactable = true;
        rt.localScale = Vector3.one;
    }

    IEnumerator AnimateToastRoutine(GameObject toastGo, Image img, Text txt, float duration)
    {
        if (toastGo == null) yield break;
        float halfDur = Mathf.Max(0.5f, duration * 0.2f);

        float t = 0;
        while (t < halfDur && toastGo != null)
        {
            t += Time.deltaTime;
            float a = Mathf.Lerp(0, 1f, Mathf.Clamp01(t / halfDur));
            img.color = new Color(img.color.r, img.color.g, img.color.b, 0.75f * a);
            if (txt != null) txt.color = new Color(txt.color.r, txt.color.g, txt.color.b, a);
            yield return null;
        }

        float holdTime = Mathf.Max(0.3f, duration - halfDur * 2f);
        yield return new WaitForSeconds(holdTime);

        if (toastGo == null)
        {
            FadeOutCurtain();
            yield break;
        }
        t = 0;
        while (t < halfDur && toastGo != null)
        {
            t += Time.deltaTime;
            float a = 1f - Mathf.Clamp01(t / halfDur);
            img.color = new Color(img.color.r, img.color.g, img.color.b, 0.75f * a);
            if (txt != null) txt.color = new Color(txt.color.r, txt.color.g, txt.color.b, a);
            yield return null;
        }

        FadeOutCurtain();
        if (toastGo != null) Destroy(toastGo);
    }

    void EnsureToastCurtain()
    {
        if (_toastCurtain != null) return;
        // 没走 EnsureToastContainer 也要兜底
        EnsureToastContainer();
    }

    IEnumerator FadeCurtainRoutine(CanvasGroup cg, float dur, float targetAlpha)
    {
        if (cg == null) yield break;
        float t = 0;
        float start = cg.alpha;
        while (t < dur && cg != null)
        {
            t += Time.deltaTime;
            cg.alpha = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(t / dur));
            yield return null;
        }
        if (cg != null) cg.alpha = targetAlpha;
    }

    void FadeOutCurtain()
    {
        if (_toastCurtain == null) return;
        StartCoroutine(FadeCurtainRoutine(_toastCurtain.GetComponent<CanvasGroup>(), 0.3f, 0f));
        // 0.35s 后彻底禁用
        StartCoroutine(DisableCurtainAfter(0.4f));
    }

    IEnumerator DisableCurtainAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (_toastCurtain != null) _toastCurtain.SetActive(false);
    }

    // ========== BUTTON GUIDE SYSTEM ==========
    void ShowGuideBubble(string targetId, string message, float duration = 3f)
    {
        HideGuideBubble();
        
        _guideTargetId = targetId;
        _guideShowTime = Time.time;
        _guideFindRetries = 0;
        
        EnsureGuideBubble();
        if (_guideBubble == null) return;
        
        _guideBubble.SetActive(true);
        _guideBubbleRT.localScale = Vector3.zero;
        var cg = _guideBubble.GetComponent<CanvasGroup>();
        if (cg == null) cg = _guideBubble.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        
        if (_guideCoroutine != null) StopCoroutine(_guideCoroutine);
        _guideCoroutine = StartCoroutine(GuideDelayedShowRoutine(duration));
        
        LogHelper.Debug($"[Guide] ShowGuideBubble: {targetId} - {message}");
    }
    
    System.Collections.IEnumerator GuideDelayedShowRoutine(float duration)
    {
        yield return null; // 等布局刷新
        UpdateGuidePosition();
        yield return StartCoroutine(GuideAnimationRoutine(duration));
    }
    
    public void HideGuideBubble()
    {
        if (_guideCoroutine != null)
        {
            StopCoroutine(_guideCoroutine);
            _guideCoroutine = null;
        }
        if (_guideBubble != null && _guideBubble.activeSelf)
        {
            _guideBubble.SetActive(false);
        }
        _guideTargetId = null;
    }
    
    System.Collections.IEnumerator GuideAnimationRoutine(float duration)
    {
        // 淡入
        float t = 0;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.25f);
            _guideBubbleRT.localScale = Vector3.Lerp(Vector3.zero, Vector3.one, k);
            var cg = _guideBubble.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = k;
            // 仅淡入阶段更新位置 (一次足够, 避免重复计算)
            if (Mathf.Approximately(k, 1f)) UpdateGuidePosition();
            yield return null;
        }

        // 保持阶段: 轻微 bounce + 柔和 pulse
        float remainTime = duration;
        Vector3 basePos = _guideBubbleRT.localPosition; // 缓存基准位置, 动画只叠加 bounce 偏移
        while (remainTime > 0)
        {
            remainTime -= Time.deltaTime;
            // 每 0.5s 刷新一次基准位置 (按钮布局可能变化)
            if (Mathf.Repeat(Time.time, 0.5f) < Time.deltaTime)
            {
                UpdateGuidePosition();
                basePos = _guideBubbleRT.localPosition;
            }
            // 柔和弹跳: 0~5px, 2Hz (之前 0~14px, 3Hz 太凶)
            float bounce = Mathf.Abs(Mathf.Sin(Time.time * 2f)) * 5f;
            _guideBubbleRT.localPosition = basePos + new Vector3(0, bounce, 0);
            float pulse = 1f + 0.04f * Mathf.Sin(Time.time * 2f);
            _guideBubbleRT.localScale = Vector3.one * pulse;
            yield return null;
        }

        // 淡出
        t = 0;
        while (t < 0.2f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.2f);
            var cg = _guideBubble.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f - k;
            _guideBubbleRT.localScale = Vector3.one * (1f - 0.2f * k);
            yield return null;
        }

        HideGuideBubble();
    }
    
    void UpdateGuidePosition()
    {
        if (_guideBubble == null || string.IsNullOrEmpty(_guideTargetId)) return;
        if (_root == null) return;

        GameObject targetObj = GetGuideTarget(_guideTargetId);
        if (targetObj == null)
        {
            _guideFindRetries++;
            if (_guideFindRetries > MaxGuideFindRetries)
            {
                if (_guideBubble.activeSelf) _guideBubble.SetActive(false);
            }
            return;
        }
        _guideFindRetries = 0;

        var targetRT = targetObj.GetComponent<RectTransform>();
        if (targetRT == null) return;

        // ===== 直接把 target 的世界中心 -> 映射到 _root (SafeArea) 本地坐标 =====
        // 替代冗长的 WorldCorners → WorldToScreenPoint → ScreenPointToLocalPointInRectangle 链
        Vector3 targetWorldCenter = targetRT.TransformPoint(targetRT.rect.center);
        Vector3 localCenter = (_root as RectTransform).InverseTransformPoint(targetWorldCenter);
        float targetTopY = localCenter.y + targetRT.rect.height * 0.5f;

        // 手紧贴目标正上方: 目标顶 + 小手半高 + 4px gap
        float handHalfH = _guideBubbleRT.rect.height * 0.5f;
        float desiredY = targetTopY + handHalfH + 4f;

        _guideBubbleRT.localPosition = new Vector3(localCenter.x, desiredY, 0);
    }
    
    GameObject GetGuideTarget(string targetId)
    {
        switch (targetId)
        {
            case "attack":
            case "btn-attack-bottom":
                return _cAtkBtn?.gameObject;
            case "possess":
            case "btn-possess-bottom":
                return _cPossBtn?.gameObject;
            case "defend":
            case "btn-defend-bottom":
                return _cDefBtn?.gameObject;
            case "flee":
            case "btn-flee-bottom":
                return _cFleeBtn?.gameObject;
            case "save":
            case "btn-save-bottom":
                return _eSaveBtn;
            case "evolution":
            case "btn-evolution":
                return _eEvoBtn;
            case "skill":
            case "btn-skill":
                return _eSkillBtn;
            case "btn-menu-icon":
            case "menu":
            case "btn-menu":
                return _eMenuBtn;
            case "dpad":
            case "dpad-container":
                // Use Transform.Find instead of GameObject.Find to find inactive objects
                if (_explorePanel != null)
                {
                    var found = _explorePanel.transform.Find("DPad");
                    if (found != null) return found.gameObject;
                }
                // Fallback: search all panels (including inactive ones)
                var allPanels = new[] { _explorePanel, _combatPanel };
                foreach (var panel in allPanels)
                {
                    if (panel != null)
                    {
                        var found = panel.transform.Find("DPad");
                        if (found != null) return found.gameObject;
                    }
                }
                return null;
            case "fslot-0":
            case "form_slot_0":
                // 从形态行容器中查找第一个形态槽
                if (_eFormRow != null && _eFormRow.childCount > 0)
                    return _eFormRow.GetChild(0).gameObject;
                if (_cFormRow != null && _cFormRow.childCount > 0)
                    return _cFormRow.GetChild(0).gameObject;
                return null;
            case "anchor-bar":
                // 锚点管理是菜单项，指向菜单按钮
                return _eMenuBtn;
            case "pol-badge":
                // 污染徽章指向菜单中的污染技能按钮
                if (_explorePanel != null)
                {
                    var found = _explorePanel.transform.Find("PollutionBadge");
                    if (found != null) return found.gameObject;
                }
                return _eMenuBtn; // fallback到菜单按钮
            case "btn-ultimate":
                return _cUltBtn?.gameObject;
            // ★ 批次10: 器官槽行 + ComboBar 手势定位
            case "bio-slot-row":
                var hud = BioAssemblyHUD.Instance;
                var slotRow = hud?.SlotRowContainer;
                return slotRow != null ? slotRow.gameObject : null;
            case "bio-combo-bar":
                var hud2 = BioAssemblyHUD.Instance;
                var comboBar = hud2?.ComboBarRT;
                return comboBar != null ? comboBar.gameObject : null;
            default:
                return null;
        }
    }
    
    void EnsureGuideBubble()
    {
        if (_guideBubble != null) return;
        if (_root == null) return;

        // 精致  手势引导: 小巧, 目标中心正上方, 向下指向
        _guideBubble = new GameObject("GuideHand", typeof(RectTransform), typeof(Text), typeof(Outline), typeof(CanvasGroup));
        _guideBubble.transform.SetParent(_root, false);
        _guideBubble.layer = _root.gameObject.layer;

        _guideBubbleRT = _guideBubble.GetComponent<RectTransform>();
        _guideBubbleRT.sizeDelta = new Vector2(32f, 32f);
        _guideBubbleRT.anchorMin = new Vector2(0.5f, 0.5f);
        _guideBubbleRT.anchorMax = new Vector2(0.5f, 0.5f);
        _guideBubbleRT.pivot = new Vector2(0.5f, 0.5f);
        _guideBubbleRT.localPosition = Vector3.zero;

        var handTxt = _guideBubble.GetComponent<Text>();
        handTxt.font = F();
        handTxt.text = "\uD83D\uDC4B"; // 
        handTxt.fontSize = 24;
        handTxt.color = new Color(0f, 1f, 0.816f, 1f);
        handTxt.alignment = TextAnchor.MiddleCenter;
        handTxt.raycastTarget = false;
        _guideBubbleText = handTxt;

        var outline = _guideBubble.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 1f, 0.816f, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);

        var cg = _guideBubble.GetComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;

        LogHelper.Debug("[Guide] EnsureGuideBubble created (compact hand mode)");
    }
    
    void UpdateGuideAnimation()
    {
        if (_guideBubble == null || !_guideBubble.activeSelf) return;
        UpdateGuidePosition();
    }

    // ========== TUTORIAL PROGRESS BAR ==========
    void UpdateTutorialProgress()
    {
        var gs = CompleteGameSystem.Instance;
        if (gs == null) return;

        // 使用Toast软提示模式，不再显示进度条
        if (_tutorialProgressBar != null && _tutorialProgressBar.activeSelf)
            SA(_tutorialProgressBar, false);
    }

    void EnsureTutorialProgressBar()
    {
        if (_tutorialProgressBar != null) return;
        if (_root == null) return;

        _tutorialProgressBar = new GameObject("TutorialProgress", typeof(RectTransform), typeof(Image));
        _tutorialProgressBar.transform.SetParent(_root, false);
        var barRT = _tutorialProgressBar.GetComponent<RectTransform>();
        barRT.anchorMin = new Vector2(0.06f, 0.14f);
        barRT.anchorMax = new Vector2(0.94f, 0.16f);
        barRT.offsetMin = Vector2.zero;
        barRT.offsetMax = Vector2.zero;

        var barImg = _tutorialProgressBar.GetComponent<Image>();
        barImg.color = ParasiteTowerColorScheme.NearBlack;
        barImg.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(_tutorialProgressBar.transform, false);
        var fillRT = fillGo.GetComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0, 0);
        fillRT.anchorMax = new Vector2(1, 1);
        fillRT.offsetMin = new Vector2(1, 1);
        fillRT.offsetMax = new Vector2(-1, -1);
        _tutorialProgressFill = fillGo.GetComponent<Image>();
        _tutorialProgressFill.color = new Color(0f, 1f, 0.816f, 0.7f);
        _tutorialProgressFill.raycastTarget = false;

        _tutorialStageText = TxtAnchored(barRT, "", 9, new Color(0f, 1f, 0.816f),
            new Vector2(0, 0), new Vector2(0.45f, 1), 6, 0);
        _tutorialStageText.alignment = TextAnchor.MiddleLeft;
        _tutorialStageText.raycastTarget = false;

        _tutorialProgressText = TxtAnchored(barRT, "", 9, new Color(0.7f, 0.7f, 0.75f),
            new Vector2(0.85f, 0), new Vector2(1, 1), 0, 6);
        _tutorialProgressText.alignment = TextAnchor.MiddleRight;
        _tutorialProgressText.raycastTarget = false;

        var cg = _tutorialProgressBar.AddComponent<CanvasGroup>();
        cg.alpha = 1f;
    }

    void BuildGlobalEffects()
    {
    }

    enum BadgeType { Star, Plus, Circle, BossStar, X, Shield, StairGate }
}