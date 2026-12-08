using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    private GameObject _legacySelectionPanel;
    private Text _legacySelectionTitle;
    private Transform _legacyContainer;

    private List<LegacyAbility> _pendingLegacies;
    private string _pendingSourceFormId;
    private LegacyAbility _pendingNewLegacy;

    private GameObject _legacyReplacePanel;
    private Text _legacyReplaceTitle;
    private Transform _legacyReplaceContainer;

    GameObject MakePopupContainer(GameObject overlay, float widthPct, float heightPct)
    {
        var container = new GameObject("Container", typeof(RectTransform), typeof(Image), typeof(Outline));
        container.transform.SetParent(overlay.GetComponent<RectTransform>(), false);
        // ★ 精品化: 圆角卡片 (9-sliced), 替代直角矩形
        var cImg = container.GetComponent<Image>();
        cImg.sprite = RoundedSprite;
        cImg.type = Image.Type.Sliced;
        cImg.color = DarkItemBg;
        var ol = container.GetComponent<Outline>();
        ol.effectColor = new Color(0f, 1f, 0.816f, 0.5f);
        ol.effectDistance = new Vector2(2, 2);
        var cRT = container.GetComponent<RectTransform>();
        float hw = widthPct / 2f;
        float hh = heightPct / 2f;
        cRT.anchorMin = new Vector2(0.5f - hw, 0.5f - hh);
        cRT.anchorMax = new Vector2(0.5f + hw, 0.5f + hh);
        cRT.offsetMin = Vector2.zero;
        cRT.offsetMax = Vector2.zero;

        // ★ 精品细节: 顶部 1.5px teal accent 细线, 低存在感收拢视线 (ignoreLayout 防止参与 VL 排版)
        var accent = new GameObject("TopAccent", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        accent.transform.SetParent(cRT, false);
        accent.GetComponent<LayoutElement>().ignoreLayout = true;
        var aRT = accent.GetComponent<RectTransform>();
        aRT.anchorMin = new Vector2(0.04f, 1f);
        aRT.anchorMax = new Vector2(0.96f, 1f);
        aRT.pivot = new Vector2(0.5f, 1f);
        aRT.anchoredPosition = new Vector2(0, -7);
        aRT.sizeDelta = new Vector2(0, 1.5f);
        var aImg = accent.GetComponent<Image>();
        aImg.sprite = WhiteSprite;
        aImg.color = new Color(0f, 1f, 0.816f, 0.22f);
        aImg.raycastTarget = false;
        return container;
    }

    // ==================== 形态替换面板 (已废弃) ====================
    // 槽满弹窗统一走 GameplayOvl.SyncFormReplace (ShowingFormReplace 状态驱动),
    // 原 FormSlotFull 事件小弹窗整段移除 — 见 CompleteGameSystem.RequestFormReplace

    // ==================== 遗产选择面板 ====================
    public void BuildLegacySelectionPanel()
    {
        _legacySelectionPanel = ModalPanel("LegacySelection", OvlBgDense);
        _legacySelectionPanel.SetActive(false);

        // ★ 批次8: 双层描边 — SlateMid 锐利 + GlowBorder accent 青发光 + Shadow 右下 2px
        {
            var edgeOl = _legacySelectionPanel.GetComponent<Outline>();
            edgeOl.effectColor = ParasiteTowerColorScheme.SlateMid;
            edgeOl.effectDistance = new Vector2(1, 1);
            var glowOl = _legacySelectionPanel.AddComponent<Outline>();
            glowOl.effectColor = ParasiteTowerColorScheme.GlowBorder;
            glowOl.effectDistance = new Vector2(2, 2);
            var sh = _legacySelectionPanel.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.25f);
            sh.effectDistance = new Vector2(2, -2);
        }

        // ★ 弹窗整体放大: 0.42×0.35 → 0.68×0.55 (占屏幕近 7 成宽)
        var container = MakePopupContainer(_legacySelectionPanel, 0.68f, 0.55f);
        var vl = AddVL(container, 24, 14);

        Spacer(vl, 6);

        // ★ 面板放大后标题同步加大: 26 → 32
        _legacySelectionTitle = TxtGo(vl.transform, "获得遗产！", 32, ParasiteTowerColorScheme.HealthGreen);
        AddTitleAccentLine(_legacySelectionTitle.transform, ParasiteTowerColorScheme.HealthGreen);
        _legacySelectionTitle.alignment = TextAnchor.MiddleCenter;
        _legacySelectionTitle.fontStyle = FontStyle.Bold;
        var legacyTitleOutline = _legacySelectionTitle.GetComponent<Outline>();
        if (legacyTitleOutline != null)
        {
            legacyTitleOutline.effectColor = ParasiteTowerColorScheme.GlowBorder;
            legacyTitleOutline.effectDistance = new Vector2(2, 2);
        }

        Spacer(vl, 4);

        _legacyContainer = new GameObject("LegacyList", typeof(RectTransform), typeof(VerticalLayoutGroup)).transform;
        _legacyContainer.SetParent(vl.transform, false);
        var lg = _legacyContainer.GetComponent<VerticalLayoutGroup>();
        lg.spacing = 8;
        lg.childForceExpandWidth = true;
        lg.childForceExpandHeight = false;

        Spacer(vl, 6);

        var cancelBtn = BtnGo(vl.transform, "放弃", 16, Bright, 48);
        cancelBtn.GetComponent<Button>().onClick.AddListener(() => HideLegacySelectionPanel());

        EventBus.Register<List<LegacyAbility>, string>(EventTypes.LegacySelection, OnLegacySelection);
    }

    void OnLegacySelection(List<LegacyAbility> abilities, string sourceFormId)
    {
        _pendingLegacies = abilities;
        _pendingSourceFormId = sourceFormId;
        ShowLegacySelectionPanel();
    }

    void ShowLegacySelectionPanel()
    {
        ClearLegacyButtons();

        var sourceName = GetMonsterDisplayName(_pendingSourceFormId);
        _legacySelectionTitle.text = $"获得遗产！\n来自: {sourceName}";

        foreach (var ability in _pendingLegacies)
        {
            var btnGo = new GameObject($"Legacy_{ability.id}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(_legacyContainer, false);

            var btn = btnGo.GetComponent<Button>();
            var capturedAbility = ability;
            btn.onClick.AddListener(() => OnLegacySelected(capturedAbility));

            var img = btnGo.GetComponent<Image>();
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.15f, 0.1f, 0.25f);
            btn.targetGraphic = img;

            // ★ 只改高度: 70 → 84, 配合放大后的面板
            btnGo.AddComponent<LayoutElement>().preferredHeight = 84;

            var cardOL = btnGo.AddComponent<Outline>();
            cardOL.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.30f);
            cardOL.effectDistance = new Vector2(1, 1);

            var hl = btnGo.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10;
            hl.padding = new RectOffset(12, 12, 8, 8);
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            Color rc = ability.rarity == 2 ? Purp : ability.rarity == 1 ? Gold : Bright;
            // ★ 面板放大后同步加大: 图标 22 / 名称 19 / 徽章 14 / 描述 15
            var iconTxt = TxtGo(btnGo.transform, ability.icon, 22, rc);
            iconTxt.alignment = TextAnchor.MiddleCenter;
            iconTxt.fontStyle = FontStyle.Bold;

            var infoCol = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup));
            infoCol.transform.SetParent(btnGo.transform, false);
            infoCol.AddComponent<LayoutElement>().flexibleWidth = 1;
            var iv = infoCol.GetComponent<VerticalLayoutGroup>();
            iv.spacing = 3;
            iv.childAlignment = TextAnchor.MiddleLeft;
            iv.childForceExpandHeight = false;
            iv.childForceExpandWidth = true;

            var nameTxt = TxtGo(infoCol.transform, $"{ability.name} [{ability.RarityLabel()}]", 19, rc);
            nameTxt.alignment = TextAnchor.MiddleLeft;
            nameTxt.fontStyle = FontStyle.Bold;

            if (IsBeginnerLegacy(ability))
            {
                var recBadge = TxtGo(infoCol.transform, "推荐新手", 14, new Color(1f, 0.7f, 0.2f));
                recBadge.alignment = TextAnchor.MiddleLeft;
            }

            var descTxt = TxtGo(infoCol.transform, ability.description, 15, ParasiteTowerColorScheme.MidGray);
            descTxt.alignment = TextAnchor.MiddleLeft;
        }

        _legacySelectionPanel.SetActive(true);
        PopupFadeIn(_legacySelectionPanel);
        AudioManager.Instance?.PlaySFX("pickup", 1.1f);
    }

    void ClearLegacyButtons()
    {
        foreach (Transform child in _legacyContainer)
            Destroy(child.gameObject);
    }

    void OnLegacySelected(LegacyAbility ability)
    {
        bool added = LegacyManager.Instance.AddLegacy(ability);

        if (!added)
        {
            _pendingNewLegacy = ability;
            ShowLegacyReplacePanel();
            return;
        }

        HideLegacySelectionPanel();
        CompleteGameSystem.Instance?.AddCombatLog($"<color=#bb88ff>★ 获得遗产: {ability.icon} {ability.name}</color>");
    }

    // ==================== 遗产替换面板 ====================
    void ShowLegacyReplacePanel()
    {
        if (_legacyReplacePanel == null) BuildLegacyReplacePanel();

        foreach (Transform child in _legacyReplaceContainer)
            Destroy(child.gameObject);

        _legacyReplaceTitle.text = $"遗产已满！选择替换\n新: {_pendingNewLegacy.icon} {_pendingNewLegacy.name}\n{_pendingNewLegacy.description}";

        var equipped = LegacyManager.Instance.GetEquippedLegacies();
        for (int i = 0; i < equipped.Count; i++)
        {
            var leg = equipped[i];
            int idx = i;

            var btnGo = new GameObject($"LegReplace_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(_legacyReplaceContainer, false);

            var btn = btnGo.GetComponent<Button>();
            btn.onClick.AddListener(() => OnLegacyReplaceSlotSelected(idx));

            var img = btnGo.GetComponent<Image>();
            img.color = new Color(0.12f, 0.08f, 0.2f);
            btn.targetGraphic = img;

            btnGo.AddComponent<LayoutElement>().preferredHeight = 55;

            var hl = btnGo.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8;
            hl.padding = new RectOffset(12, 12, 6, 6);
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            Color rc = leg.rarity == 2 ? Purp : leg.rarity == 1 ? Gold : Bright;
            var iconTxt = TxtGo(btnGo.transform, leg.icon, 16, rc);
            iconTxt.alignment = TextAnchor.MiddleCenter;

            var infoCol = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup));
            infoCol.transform.SetParent(btnGo.transform, false);
            infoCol.AddComponent<LayoutElement>().flexibleWidth = 1;
            var iv = infoCol.GetComponent<VerticalLayoutGroup>();
            iv.spacing = 2;
            iv.childAlignment = TextAnchor.MiddleLeft;
            iv.childForceExpandHeight = false;
            iv.childForceExpandWidth = true;

            TxtGo(infoCol.transform, $"{leg.name} [{leg.RarityLabel()}]", 13, rc).alignment = TextAnchor.MiddleLeft;
            TxtGo(infoCol.transform, leg.description, 10, Dim).alignment = TextAnchor.MiddleLeft;
        }

        _legacyReplacePanel.SetActive(true);
        PopupFadeIn(_legacyReplacePanel);
        AudioManager.Instance?.PlaySFX("pickup", 1.1f);
    }

    void BuildLegacyReplacePanel()
    {
        _legacyReplacePanel = ModalPanel("LegacyReplace", OvlBgDense);
        _legacyReplacePanel.SetActive(false);

        var container = MakePopupContainer(_legacyReplacePanel, 0.42f, 0.32f);
        var vl = AddVL(container, 18, 10);

        Spacer(vl, 6);

        _legacyReplaceTitle = TxtGo(vl.transform, "", 16, Purp);
        _legacyReplaceTitle.alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 4);

        _legacyReplaceContainer = new GameObject("ReplaceList", typeof(RectTransform), typeof(VerticalLayoutGroup)).transform;
        _legacyReplaceContainer.SetParent(vl.transform, false);
        var lg = _legacyReplaceContainer.GetComponent<VerticalLayoutGroup>();
        lg.spacing = 6;
        lg.childForceExpandWidth = true;
        lg.childForceExpandHeight = false;

        Spacer(vl, 6);

        var cancelBtn = BtnGo(vl.transform, "取消", 14, Dim, 38);
        cancelBtn.GetComponent<Button>().onClick.AddListener(() =>
        {
            _legacyReplacePanel.SetActive(false);
            _pendingNewLegacy = null;
        });
    }

    void OnLegacyReplaceSlotSelected(int index)
    {
        _legacyReplacePanel.SetActive(false);
        HideLegacySelectionPanel();

        LegacyManager.Instance.ReplaceLegacy(index, _pendingNewLegacy);
        CompleteGameSystem.Instance?.AddCombatLog($"<color=#bb88ff>★ 遗产替换: {_pendingNewLegacy.icon} {_pendingNewLegacy.name}</color>");
        _pendingNewLegacy = null;
    }

    void HideLegacySelectionPanel()
    {
        _legacySelectionPanel.SetActive(false);
        _pendingLegacies = null;
        _pendingSourceFormId = null;
        if (LegacyManager.Instance != null) LegacyManager.Instance.HasPendingLegacySelection = false;
    }

    string GetMonsterDisplayName(string monsterId)
    {
        if (GameDataImporter.MonsterDefinitions == null) return monsterId;
        var monster = GameDataImporter.MonsterDefinitions.FirstOrDefault(m => m.id == monsterId);
        return !string.IsNullOrEmpty(monster.name) ? monster.name : monsterId;
    }

    bool IsBeginnerLegacy(LegacyAbility ability)
    {
        var beginnerTypes = new HashSet<string> { "AttackBonus", "lifesteal", "regen", "DefenseBonus" };
        return beginnerTypes.Contains(ability.effectType);
    }
}
