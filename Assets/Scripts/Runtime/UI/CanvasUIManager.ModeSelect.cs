using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    // ========== MODE SELECT (暗塔契约) ==========
    string _selectedModeId = "Short";
    string _selectedClassId = "titan";
    Text _modeDescTitle, _modeDescFloors, _modeDescFlavor, _modeDescFit, _modeDescFeature1, _modeDescFeature2;
    Text _modeStartBtnTxt;
    Button _modeStartBtn;
    Image[] _modeTabBgs = new Image[3];
    Text[] _modeTabLabels = new Text[3];
    Text[] _modeTabIcons = new Text[3];
    Outline[] _modeTabOutlines = new Outline[3];
    Outline _modeDescOutline;
    Image _modeDescBg;
    Image _modeStartBtnBg;
    Outline _modeStartBtnOutline;
    string _modeStartBtnLabel = "开始游戏";
    bool _classPanelBuiltWithAllModes;

    // Carousel 轮播相关
    Button _classPrevBtn, _classNextBtn;
    Image _centerCardBg;
    RectTransform _centerIconContainerRT;
    RawImage _centerCardIconImg;
    Outline _centerCardOL;
    RawImage _centerCardTopGlow;  // 顶部主题色渐变光带
    Image _centerCardLockOverlay; // 未解锁暗化遮罩
    Text _centerCardName, _centerCardDesc, _centerCardLockTxt, _centerCardRecTxt, _centerCardLockLabel;
    GameObject _centerBuyBtnGo;
    Button _classDetailBtn;  // 查看英雄介绍按钮
    GameObject _heroDetailOvl; // 英雄详情弹窗
    int _selectedClassIdx;

    enum ClassUnlockType { RunCount, Shop }

    struct ClassCardInfo
    {
        public string id, name, desc, iconPath;
        public Color themeColor;
        public ClassUnlockType unlockType;
        public int unlockAfterRuns;
        public int shopPrice;
        public bool isNewbieRecommended;
        public string pros, cons, rating; // ★ 优点/缺点/评级 (S/A/B/C/D)
        public string flavor, statsDesc, ultimateDesc, playstyle;
    }
    static readonly ClassCardInfo[] ClassCards = {
        new ClassCardInfo { id="titan", name="泰坦", desc="HP+高 防御+高\n坚如磐石", iconPath="Icons/Classes/c_titan",
            themeColor = new Color(0.4f, 0.7f, 1f), unlockType = ClassUnlockType.RunCount, unlockAfterRuns = 0, isNewbieRecommended = true,
            pros = "✓ 超高生命与防御, 站场无敌\n✓ 终极技能每层可用一次, 容错率拉满\n✓ 新手零门槛, 无需复杂构筑",
            cons = "✗ 攻击偏低, 清怪效率一般\n✗ 速度慢, 容易错过关键回合\n✗ 缺乏爆发手段, 只能稳扎稳打",
            rating = "A级 · 新手首选",
            flavor = "远古的血肉堡垒，承载着前文明最后的遗产。\n每次附身如同铸造——骨骼越厚，承受的恨意越沉。\n塔外的风暴从未停歇，但泰坦从未倒下。",
            statsDesc = "最大生命 +30%\n防御 +25%\n攻击 基准\n速度 基准",
            ultimateDesc = "【岩层共鸣】\n每层限一次使用。\n生命上限 +50%，立即回复 HP20\n攻击 +15，防御 +15",
            playstyle = "坦克流 / 新手友好\n适合扛住群伤、稳扎稳打\n推荐给刚接触游戏的玩家" },
        new ClassCardInfo { id="swarm", name="虫群", desc="EP+高 速度+高\n数量即力量", iconPath="Icons/Classes/c_swarm",
            themeColor = new Color(0.2f, 0.9f, 0.5f), unlockType = ClassUnlockType.RunCount, unlockAfterRuns = 1,
            pros = "✓ EP获取+50%, 进化比别人快一倍\n✓ 速度+30%, 先手权永远在你\n✓ 终极技能爆发极强, 滚雪球迅速成型",
            cons = "✗ 生命和防御都是基准, 身板脆如纸\n✗ 前期弱, 没进化前就是炮灰\n✗ 污染度容易失控, 一不小心暴毙",
            rating = "S级 · 速通神器",
            flavor = "一滴孢子即是一方王国。\n分裂、繁衍、进化——每一次决策都改写种群的命运。\n当虫群苏醒，塔内再无净土。",
            statsDesc = "[生] EP（进化点）+50%\n行动速度 +30%\n生命 基准\n攻击 基准",
            ultimateDesc = "【种群爆发】\n立即获得 EP +30\n自动解锁下一段进化链\n无需消耗任何资源",
            playstyle = "[生] 构筑流 / 速通流\n快速进化，滚雪球压制\n后期成型后威力恐怖" },
        new ClassCardInfo { id="ghost", name="幽影", desc="攻击+高 视野+大\n无形无影", iconPath="Icons/Classes/c_ghost",
            themeColor = new Color(0.42f, 0.62f, 0.92f), unlockType = ClassUnlockType.RunCount, unlockAfterRuns = 1,
            pros = "✓ 攻击+35%, 伤害天花板\n✓ 视野+50%, 敌人还没靠近你就看见了\n✓ 终极技能穿透护甲, 无视任何减伤",
            cons = "✗ 防御基准, 被摸到就是残血\n✗ 需要精准走位和时机判断\n✗ 手残党容易暴毙, 容错率低",
            rating = "A级 · 狙击首选",
            flavor = "没有形体的形体，比血肉更鲜活。\n在宿主的恐惧中潜行，一击即退。\n当你发现幽影的存在时，它早已离开。",
            statsDesc = "攻击 +35%\n[王] 视野 +50%\n防御 基准\n速度 基准",
            ultimateDesc = "【暗影穿刺】\n本次攻击 +20 伤害\n完全穿透目标护甲\n无视格挡和减伤",
            playstyle = "刺客流 / 狙击流\n远程高伤，一击必杀\n适合喜欢精准打击的玩家" },
        new ClassCardInfo { id="blood", name="血裔", desc="攻吸+高 暴击+高\n嗜血如命", iconPath="Icons/Classes/c_blood",
            themeColor = new Color(0.85f, 0.25f, 0.35f), unlockType = ClassUnlockType.Shop, shopPrice = 150,
            pros = "✓ 吸血+25%, 越打血越多, 续航无解\n✓ 暴击+20%, 爆发伤害随机惊喜\n✓ 终极技能回血不触发治疗减半",
            cons = "✗ 需要商店购买解锁\n✗ 防御基准, 纯靠吸血保命\n✗ 面对无血可吸的敌人陷入绝境",
            rating = "A级 · 狂战之王",
            flavor = "以敌之血为己之粮。\n每一次收割都延长自己的腐朽生命。\n血裔从不疲倦，因为敌人的痛苦就是它的食粮。",
            statsDesc = "攻击 +20%\n吸血 +25%（造成伤害的 25% 回血）\n暴击率 +20%\n防御 基准",
            ultimateDesc = "【血气喷涌】\n攻击 +8，立即回血 HP10\n（此回血为吸血类型，不触发治疗减半）\n持续 3 回合",
            playstyle = "吸血流 / 狂战流\n越战越勇，续航拉满\n越打血越多，死不掉的怪物" },
        new ClassCardInfo { id="mech", name="机械", desc="护盾+高 反伤+高\n钢铁之躯", iconPath="Icons/Classes/c_mech",
            themeColor = new Color(0.6f, 0.7f, 0.85f), unlockType = ClassUnlockType.Shop, shopPrice = 200,
            pros = "✓ 防御+35% + 自动护盾, 最硬身板\n✓ 反伤+20%, 敌人越强你越狠\n✓ 终极技能反弹一次全部伤害, 完美counter Boss",
            cons = "✗ 最贵的解锁价格 200 echoes\n✗ 攻击基准, 输出全靠反伤\n✗ 被沉默或缴械时彻底废柴",
            rating = "B级 · 反伤专家",
            flavor = "被寄生的不是血肉，而是精密的造物。\n电路与血管交融，每一次反射都算好了代价。\n机械从不抱怨——它只是执行命令。",
            statsDesc = "防御 +35%\n 反伤 +20%（受到伤害时反弹）\n 护盾自动回复\n攻击 基准",
            ultimateDesc = "【过载装甲】\n防御 +8（持续 4 回合）\n反弹受到的全部伤害 1 次\n反弹伤害不受减伤影响",
            playstyle = "反伤流 / 龟壳流\n以彼之道，还施彼身\n敌人越强，你越狠" },
    };

    /// <summary>判断某个职业是否已解锁（支持两种解锁类型）</summary>
    bool IsClassUnlocked(ClassCardInfo cInfo)
    {
        bool result;
        if (cInfo.unlockType == ClassUnlockType.RunCount)
        {
            int total = MetaProgressSystem.Instance?.metaData.totalGamesPlayed ?? 0;
            result = cInfo.unlockAfterRuns <= total;
            LogHelper.Debug($"[ClassUnlock] {cInfo.id} RunCount need={cInfo.unlockAfterRuns} totalGamesPlayed={total} → {result}");
        }
        else // Shop
        {
            int purchased = PlayerPrefs.GetInt("pt_class_" + cInfo.id + "_purchased", 0);
            result = purchased == 1;
            LogHelper.Debug($"[ClassUnlock] {cInfo.id} Shop purchasedKey=pt_class_{cInfo.id}_purchased val={purchased} → {result}");
        }
        return result;
    }

    /// <summary>商店购买解锁职业 — 扣 echoes + 写 PlayerPrefs</summary>
    bool TryPurchaseClass(ClassCardInfo cInfo)
    {
        int echoes = PlayerPrefs.GetInt("pt_meta_echoes", 0);
        if (echoes < cInfo.shopPrice) return false;
        PlayerPrefs.SetInt("pt_meta_echoes", echoes - cInfo.shopPrice);
        PlayerPrefs.SetInt("pt_class_" + cInfo.id + "_purchased", 1);
        PlayerPrefs.Save();
        return true;
    }

    // ★ 详情弹窗 helper: 一段标题 + 一条 1px 分隔线
    void SectionHdr(Transform parent, string text, float CW, Color col, float h)
    {
        var go = new GameObject("H", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = CW; le.preferredHeight = h;
        var t = TxtGo(go.transform, text, 15, col);
        t.fontStyle = FontStyle.Bold;
    }
    void SpacerVL(VerticalLayoutGroup vl, float h)
    {
        var go = new GameObject("S", typeof(RectTransform));
        go.transform.SetParent(vl.transform, false);
        go.AddComponent<LayoutElement>().preferredHeight = h;
    }
    // ★ 详情弹窗 helper: 徽章 (带颜色底板)
    void MakeBadge(Transform parent, string text, Color bg, Color fg)
    {
        var go = new GameObject("B", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 20; le.minWidth = 0;
        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite; img.color = bg;
        var txtGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(go.transform, false);
        Stretch(txtGo);
        var t = txtGo.GetComponent<Text>();
        t.font = F(); t.fontSize = 11; t.color = fg; t.text = text;
        t.alignment = TextAnchor.MiddleCenter;
    }

    // ★ Section 卡片化容器: 深蓝底板 + 左侧主题色 3px 竖条 (Bar 是 card 子对象但 VL 不管它)
    GameObject SectionCard(Transform parent, Color themeColor, float cardWidth, float cardMinHeight)
    {
        var card = new GameObject("SecCard", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        card.transform.SetParent(parent, false);
        var le = card.AddComponent<LayoutElement>();
        le.preferredWidth = cardWidth;
        le.minHeight = cardMinHeight;
        // 深蓝半透明底板 — 统一用 UiCardBg
        var img = card.GetComponent<Image>();
        img.sprite = WhiteSprite;
        img.color = ParasiteTowerColorScheme.UiCardBg;
        // 内部 VL: padding left=14 (避开左侧 3px Bar)
        var vl = card.GetComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(14, 10, 8, 10);
        vl.spacing = 4;
        vl.childForceExpandWidth = false;
        vl.childForceExpandHeight = false;
        vl.childControlWidth = false;
        vl.childControlHeight = false;
        // 左侧 3px 主题色竖条: ★ 作为 card 子对象, 但用 Stretch anchor 绝对定位 (VL childControl=false 不会管它)
        var leftBar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        leftBar.transform.SetParent(card.transform, false);
        Stretch(leftBar);
        var lbRT = leftBar.GetComponent<RectTransform>();
        lbRT.anchorMin = new Vector2(0, 0); lbRT.anchorMax = new Vector2(0, 1);
        lbRT.pivot = new Vector2(0, 0.5f);
        lbRT.sizeDelta = new Vector2(3, 0);
        leftBar.GetComponent<Image>().sprite = WhiteSprite;
        leftBar.GetComponent<Image>().color = themeColor;
        return card;
    }

    struct ModeInfo
    {
        public string id, icon, label, descTitle, floors, flavor, fit, feat1, feat2;
        public Color themeColor;
        public Color bgColor;
        public string startBtnText;
    }
    static readonly ModeInfo[] ModeInfos = {
        new ModeInfo { id="Short", icon="▶", label="暗影", descTitle="▶ 暗影（新手首选）",
            floors="12层速巡 · 约15分钟", flavor="暗影穿行，宿主更迭。",
            fit=" 第一次来？从这里开始\n核心玩法：附身→拼装组件→污染平衡",
            feat1="[生] 核心3玩法全开", feat2="无祭坛/签名等高阶抉择",
            themeColor = new Color(0.9f, 0.6f, 0.2f), bgColor = new Color(0.08f, 0.09f, 0.14f),
            startBtnText = "开始游戏" },
        new ModeInfo { id="Expedition", icon="◆", label="远征", descTitle="◆ 远征",
            floors="10关 × 20层 · 约5小时", flavor="穿越十重裂隙，征服暗塔。",
            fit="喜欢长线挑战、享受跨层继承成长的闯塔者。",
            feat1="★ 关间奖励继承", feat2="难度逐关递增",
            themeColor = new Color(0.10f, 0.78f, 0.62f), bgColor = new Color(0.08f, 0.09f, 0.14f),
            startBtnText = "开启远征" },
        new ModeInfo { id="Classic", icon="●", label="宿命", descTitle="● 宿命",
            floors="50层全程 · 约60分钟", flavor="完整体验寄生者的宿命轮回。",
            fit="追求完整体验、挑战极限的闯塔者。\n全玩法：祭坛/签名/波次/赏金/反噬",
            feat1="★ 全玩法全开", feat2="Boss层完整",
            themeColor = new Color(0.85f, 0.25f, 0.35f), bgColor = new Color(0.08f, 0.09f, 0.14f),
            startBtnText = "开启宿命" },
    };

    void BuildClass()
    {
        _classPanel = Panel("Class", ParasiteTowerColorScheme.NearBlack);

        // Background art (same as menu for unified style)
        var heroTex = LoadTex("UI/menu_hero");
        if (heroTex != null)
        {
            var bgGo = new GameObject("BgHero", typeof(RectTransform), typeof(RawImage));
            bgGo.transform.SetParent(_classPanel.transform, false);
            var bgRI = bgGo.GetComponent<RawImage>();
            bgRI.texture = heroTex;
            bgRI.color = new Color(1f, 1f, 1f, 0.3f);
            bgRI.raycastTarget = false;
            Stretch(bgGo);
            // ★ 反向扩张铺满物理全屏: classPanel 在 SafeArea 内, 顶部刘海/挖孔 inset 区
            //   原本露出纯色底 → 用户看到"顶部一大块空白"。把背景上下左右扩到屏幕物理边缘。
            var bgRT = bgGo.GetComponent<RectTransform>();
            var bgCanvas = bgGo.GetComponentInParent<Canvas>().rootCanvas;
            var bgCanvasSize = bgCanvas.GetComponent<RectTransform>().rect.size;
            float bsx = bgCanvasSize.x / Screen.width;
            float bsy = bgCanvasSize.y / Screen.height;
            var bsa = Screen.safeArea;
            bgRT.offsetMin = new Vector2(-bsa.x * bsx, -bsa.y * bsy);
            bgRT.offsetMax = new Vector2((Screen.width - bsa.x - bsa.width) * bsx, (Screen.height - bsa.y - bsa.height) * bsy);
        }

        // Scrollable content
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(_classPanel.transform, false);
        Stretch(scrollGo);
        // ★ 用户要求: 标题区整体上提 — Scroll 顶边突破 SafeArea 顶部 inset 的大部分。
        //   实际 inset 运行时读取, 留 52 参考px 缓冲避开挖孔/状态栏图标, 上限 90; 无 inset 的设备 lift=0 不动
        {
            var sRT = scrollGo.GetComponent<RectTransform>();
            var sc = scrollGo.GetComponentInParent<Canvas>().rootCanvas;
            var cs = sc.GetComponent<RectTransform>().rect.size;
            float sx = cs.x / Screen.width;
            float sy = cs.y / Screen.height;
            float topInset = (Screen.height - Screen.safeArea.y - Screen.safeArea.height) * sy;
            float lift = Mathf.Clamp(topInset - 52f, 0f, 90f);
            sRT.offsetMax = new Vector2(0, lift);
        }
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = false;   // ★ 禁止上下滑动 — 页面内容固定布局
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 0f;

        var vpGo = new GameObject("VP", typeof(RectTransform), typeof(Image), typeof(Mask));
        vpGo.transform.SetParent(scrollGo.transform, false);
        Stretch(vpGo);
        vpGo.GetComponent<Image>().color = new Color(1,1,1,0.003f);
        vpGo.GetComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpGo.GetComponent<RectTransform>();

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vpGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0, 1);
        contentRT.anchorMax = new Vector2(1, 1);
        contentRT.pivot = new Vector2(0.5f, 1);
        contentRT.sizeDelta = new Vector2(0, 0);
        var contentVL = contentGo.GetComponent<VerticalLayoutGroup>();
        contentVL.padding = new RectOffset(16, 16, 0, 100); // bottom 100 → 给固定底部的开始按钮留空间
        contentVL.spacing = 0;
        contentVL.childAlignment = TextAnchor.UpperCenter;
        contentVL.childForceExpandWidth = true;  // 让子元素统一拉满 content 宽度
        contentVL.childForceExpandHeight = false;
        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        var vl = contentVL;

        // ★ 顶部留白 — Scroll 已上提突破 inset, 内容起点更紧
        Spacer(vl, 6);

        // Back button
        var backRow = new GameObject("BackRow", typeof(RectTransform));
        backRow.transform.SetParent(contentGo.transform, false);
        backRow.AddComponent<LayoutElement>().preferredHeight = 36;
        backRow.GetComponent<LayoutElement>().flexibleWidth = 1;
        Text backTxt;
        var backBtn = BuildBtn(backRow.transform, "BackBtn",
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(130, 36), Vector2.zero,
            ParasiteTowerColorScheme.UiBtnBg, new Color(ParasiteTowerColorScheme.HealthGreen.r, ParasiteTowerColorScheme.HealthGreen.g, ParasiteTowerColorScheme.HealthGreen.b, 0.55f), new Vector2(1, 1),
            "← 返回主页", 13, new Color(0.7f, 0.65f, 0.8f), out backTxt);
        backTxt.verticalOverflow = VerticalWrapMode.Truncate;
        backTxt.resizeTextForBestFit = true;
        backTxt.resizeTextMinSize = 8; backTxt.resizeTextMaxSize = 13;
        backBtn.onClick.AddListener(() => {
            if (CompleteGameSystem.Instance != null)
                CompleteGameSystem.Instance.ReturnToMenu();
            else { SA(_classPanel, false); SA(_menuPanel, true); }
        });

        Spacer(vl, 8);

        // Title area
        var titleTxt = Txt(vl, "暗 塔 契 约", 34, Bright, 48);
        titleTxt.GetComponent<Text>().fontStyle = FontStyle.Bold;
        Spacer(vl, 2);
        // ★ 用户要求 2: 副标题字号 10→13
        Txt(vl, "D A R K  T O W E R  P R O T O C O L", 13, new Color(0.5f, 0.45f, 0.6f), 18);
        Spacer(vl, 8);

        // Decorative separator
        var sepRow = new GameObject("Sep", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        sepRow.transform.SetParent(contentGo.transform, false);
        sepRow.AddComponent<LayoutElement>().preferredHeight = 16;
        sepRow.GetComponent<LayoutElement>().flexibleWidth = 1;
        var sepHL = sepRow.GetComponent<HorizontalLayoutGroup>();
        sepHL.spacing = 12; sepHL.childAlignment = TextAnchor.MiddleCenter; sepHL.childForceExpandWidth = false;
        TxtGo(sepRow.transform, "━━━━━━", 9, new Color(0.3f, 0.25f, 0.4f)).alignment = TextAnchor.MiddleCenter;
        TxtGo(sepRow.transform, "◈", 12, new Color(0.5f, 0.4f, 0.65f)).alignment = TextAnchor.MiddleCenter;
        TxtGo(sepRow.transform, "━━━━━━", 9, new Color(0.3f, 0.25f, 0.4f)).alignment = TextAnchor.MiddleCenter;

        Spacer(vl, 14);
        Txt(vl, "选择你的闯塔之路", 16, new Color(0.7f, 0.65f, 0.8f), 26);

        Spacer(vl, 12);

        // Mode tabs row
        var modeRow = new GameObject("ModeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        modeRow.transform.SetParent(contentGo.transform, false);
        modeRow.AddComponent<LayoutElement>().preferredHeight = 72;
        modeRow.GetComponent<LayoutElement>().flexibleWidth = 1;
        var modeHL = modeRow.GetComponent<HorizontalLayoutGroup>();
        modeHL.spacing = 10;
        modeHL.childAlignment = TextAnchor.MiddleCenter;
        // ★ 用户要求 3: 按钮长度尽量一致 — 改成不强制拉满, 用固定 preferredWidth 等宽
        modeHL.childForceExpandWidth = false;
        modeHL.childForceExpandHeight = false;

        int unlockedModeCount = 0;
        for (int i = 0; i < 3; i++)
        {
            var info = ModeInfos[i];
            bool isUnlocked = IsModeUnlocked(info.id);
            if (!isUnlocked) continue;

            int idx = i;
            bool active = info.id == _selectedModeId;

            var tab = new GameObject("Tab_" + info.id, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            tab.transform.SetParent(modeRow.transform, false);
            // ★ 用户要求 3: 固定宽度 150, 所有 tab 等宽
            var tabLE = tab.AddComponent<LayoutElement>();
            tabLE.preferredWidth = 150;
            tabLE.preferredHeight = 62;
            tabLE.flexibleWidth = 0;
            tabLE.flexibleHeight = 0;

            var tabImg = tab.GetComponent<Image>();
            tabImg.color = active ? ParasiteTowerColorScheme.UiCardBgHover : ParasiteTowerColorScheme.UiCardBg;
            _modeTabBgs[i] = tabImg;

            var tabOL = tab.GetComponent<Outline>();
            tabOL.effectColor = active
                ? new Color(0.10f, 0.78f, 0.62f, 0.65f)
                : new Color(0.10f, 0.78f, 0.62f, 0.15f);
            tabOL.effectDistance = new Vector2(1, 1);
            _modeTabOutlines[i] = tabOL;

            var inner = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
            inner.transform.SetParent(tab.transform, false);
            Stretch(inner);
            var ihl = inner.GetComponent<VerticalLayoutGroup>();
            ihl.spacing = 4;
            ihl.childAlignment = TextAnchor.MiddleCenter;
            ihl.childForceExpandWidth = true;
            ihl.childForceExpandHeight = false;
            ihl.padding = new RectOffset(4, 4, 8, 6);

            var iconT = TxtGo(inner.transform, info.icon, 22, active ? Bright : new Color(0.5f, 0.52f, 0.6f));
            iconT.alignment = TextAnchor.MiddleCenter;
            iconT.fontStyle = FontStyle.Bold;
            iconT.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            _modeTabIcons[i] = iconT;

            var labelT = TxtGo(inner.transform, info.label, 15, active ? Bright : MutedPurp);
            labelT.alignment = TextAnchor.MiddleCenter;
            labelT.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            labelT.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;
            _modeTabLabels[i] = labelT;

            tab.GetComponent<Button>().targetGraphic = tabImg;
            tab.GetComponent<Button>().onClick.AddListener(() => SelectModeTab(idx));

            unlockedModeCount++;
        }

        if (unlockedModeCount > 0)
        {
            int firstUnlockedIdx = -1;
            for (int i = 0; i < 3; i++)
            {
                if (IsModeUnlocked(ModeInfos[i].id))
                {
                    firstUnlockedIdx = i;
                    break;
                }
            }
            if (firstUnlockedIdx >= 0 && !IsModeUnlocked(_selectedModeId))
            {
                SelectModeTab(firstUnlockedIdx);
            }
        }

        Spacer(vl, 10);

        // Description card (VL 直接子元素 — 不能显式设 anchor, 让 LayoutGroup 管)
        var descCard = new GameObject("DescCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        descCard.transform.SetParent(contentGo.transform, false);
        descCard.AddComponent<LayoutElement>().flexibleWidth = 1;
        descCard.GetComponent<LayoutElement>().preferredHeight = 260;
        _modeDescBg = descCard.GetComponent<Image>();
        _modeDescBg.color = ParasiteTowerColorScheme.UiCardBg;
        _modeDescOutline = descCard.GetComponent<Outline>();
        _modeDescOutline.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.35f);
        _modeDescOutline.effectDistance = new Vector2(1.5f, 1.5f);

        var descInner = new GameObject("DescInner", typeof(RectTransform), typeof(VerticalLayoutGroup));
        descInner.transform.SetParent(descCard.transform, false);
        var diRT = descInner.GetComponent<RectTransform>();
        diRT.anchorMin = new Vector2(0.05f, 0.04f);
        diRT.anchorMax = new Vector2(0.95f, 0.96f);
        diRT.offsetMin = Vector2.zero;
        diRT.offsetMax = Vector2.zero;
        var divl = descInner.GetComponent<VerticalLayoutGroup>();
        divl.spacing = 4;
        divl.childAlignment = TextAnchor.UpperLeft;
        divl.childForceExpandWidth = true;
        divl.childForceExpandHeight = false;

        _modeDescTitle = TxtGo(descInner.transform, "", 13, Bright);
        _modeDescTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;

        Spacer(divl, 6);

        _modeDescFloors = TxtGo(descInner.transform, "", 20, Bright);
        _modeDescFloors.fontStyle = FontStyle.Bold;
        _modeDescFloors.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;

        Spacer(divl, 4);

        _modeDescFlavor = TxtGo(descInner.transform, "", 14, new Color(0.65f, 0.68f, 0.75f));
        _modeDescFlavor.fontStyle = FontStyle.Italic;
        _modeDescFlavor.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;

        Spacer(divl, 12);

        // Thin separator inside card — 统一青绿 accent
        var cardSep = BuildImg(descInner.transform, "CardSep", new Color(0.10f, 0.78f, 0.62f, 0.22f),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        cardSep.gameObject.AddComponent<LayoutElement>().preferredHeight = 1;

        Spacer(divl, 10);

        var fitLabel = TxtGo(descInner.transform, "适合玩家:", 11, new Color(0.52f, 0.56f, 0.68f));
        fitLabel.gameObject.AddComponent<LayoutElement>().preferredHeight = 18;
        _modeDescFit = TxtGo(descInner.transform, "", 14, Bright);
        _modeDescFit.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;

        Spacer(divl, 8);

        var featLabel = TxtGo(descInner.transform, "结算特性:", 11, new Color(0.52f, 0.56f, 0.68f));
        featLabel.gameObject.AddComponent<LayoutElement>().preferredHeight = 18;
        _modeDescFeature1 = TxtGo(descInner.transform, "", 14, Bright);
        _modeDescFeature1.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;
        _modeDescFeature2 = TxtGo(descInner.transform, "", 14, Bright);
        _modeDescFeature2.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;

        Spacer(vl, 14);

        // ── Hero class selection ──
        Txt(vl, "✧ 选择初始宿主 ✧", 18, ParasiteTowerColorScheme.HealthGreen, 28);
        Spacer(vl, 10);

        // ── 选中索引（优先使用存档值，否则默认泰坦）──
        int initIdx = 0;
        for (int i = 0; i < ClassCards.Length; i++)
        {
            if (ClassCards[i].id == _selectedClassId) { initIdx = i; break; }
        }

        var classRow = new GameObject("ClassRow", typeof(RectTransform), typeof(LayoutElement));
        classRow.transform.SetParent(contentGo.transform, false);
        var classRowLE = classRow.GetComponent<LayoutElement>();
        classRowLE.preferredHeight = 240;
        classRowLE.flexibleWidth = 1; // VL 只管行高；三个子元素用显式锚点相对行中心定位

        // ── 左箭头（升级：双层描边 + 按压反馈）──
        var prevBtn = MakeArrowBtn(classRow.transform, "◀", -128f);
        _classPrevBtn = prevBtn.GetComponent<Button>();
        _classPrevBtn.onClick.AddListener(PrevClass);

        // ── 中央大卡片 — 显式锚点: 锚定 classRow 正中心，永不偏移 ──
        var centerCard = new GameObject("CenterCard", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
        centerCard.transform.SetParent(classRow.transform, false);
        var ccRT = centerCard.GetComponent<RectTransform>();
        ccRT.anchorMin = new Vector2(0.5f, 0.5f);
        ccRT.anchorMax = new Vector2(0.5f, 0.5f);
        ccRT.pivot = new Vector2(0.5f, 0.5f);
        ccRT.sizeDelta = new Vector2(168, 200);
        ccRT.anchoredPosition = Vector2.zero;
        _centerCardBg = centerCard.GetComponent<Image>();
        _centerCardBg.color = ParasiteTowerColorScheme.SlateMid;
        _centerCardOL = centerCard.GetComponent<Outline>();
        _centerCardOL.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.55f);
        _centerCardOL.effectDistance = new Vector2(2, 2);
        var ccShadow = centerCard.GetComponent<Shadow>();
        ccShadow.effectColor = new Color(0, 0, 0, 0.4f);
        ccShadow.effectDistance = new Vector2(3, -3);

        // 顶部主题色渐变光带（6px）— 每次 RefreshCenterClassCard 刷新主题色
        _centerCardTopGlow = null; // 延迟到 RefreshCenterClassCard 统一创建

        // icon 容器 — 居中偏上，100×80，给图标留呼吸空间
        var iconContainer = new GameObject("IconContainer", typeof(RectTransform));
        iconContainer.transform.SetParent(centerCard.transform, false);
        var iconRT = iconContainer.GetComponent<RectTransform>();
        iconRT.anchorMin = new Vector2(0.5f, 1);
        iconRT.anchorMax = new Vector2(0.5f, 1);
        iconRT.pivot = new Vector2(0.5f, 1);
        iconRT.sizeDelta = new Vector2(100, 80);
        iconRT.anchoredPosition = new Vector2(0, -14);

        // 名称 — 图标下方，18号 Bold 居中
        _centerCardName = TxtGo(centerCard.transform, "", 18, Bright);
        var nameRT = _centerCardName.rectTransform;
        nameRT.anchorMin = new Vector2(0, 1);
        nameRT.anchorMax = new Vector2(1, 1);
        nameRT.pivot = new Vector2(0.5f, 1);
        nameRT.sizeDelta = new Vector2(-10, 26);
        nameRT.anchoredPosition = new Vector2(0, -106);
        _centerCardName.alignment = TextAnchor.MiddleCenter;
        _centerCardName.fontStyle = FontStyle.Bold;
        _centerCardName.horizontalOverflow = HorizontalWrapMode.Wrap;

        // 描述 — 底部，11号 Dim，行高 16，最多 2 行
        _centerCardDesc = TxtGo(centerCard.transform, "", 11, ParasiteTowerColorScheme.TextSecondary);
        var descRT = _centerCardDesc.rectTransform;
        descRT.anchorMin = new Vector2(0, 0);
        descRT.anchorMax = new Vector2(1, 0);
        descRT.pivot = new Vector2(0.5f, 0);
        descRT.sizeDelta = new Vector2(-10, 36);
        descRT.anchoredPosition = new Vector2(0, 16);
        _centerCardDesc.alignment = TextAnchor.MiddleCenter;
        _centerCardDesc.horizontalOverflow = HorizontalWrapMode.Wrap;

        _centerCardLockTxt = null;
        _centerCardLockLabel = null;
        _centerCardLockOverlay = null;
        _centerBuyBtnGo = null;
        _centerIconContainerRT = iconRT;
        _selectedClassIdx = initIdx;

        // ── 右箭头（升级：双层描边 + 按压反馈）──
        var nextBtn = MakeArrowBtn(classRow.transform, "▶", 128f);
        _classNextBtn = nextBtn.GetComponent<Button>();
        _classNextBtn.onClick.AddListener(NextClass);

        // ── "英雄介绍"按钮 ── 包在行内: 行拉满宽度, 按钮固定 140×28 居中（不被 VL 强制拉宽）
        var detailRow = new GameObject("DetailRow", typeof(RectTransform));
        detailRow.transform.SetParent(contentGo.transform, false);
        detailRow.AddComponent<LayoutElement>().preferredHeight = 28;
        detailRow.GetComponent<LayoutElement>().flexibleWidth = 1;
        var detailBtnGo = new GameObject("ClassDetailBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        detailBtnGo.transform.SetParent(detailRow.transform, false);
        var dbRT = detailBtnGo.GetComponent<RectTransform>();
        dbRT.anchorMin = new Vector2(0.5f, 0.5f);
        dbRT.anchorMax = new Vector2(0.5f, 0.5f);
        dbRT.pivot = new Vector2(0.5f, 0.5f);
        dbRT.sizeDelta = new Vector2(140, 28);
        dbRT.anchoredPosition = Vector2.zero;
        var dbImg = detailBtnGo.GetComponent<Image>();
        dbImg.sprite = WhiteSprite;
        dbImg.color = ParasiteTowerColorScheme.UiBtnBg;
        var dbOL = detailBtnGo.GetComponent<Outline>();
        dbOL.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.45f);
        dbOL.effectDistance = new Vector2(1.5f, 1.5f);
        var dbTxtGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        dbTxtGo.transform.SetParent(detailBtnGo.transform, false);
        Stretch(dbTxtGo);
        var dbTxt = dbTxtGo.GetComponent<Text>();
        dbTxt.font = F(); dbTxt.fontSize = 11; dbTxt.color = ParasiteTowerColorScheme.HealthGreen;
        dbTxt.text = "英雄介绍"; dbTxt.alignment = TextAnchor.MiddleCenter;
        _classDetailBtn = detailBtnGo.GetComponent<Button>();
        _classDetailBtn.targetGraphic = dbImg;
        _classDetailBtn.gameObject.AddComponent<ButtonPressFeedback>();
        _classDetailBtn.onClick.AddListener(ShowHeroDetail);

        Spacer(vl, 16); // detailBtn 和开始游戏间距 16

        // Big start button — ★ 固定在页面底部（Scroll 之外）: 内容流高度随分辨率变化,
        // 之前按钮排在 content 尾部, 禁滚动后被裁出视口 → 锚定 classPanel 底部永远可见
        var startBtn = BuildMenuMainButton(_classPanel.transform, "开始本次闯塔", 22, new Color(0.10f, 0.78f, 0.62f),
            ParasiteTowerColorScheme.UiBtnBg, ParasiteTowerColorScheme.UiBtnBgHover, false);
        var sbRT = startBtn.GetComponent<RectTransform>();
        sbRT.anchorMin = new Vector2(0, 0);
        sbRT.anchorMax = new Vector2(1, 0);
        sbRT.pivot = new Vector2(0.5f, 0);
        sbRT.sizeDelta = new Vector2(-32, 60);   // 左右留 16 边距, 高 60
        sbRT.anchoredPosition = new Vector2(0, 26); // 距底 26 — 避开 Android 手势条
        _modeStartBtnTxt = startBtn.GetComponentInChildren<Text>();
        _modeStartBtnBg = startBtn.GetComponent<Image>();
        _modeStartBtnOutline = startBtn.GetComponent<Outline>();
        _modeStartBtnOutline.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.5f);
        _modeStartBtnOutline.effectDistance = new Vector2(1.5f, 1.5f);
        _modeStartBtn = startBtn.GetComponent<Button>();
        _modeStartBtn.onClick.AddListener(() => StartSelectedMode());

        Spacer(vl, 35);

        // Init description
        int initIdx2 = -1;
        for (int i = 0; i < 3; i++)
        {
            if (IsModeUnlocked(ModeInfos[i].id))
            {
                initIdx2 = i;
                break;
            }
        }
        if (initIdx2 >= 0)
            SelectModeTab(initIdx2);

        _classPanelBuiltWithAllModes = ModuleUnlockSystem.Instance != null
            && ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ClassicMode)
            && ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ExpeditionMode);

        // 必须初始化一次中央卡片的名称/描述/锁定态 — 否则永远是空的
        RefreshCenterClassCard();
        Canvas.ForceUpdateCanvases(); // ★ BuildClass 完成后强制布局刷新
    }

    /// <summary>构建箭头按钮（◀ / ▶）— 显式锚点: 锚定 parent 中心, xOff 左右偏移</summary>
    GameObject MakeArrowBtn(Transform parent, string label, float xOff)
    {
        var btn = new GameObject("Arrow_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline), typeof(Shadow));
        btn.transform.SetParent(parent, false);
        var rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(48, 68);
        rt.anchoredPosition = new Vector2(xOff, 0);
        var btnImg = btn.GetComponent<Image>();
        btnImg.color = ParasiteTowerColorScheme.SlateMid;
        var btnOL = btn.GetComponent<Outline>();
        btnOL.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.55f);
        btnOL.effectDistance = new Vector2(1.5f, 1.5f);
        var btnShadow = btn.GetComponent<Shadow>();
        btnShadow.effectColor = new Color(0, 0, 0, 0.35f);
        btnShadow.effectDistance = new Vector2(2, -2);
        var btnTxt = TxtGo(btn.transform, label, 22, ParasiteTowerColorScheme.HealthGreen);
        btnTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(btnTxt.gameObject);
        btn.AddComponent<ButtonPressFeedback>();
        return btn;
    }

    /// <summary>刷新中央大卡片显示（根据 _selectedClassIdx）— 主题色联动 + 完整锁定态</summary>
    void RefreshCenterClassCard()
    {
        var centerCard = _centerCardBg?.transform.parent as RectTransform;
        if (centerCard == null) return;

        // ── 统一清理区 ──
        if (_centerIconContainerRT != null)
        {
            for (int i = _centerIconContainerRT.childCount - 1; i >= 0; i--)
                Destroy(_centerIconContainerRT.GetChild(i).gameObject);
        }
        if (_centerCardLockTxt != null) { Destroy(_centerCardLockTxt.gameObject); _centerCardLockTxt = null; }
        if (_centerCardLockLabel != null) { Destroy(_centerCardLockLabel.gameObject); _centerCardLockLabel = null; }
        if (_centerCardLockOverlay != null) { Destroy(_centerCardLockOverlay.gameObject); _centerCardLockOverlay = null; }
        if (_centerCardRecTxt != null) { Destroy(_centerCardRecTxt.gameObject); _centerCardRecTxt = null; }
        if (_centerBuyBtnGo != null) { Destroy(_centerBuyBtnGo); _centerBuyBtnGo = null; }
        if (_centerCardIconImg != null) { Destroy(_centerCardIconImg.gameObject); _centerCardIconImg = null; }
        if (_centerCardTopGlow != null) { Destroy(_centerCardTopGlow.gameObject); _centerCardTopGlow = null; }

        var cInfo = ClassCards[_selectedClassIdx];
        bool unlocked = IsClassUnlocked(cInfo);
        _selectedClassId = cInfo.id;

        Color themeCol = ParasiteTowerColorScheme.GetClassPrimaryColor(cInfo.id);
        Color darkCol = ParasiteTowerColorScheme.GetClassDarkColor(cInfo.id);

        // ── 背景 + 双层描边 + Shadow ──
        _centerCardBg.color = unlocked
            ? ParasiteTowerColorScheme.SlateMid
            : Color.Lerp(ParasiteTowerColorScheme.SlateMid, new Color(0, 0, 0, 0.5f), 0.5f);
        _centerCardOL.effectColor = unlocked
            ? new Color(themeCol.r, themeCol.g, themeCol.b, 0.55f)
            : new Color(0.45f, 0.35f, 0.5f, 0.45f);
        _centerCardOL.effectDistance = new Vector2(2, 2);

        // ── 顶部 6px 主题色渐变光带 ──
        var glowGo = new GameObject("TopGlow", typeof(RectTransform), typeof(RawImage));
        glowGo.transform.SetParent(centerCard.transform, false);
        var glowRT = glowGo.GetComponent<RectTransform>();
        glowRT.anchorMin = new Vector2(0, 1);
        glowRT.anchorMax = new Vector2(1, 1);
        glowRT.pivot = new Vector2(0.5f, 1);
        glowRT.sizeDelta = new Vector2(0, 6);
        glowRT.anchoredPosition = new Vector2(0, 0);
        _centerCardTopGlow = glowGo.GetComponent<RawImage>();
        _centerCardTopGlow.texture = MakeVerticalGradientTex(64, 6,
            unlocked ? new Color(themeCol.r, themeCol.g, themeCol.b, 0.85f)
                      : new Color(0.45f, 0.35f, 0.5f, 0.6f),
            new Color(0, 0, 0, 0));
        _centerCardTopGlow.color = Color.white;

        // ── 图标 ──
        if (_centerIconContainerRT != null)
        {
            PlaceClassIcon(_centerIconContainerRT, cInfo.iconPath, cInfo.name[0].ToString(), unlocked, 6);
        }

        // ── 锁定态：图标区域虚影锁（半透明 叠在图标上面） ──
        if (!unlocked)
        {
            _centerCardLockTxt = BuildTxt(_centerIconContainerRT, "LockIcon", "", 32,
                new Color(1, 1, 1, 0.42f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(40, 40), Vector2.zero, TextAnchor.MiddleCenter);
        }

        // ── 名称 ──（主题色联动 + 未解锁变暗）
        _centerCardName.text = cInfo.name;
        _centerCardName.color = unlocked ? themeCol : new Color(0.55f, 0.5f, 0.6f);

        // ── 新手推荐徽章 ──（已解锁 + isNewbieRecommended 才显示，顶部下沿 HealthGreen 底白字）
        if (cInfo.isNewbieRecommended && unlocked)
        {
            var recBg = BuildImg(centerCard, "RecBadge", ParasiteTowerColorScheme.HealthGreen,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(72, 16), new Vector2(-8, -10));
            _centerCardRecTxt = BuildTxt(recBg.transform, "T", "★ 新手", 9, ParasiteTowerColorScheme.NearBlack,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        }

        // ── 描述 ──（已解锁显示 desc，未解锁显示解锁条件文案）
        if (unlocked)
        {
            _centerCardDesc.text = cInfo.desc;
            _centerCardDesc.color = ParasiteTowerColorScheme.TextSecondary;
        }
        else
        {
            string unlockMsg;
            if (cInfo.unlockType == ClassUnlockType.RunCount)
                unlockMsg = cInfo.unlockAfterRuns == 1
                    ? "完成首次闯塔解锁"
                    : $"闯塔 {cInfo.unlockAfterRuns} 次后解锁";
            else
                unlockMsg = $" {cInfo.shopPrice} echoes 购买";
            _centerCardDesc.text = unlockMsg;
            _centerCardDesc.color = new Color(0.75f, 0.5f, 0.55f);
        }

        // ── Shop 类型未解锁 → 卡片内直接加购买按钮 ──
        if (!unlocked && cInfo.unlockType == ClassUnlockType.Shop)
        {
            int echoes = PlayerPrefs.GetInt("pt_meta_echoes", 0);
            bool canAfford = echoes >= cInfo.shopPrice;
            Color bbBg = canAfford
                ? new Color(0.08f, 0.55f, 0.45f, 0.9f)
                : new Color(0.35f, 0.18f, 0.22f, 0.9f);
            Color bbOl = canAfford
                ? new Color(0.10f, 0.78f, 0.62f, 0.7f)
                : new Color(0.88f, 0.18f, 0.22f, 0.55f);
            string bbLabel = canAfford ? $" 购买 ({cInfo.shopPrice})" : $" 不足（{echoes}）";
            Text bbTxt;
            var bbBtn = BuildBtn(centerCard, "BuyBtn",
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(140, 30), new Vector2(0, 4),
                bbBg, bbOl, new Vector2(1.5f, 1.5f),
                bbLabel, 11, Bright, out bbTxt);
            _centerBuyBtnGo = bbBtn.gameObject;
            bbBtn.enabled = canAfford;
            if (canAfford)
                bbBtn.onClick.AddListener(() => {
                    if (TryPurchaseClass(cInfo)) { ShowFlashBanner($" 已解锁 {cInfo.name}！", Cyan, 2f); RefreshCenterClassCard(); }
                });
        }

        // ── 箭头可用状态 ──
        if (_classPrevBtn != null)
        {
            _classPrevBtn.enabled = _selectedClassIdx > 0;
            var prevImg = _classPrevBtn.GetComponent<Image>();
            prevImg.color = _classPrevBtn.enabled
                ? ParasiteTowerColorScheme.SlateMid
                : Color.Lerp(ParasiteTowerColorScheme.SlateMid, new Color(0, 0, 0, 0), 0.55f);
        }
        if (_classNextBtn != null)
        {
            _classNextBtn.enabled = _selectedClassIdx < ClassCards.Length - 1;
            var nextImg = _classNextBtn.GetComponent<Image>();
            nextImg.color = _classNextBtn.enabled
                ? ParasiteTowerColorScheme.SlateMid
                : Color.Lerp(ParasiteTowerColorScheme.SlateMid, new Color(0, 0, 0, 0), 0.55f);
        }

        // ── 开始游戏按钮: 未解锁英雄 → 禁用态 ──
        UpdateStartBtnVisual(unlocked);

        Canvas.ForceUpdateCanvases(); // ★ Destroy+重建后强制刷新 LayoutGroup
    }

    /// <summary>生成纵向渐变 Texture2D（用于顶部主题色光带）</summary>
    Texture2D MakeVerticalGradientTex(int w, int h, Color top, Color bottom)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var cols = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = h <= 1 ? 0 : (float)y / (h - 1);
            var c = Color.Lerp(top, bottom, t);
            for (int x = 0; x < w; x++) cols[y * w + x] = c;
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    void PrevClass()
    {
        if (_selectedClassIdx > 0)
        {
            _selectedClassIdx--;
            RefreshCenterClassCard();
        }
    }

    void NextClass()
    {
        if (_selectedClassIdx < ClassCards.Length - 1)
        {
            _selectedClassIdx++;
            RefreshCenterClassCard();
        }
    }

    /// <summary>打开英雄详情弹窗</summary>
    void ShowHeroDetail()
    {
        var cInfo = ClassCards[_selectedClassIdx];
        bool unlocked = IsClassUnlocked(cInfo);
        LogHelper.Debug($"[HeroDetail] open hero={cInfo.id} unlocked={unlocked}");

        if (_heroDetailOvl != null) { Destroy(_heroDetailOvl); _heroDetailOvl = null; }

        // ============================================================
        // ★ 遮罩 + 居中卡片 (无 LayoutGroup, 全显式 anchor)
        // ============================================================
        var maskGo = new GameObject("HeroDetailMask", typeof(RectTransform), typeof(Image), typeof(Button));
        maskGo.transform.SetParent(_root, false);
        var maskRT = maskGo.GetComponent<RectTransform>();
        maskRT.anchorMin = Vector2.zero; maskRT.anchorMax = Vector2.one;
        maskRT.offsetMin = Vector2.zero; maskRT.offsetMax = Vector2.zero;
        var maskImg = maskGo.GetComponent<Image>();
        maskImg.sprite = WhiteSprite; maskImg.color = new Color(0, 0, 0, 0.6f);
        maskGo.GetComponent<Button>().onClick.AddListener(() => { Destroy(maskGo); _heroDetailOvl = null; });
        maskGo.transform.SetAsLastSibling();

        var cardGo = new GameObject("HeroDetailCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        cardGo.transform.SetParent(maskGo.transform, false);
        var cardRT = cardGo.GetComponent<RectTransform>();
        cardRT.anchorMin = cardRT.anchorMax = new Vector2(0.5f, 0.5f);
        cardRT.pivot = new Vector2(0.5f, 0.5f);
        cardRT.sizeDelta = new Vector2(440, 780);
        cardRT.anchoredPosition = Vector2.zero;
        cardGo.GetComponent<Image>().sprite = WhiteSprite;
        cardGo.GetComponent<Image>().color = ParasiteTowerColorScheme.NearBlack;
        AddOutline(cardGo, new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.55f), new Vector2(2, 2));
        _heroDetailOvl = cardGo;

        // 关闭按钮 (右上, 独立 anchor)
        var closeBtnGo = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
        closeBtnGo.transform.SetParent(cardGo.transform, false);
        var closeRT = closeBtnGo.GetComponent<RectTransform>();
        closeRT.anchorMin = closeRT.anchorMax = new Vector2(1, 1);
        closeRT.pivot = new Vector2(1, 1);
        closeRT.sizeDelta = new Vector2(32, 32);
        closeRT.anchoredPosition = new Vector2(-10, -10);
        closeBtnGo.GetComponent<Image>().sprite = WhiteSprite;
        closeBtnGo.GetComponent<Image>().color = new Color(0.15f, 0.15f, 0.2f, 0.8f);
        BuildTxt(closeBtnGo.transform, "T", "✕", 16, LightRed,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        closeBtnGo.GetComponent<Button>().onClick.AddListener(() => { Destroy(maskGo); _heroDetailOvl = null; });

        // ============================================================
        // ★ 顶部 Banner (240px 高: 顶部 IconWrap 居中 + 下方文字居中)
        // ============================================================
        const float BANNER_H = 240f;
        var bannerRT = BuildImg(cardGo.transform, "BannerBg",
            new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.10f),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(-24, BANNER_H), new Vector2(0, -14)).rectTransform;

        // 顶部 6px 主题色光带
        BuildImg(cardGo.transform, "TopStripe", cInfo.themeColor,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(-24, 6), new Vector2(0, -14));

        // IconWrap 108×108 (水平居中, 在 Banner 顶部)
        const float ICON_SIZE = 108f;
        var iconWrapRT = BuildImg(cardGo.transform, "IconWrap", Color.clear,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(ICON_SIZE, ICON_SIZE), new Vector2(0, -16)).rectTransform;

        // 外圈 4px 发光
        BuildImg(iconWrapRT, "RingOut",
            new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.30f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        // 中圈 2px 描边 (内缩 4px)
        BuildImg(iconWrapRT, "RingMid",
            new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.85f),
            new Vector2(0.037f, 0.037f), new Vector2(0.963f, 0.963f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);
        // 内圈深蓝底 — 统一用 UiCardBg
        var innerBgGo = BuildImg(iconWrapRT, "InnerBg",
            ParasiteTowerColorScheme.UiCardBg,
            new Vector2(0.074f, 0.074f), new Vector2(0.926f, 0.926f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero).gameObject;
        PlaceClassIcon(innerBgGo.transform, cInfo.iconPath, cInfo.name[0].ToString(), unlocked, 8);

        // nameCol (覆盖整个 Banner 宽度, 从 IconWrap 下方开始)
        // Banner 底部 = 780-14-240 = 526 (从 cardGo 底部算), 对应 anchor y = 526/780 ≈ 0.674
        // nameCol 顶部 = IconWrap 底部下方 = (780-16-108) = 656 (从底部), anchor y = 656/780 ≈ 0.841
        var nameColRT = BuildImg(cardGo.transform, "NameCol", Color.clear,
            new Vector2(0, 0.674f), new Vector2(1, 0.841f), new Vector2(0.5f, 1),
            Vector2.zero, new Vector2(0, 0)).rectTransform;

        // 评级徽章 (22px 高, 主题色背景) — 居中
        BuildImg(nameColRT, "RatingBg",
            new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.22f),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(140, 22), new Vector2(0, -2)).gameObject.AddComponent<LayoutElement>();
        var ratingTxt = BuildTxt(nameColRT, "RatingTxt", " " + cInfo.rating, 13, cInfo.themeColor,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(140, 22), new Vector2(0, -2), TextAnchor.MiddleCenter);
        ratingTxt.fontStyle = FontStyle.Bold;

        // 英雄名称 (26号 Bold) — 居中
        var nameTxt = BuildTxt(nameColRT, "Name", cInfo.name, 26, Bright,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(-4, 34), new Vector2(0, -28), TextAnchor.MiddleCenter);
        nameTxt.fontStyle = FontStyle.Bold;

        // 副标题 — 居中
        BuildTxt(nameColRT, "SubDesc", cInfo.desc.Replace("\n", " · "), 12, Dim,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
            new Vector2(-4, 18), new Vector2(0, -58), TextAnchor.MiddleCenter);

        // 徽章横排 (HorizontalLayoutGroup) — 居中
        var badgeRowGo = new GameObject("BadgeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        badgeRowGo.transform.SetParent(nameColRT, false);
        var brRT = badgeRowGo.GetComponent<RectTransform>();
        brRT.anchorMin = new Vector2(0, 1); brRT.anchorMax = new Vector2(1, 1);
        brRT.pivot = new Vector2(0, 1);
        brRT.sizeDelta = new Vector2(-4, 22);
        brRT.anchoredPosition = new Vector2(0, -78);
        var brHL = badgeRowGo.GetComponent<HorizontalLayoutGroup>();
        brHL.spacing = 5; brHL.childAlignment = TextAnchor.MiddleCenter;
        brHL.childControlWidth = false; brHL.childForceExpandWidth = false;
        brHL.childControlHeight = true; brHL.childForceExpandHeight = false;
        if (cInfo.isNewbieRecommended) MakeBadge(badgeRowGo.transform, "★ 新手", ParasiteTowerColorScheme.HealthGreen, ParasiteTowerColorScheme.NearBlack);
        if (!unlocked) MakeBadge(badgeRowGo.transform, " 未解锁", ParasiteTowerColorScheme.CriticalRed, Bright);
        if (unlocked) MakeBadge(badgeRowGo.transform, "✓ 可用", new Color(0.10f, 0.78f, 0.62f, 0.85f), ParasiteTowerColorScheme.NearBlack);

        // ============================================================
        // ★ Banner 下分隔线 (1px)
        // ============================================================
        BuildImg(cardGo.transform, "Sep",
            new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.30f),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(-24, 1), new Vector2(0, -258));

        // ============================================================
        // ★ ScrollRect 内容区 (offsetTop=-266, offsetBottom=80)
        // ============================================================
        const float SCROLL_TOP_OFFSET = 266f;
        const float SCROLL_BTM_OFFSET = 80f;
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(cardGo.transform, false);
        var scrollRT = scrollGo.GetComponent<RectTransform>();
        scrollRT.anchorMin = Vector2.zero; scrollRT.anchorMax = Vector2.one;
        scrollRT.offsetMin = new Vector2(24, SCROLL_BTM_OFFSET);
        scrollRT.offsetMax = new Vector2(-24, -SCROLL_TOP_OFFSET);
        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        // viewport (整个 scrollGo 本身就是 viewport, 加个 Image 做裁剪背景)
        var vpImg = scrollGo.AddComponent<Image>();
        vpImg.color = new Color(ParasiteTowerColorScheme.NearBlack.r, ParasiteTowerColorScheme.NearBlack.g, ParasiteTowerColorScheme.NearBlack.b, 0.2f);
        scrollGo.AddComponent<Mask>().showMaskGraphic = false;

        // content (VL 只负责垂直排 SectionCard, Stretch 填满 viewport)
        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
        contentGo.transform.SetParent(scrollGo.transform, false);
        var contentRT = contentGo.GetComponent<RectTransform>();
        Stretch(contentGo); // anchorMin=(0,0), anchorMax=(1,1)
        contentRT.pivot = new Vector2(0.5f, 1);
        var contentVL = contentGo.GetComponent<VerticalLayoutGroup>();
        contentVL.spacing = 10; contentVL.padding = new RectOffset(0, 0, 4, 4);
        contentVL.childForceExpandWidth = true; contentVL.childForceExpandHeight = false;
        var contentCSF = contentGo.AddComponent<ContentSizeFitter>();
        contentCSF.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRT;

        // ============================================================
        // ★ SectionCard helper: 深蓝底板 + 左侧主题色 3px 竖条 + 标题 + 正文
        //  SecCard 是 VL 直接子元素 → 不能显式设 anchor, 用 LayoutElement 控尺寸
        //  Bar/Hdr/Body 是 SecCard 内部子元素 → 显式 anchor OK
        // ============================================================
        Action<Color, string, Color, string, Color, float> addSection = (theme, hdrTxt, hdrColor, bodyTxt, bodyColor, minH) =>
        {
            var cardBgGo = new GameObject("SecCard", typeof(RectTransform), typeof(Image));
            cardBgGo.transform.SetParent(contentGo.transform, false);
            var cardBgImg = cardBgGo.GetComponent<Image>();
            cardBgImg.sprite = WhiteSprite;
            cardBgImg.color = ParasiteTowerColorScheme.UiCardBg;
            var cardLE = cardBgGo.AddComponent<LayoutElement>();
            cardLE.preferredHeight = minH;

            // 左侧 3px 主题色竖条 (Stretch top→bottom, anchor 0→1 左边缘)
            BuildImg(cardBgGo.transform, "Bar", theme,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f),
                new Vector2(3, 0), Vector2.zero);
            // 标题 — 居中
            var hdr = BuildTxt(cardBgGo.transform, "Hdr", hdrTxt, 16, hdrColor,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(-24, 22), new Vector2(0, -8), TextAnchor.MiddleCenter);
            hdr.fontStyle = FontStyle.Bold;
            // 正文 — 居中 (从 Hdr 下方 -30px 延伸到 SecCard 底部)
            BuildTxt(cardBgGo.transform, "Body", bodyTxt, 13, bodyColor,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(-24, -30), new Vector2(0, -30), TextAnchor.UpperCenter);
        };

        addSection(ParasiteTowerColorScheme.HealthGreen, "✓ 优点", ParasiteTowerColorScheme.HealthGreen,
            cInfo.pros, ParasiteTowerColorScheme.HealthGreen, 72);

        addSection(ParasiteTowerColorScheme.CriticalRed, "✗ 缺点", ParasiteTowerColorScheme.CriticalRed,
            cInfo.cons, new Color(1.0f, 0.55f, 0.58f), 72);

        addSection(cInfo.themeColor, " 背景故事", cInfo.themeColor,
            cInfo.flavor, ParasiteTowerColorScheme.TextSecondary, 80);

        addSection(cInfo.themeColor, "⚔ 初始属性加成", cInfo.themeColor,
            cInfo.statsDesc, Bright, 72);

        addSection(cInfo.themeColor, "★ 终极技能", cInfo.themeColor,
            cInfo.ultimateDesc, Bright, 72);

        addSection(cInfo.themeColor, " 玩法定位", cInfo.themeColor,
            cInfo.playstyle, ParasiteTowerColorScheme.TextSecondary, 64);

        if (!unlocked)
        {
            string unlockMsg = cInfo.unlockType == ClassUnlockType.RunCount
                ? (cInfo.unlockAfterRuns == 1 ? "完成首次闯塔后解锁（不管胜负）"
                      : $"完成 {cInfo.unlockAfterRuns} 次闯塔后解锁")
                : $"前往商店花费 {cInfo.shopPrice} echoes 解锁";
            addSection(ParasiteTowerColorScheme.CriticalRed, " 解锁条件", ParasiteTowerColorScheme.CriticalRed,
                unlockMsg, new Color(0.75f, 0.55f, 0.6f), 60);
        }

        // ============================================================
        // ★ 底部按钮 (anchorBottom, 显式)
        // ============================================================
        var bottomBtn = new GameObject("BottomBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        bottomBtn.transform.SetParent(cardGo.transform, false);
        var bbRT = bottomBtn.GetComponent<RectTransform>();
        bbRT.anchorMin = bbRT.anchorMax = new Vector2(0.5f, 0);
        bbRT.pivot = new Vector2(0.5f, 0);
        bbRT.sizeDelta = new Vector2(200, 44);
        bbRT.anchoredPosition = new Vector2(0, 16);
        var bbImg = bottomBtn.GetComponent<Image>();
        bbImg.sprite = WhiteSprite;

        if (unlocked)
        {
            bbImg.color = new Color(cInfo.themeColor.r * 0.5f, cInfo.themeColor.g * 0.5f, cInfo.themeColor.b * 0.5f, 0.9f);
            AddOutline(bottomBtn, new Color(cInfo.themeColor.r, cInfo.themeColor.g, cInfo.themeColor.b, 0.7f), new Vector2(1.5f, 1.5f));
            BuildTxt(bottomBtn.transform, "T", "✓ 确认选择此英雄", 14, Bright,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            bottomBtn.GetComponent<Button>().onClick.AddListener(() => {
                _selectedClassId = cInfo.id;
                PlayerPrefs.SetString("pt_selected_avatar_class", cInfo.id);
                PlayerPrefs.Save();
                Destroy(maskGo); _heroDetailOvl = null;
                ShowFlashBanner($"已选择 {cInfo.name} 作为初始英雄", ParasiteTowerColorScheme.HealthGreen, 1.5f);
            });
        }
        else if (cInfo.unlockType == ClassUnlockType.Shop)
        {
            int echoes = PlayerPrefs.GetInt("pt_meta_echoes", 0);
            bool canAfford = echoes >= cInfo.shopPrice;
            bbImg.color = canAfford
                ? new Color(0.08f, 0.55f, 0.45f, 0.9f)
                : new Color(0.35f, 0.18f, 0.22f, 0.9f);
            AddOutline(bottomBtn, canAfford ? Cyan : LightRed, new Vector2(1.5f, 1.5f));
            BuildTxt(bottomBtn.transform, "T",
                canAfford ? $" 购买解锁 ({cInfo.shopPrice})" : $" 不足（拥有 {echoes}）",
                14, Bright,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            var bbBtn = bottomBtn.GetComponent<Button>();
            bbBtn.enabled = canAfford;
            if (canAfford)
                bbBtn.onClick.AddListener(() => {
                    if (TryPurchaseClass(cInfo))
                    {
                        ShowFlashBanner($" 已解锁 {cInfo.name}！", Cyan, 2f);
                        Destroy(maskGo); _heroDetailOvl = null;
                    }
                });
        }
        else
        {
            bbImg.color = new Color(0.12f, 0.1f, 0.16f, 0.9f);
            AddOutline(bottomBtn, new Color(0.4f, 0.35f, 0.5f, 0.4f), new Vector2(1.5f, 1.5f));
            BuildTxt(bottomBtn.transform, "T", "关闭（先完成一次闯塔）", 14, Dim,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            bottomBtn.GetComponent<Button>().onClick.AddListener(() => { Destroy(maskGo); _heroDetailOvl = null; });
        }

        Canvas.ForceUpdateCanvases();
    }

    void SelectModeTab(int idx)
    {
        var info = ModeInfos[idx];
        if (!IsModeUnlocked(info.id)) return;
        _selectedModeId = info.id;

        // 统一 slate + accent — 不随 mode 变!
        for (int i = 0; i < 3; i++)
        {
            bool active = i == idx;
            if (_modeTabBgs[i] != null)
                _modeTabBgs[i].color = active ? new Color(0.10f, 0.11f, 0.17f, 0.82f) : new Color(0.08f, 0.09f, 0.13f, 0.4f);
            if (_modeTabOutlines[i] != null)
                _modeTabOutlines[i].effectColor = active
                    ? new Color(0.10f, 0.78f, 0.62f, 0.65f)
                    : new Color(0.10f, 0.78f, 0.62f, 0.15f);
            if (_modeTabIcons[i] != null)
                _modeTabIcons[i].color = active ? Bright : new Color(0.5f, 0.52f, 0.6f);
            if (_modeTabLabels[i] != null)
            {
                _modeTabLabels[i].color = active ? Bright : MutedPurp;
                _modeTabLabels[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        // DescCard 文字内容变, 样式不变!
        if (_modeDescTitle != null)
        {
            _modeDescTitle.text = "当前已选: " + info.descTitle;
            _modeDescTitle.color = Bright;
        }
        if (_modeDescFloors != null) _modeDescFloors.text = info.floors;
        if (_modeDescFlavor != null) _modeDescFlavor.text = info.flavor;
        if (_modeDescFit != null) _modeDescFit.text = info.fit;
        if (_modeDescFeature1 != null) _modeDescFeature1.text = info.feat1;
        if (_modeDescFeature2 != null) _modeDescFeature2.text = info.feat2;

        // DescCard Outline 和 Bg 不再随 mode 变!
        if (_modeDescOutline != null)
            _modeDescOutline.effectColor = new Color(0.10f, 0.78f, 0.62f, 0.35f);
        if (_modeDescBg != null)
            _modeDescBg.color = new Color(0.08f, 0.09f, 0.13f, 0.48f);

        // Start button 文案随 mode 变, 颜色/禁用态跟随英雄解锁状态
        _modeStartBtnLabel = info.startBtnText;
        UpdateStartBtnVisual(IsClassUnlocked(ClassCards[_selectedClassIdx]));
    }

    /// <summary>开始游戏按钮视觉状态 — 颜色/描边/禁用统一由英雄解锁状态决定（切英雄、切模式都走这里）</summary>
    void UpdateStartBtnVisual(bool heroUnlocked)
    {
        if (_modeStartBtn == null) return;
        _modeStartBtn.enabled = heroUnlocked;
        if (_modeStartBtnBg != null)
            _modeStartBtnBg.color = heroUnlocked
                ? ParasiteTowerColorScheme.UiBtnBg
                : new Color(ParasiteTowerColorScheme.NearBlack.r, ParasiteTowerColorScheme.NearBlack.g, ParasiteTowerColorScheme.NearBlack.b, 0.55f);
        if (_modeStartBtnTxt != null)
        {
            _modeStartBtnTxt.text = heroUnlocked ? _modeStartBtnLabel : " 宿主未解锁";
            _modeStartBtnTxt.color = heroUnlocked
                ? Bright
                : new Color(0.40f, 0.41f, 0.45f, 0.85f);
        }
        if (_modeStartBtnOutline != null)
            _modeStartBtnOutline.effectColor = heroUnlocked
                ? new Color(0.10f, 0.78f, 0.62f, 0.5f)
                : new Color(0.20f, 0.20f, 0.22f, 0.10f);
    }

    void BuildChallengeCard(Transform parent, string icon, string title, string desc, Color themeColor, Color bgColor, System.Action onClick)
    {
        var card = new GameObject("Chal_" + title, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        card.transform.SetParent(parent, false);
        var cardImg = card.GetComponent<Image>();
        cardImg.color = bgColor;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = new Color(themeColor.r, themeColor.g, themeColor.b, 0.4f);
        ol.effectDistance = new Vector2(1, 1);

        var inner = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
        inner.transform.SetParent(card.transform, false);
        Stretch(inner);
        var ivl = inner.GetComponent<VerticalLayoutGroup>();
        ivl.spacing = 3; ivl.padding = new RectOffset(8, 8, 10, 8);
        ivl.childAlignment = TextAnchor.MiddleCenter;
        ivl.childForceExpandWidth = true; ivl.childForceExpandHeight = false;

        var iconTxt = TxtGo(inner.transform, icon, 22, themeColor);
        iconTxt.alignment = TextAnchor.MiddleCenter;
        iconTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;

        var titleTxt = TxtGo(inner.transform, title, 13, Bright);
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 20;

        var descTxt = TxtGo(inner.transform, desc, 10, Dim);
        descTxt.alignment = TextAnchor.MiddleCenter;
        descTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 16;

        card.GetComponent<Button>().targetGraphic = cardImg;
        card.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
    }

    void GoToModeSelect()
    {
        if (CompleteGameSystem.Instance != null)
            CompleteGameSystem.Instance.ShowModeSelect();
        SA(_menuPanel, false);

        bool allModesUnlocked = ModuleUnlockSystem.Instance != null
            && ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ClassicMode)
            && ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ExpeditionMode);
        bool needRebuild = _classPanel == null || (!_classPanelBuiltWithAllModes && allModesUnlocked);
        if (needRebuild)
        {
            if (_classPanel != null) { Destroy(_classPanel); _classPanel = null; }
            BuildClass();
        }
        SA(_classPanel, true);
    }

    bool IsModeUnlocked(string modeId)
    {
        switch (modeId)
        {
            case "Short": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ShortMode);
            case "Classic": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ClassicMode);
            case "Expedition": return ModuleUnlockSystem.Instance.IsModuleUnlocked(Module.ExpeditionMode);
            default: return true;
        }
    }

    void StartSelectedMode()
    {
        if (!IsModeUnlocked(_selectedModeId)) return;

        var cInfo = ClassCards[_selectedClassIdx];
        if (!IsClassUnlocked(cInfo))
        {
            ShowToast($"需要先解锁英雄「{cInfo.name}」", 1.8f);
            return;
        }

        var gm = GameManager.Instance;
        if (gm != null && (gm.CurrentMode == GameMode.Daily || gm.CurrentMode == GameMode.Weekly))
        {
            StartCoroutine(DelayedSelectClass());
            return;
        }

        gm?.StartNewGame(_selectedModeId);
        StartCoroutine(DelayedSelectClass());
    }

    IEnumerator DelayedSelectClass()
    {
        yield return null;
        CompleteGameSystem.Instance?.SelectClass(_selectedClassId);
    }

    void BuildChallengeTab(Transform parent, string label, bool active)
    {
        var tab = new GameObject("ChalTab_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        tab.transform.SetParent(parent, false);
        tab.AddComponent<LayoutElement>().preferredWidth = 120;
        tab.GetComponent<Image>().color = active ? new Color(0.08f, 0.06f, 0.12f) : new Color(0.08f, 0.06f, 0.12f);
        tab.GetComponent<Outline>().effectColor = active ? new Color(Gold.r, Gold.g, Gold.b, 0.35f) : Color.clear;
        tab.GetComponent<Outline>().effectDistance = new Vector2(1, 1);

        var txt = new GameObject("T", typeof(RectTransform), typeof(Text));
        txt.transform.SetParent(tab.transform, false);
        Stretch(txt);
        var t = txt.GetComponent<Text>();
        t.font = F(); t.fontSize = 12; t.color = active ? Gold : Dim;
        t.alignment = TextAnchor.MiddleCenter; t.text = label;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 7; t.resizeTextMaxSize = 12;

        tab.GetComponent<Button>().targetGraphic = tab.GetComponent<Image>();
    }

    void ShowChallengePanel()
    {
        if (_chalOvl == null) BuildChallengeOverlay();
        OpenOverlayAnimated(_chalOvl);
    }

    InputField _chalSeedInput;

    void BuildChallengeOverlay()
    {
        var content = BuildOverlayScaffold(ref _chalOvl, "ChalOvl", LocalizationData.T("挑战模式"), Gold, new Color(0.08f, 0.06f, 0.12f, 0.82f), "bg_challenge");

        // ===== 每日挑战 =====
        Spacer(content.GetComponent<VerticalLayoutGroup>(), 12);
        Txt(content, LocalizationData.T("今 日 挑 战"), 16, Gold, 28);
        Txt(content, "D A I L Y  A N O M A L Y", 9, Dim, 16);

        var dailyMod = CompleteGameSystem.GetTodayDailyModifier();
        Spacer(content.GetComponent<VerticalLayoutGroup>(), 6);
        var dailyModTxt = Txt(content, $"{dailyMod.icon} {dailyMod.name}：{dailyMod.desc}", 13, new Color(1f, 0.7f, 0.2f), 40);
        dailyModTxt.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;

        Spacer(content.GetComponent<VerticalLayoutGroup>(), 8);
        var dailyBtn = new GameObject("DailyBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        dailyBtn.transform.SetParent(content.transform, false);
        dailyBtn.AddComponent<LayoutElement>().preferredHeight = 48;
        var dailyImg = dailyBtn.GetComponent<Image>();
        dailyImg.color = new Color(0.12f, 0.1f, 0.2f);
        var dailyOl = dailyBtn.GetComponent<Outline>();
        dailyOl.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
        dailyOl.effectDistance = new Vector2(1, 1);
        var dailySh = dailyBtn.AddComponent<Shadow>();
        dailySh.effectColor = new Color(0, 0, 0, 0.24f);
        dailySh.effectDistance = new Vector2(0, -2);
        dailyBtn.GetComponent<Button>().targetGraphic = dailyImg;
        dailyBtn.AddComponent<ButtonPressFeedback>();
        var dTxt = TxtGo(dailyBtn.transform, LocalizationData.T("开始每日挑战"), 14, Gold);
        dTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(dTxt.gameObject);
        dailyBtn.GetComponent<Button>().onClick.AddListener(() => {
            StartCoroutine(CloseOverlayAnimated(_chalOvl));
            CompleteGameSystem.Instance?.StartChallengeMode("daily");
        });

        // ===== 本周挑战 =====
        Spacer(content.GetComponent<VerticalLayoutGroup>(), 20);
        Txt(content, LocalizationData.T("本 周 挑 战"), 16, Purp, 28);
        Txt(content, "W E E K L Y  C H A L L E N G E", 9, Dim, 16);

        var weeklyMod = CompleteGameSystem.GetThisWeekModifier();
        Spacer(content.GetComponent<VerticalLayoutGroup>(), 6);
        var weeklyModTxt = Txt(content, $"{weeklyMod.icon} {weeklyMod.name}：{weeklyMod.desc}", 13, new Color(0.8f, 0.5f, 1f), 40);
        weeklyModTxt.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;

        Spacer(content.GetComponent<VerticalLayoutGroup>(), 8);
        var weeklyBtn = new GameObject("WeeklyBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        weeklyBtn.transform.SetParent(content.transform, false);
        weeklyBtn.AddComponent<LayoutElement>().preferredHeight = 48;
        var weeklyImg = weeklyBtn.GetComponent<Image>();
        weeklyImg.color = new Color(0.12f, 0.1f, 0.2f);
        var weeklyOl = weeklyBtn.GetComponent<Outline>();
        weeklyOl.effectColor = new Color(Purp.r, Purp.g, Purp.b, 0.45f);
        weeklyOl.effectDistance = new Vector2(1, 1);
        var weeklySh = weeklyBtn.AddComponent<Shadow>();
        weeklySh.effectColor = new Color(0, 0, 0, 0.24f);
        weeklySh.effectDistance = new Vector2(0, -2);
        weeklyBtn.GetComponent<Button>().targetGraphic = weeklyImg;
        weeklyBtn.AddComponent<ButtonPressFeedback>();
        var wTxt = TxtGo(weeklyBtn.transform, LocalizationData.T("开始本周挑战"), 14, Purp);
        wTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(wTxt.gameObject);
        weeklyBtn.GetComponent<Button>().onClick.AddListener(() => {
            StartCoroutine(CloseOverlayAnimated(_chalOvl));
            CompleteGameSystem.Instance?.StartChallengeMode("weekly");
        });

        // ===== 自定义种子 =====
        Spacer(content.GetComponent<VerticalLayoutGroup>(), 20);
        Txt(content, LocalizationData.T("自定义种子"), 16, Cyan, 28);
        Txt(content, LocalizationData.T("输入种子码与好友同台竞技，相同种子生成相同关卡。"), 11, Dim, 36);

        Spacer(content.GetComponent<VerticalLayoutGroup>(), 8);
        var seedRow = new GameObject("SeedRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        seedRow.transform.SetParent(content.transform, false);
        seedRow.AddComponent<LayoutElement>().preferredHeight = 44;
        var shl = seedRow.GetComponent<HorizontalLayoutGroup>();
        shl.spacing = 8; shl.childForceExpandWidth = true; shl.childForceExpandHeight = true;

        var inputGo = new GameObject("SeedInput", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputGo.transform.SetParent(seedRow.transform, false);
        inputGo.GetComponent<Image>().color = ParasiteTowerColorScheme.UiCardBg;
        var placeholder = TxtGo(inputGo.transform, LocalizationData.T("输入种子码..."), 12, Dim);
        placeholder.alignment = TextAnchor.MiddleLeft;
        Stretch(placeholder.gameObject);
        var inputText = TxtGo(inputGo.transform, "", 12, Bright);
        inputText.alignment = TextAnchor.MiddleLeft;
        Stretch(inputText.gameObject);
        _chalSeedInput = inputGo.GetComponent<InputField>();
        _chalSeedInput.textComponent = inputText;
        _chalSeedInput.placeholder = placeholder;
        _chalSeedInput.targetGraphic = inputGo.GetComponent<Image>();

        var seedBtn = new GameObject("SeedStartBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        seedBtn.transform.SetParent(seedRow.transform, false);
        seedBtn.AddComponent<LayoutElement>().preferredWidth = 80;
        var seedImg = seedBtn.GetComponent<Image>();
        seedImg.color = new Color(0.12f, 0.1f, 0.2f);
        var seedOl = seedBtn.GetComponent<Outline>();
        seedOl.effectColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.45f);
        seedOl.effectDistance = new Vector2(1, 1);
        var seedSh = seedBtn.AddComponent<Shadow>();
        seedSh.effectColor = new Color(0, 0, 0, 0.24f);
        seedSh.effectDistance = new Vector2(0, -2);
        seedBtn.GetComponent<Button>().targetGraphic = seedImg;
        seedBtn.AddComponent<ButtonPressFeedback>();
        var sTxt = TxtGo(seedBtn.transform, LocalizationData.T("开始"), 13, Cyan);
        sTxt.alignment = TextAnchor.MiddleCenter;
        Stretch(sTxt.gameObject);
        seedBtn.GetComponent<Button>().onClick.AddListener(() => {
            string seed = _chalSeedInput != null ? _chalSeedInput.text : "";
            if (string.IsNullOrEmpty(seed)) seed = UnityEngine.Random.Range(100000, 999999).ToString();
            StartCoroutine(CloseOverlayAnimated(_chalOvl));
            CompleteGameSystem.Instance?.StartChallengeMode("custom", seed);
        });
    }


}
