using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    GameObject _buildOvl;
    Transform _buildContent;

    public void ShowBuildOverviewPanel()
    {
        if (_buildOvl == null) BuildBuildOverviewOverlay();
        SyncBuildOverview();
        OpenOverlayAnimated(_buildOvl);
    }

    void BuildBuildOverviewOverlay()
    {
        var content = BuildOverlayScaffold(ref _buildOvl, "BuildOvl", "⊞ 构筑档案", Cyan, OvlBgDense);
        BuildArchiveTabs(content, "build", _buildOvl);
        var listGo = new GameObject("BuildContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
        listGo.transform.SetParent(content, false);
        var lg = listGo.GetComponent<VerticalLayoutGroup>();
        lg.spacing = 8;
        lg.padding = new RectOffset(4, 4, 4, 4);
        lg.childForceExpandWidth = true;
        lg.childForceExpandHeight = false;
        _buildContent = listGo.transform;
    }

    // ★ 档案三合一页签 (构筑 / 羁绊 / 图鉴) — 插在 content 顶部, 点击关闭当前档案面板并打开目标面板
    void BuildArchiveTabs(Transform content, string current, GameObject curOvl)
    {
        var tabRow = new GameObject("ArchiveTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        tabRow.transform.SetParent(content, false);
        tabRow.GetComponent<LayoutElement>().preferredHeight = 34;
        var hlg = tabRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6;
        hlg.padding = new RectOffset(2, 2, 0, 0);
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var tabs = new (string name, string label, System.Action show)[]
        {
            ("build", "构 筑", () => ShowBuildOverviewPanel()),
            ("bond",  "羁 绊", () => ShowFormBondPanel()),
            ("best",  "图 鉴", () => ShowBestiaryPanel()),
        };

        foreach (var tab in tabs)
        {
            bool active = tab.name == current;
            string tabName = tab.name;
            var btnGo = new GameObject($"Tab_{tab.name}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(tabRow.transform, false);
            var img = btnGo.GetComponent<Image>();
            img.color = active ? new Color(0f, 1f, 0.82f, 0.16f) : DarkItemBg;

            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (tabName == current) return;
                // 与菜单同款修复: 先开目标面板 (OpenOverlayAnimated 已 SetAsLastSibling 置顶) 再关当前面板
                tab.show();
                StartCoroutine(CloseOverlayAnimated(curOvl));
            });

            var txtGo = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(btnGo.transform, false);
            Stretch(txtGo);
            var t = txtGo.GetComponent<Text>();
            t.font = F(); t.fontSize = 13;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = active ? Cyan : Dim;
            t.text = tab.label;
            t.raycastTarget = false;
        }
    }

    void SyncBuildOverview()
    {
        if (_buildContent == null) return;

        for (int i = _buildContent.childCount - 1; i >= 0; i--)
            DestroyImmediate(_buildContent.GetChild(i).gameObject);

        var player = GameManager.Instance?.Player;
        if (player == null) return;

        BuildSection_PollutionTier(player);
        BuildSection_ActiveResonances();
        BuildSection_Legacies();
        BuildSection_Proficiency(player);
        BuildSection_EvolutionInfo(player);
    }

    void BuildSection_PollutionTier(GameManager.PlayerData player)
    {
        BuildSectionSep("污染状态");

        var tier = PollutionPassiveSystem.GetPollutionTier(player.pollution);
        var card = CardGo(_buildContent, new Color(0.08f, 0.06f, 0.14f, 0.9f), 70);
        var vl = AddVL(card, 6, 6);

        var row1 = BuildHL(vl.transform, 6);
        Txt(row1, tier.icon, 18, tier.color, 24);
        Txt(row1, tier.label, 16, tier.color, 24);
        Txt(row1, $"({player.pollution:F0}%)", 13, Dim, 24);

        var row2 = BuildHL(vl.transform, 6);
        Txt(row2, $"ATK x{tier.atkMult:F1}", 12,
            tier.atkMult > 1f ? new Color(1f, 0.6f, 0.3f) : Dim, 18);
        Txt(row2, $"DEF x{tier.defMult:F2}", 12,
            tier.defMult < 1f ? SoftRed : new Color(0.5f, 0.8f, 0.5f), 18);

        if (player.pollution < 30f)
            Txt(vl.gameObject, "净化回血: 每回合+2%HP", 11, new Color(0.5f, 0.8f, 0.5f), 16);
        else if (player.pollution >= 85f)
            Txt(vl.gameObject, "遗产腐蚀风险 / 共鸣增幅+50%", 11, SoftRed, 16);
        else if (player.pollution >= 60f)
            Txt(vl.gameObject, "遗产效果+25% / 附身变异概率", 11, new Color(1f, 0.7f, 0f), 16);
    }

    void BuildSection_ActiveResonances()
    {
        var frs = FormResonanceSystem.Instance;
        if (frs == null) return;

        var effects = frs.GetAllActiveEffects();

        BuildSectionSep("共鸣效果");

        if (effects.Count == 0)
        {
            Txt(_buildContent.gameObject, "  无激活共鸣 (切换形态触发)", 11, Dim, 20);
            return;
        }

        foreach (var e in effects)
        {
            var card = CardGo(_buildContent, ParasiteTowerColorScheme.NearBlack, 40);
            var vl = AddVL(card, 4, 4);
            var row = BuildHL(vl.transform, 6);
            Txt(row, "◈", 13, new Color(0f, 0.8f, 1f), 18);
            Txt(row, e.comboName, 12, Bright, 18);
            Txt(row, $"{e.turnsRemaining}回合", 11, new Color(1f, 0.85f, 0.4f), 18);
        }
    }

    void BuildSection_Legacies()
    {
        var mgr = LegacyManager.Instance;
        if (mgr == null) return;

        var equipped = mgr.GetEquippedLegacies();
        int maxSlots = mgr.GetMaxLegacies();

        BuildSectionSep($"附身遗产 ({equipped.Count}/{maxSlots})");

        if (equipped.Count == 0)
        {
            Txt(_buildContent.gameObject, "  无遗产 (替换形态后获得)", 11, Dim, 20);
            return;
        }

        foreach (var leg in equipped)
        {
            Color rc = leg.rarity == 2 ? Purp : leg.rarity == 1 ? Gold : Bright;
            Color bg = leg.isMutated
                ? new Color(0.15f, 0.06f, 0.06f, 0.9f)
                : ParasiteTowerColorScheme.NearBlack;

            var card = CardGo(_buildContent, bg, 44);
            var cvl = AddVL(card, 4, 2);
            var row = BuildHL(cvl.transform, 6);
            Txt(row, leg.icon, 13, rc, 20);
            Txt(row, leg.name, 12, rc, 20);
            if (leg.isMutated)
                Txt(row, "腐蚀", 9, SoftRed, 20);

            var valGo = Txt(row, FormatLegacyStat(leg.effectType, leg.effectValue), 11, Dim, 20);
            var le = valGo.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            valGo.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
        }
    }

    void BuildSection_Proficiency(GameManager.PlayerData player)
    {
        var frs = FormResonanceSystem.Instance;
        if (frs == null) return;

        var profs = frs.GetAllProficiencies();
        if (profs.Count == 0 && player.ownedForms.Count <= 1) return;

        BuildSectionSep("巨 形态熟练度");

        bool any = false;
        foreach (var form in player.ownedForms)
        {
            float bonus = frs.GetProficiencyBonus(form);
            if (bonus <= 0) continue;
            any = true;

            string formName = BuildFormName(form);
            bool isCurrent = form == player.currentFormId;
            Color nameColor = isCurrent ? Cyan : Bright;

            var card = CardGo(_buildContent, ParasiteTowerColorScheme.NearBlack, 32);
            var pvl = AddVL(card, 4, 2);
            var row = BuildHL(pvl.transform, 6);
            if (isCurrent) Txt(row, "▶", 10, Cyan, 18);
            Txt(row, formName, 12, nameColor, 18);

            var pctGo = Txt(row, $"+{bonus * 100:F0}%", 12, new Color(0.6f, 0.85f, 1f), 18);
            var le = pctGo.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            pctGo.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
        }

        if (!any)
            Txt(_buildContent.gameObject, "  连续使用同一形态3回合提升", 11, Dim, 20);
    }

    void BuildSection_EvolutionInfo(GameManager.PlayerData player)
    {
        var cgs = CompleteGameSystem.Instance;
        if (cgs == null) return;

        int evoLv = cgs.EvolutionLevel;
        string cls = player.selectedClass;
        string clsName = cls == "titan" ? "泰坦" : cls == "swarm" ? "虫群" : cls == "ghost" ? "幽灵" : cls == "blood" ? "血族" : cls;

        BuildSectionSep($"进化 Lv{evoLv} [{clsName}]");

        var card = CardGo(_buildContent, ParasiteTowerColorScheme.NearBlack, 50);
        var vl = AddVL(card, 4, 6);

        if (evoLv >= 2)
            Txt(vl.gameObject, $"遗产槽位+{(evoLv >= 4 ? 2 : 1)}  效果x{(evoLv >= 4 ? "1.25" : "1.1")}", 11, Gold, 16);
        if (evoLv >= 3)
            Txt(vl.gameObject, "共鸣持续+1回合", 11, new Color(0f, 0.8f, 1f), 16);
        if (evoLv >= 5)
            Txt(vl.gameObject, "共鸣效果x1.5", 11, new Color(0f, 0.8f, 1f), 16);
        int nextCost = cgs.GetNextEvolutionNode().epCost;
        if (nextCost < 9999)
            Txt(vl.gameObject, $"EP: {player.evolutionPoints}/{nextCost}", 11, Dim, 16);
        else
            Txt(vl.gameObject, "已达最高进化", 11, Gold, 16);
    }

    void BuildSectionSep(string text)
    {
        Spacer(_buildContent.gameObject, 4);
        var sep = new GameObject("Sep", typeof(RectTransform), typeof(Image));
        sep.transform.SetParent(_buildContent, false);
        sep.AddComponent<LayoutElement>().preferredHeight = 1;
        sep.GetComponent<Image>().color = new Color(0f, 1f, 0.816f, 0.15f);
        Txt(_buildContent.gameObject, text, 14, Cyan, 22);
    }

    GameObject BuildHL(Transform parent, float spacing)
    {
        var go = new GameObject("HL", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        go.transform.SetParent(parent, false);
        go.AddComponent<LayoutElement>().preferredHeight = 22;
        var hlg = go.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;
        hlg.padding = new RectOffset(6, 6, 0, 0);
        return go;
    }

    string BuildFormName(string formId)
    {
        if (formId == "human") return "人类";
        if (GameDataImporter.MonsterDefinitions == null) return formId;
        var m = GameDataImporter.MonsterDefinitions.FirstOrDefault(x => x.id == formId);
        return string.IsNullOrEmpty(m.name) ? formId : m.name;
    }

    /// <summary>根据 effectType 返回带 emoji 的属性值字符串</summary>
    static string FormatLegacyStat(string effectType, float value)
    {
        string sign = value >= 0 ? "+" : "";
        string vstr = Mathf.Abs(value) == Mathf.Floor(Mathf.Abs(value))
            ? $"{sign}{Mathf.RoundToInt(value)}"
            : $"{sign}{value:F1}";
        return effectType switch
        {
            "AttackBonus" => $"ATK{vstr}",
            "DefenseBonus" => $"DEF{vstr}",
            "MaxHpBonus" => $"HP{vstr}",
            "lifesteal" => $"HP吸血{vstr}",
            "regen" => $"HP回合{vstr}",
            "critChance" => $"★暴击{vstr}",
            "speed" => $"闪速度{vstr}",
            _ => $"{vstr}"
        };
    }
}
