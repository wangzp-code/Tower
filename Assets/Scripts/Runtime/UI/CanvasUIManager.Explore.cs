using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public partial class CanvasUIManager
{
    // ========== EXPLORE ==========
    void BuildExplore()
    {
        _explorePanel = Panel("Explore", PanelBg);
        var rt = _explorePanel.GetComponent<RectTransform>();

        // ★ 批次8: 双层描边 — SlateMid 锐利 + GlowBorder accent 青发光 + Shadow 右下 2px
        {
            var edgeOl = _explorePanel.GetComponent<Outline>();
            edgeOl.effectColor = ParasiteTowerColorScheme.SlateMid;
            edgeOl.effectDistance = new Vector2(1, 1);
            var glowOl = _explorePanel.AddComponent<Outline>();
            glowOl.effectColor = ParasiteTowerColorScheme.GlowBorder;
            glowOl.effectDistance = new Vector2(2, 2);
            var sh = _explorePanel.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.25f);
            sh.effectDistance = new Vector2(2, -2);
        }
        
        // ParasiteBackground Shader 动态 procedural 主背景 (生物膜质感 + 粒子流动 + 视差)
        // 每层独立 seed, 每层都有独特场景感, 完全替代静态 floor_bg 图
        var shaderBgGo = new GameObject("BgShaderMain", typeof(RectTransform), typeof(Image));
        shaderBgGo.transform.SetParent(rt, false);
        Stretch(shaderBgGo);
        _eBgShaderOverlay = shaderBgGo.GetComponent<Image>();
        _eBgShaderOverlay.raycastTarget = false;
        _eBgShaderOverlay.sprite = WhiteSprite;
        _eBgShaderOverlay.color = new Color(1, 1, 1, 1f);  // 主背景完全不透明
        // Material 在首次楼层更新时由 ShaderMaterialManager 按楼层 seed 创建

        // floor_bg 原图 (次底层, 用于加载纹理占位, 被 Shader 主背景盖住后可见 floor_bg 的 meta 作用)
        var floorBgGo = new GameObject("FloorBg", typeof(RectTransform), typeof(RawImage));
        floorBgGo.transform.SetParent(rt, false);
        Stretch(floorBgGo);
        _eFloorBg = floorBgGo.GetComponent<RawImage>();
        _eFloorBg.color = new Color(1f, 1f, 1f, 0.0f);  // 全透明, 不参与最终渲染
        _eFloorBg.raycastTarget = false;
        _eFloorBgIdx = -1;

        // ★ 全局氛围层: 电影感径向暗角 — 中心不遮挡, 四周渐暗, 沉浸"塔内"感
        {
            var vigGo = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(rt, false);
            Stretch(vigGo);
            var vigImg = vigGo.GetComponent<Image>();
            vigImg.sprite = VignetteSprite;
            vigImg.raycastTarget = false;
        }

        // === HUD (top ~8%) ===
        var hudGo = new GameObject("HUD", typeof(RectTransform), typeof(Image));
        hudGo.transform.SetParent(rt, false);
        var hudImg = hudGo.GetComponent<Image>();
        hudImg.color = new Color(0.07f, 0.09f, 0.13f, 1f);  // ★ alpha 0.42→1.0 全实色, 彻底遮住 Shader 亮斑块
        
        var hudRT = hudGo.GetComponent<RectTransform>();
        hudRT.anchorMin = new Vector2(0, 0.91f);
        hudRT.anchorMax = new Vector2(1, 1);
        hudRT.offsetMin = Vector2.zero;
        hudRT.offsetMax = Vector2.zero;

        // Row 1 (上半): 楼层 | HP | 时间
        _eFloor = TxtAnchored(hudRT, "F1 入口通道", 14, Gold, new Vector2(0, 0.5f), new Vector2(0.38f, 1), 10, 0);
        _eFloor.alignment = TextAnchor.MiddleLeft;
        _eFloor.fontStyle = FontStyle.Bold;

        _eHpTxt = TxtAnchored(hudRT, "HP 100/100", 14, Color.white, new Vector2(0.38f, 0.5f), new Vector2(0.72f, 1), 0, 0);
        _eHpTxt.alignment = TextAnchor.MiddleCenter;
        _eHpTxt.fontStyle = FontStyle.Bold;

        _eTimer = TxtAnchored(hudRT, "", 13, new Color(0.8f, 0.75f, 0.95f), new Vector2(0.72f, 0.5f), new Vector2(1, 1), 0, 6);
        _eTimer.alignment = TextAnchor.MiddleRight;
        _eTimer.fontStyle = FontStyle.Bold;

        // Row 2 (下半): 形态名 | 污染
        _eFormName = TxtAnchored(hudRT, "泰坦", 12, new Color(0.9f, 0.88f, 0.95f), new Vector2(0, 0.02f), new Vector2(0.5f, 0.5f), 10, 0);
        _eFormName.alignment = TextAnchor.MiddleLeft;
        _eFormName.fontStyle = FontStyle.Bold;

        _ePollTxt = TxtAnchored(hudRT, "污染 0%", 12, Color.white, new Vector2(0.5f, 0.02f), new Vector2(1, 0.5f), 0, 6);
        _ePollTxt.alignment = TextAnchor.MiddleRight;
        _ePollTxt.fontStyle = FontStyle.Bold;

        // ★ HostBar 空档垫条 (0.88-0.91): HostBar 未附身时隐藏, 该空档直接露出 Shader 亮斑块
        //   用与 HUD 同色的实色垫条补满, 顶部区域连成一整块深底
        {
            var hudFill = new GameObject("HudBaseFill", typeof(RectTransform), typeof(Image));
            hudFill.transform.SetParent(rt, false);
            var hfRT = hudFill.GetComponent<RectTransform>();
            hfRT.anchorMin = new Vector2(0, 0.88f);
            hfRT.anchorMax = new Vector2(1, 0.91f);
            hfRT.offsetMin = Vector2.zero;
            hfRT.offsetMax = Vector2.zero;
            hudFill.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 1f);
            hudFill.GetComponent<Image>().raycastTarget = false;
        }

        // === Host bar below HUD (explore) ===
        _eHostBar = new GameObject("ExHostBar", typeof(RectTransform), typeof(Image));
        _eHostBar.transform.SetParent(rt, false);
        var ehBg = _eHostBar.GetComponent<Image>();
        ehBg.color = new Color(0.11f, 0.13f, 0.20f, 0.78f);  // 低调深蓝 (透明度0.78 融入 HUD)
        ehBg.raycastTarget = true;
        // ★ 去掉 Outline — 它是信息条, 不是装饰条, 亮青描边太扎眼
        // 保留一条 1px 极细的同色系下分隔线就够区分层级
        
        var ehRT = _eHostBar.GetComponent<RectTransform>();
        ehRT.anchorMin = new Vector2(0, 0.88f);
        ehRT.anchorMax = new Vector2(1, 0.91f);
        ehRT.offsetMin = new Vector2(4, 0); ehRT.offsetMax = new Vector2(-4, 0);

        var possessBadgeGo = new GameObject("PossessBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
        possessBadgeGo.GetComponent<Image>().color = new Color(0.10f, 0.78f, 0.62f, 0.85f);
        // ★ 关掉 Outline — 防渲染抖动
        possessBadgeGo.GetComponent<Outline>().enabled = false;
        possessBadgeGo.transform.SetParent(ehRT, false);
        var possessBadgeRT = possessBadgeGo.GetComponent<RectTransform>();
        possessBadgeRT.anchorMin = new Vector2(0, 0);
        possessBadgeRT.anchorMax = new Vector2(0.06f, 1);
        possessBadgeRT.offsetMin = new Vector2(4, 4);
        possessBadgeRT.offsetMax = new Vector2(-4, -4);
        var possessBadgeImg = possessBadgeGo.GetComponent<Image>();
        possessBadgeImg.color = new Color(0f, 1f, 0.816f, 0.60f);
        possessBadgeImg.sprite = CreateCircleSprite(24);
        var possessBadgeOutline = possessBadgeGo.GetComponent<Outline>();
        possessBadgeOutline.effectColor = new Color(0f, 1f, 0.816f, 0.35f);
        possessBadgeOutline.effectDistance = new Vector2(0.5f, 0.5f);
        _ePossessBadge = possessBadgeGo;
        
        // ★ 单字"生" — 原"[生]"三字符挤在小圆内换行成竖排, 看起来像一列竖线 (用户反馈的"奇怪符号")
        var possessBadgeTxt = TxtAnchored(possessBadgeRT, "生", 10, Color.black, new Vector2(0,0), new Vector2(1,1), 0, 0);
        possessBadgeTxt.alignment = TextAnchor.MiddleCenter;
        possessBadgeTxt.fontStyle = FontStyle.Bold;
        possessBadgeTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
        possessBadgeTxt.verticalOverflow = VerticalWrapMode.Overflow;

        // ★ 技能介绍紧贴名称: 名称区缩窄, 特性区起点从 0.36 提前到 0.30 (用户反馈"要靠近名称")
        _eHostName = TxtAnchored(ehRT, "", 13, Cyan, new Vector2(0.06f, 0), new Vector2(0.30f, 1), 6, 0);
        _eHostName.alignment = TextAnchor.MiddleLeft;
        _eHostName.fontStyle = FontStyle.Bold;

        _eHostTraits = TxtAnchored(ehRT, "", 11, new Color(0.82f, 0.75f, 0.95f), new Vector2(0.30f, 0), new Vector2(0.82f, 1), 4, 0);
        _eHostTraits.alignment = TextAnchor.MiddleLeft;

        var eHostInfoBtn = new GameObject("EHostInfoBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        eHostInfoBtn.transform.SetParent(ehRT, false);
        var ehBtnRT = eHostInfoBtn.GetComponent<RectTransform>();
        ehBtnRT.anchorMin = new Vector2(0.84f, 0.12f);
        ehBtnRT.anchorMax = new Vector2(0.98f, 0.88f);
        ehBtnRT.offsetMin = Vector2.zero; ehBtnRT.offsetMax = Vector2.zero;
        eHostInfoBtn.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.95f);

        // ★ "i" → "详情" — 单字母 i 像误入的杂符号 (用户反馈); "详情"语义明确且宽度足够
        var ehBtnTxt = TxtAnchored(ehBtnRT, "详情", 11, Gold, Vector2.zero, Vector2.one, 0, 0);
        ehBtnTxt.alignment = TextAnchor.MiddleCenter;
        ehBtnTxt.fontStyle = FontStyle.Bold;
        eHostInfoBtn.GetComponent<Button>().targetGraphic = eHostInfoBtn.GetComponent<Image>();
        eHostInfoBtn.GetComponent<Button>().onClick.AddListener(() => ShowHostTraitInfo());

        _eHostBar.SetActive(false);

        // === Tutorial (thin bar below HUD) ===
        // ★ 分隔线移到宿主栏上方 (原在栏下方, 用户反馈"辐射蟑螂下面这条线很奇怪") + 降低存在感
        var hudSep = new GameObject("HudSep", typeof(RectTransform), typeof(Image));
        hudSep.transform.SetParent(rt, false);
        var hudSepRT = hudSep.GetComponent<RectTransform>();
        hudSepRT.anchorMin = new Vector2(0.03f, 0.9105f); hudSepRT.anchorMax = new Vector2(0.97f, 0.9115f);
        hudSepRT.offsetMin = Vector2.zero; hudSepRT.offsetMax = Vector2.zero;
        hudSep.GetComponent<Image>().color = new Color(0f, 1f, 0.816f, 0.15f);

        // === Tutorial notification bar (compact, top area) ===
        _eTutGo = new GameObject("Tut", typeof(RectTransform), typeof(Image), typeof(Outline));
        _eTutGo.transform.SetParent(_root, false);
        _eTutGo.GetComponent<Image>().color = ParasiteTowerColorScheme.NearBlack;
        _eTutGo.GetComponent<Image>().raycastTarget = false;
        var tutOL = _eTutGo.GetComponent<Outline>();
        tutOL.effectColor = new Color(0f, 1f, 0.816f, 0.22f);
        tutOL.effectDistance = new Vector2(0.5f, -0.5f);
        var tutRT = _eTutGo.GetComponent<RectTransform>();
        tutRT.anchorMin = new Vector2(0.04f, 0.92f);
        tutRT.anchorMax = new Vector2(0.96f, 0.98f);

        _eTutTitle = TxtAnchored(tutRT, "", 14, new Color(0f, 1f, 0.816f), new Vector2(0, 0.52f), new Vector2(0.72f, 1), 10, 0);
        _eTutTitle.alignment = TextAnchor.MiddleLeft;
        _eTutTitle.fontStyle = FontStyle.Bold;
        _eTutTitle.raycastTarget = false;

        _eTutStep = TxtAnchored(tutRT, "", 9, new Color(0.5f, 0.5f, 0.55f), new Vector2(0.72f, 0.55f), new Vector2(1, 1), 0, 6);
        _eTutStep.alignment = TextAnchor.MiddleRight;
        _eTutStep.raycastTarget = false;

        _eTutTxt = TxtAnchored(tutRT, "", 11, new Color(0.82f, 0.82f, 0.82f), new Vector2(0, 0), new Vector2(0.78f, 0.52f), 10, 0);
        _eTutTxt.alignment = TextAnchor.MiddleLeft;
        _eTutTxt.raycastTarget = false;

        _eTutSkipBtn = new GameObject("Skip", typeof(RectTransform), typeof(Image), typeof(Button));
        _eTutSkipBtn.transform.SetParent(tutRT, false);
        var skipRT = _eTutSkipBtn.GetComponent<RectTransform>();
        skipRT.anchorMin = new Vector2(0.78f, 0.08f);
        skipRT.anchorMax = new Vector2(0.98f, 0.48f);
        skipRT.offsetMin = Vector2.zero; skipRT.offsetMax = Vector2.zero;
        _eTutSkipBtn.GetComponent<Image>().color = new Color(0f, 1f, 0.816f, 0.1f);
        var skipTxt = new GameObject("T", typeof(RectTransform), typeof(Text));
        skipTxt.transform.SetParent(_eTutSkipBtn.transform, false); Stretch(skipTxt);
        var st = skipTxt.GetComponent<Text>();
        st.font = F(); st.text = "知道了"; st.fontSize = 10;
        st.color = new Color(0f, 1f, 0.816f, 0.7f);
        st.alignment = TextAnchor.MiddleCenter; st.raycastTarget = false;
        _eTutSkipBtn.GetComponent<Button>().targetGraphic = _eTutSkipBtn.GetComponent<Image>();
        _eTutSkipBtn.GetComponent<Button>().onClick.AddListener(() => CompleteGameSystem.Instance?.DismissTutorial());

        // === Map grid (middle 60%) ===
        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(Image));
        var mapImgComp = mapGo.GetComponent<Image>();
        mapImgComp.color = new Color(1, 1, 1, 0);
        mapImgComp.raycastTarget = false;
        mapGo.transform.SetParent(rt, false);
        var mapRT = mapGo.GetComponent<RectTransform>();
        mapRT.anchorMin = new Vector2(0, 0.27f);
        mapRT.anchorMax = new Vector2(1, 0.88f);
        mapRT.offsetMin = new Vector2(0, 0);
        mapRT.offsetMax = new Vector2(0, 0);

        // —— 地图容器装饰外框（整体感, 把 169 格子包成一幅地图）——
        {
            var mapFrame = new GameObject("MapFrame", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
            mapFrame.transform.SetParent(mapGo.transform, false);
            Stretch(mapFrame);
            var mfImg = mapFrame.GetComponent<Image>();
            mfImg.color = ParasiteTowerColorScheme.NearBlack;  // 半透明深蓝底纹, 透出 shader 主背景
            var mfOl = mapFrame.GetComponent<Outline>();
            mfOl.effectColor = ParasiteTowerColorScheme.SlateMid;
            mfOl.effectDistance = new Vector2(2, 2);
            var mfGlow = mapFrame.AddComponent<Outline>();
            mfGlow.effectColor = ParasiteTowerColorScheme.GlowBorder;
            mfGlow.effectDistance = new Vector2(3, 3);
            var mfShadow = mapFrame.GetComponent<Shadow>();
            mfShadow.effectColor = new Color(0, 0, 0, 0.4f);
            mfShadow.effectDistance = new Vector2(4, -4);
        }

        // —— 楼层主题 sprite 预生成一次 (避免每帧 Texture2D 重建) ——
        int preFloor = GameManager.Instance != null ? GameManager.Instance.CurrentFloor : 1;
        var theme = ShaderMaterialManager.GetFloorTheme(preFloor);
        Sprite floorCellSpr = CreateFloorCellSprite(theme.FloorTint, theme.Accent);
        Sprite wallCellSpr  = CreateWallCellSprite(theme.WallTint, theme.Accent);
        Sprite fogCellSpr   = CreateFogCellSprite();
        _eFloorCellSprite   = floorCellSpr;
        _eWallCellSprite    = wallCellSpr;
        _eFogCellSprite     = fogCellSpr;

        int gridCount = 13;
        float cellGap = 0f;  // ★ 补丁: 取消缝隙 → 169 格子拼成一整块
        float cellW = (1f - cellGap * (gridCount - 1)) / gridCount;
        for (int yy = 0; yy < 13; yy++)
        {
            for (int xx = 0; xx < 13; xx++)
            {
                int dataY = 12 - yy;
                int dataX = xx;
                
                var cell = new GameObject($"C{dataX}_{dataY}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Shadow));
                cell.transform.SetParent(mapGo.transform, false);
                var cellRT = cell.GetComponent<RectTransform>();

                float xMin = (float)xx / gridCount + cellGap;
                float xMax = xMin + cellW;
                float yMax = 1f - (float)(12 - yy) / gridCount - cellGap;
                float yMin = yMax - cellW;
                cellRT.anchorMin = new Vector2(xMin, yMin);
                cellRT.anchorMax = new Vector2(xMax, yMax);
                cellRT.offsetMin = Vector2.zero;
                cellRT.offsetMax = Vector2.zero;
                cellRT.pivot = new Vector2(0.5f, 0.5f);

                var cellImg = cell.GetComponent<Image>();
                cellImg.sprite = floorCellSpr;  // 初始地板 sprite (带纹理+边框+暗角)
                _mapImg[dataY, dataX] = cellImg;
                _mapImg[dataY, dataX].color = Color.white;  // sprite 自带颜色
                _mapImg[dataY, dataX].raycastTarget = false;
                _mapCellOutline[dataY, dataX] = cell.GetComponent<Outline>();
                _mapCellOutline[dataY, dataX].effectColor = new Color(0, 0, 0, 0);
                _mapCellOutline[dataY, dataX].effectDistance = new Vector2(0, 0);
                _mapCellShadow[dataY, dataX] = cell.GetComponent<Shadow>();
                _mapCellShadow[dataY, dataX].enabled = false;
                _mapCellShadow[dataY, dataX].effectDistance = new Vector2(1, -1);
                _mapCellShadow[dataY, dataX].effectColor = new Color(0.03f, 0.02f, 0.10f, 0.7f);

                // Cell Highlight Outline: 墙壁专用右上高光 (立体)
                var hlOutline = cell.AddComponent<Outline>();
                hlOutline.effectColor = new Color(1f, 1f, 1f, 0);
                hlOutline.effectDistance = new Vector2(-0.5f, 0.5f);
                hlOutline.enabled = false;
                _mapCellHighlight[dataY, dataX] = hlOutline;

                // Pattern: 地板/墙壁 生物膜纹理层 (Perlin noise, alpha 0.18)
                var patGo = new GameObject("Pat", typeof(RectTransform), typeof(Image));
                patGo.transform.SetParent(cell.transform, false);
                var patRT = patGo.GetComponent<RectTransform>();
                patRT.anchorMin = Vector2.zero;
                patRT.anchorMax = Vector2.one;
                patRT.offsetMin = Vector2.zero;
                patRT.offsetMax = Vector2.zero;
                var patImg = patGo.GetComponent<Image>();
                patImg.color = new Color(1, 1, 1, 0);
                patImg.raycastTarget = false;
                _mapPattern[dataY, dataX] = patImg;

                // Icon Glow Ring: scale 1.18x, alpha 0.22 的同色图标 → 悬浮光晕
                // 紧凑尺寸: anchor -0.08 → 1.08, 避免溢出到邻格造成十字交叉
                var glowGo = new GameObject("Glow", typeof(RectTransform), typeof(Image));
                glowGo.transform.SetParent(cell.transform, false);
                var glowRT = glowGo.GetComponent<RectTransform>();
                glowRT.anchorMin = new Vector2(-0.08f, -0.08f);
                glowRT.anchorMax = new Vector2(1.08f, 1.08f);
                glowRT.offsetMin = Vector2.zero;
                glowRT.offsetMax = Vector2.zero;
                glowRT.pivot = new Vector2(0.5f, 0.5f);
                glowGo.SetActive(false);
                var glowImg = glowGo.GetComponent<Image>();
                glowImg.color = new Color(1, 1, 1, 0);
                glowImg.preserveAspect = true;
                glowImg.raycastTarget = false;
                _mapGlow[dataY, dataX] = glowImg;
                
                // Icon: 填满格子 + Outline发光边框 (唯一区分手段)
                var ico = new GameObject("I", typeof(RectTransform), typeof(Image), typeof(Outline));
                ico.transform.SetParent(cell.transform, false);
                var icoRT = ico.GetComponent<RectTransform>();
                icoRT.anchorMin = Vector2.zero;
                icoRT.anchorMax = Vector2.one;
                icoRT.offsetMin = Vector2.zero;
                icoRT.offsetMax = Vector2.zero;
                icoRT.pivot = new Vector2(0.5f, 0.5f);
                var icoImg = ico.GetComponent<Image>();
                icoImg.color = new Color(1, 1, 1, 0);
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
                _mapIcon[dataY, dataX] = icoImg;
                var icoOutline = ico.GetComponent<Outline>();
                icoOutline.effectColor = new Color(0f, 1f, 0.85f, 0f);
                icoOutline.effectDistance = new Vector2(1, 1);
                _mapOutline[dataY, dataX] = icoOutline;
                
                // Badge: 右上角标记
                var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
                badgeGo.transform.SetParent(cell.transform, false);
                var badgeRT = badgeGo.GetComponent<RectTransform>();
                badgeRT.anchorMin = new Vector2(0.55f, 0.55f);
                badgeRT.anchorMax = new Vector2(1f, 1f);
                badgeRT.offsetMin = Vector2.zero;
                badgeRT.offsetMax = Vector2.zero;
                badgeRT.pivot = new Vector2(1f, 1f);
                badgeGo.SetActive(false);
                var badgeImg = badgeGo.GetComponent<Image>();
                badgeImg.preserveAspect = true;
                badgeImg.color = Color.white;
                badgeImg.raycastTarget = false;
                _mapBadge[dataY, dataX] = badgeImg;

                // Fog overlay: darkens undiscovered cells
                var fogGo = new GameObject("Fog", typeof(RectTransform), typeof(Image));
                fogGo.transform.SetParent(cell.transform, false);
                var fogRT = fogGo.GetComponent<RectTransform>();
                fogRT.anchorMin = Vector2.zero;
                fogRT.anchorMax = Vector2.one;
                fogRT.offsetMin = Vector2.zero;
                fogRT.offsetMax = Vector2.zero;
                var fogImg = fogGo.GetComponent<Image>();
                fogImg.color = new Color(0.02f, 0.01f, 0.04f, 0.94f);
                fogImg.raycastTarget = false;
                _mapFog[dataY, dataX] = fogImg;

                // Player Halo: 玩家专属呼吸环 + 四角刻度 + 朝向箭头 (默认隐藏)
                var haloGo = new GameObject("PlayerHalo", typeof(RectTransform), typeof(Image));
                haloGo.transform.SetParent(cell.transform, false);
                haloGo.SetActive(false);
                var haloRT = haloGo.GetComponent<RectTransform>();
                haloRT.anchorMin = new Vector2(0.5f, 0.5f);
                haloRT.anchorMax = new Vector2(0.5f, 0.5f);
                haloRT.pivot = new Vector2(0.5f, 0.5f);
                haloRT.sizeDelta = new Vector2(0, 0);
                var haloImg = haloGo.GetComponent<Image>();
                haloImg.color = new Color(0.10f, 0.78f, 0.62f, 0.15f);
                haloImg.raycastTarget = false;
                _mapPlayerHalo[dataY, dataX] = haloImg;
            }
        }

        // === Message area (5%) ===
        var msgBgGo = new GameObject("MsgBg", typeof(RectTransform), typeof(Image));
        msgBgGo.transform.SetParent(rt, false);
        var msgBgRT = msgBgGo.GetComponent<RectTransform>();
        msgBgRT.anchorMin = new Vector2(0, 0.22f); msgBgRT.anchorMax = new Vector2(1, 0.27f);
        msgBgRT.offsetMin = Vector2.zero; msgBgRT.offsetMax = Vector2.zero;
        msgBgGo.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 1f);  // ★ 全实色深底, 遮住亮斑块
        msgBgGo.GetComponent<Image>().raycastTarget = false;

        _eMsg = TxtAnchored(rt, "", 12, new Color(0.6f,0.85f,0.6f), new Vector2(0,0.22f), new Vector2(0.7f,0.27f), 8, 0);
        _eMsg.alignment = TextAnchor.MiddleLeft;
        _eMsg.supportRichText = true;

        // === Action area (15%) ===
        // ★ 锚点 0.06-0.21 → 0.04-0.22: 上顶住日志条、下顶住形态槽,
        //   消除 0.04-0.06 与 0.21-0.22 两条露出 Shader 亮斑的缝隙
        var actGo = new GameObject("Actions", typeof(RectTransform), typeof(Image));
        actGo.transform.SetParent(rt, false);
        actGo.GetComponent<Image>().color = ParasiteTowerColorScheme.NearBlack;
        var actRT = actGo.GetComponent<RectTransform>();
        actRT.anchorMin = new Vector2(0, 0.04f);
        actRT.anchorMax = new Vector2(1, 0.22f);
        actRT.offsetMin = Vector2.zero;
        actRT.offsetMax = Vector2.zero;

        // === Status bar (4%) ===
        // ★ 移到 Actions 之后创建 — 之前排在 Actions 前面被其实色底盖住 (uGUI 后创建者在上),
        //   状态/碎片/Evo 文字基本看不见
        _eProg = TxtAnchored(rt, "", 12, Bright, new Vector2(0,0.18f), new Vector2(0.5f,0.22f), 8, 0);
        _eProg.alignment = TextAnchor.MiddleLeft;

        _eFragments = TxtAnchored(rt, "碎片×0", 12, Cyan, new Vector2(0.5f,0.18f), new Vector2(0.75f,0.22f), 0, 0);
        _eFragments.alignment = TextAnchor.MiddleCenter;

        _eEvoLvl = TxtAnchored(rt, "Evo Lv0", 12, Gold, new Vector2(0.75f,0.18f), new Vector2(1,0.22f), 0, 0);
        _eEvoLvl.alignment = TextAnchor.MiddleRight;

        // === Form slots bar (4%) - at very bottom ===
        // ★ 加实色深底, 遮住最底边的亮斑块
        var eFormRow = new GameObject("EForms", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
        eFormRow.transform.SetParent(rt, false);
        eFormRow.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 1f);
        eFormRow.GetComponent<Image>().raycastTarget = false;
        var eFormRT = eFormRow.GetComponent<RectTransform>();
        eFormRT.anchorMin = new Vector2(0, 0);
        eFormRT.anchorMax = new Vector2(1, 0.04f);
        eFormRT.offsetMin = new Vector2(8, 0);
        eFormRT.offsetMax = new Vector2(-8, 0);
        var eFormHL = eFormRow.GetComponent<HorizontalLayoutGroup>();
        eFormHL.spacing = 4;
        eFormHL.childAlignment = TextAnchor.MiddleCenter;
        // ★ 关掉 forceExpand — 之前只有 1 个形态时会被拉满整行变成"整条绿",
        // 改成固定 60×32 小格子居中, 和战斗页形态栏统一视觉
        eFormHL.childForceExpandWidth = false;
        eFormHL.childForceExpandHeight = false;
        _eFormRow = eFormRow.transform;

        // D-pad wheel (left side) — 基于锚点的相对位置,适配不同分辨率
        var dpadGo = new GameObject("DPad", typeof(RectTransform), typeof(Image), typeof(DPadWheel));
        dpadGo.transform.SetParent(actRT, false);
        var dpadRT = dpadGo.GetComponent<RectTransform>();
        dpadRT.anchorMin = new Vector2(0f, 0.5f);
        dpadRT.anchorMax = new Vector2(0f, 0.5f);
        dpadRT.pivot = new Vector2(0.5f, 0.5f);
        dpadRT.anchoredPosition = new Vector2(80f, -19f);   // ★ 居中于 ATK文字行(173) 与 形态槽(38) 之间的空带: 直径130 上下各留 2px 安全边
        var dpad = dpadGo.GetComponent<DPadWheel>();
        dpad.Setup(actRT, dpadRT.anchoredPosition, 130);
        dpad.onDirection = dir => CompleteGameSystem.Instance?.Move(dir);

        // Right side: 3 quick-access icon buttons (icon + label) + 菜单按钮居中
        float qbSize = 46f;   // ★ 整排缩小: 菜单/进化/存档/技能统一 46 (菜单 52) — 之前 56 视觉过重
        float qbY = 35f;

        Button MakeIconBtn(Transform par, string ico, string lbl, Color acc, Vector2 pos, Action act)
        {
            var go = new GameObject($"QB_{lbl}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(par, false);
            var goRT = go.GetComponent<RectTransform>();
            goRT.anchoredPosition = pos;
            goRT.sizeDelta = new Vector2(qbSize, qbSize);
            Color bg = Color.Lerp(new Color(0.08f, 0.06f, 0.14f), acc, 0.12f);
            bg.a = 0.92f;
            go.GetComponent<Image>().color = bg;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(acc.r, acc.g, acc.b, 0.3f);
            ol.effectDistance = new Vector2(1, 1);
            var it = TxtAnchored(goRT, ico, 22, acc, new Vector2(0, 0.28f), new Vector2(1, 1), 0, 0);
            it.alignment = TextAnchor.MiddleCenter;
            it.fontStyle = FontStyle.Bold;
            it.raycastTarget = false;
            var lt = TxtAnchored(goRT, lbl, 10, new Color(acc.r, acc.g, acc.b, 0.6f),
                new Vector2(0, 0), new Vector2(1, 0.30f), 0, 0);
            lt.alignment = TextAnchor.MiddleCenter;
            lt.raycastTarget = false;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            var cols = btn.colors;
            cols.normalColor = bg;
            cols.highlightedColor = Color.Lerp(bg, Color.white, 0.15f);
            cols.pressedColor = Color.Lerp(bg, Color.black, 0.25f);
            btn.colors = cols;
            btn.onClick.AddListener(() => act?.Invoke());
            go.AddComponent<ButtonPressFeedback>();
            return btn;
        }

        _eEvoBtn = MakeIconBtn(actGo.transform, "★", "进化", Cyan, new Vector2(60f, qbY), () => ShowEvolutionPanel()).gameObject;
        _hudMenuRedDot = new GameObject("EvoRedDot", typeof(RectTransform));
        _hudMenuRedDot.transform.SetParent(_eEvoBtn.transform, false);
        var mrdRT = _hudMenuRedDot.GetComponent<RectTransform>();
        mrdRT.anchorMin = new Vector2(1, 1); mrdRT.anchorMax = new Vector2(1, 1);
        mrdRT.pivot = new Vector2(0.5f, 0.5f);
        mrdRT.anchoredPosition = new Vector2(-6, -6);
        mrdRT.sizeDelta = new Vector2(12, 12);
        var mrdDot = TxtGo(_hudMenuRedDot.transform, "●", 12, LightRed);
        mrdDot.alignment = TextAnchor.MiddleCenter;
        Stretch(mrdDot.gameObject);
        _hudMenuRedDot.SetActive(false);

        _eSaveBtn = MakeIconBtn(actGo.transform, "◆", "存档", new Color(0.5f, 0.75f, 0.55f),
            new Vector2(122f, qbY), () => DoSaveGame()).gameObject;
        // ★ "辐" → "✦" — 之前用污染技能名首字当图标 (用户反馈"辐很奇怪"); ✦ 与 ★进化/◆存档 同族几何符号
        _eSkillBtn = MakeIconBtn(actGo.transform, "✦", "技能", new Color(0.75f, 0.5f, 0.3f),
            new Vector2(184f, qbY), () => ShowPollutionSkillPanel()).gameObject;
        // ★ 菜单按钮 — 屏幕正中央 + 立体凸起 + 常驻搏动特效 (底部视觉锚点, 全场最突出)
        //   凸起三层: 暗色底座(露出厚度) → 主按钮(Shadow 投影) → 顶部受光高光线
        var menuBaseGo = new GameObject("QB_菜单底座", typeof(RectTransform), typeof(Image));
        menuBaseGo.transform.SetParent(actGo.transform, false);
        var menuBaseRT = menuBaseGo.GetComponent<RectTransform>();
        menuBaseRT.anchoredPosition = new Vector2(0f, qbY - 3f);   // 比按钮低 3px — 底部露出厚度
        menuBaseRT.sizeDelta = new Vector2(qbSize + 14, qbSize + 14);
        menuBaseRT.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.10f, 0.92f);   // 中性深底 (随按钮低调化, 不再偏绿)
        menuBaseRT.GetComponent<Image>().raycastTarget = false;

        var menuGo = new GameObject("QB_菜单", typeof(RectTransform), typeof(Image), typeof(Button));
        menuGo.transform.SetParent(actGo.transform, false);
        var menuRT = menuGo.GetComponent<RectTransform>();
        menuRT.anchoredPosition = new Vector2(0f, qbY);  // anchor 默认 (0.5,0.5) → x=0 即屏幕水平正中
        menuRT.sizeDelta = new Vector2(qbSize + 6, qbSize + 6);  // 比其他按钮大一圈
        _menuBtnImg = menuGo.GetComponent<Image>();
        _menuBtnImg.color = MenuBtnBase;
        var menuShadow = menuGo.AddComponent<Shadow>();  // 右下投影 — 浮起感 (Shadow 开销低于 Outline)
        menuShadow.effectColor = new Color(0, 0, 0, 0.45f);
        menuShadow.effectDistance = new Vector2(2, -2);
        var menuIco = TxtAnchored(menuRT, "≡", 23, Color.white, new Vector2(0, 0.28f), new Vector2(1, 1), 0, 0);
        menuIco.alignment = TextAnchor.MiddleCenter;
        menuIco.fontStyle = FontStyle.Bold;
        menuIco.raycastTarget = false;
        var menuLbl = TxtAnchored(menuRT, "菜单", 11, new Color(1, 1, 1, 0.85f), new Vector2(0, 0), new Vector2(1, 0.30f), 0, 0);
        menuLbl.alignment = TextAnchor.MiddleCenter;
        menuLbl.raycastTarget = false;
        // 顶部受光高光线 — 立体感的关键一笔
        var menuHiGo = new GameObject("TopLight", typeof(RectTransform), typeof(Image));
        menuHiGo.transform.SetParent(menuGo.transform, false);
        var menuHiRT = menuHiGo.GetComponent<RectTransform>();
        menuHiRT.anchorMin = new Vector2(0.10f, 0.87f);
        menuHiRT.anchorMax = new Vector2(0.90f, 0.915f);
        menuHiRT.offsetMin = Vector2.zero; menuHiRT.offsetMax = Vector2.zero;
        menuHiGo.GetComponent<Image>().color = new Color(1, 1, 1, 0.18f);
        menuHiGo.GetComponent<Image>().raycastTarget = false;
        var menuBtn = menuGo.GetComponent<Button>();
        menuBtn.targetGraphic = _menuBtnImg;
        menuBtn.transition = Selectable.Transition.None;  // 颜色由搏动协程驱动, 关掉 ColorTint 防覆盖
        menuBtn.onClick.AddListener(() => ShowMenuPanel());
        menuGo.AddComponent<ButtonPressFeedback>();
        _eMenuBtn = menuGo;
        // ★ 菜单按钮常驻搏动已移除 (用户反馈"菜单还是有呼吸效果") — 静态立体按钮,
        //   按压反馈交给 ButtonPressFeedback, 不再无限呼吸

        // ★ 刚进入游戏: 只留"菜单"按钮 (方便不想玩的退出)
        //   进化/存档/技能 需要附身成功后才解锁显示
        _eEvoBtn.SetActive(false);
        _eSaveBtn.SetActive(false);
        _eSkillBtn.SetActive(false);


        // Mini-map (top right of map area)
        BuildMiniMap(rt);

        // 启动探索界面光效脉冲协程 (常驻, 动态开关)
        _eFxPulseCoroutine = StartCoroutine(PulseExploreMapFX());
    }

    // ========== 菜单按钮搏动特效 ==========
    // ★ 低调化: 深石板蓝底 (与 NearBlack 动作区融为一体), 呼吸幅度减小 — 用户反馈鲜绿太抢眼
    static readonly Color MenuBtnBase = new Color(0.10f, 0.14f, 0.19f, 0.95f);   // 深石板蓝底
    static readonly Color MenuBtnHi = new Color(0.13f, 0.20f, 0.26f, 0.95f);     // 呼吸峰值 (轻微提亮)
    Image _menuBtnImg;
    Coroutine _menuBtnPulseCo;

    /// <summary>菜单按钮常驻搏动: scale 1.0↔1.07 + 底色呼吸 (1.4s 周期, 单 GO 每帧开销可忽略)</summary>
    IEnumerator PulseMenuBtnCo()
    {
        var rt = _eMenuBtn.GetComponent<RectTransform>();
        float t = 0;
        while (true)
        {
            if (_eMenuBtn != null && _eMenuBtn.activeInHierarchy && _menuBtnImg != null)
            {
                t += Time.unscaledDeltaTime;
                float k = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f / 1.4f);
                rt.localScale = Vector3.one * (1f + 0.035f * k);
                _menuBtnImg.color = Color.Lerp(MenuBtnBase, MenuBtnHi, k);
            }
            yield return null;
        }
    }

    // ========== CELL SPRITE GENERATORS (procedural 美术) ==========

    // 地板格子 sprite: 主题 FloorTint 为底色 + 四角暗角 + accent 青 1px 细边框 + 微妙噪点
    Sprite CreateFloorCellSprite(Color floorTint, Color accentTeal)
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];

        // 暗角强度 (角落更暗, 中心最亮)
        float vignetteStrength = 0.38f;
        // 噪点 hash seed (每次 sprite 生成略有不同, 但同一 sprite 内部固定)
        float noiseSeed = (floorTint.r * 31f + floorTint.g * 17f + floorTint.b * 13f) % 1000f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - size * 0.5f;
                float dy = y - size * 0.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float maxDist = Mathf.Sqrt(2f) * size * 0.5f;
                float vignette = 1f - (dist / maxDist) * vignetteStrength;

                // 基底色 × 暗角
                float rr = floorTint.r * vignette;
                float gg = floorTint.g * vignette;
                float bb = floorTint.b * vignette;

                // 边框 (最外 1px) — ★ 补丁: 去掉格子内部边框, 由整体 MapFrame 外框负责边界感
                // 保留最边缘 0.5px 极弱暗化, 避免完全无缝时相邻地板有颜色断层
                bool isEdge = (x == 0 || y == 0 || x == size - 1 || y == size - 1);
                if (isEdge)
                {
                    float edgeDarken = 0.06f;  // 极弱, 只在 theme 差异大时防止断层
                    rr = Mathf.Lerp(rr, 0f, edgeDarken);
                    gg = Mathf.Lerp(gg, 0f, edgeDarken);
                    bb = Mathf.Lerp(bb, 0f, edgeDarken);
                }

                // 微妙噪点 (hash-based, 避免 per-pixel random 开销)
                float h = Mathf.Sin((x + noiseSeed) * 12.9898f + (y + noiseSeed) * 78.233f) * 43758.5453f;
                h = h - Mathf.Floor(h);  // 0~1
                float noise = (h - 0.5f) * 0.04f;  // ±0.02 轻微亮度抖动
                rr = Mathf.Clamp01(rr + noise);
                gg = Mathf.Clamp01(gg + noise);
                bb = Mathf.Clamp01(bb + noise);

                pixels[y * size + x] = new Color(rr, gg, bb, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // 墙壁格子 sprite: 主题 WallTint 深色 + 顶部高光带 + 右下阴影带 + 立体凹凸感
    Sprite CreateWallCellSprite(Color wallTint, Color accentTeal)
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];

        float noiseSeed = (wallTint.r * 23f + wallTint.g * 29f + wallTint.b * 7f) % 1000f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 基底
                float rr = wallTint.r;
                float gg = wallTint.g;
                float bb = wallTint.b;

                // 顶部 2px 高光带 (模拟从左上受光)
                if (y >= size - 2)
                {
                    float t = (y - (size - 2f)) / 2f;  // 0 顶端 -> 1 底端
                    float hi = 1f + 0.45f * (1f - t);   // 顶端最亮, 向下渐变到 1
                    rr = Mathf.Clamp01(rr * hi + accentTeal.r * 0.08f * (1f - t));
                    gg = Mathf.Clamp01(gg * hi + accentTeal.g * 0.08f * (1f - t));
                    bb = Mathf.Clamp01(bb * hi + accentTeal.b * 0.08f * (1f - t));
                }

                // 右下 2px 阴影带
                if (x >= size - 2 || y <= 1)
                {
                    float sx = x >= size - 2 ? Mathf.Min(1f, (x - (size - 2f)) / 2f) : 0f;
                    float sy = y <= 1 ? Mathf.Min(1f, (2f - y) / 2f) : 0f;
                    float shadow = 1f - 0.45f * Mathf.Max(sx, sy);
                    rr *= shadow;
                    gg *= shadow;
                    bb *= shadow;
                }

                // 左侧 1px 受光 (轻微)
                if (x <= 1)
                {
                    float t = Mathf.Min(1f, (2f - x) / 2f);
                    float hi = 1f + 0.12f * t;
                    rr *= hi; gg *= hi; bb *= hi;
                }

                // 噪点 (比地板稍强, 表现岩石/生物组织质感)
                float h = Mathf.Sin((x + noiseSeed) * 12.9898f + (y + noiseSeed) * 78.233f) * 43758.5453f;
                h = h - Mathf.Floor(h);
                float noise = (h - 0.5f) * 0.06f;
                rr = Mathf.Clamp01(rr + noise);
                gg = Mathf.Clamp01(gg + noise);
                bb = Mathf.Clamp01(bb + noise);

                pixels[y * size + x] = new Color(rr, gg, bb, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // 迷雾格子 sprite: 半透明深蓝黑, 边缘 soft 过渡 (alpha 中心 0.94 -> 边缘 0.90)
    Sprite CreateFogCellSprite()
    {
        int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];

        float baseR = 0.02f;
        float baseG = 0.015f;
        float baseB = 0.04f;
        float centerAlpha = 0.94f;
        float edgeAlpha = 0.90f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - size * 0.5f;
                float dy = y - size * 0.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float maxDist = Mathf.Sqrt(2f) * size * 0.5f;
                float t = dist / maxDist;  // 0 中心 -> 1 四角
                float alpha = Mathf.Lerp(centerAlpha, edgeAlpha, t * t);  // 二次方, 中心更均匀

                pixels[y * size + x] = new Color(baseR, baseG, baseB, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

}
