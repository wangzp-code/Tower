using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public partial class CanvasUIManager
{
    GameObject _flashBanner;
    Text _flashText;
    CanvasGroup _flashCG;
    Image _flashBorderImg;   // 外圈描边 — 颜色跟随每条横幅的主题色
    List<(string text, Color color, float duration)> _flashQueue = new List<(string text, Color color, float duration)>();
    float _lastEnqueueRealtime = -999f;   // 批次合并窗口基准
    bool _flashPlaying;
    const float FlashBannerY = -96f;   // 顶部停靠高度 (SafeArea 内)

    void BuildFlashBanner()
    {
        _flashBanner = new GameObject("FlashBanner", typeof(RectTransform), typeof(CanvasGroup));
        _flashBanner.transform.SetParent(_root, false);
        _flashCG = _flashBanner.GetComponent<CanvasGroup>();
        _flashCG.alpha = 0;
        _flashCG.blocksRaycasts = false;
        _flashCG.interactable = false;

        var rt = _flashBanner.GetComponent<RectTransform>();
        // ★ 紧凑胶囊 toast: 顶部居中窄条, 不再遮挡画面中心 (旧版 60%×15% 黑底大卡片)
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, FlashBannerY);
        rt.sizeDelta = new Vector2(300f, 44f);

        // 外圈 = 主题色描边 (每条横幅动态着色)
        var borderImg = _flashBanner.GetComponent<Image>() ?? _flashBanner.AddComponent<Image>();
        borderImg.sprite = RoundedSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0.3f, 0.9f, 0.75f, 0.85f);
        borderImg.raycastTarget = false;
        _flashBorderImg = borderImg;

        // 内圈 = 半透明深底, 与外圈形成 1.5px 彩色描边环
        var innerGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        innerGo.transform.SetParent(_flashBanner.transform, false);
        Stretch(innerGo);
        var innerRT = innerGo.GetComponent<RectTransform>();
        innerRT.offsetMin = new Vector2(1.5f, 1.5f);
        innerRT.offsetMax = new Vector2(-1.5f, -1.5f);
        var innerImg = innerGo.GetComponent<Image>();
        innerImg.sprite = RoundedSprite;
        innerImg.type = Image.Type.Sliced;
        innerImg.color = new Color(0.05f, 0.07f, 0.10f, 0.72f);
        innerImg.raycastTarget = false;

        // ★ 左侧 accent 竖条已删除: 用户反馈视觉上像一个 "|" 乱码字符, 装饰反而被当 bug

        var txtGo = new GameObject("Txt", typeof(RectTransform), typeof(Text), typeof(Shadow));
        txtGo.transform.SetParent(innerGo.transform, false);
        var txtRT = txtGo.GetComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero;
        txtRT.anchorMax = Vector2.one;
        txtRT.offsetMin = new Vector2(22f, 3f);
        txtRT.offsetMax = new Vector2(-14f, -3f);

        _flashText = txtGo.GetComponent<Text>();
        _flashText.font = F();
        _flashText.fontSize = 20;
        _flashText.alignment = TextAnchor.MiddleCenter;
        _flashText.fontStyle = FontStyle.Bold;
        _flashText.raycastTarget = false;
        _flashText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _flashText.verticalOverflow = VerticalWrapMode.Overflow;

        var shadow = txtGo.GetComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.55f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        _flashBanner.SetActive(false);
    }

    public void ShowFlashBanner(string text, Color color, float duration = 1.2f)
    {
        if (_flashBanner == null) BuildFlashBanner();

        // ★ 批次合并 (用户要求"一次不要太多提示"): 1.0s 窗口内连续触发的提示合并为一条 —
        //   附身流一次可连发 3-5 条(套装共鸣/拼装完成/羁绊/污染tier), 串行逐条播放要十几秒
        if (_flashQueue.Count > 0 && Time.unscaledTime - _lastEnqueueRealtime < 1.0f)
        {
            var last = _flashQueue[_flashQueue.Count - 1];
            string merged = last.text.Length + text.Length <= 34 ? $"{last.text} ｜ {text}" : $"{last.text} 等";
            _flashQueue[_flashQueue.Count - 1] = (merged, last.color, Mathf.Max(last.duration, duration));
            _lastEnqueueRealtime = Time.unscaledTime;
            return;
        }

        _flashQueue.Add((text, color, duration));
        _lastEnqueueRealtime = Time.unscaledTime;
        if (!_flashPlaying)
            _flashQueueCo = StartCoroutine(PlayFlashQueue());
    }

    Coroutine _flashQueueCo;  // 队列协程引用 — StopCoroutine 需要运行中实例而非新枚举器

    // ★ 注销/场景切换时清掉所有残留 FlashBanner
    public void HideAllFlashBanners()
    {
        _flashQueue.Clear();
        if (_flashQueueCo != null) { StopCoroutine(_flashQueueCo); _flashQueueCo = null; }
        _flashPlaying = false;
        if (_flashBanner != null) _flashBanner.SetActive(false);
    }

    IEnumerator PlayFlashQueue()
    {
        _flashPlaying = true;
        while (_flashQueue.Count > 0)
        {
            // ★ 模态互斥: 全屏流程面板显示期间挂起队列 — 用户要求"提示信息不要同时弹出",
            //   防止顶部横幅与器官选择/遗产选择/附身QTE/祭坛等面板同时出现互相遮挡
            while (AnyModalBlocking()) yield return null;

            var (text, color, duration) = _flashQueue[0];
            _flashQueue.RemoveAt(0);

            _flashText.text = text;
            _flashText.color = color;
            var accent = new Color(color.r, color.g, color.b, 0.9f);
            if (_flashBorderImg != null) _flashBorderImg.color = accent;

            // ★ 动态尺寸: 单行窄胶囊, 超宽限幅换行并增高
            float maxW = 620f;
            if (_root != null && _root.rect.width > 100f)
                maxW = Mathf.Min(620f, _root.rect.width * 0.72f);

            var rt = _flashBanner.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(maxW, 44f);   // 先拉到限宽测单行宽
            float prefW = _flashText.preferredWidth;
            float w = prefW + 54f;
            float h = 44f;
            if (w > maxW)
            {
                w = maxW;
                h = _flashText.preferredHeight + 20f;
            }
            rt.sizeDelta = new Vector2(w, Mathf.Max(40f, h));

            _flashBanner.SetActive(true);
            _flashBanner.transform.SetAsLastSibling();

            // 下滑入场 + 淡入
            Vector2 targetPos = new Vector2(0f, FlashBannerY);
            rt.anchoredPosition = targetPos + new Vector2(0f, 20f);

            float fadeIn = 0.18f;
            float hold = duration - 0.5f;
            float fadeOut = 0.3f;

            float t = 0;
            while (t < fadeIn)
            {
                t += Time.deltaTime;
                float p = t / fadeIn;
                _flashCG.alpha = p;
                rt.anchoredPosition = Vector2.Lerp(targetPos + new Vector2(0f, 20f), targetPos, p);
                yield return null;
            }
            _flashCG.alpha = 1;
            rt.anchoredPosition = targetPos;

            yield return new WaitForSeconds(Mathf.Max(0.1f, hold));

            // 上滑淡出
            t = 0;
            while (t < fadeOut)
            {
                t += Time.deltaTime;
                float p = t / fadeOut;
                _flashCG.alpha = 1f - p;
                rt.anchoredPosition = targetPos + new Vector2(0f, -10f * p);
                yield return null;
            }

            _flashCG.alpha = 0;
            _flashBanner.SetActive(false);

            if (_flashQueue.Count > 0)
                yield return new WaitForSeconds(0.12f);
        }
        _flashPlaying = false;
    }

    /// <summary>是否有全屏模态面板正在显示 (横幅挂起条件) — 覆盖全部流程弹窗状态</summary>
    bool AnyModalBlocking()
    {
        var gs = CompleteGameSystem.Instance;
        if (gs != null && (gs.ShowingFragmentChoice || gs.ShowingSynthConfirm || gs.ShowingAltar ||
                           gs.ShowingStoryEvent || gs.ShowingFormReplace || gs.ShowingDeathRollback ||
                           gs.ShowingDeathFormSelect || gs.ShowingRouteSelect || gs.ShowingCollapse))
            return true;
        if (LegacyManager.Instance != null && LegacyManager.Instance.HasPendingLegacySelection) return true;
        if (OrganSelectPanel.Instance != null && OrganSelectPanel.Instance.IsShowing) return true;
        if (PossessionQTESystem.Instance != null && PossessionQTESystem.Instance.IsRunning) return true;
        return false;
    }

    void RegisterFlashEvents()
    {
        EventBus.Register(EventTypes.PollutionTierUp, OnFlashPollutionTierUp);
        EventBus.Register(EventTypes.PollutionTierDown, OnFlashPollutionTierDown);
        EventBus.Register<LegacyAbility>(EventTypes.LegacyAdded, OnFlashLegacyAdded);
        EventBus.Register<int, LegacyAbility>(EventTypes.LegacyReplaced, OnFlashLegacyReplaced);
        EventBus.Register<string, string>(EventTypes.FeatureUnlocked, OnFlashFeatureUnlocked);
        EventBus.Register<Module>(EventTypes.ModuleUnlocked, OnFlashModuleUnlocked);
    }

    void OnFlashPollutionTierUp()
    {
        var player = GameManager.Instance?.Player;
        if (player == null) return;
        var tier = PollutionPassiveSystem.GetPollutionTier(player.pollution);
        ShowFlashBanner($"{tier.icon} {tier.label}", tier.color, 1.5f);
    }

    void OnFlashPollutionTierDown()
    {
        var player = GameManager.Instance?.Player;
        if (player == null) return;
        var tier = PollutionPassiveSystem.GetPollutionTier(player.pollution);
        ShowFlashBanner($"{tier.icon} {tier.label}", tier.color, 1.2f);
    }

    void OnFlashLegacyAdded(LegacyAbility leg)
    {
        Color c = leg.rarity == 2 ? Purp : leg.rarity == 1 ? Gold : Bright;
        ShowFlashBanner($"{leg.icon} {leg.name}", c, 1.0f);
    }

    void OnFlashLegacyReplaced(int idx, LegacyAbility leg)
    {
        Color c = leg.rarity == 2 ? Purp : leg.rarity == 1 ? Gold : Bright;
        ShowFlashBanner($"{leg.icon} {leg.name}", c, 1.0f);
    }

    void OnFlashFeatureUnlocked(string flagName, string displayName)
    {
        // 新手渐进解锁提示 — 绿色成功感，2.5 秒让玩家看清名字
        ShowFlashBanner($"解锁新玩法：{displayName}", new Color(0.30f, 0.95f, 0.55f), 2.5f);
    }

    /// <summary>
    /// 渐进解锁系统模块时的横幅提示 — 每解锁一个外围系统都有明确的文案反馈
    /// </summary>
    void OnFlashModuleUnlocked(Module module)
    {
        // ★ 模块解锁不再弹文字横幅 — 用户要求: 报告屏零解锁消息,
        // 解锁的唯一反馈 = 回主页时 NavBar/侧按钮随菜单重建动画自然展开
    }

    public void ShowPickupAnimation(string icon, Vector2Int mapPos)
    {
        StartCoroutine(PlayPickupAnimation(icon, mapPos));
    }

    IEnumerator PlayPickupAnimation(string icon, Vector2Int mapPos)
    {
        var pickupGo = new GameObject("PickupAnim", typeof(RectTransform), typeof(Text), typeof(CanvasGroup));
        pickupGo.transform.SetParent(_root, false);
        
        var rt = pickupGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        
        var mapCellSize = 36f;
        var mapOffsetX = Screen.width * 0.008f + 18f;
        var mapOffsetY = Screen.height * 0.304f + 18f;
        
        float startX = mapOffsetX + mapPos.x * (mapCellSize + 1);
        float startY = mapOffsetY + mapPos.y * (mapCellSize + 1);
        
        rt.position = new Vector3(startX, startY, 0);
        rt.sizeDelta = new Vector2(40, 40);
        
        var txt = pickupGo.GetComponent<Text>();
        txt.font = F();
        txt.fontSize = 24;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.text = icon;
        txt.color = Color.white;
        txt.fontStyle = FontStyle.Bold;
        txt.raycastTarget = false;
        
        var cg = pickupGo.GetComponent<CanvasGroup>();
        cg.alpha = 1;
        cg.blocksRaycasts = false;
        
        pickupGo.transform.SetAsLastSibling();
        
        float duration = 0.6f;
        float t = 0;
        
        Vector3 endPos = new Vector3(Screen.width / 2f, Screen.height * 0.85f, 0);
        
        while (t < duration)
        {
            t += Time.deltaTime;
            float p = t / duration;
            float eased = 1 - Mathf.Pow(1 - p, 3);
            
            rt.position = Vector3.Lerp(new Vector3(startX, startY, 0), endPos, eased);
            
            float scale = 1f + p * 0.5f;
            rt.localScale = Vector3.one * scale;
            
            float alpha = 1f - p * 0.3f;
            cg.alpha = alpha;
            
            float rotate = p * 360f;
            rt.localRotation = Quaternion.Euler(0, 0, rotate);
            
            yield return null;
        }
        
        Destroy(pickupGo);
        
        ShowFlashBanner($"{icon} 获得物品", Gold, 1.0f);
    }
}
