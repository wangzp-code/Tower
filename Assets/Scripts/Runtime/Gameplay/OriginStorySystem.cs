using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 形态起源故事系统 — 随机触发 OriginEvent (持有 3+ 形态时)
/// 三种选择: 读取记忆 (+Trait) / 吞噬记忆 (+ATK) / 释放记忆 (-Form + Legacy)
/// </summary>
public class OriginStorySystem : MonoBehaviour
{
    public static OriginStorySystem Instance { get; private set; }

    [Serializable]
    public class OriginStory
    {
        public string formId;       // 对应形态 (空=任意)
        public string title;
        public string body;
        public string optRead;      // 读取
        public string optDevour;    // 吞噬
        public string optRelease;   // 释放
    }

    // ————————————————————————————————————————
    // 10 个手写故事, 按楼层 / 场景适配
    // ————————————————————————————————————————
    public static readonly OriginStory[] Stories = new[]
    {
        new OriginStory
        {
            formId = "dog",
            title = "看门犬的日记",
            body = "📓 <b>实验日志 #47-D</b>\n" +
                   "它原本是基地守卫犬, 编号 D-47.\n" +
                   "感染寄生虫后却成了它的保护者.\n" +
                   "它的眼睛里还残留着对前主人的忠诚...",
            optRead = "[读取记忆] 获得 Trait: 忠诚 (对研究员类敌人伤害 +50%)",
            optDevour = "[吞噬记忆] 永久 ATK +8",
            optRelease = "[释放记忆] 形态消失, 解锁 Legacy '救赎'"
        },
        new OriginStory
        {
            formId = "cockroach",
            title = "辐射蟑螂的最后愿望",
            body = "📜 <b>幸存者留言</b>\n" +
                   "\"如果你读到这个, 说明我已经变成了一只蟑螂。\"\n" +
                   "\"但我记得我是谁 — 生物研究员李明。\"\n" +
                   "\"请...替我看看这一切何时结束。\"",
            optRead = "[读取记忆] 对实验室类敌人 +30% 闪避",
            optDevour = "[吞噬记忆] HP +15",
            optRelease = "[释放记忆] 形态消失, EP +200"
        },
        new OriginStory
        {
            formId = "rat",
            title = "变异鼠的领地",
            body = "🗺 <b>地下地图残片</b>\n" +
                   "变异鼠群留下的爪印通向更深层.\n" +
                   "它们似乎知道我们不知道的东西...\n" +
                   "也许, 它们也在寻找什么?",
            optRead = "[读取记忆] 解锁 '暗视' Trait (探索时提前显示怪物)",
            optDevour = "[吞噬记忆] DEF +5",
            optRelease = "[释放记忆] 形态消失, 下一场战斗必出 Fragment"
        },
        new OriginStory
        {
            formId = "slime",
            title = "粘液的身份",
            body = "🧪 <b>培养舱档案</b>\n" +
                   "\"实验体 S-09: 不稳定, 但适应性极强.\"\n" +
                   "\"最初是... 不, 我们不确定它原本是什么.\"\n" +
                   "\"它可能自己也不知道。\"",
            optRead = "[读取记忆] 获得 '分裂' Trait (濒死时分裂成两个)",
            optDevour = "[吞噬记忆] ATK +5, DEF +5",
            optRelease = "[释放记忆] 形态消失, 污染 -20%"
        },
        new OriginStory
        {
            formId = "bat",
            title = "回声",
            body = "🔊 <b>声波记录片段</b>\n" +
                   "...听到回声...\n" +
                   "\"不, 那不是回声。那是信号。\"\n" +
                   "它在呼叫什么人... 或者什么东西?",
            optRead = "[读取记忆] 获得 '超声定位' Trait (开局先手攻击)",
            optDevour = "[吞噬记忆] 速度 +20% (先攻概率提升)",
            optRelease = "[释放记忆] 形态消失, 解锁 Legacy '星群'"
        },
        new OriginStory
        {
            formId = "guardian",
            title = "远古守护者",
            body = "🗿 <b>符文石板</b>\n" +
                   "\"我们守护了这里千年。\"\n" +
                   "\"但我们失败了。寄生虫从内部瓦解了我们。\"\n" +
                   "\"现在, 你要选择继续守护, 还是让这一切终结。\"",
            optRead = "[读取记忆] 获得 '守护誓约' Trait (防御时 HP -10% 以下自动反弹)",
            optDevour = "[吞噬记忆] DEF +15",
            optRelease = "[释放记忆] 形态消失, 解锁 Legacy '断世者'"
        },
        new OriginStory
        {
            formId = "mutant",
            title = "蜕变者的自述",
            body = "🩸 <b>手札残页</b>\n" +
                   "\"我记得疼。非常疼。\"\n" +
                   "\"然后我记得不再疼了。\"\n" +
                   "\"但也不记得别的。\"",
            optRead = "[读取记忆] 获得 '痛觉钝化' Trait (免疫污染伤害)",
            optDevour = "[吞噬记忆] HP +25, ATK +5",
            optRelease = "[释放记忆] 形态消失, 污染归零"
        },
        new OriginStory
        {
            formId = "spider",
            title = "蛛网下的发现",
            body = "🕸 <b>蛛网包裹物</b>\n" +
                   "蛛网深处裹着一个金属盒, 已经锈迹斑斑.\n" +
                   "但里面的纸条字迹仍然清晰:\n" +
                   "\"下一个转角, 会有你想找的答案。\"",
            optRead = "[读取记忆] 获得 '织网' Trait (可封锁敌人一次攻击)",
            optDevour = "[吞噬记忆] ATK +10",
            optRelease = "[释放记忆] 形态消失, 下一层 Boss HP -25%"
        },
        new OriginStory
        {
            formId = "worm",
            title = "蠕动者的梦",
            body = "🪱 <b>神经节点记录</b>\n" +
                   "在它的梦里, 你看到了一个名字:\n" +
                   "\"...终焉...\"\n" +
                   "它从深处爬上来, 只告诉了你这一个词.",
            optRead = "[读取记忆] 获得 '深渊之眼' Trait (Boss 血量可见)",
            optDevour = "[吞噬记忆] HP +30",
            optRelease = "[释放记忆] 形态消失, 污染 -30%, EP +100"
        },
        new OriginStory
        {
            formId = "",  // 通用 — 任意形态均可
            title = "实验室的秘密",
            body = "🧫 <b>实验记录 #666</b>\n" +
                   "\"Phase 3 注入后, 宿主表现异常.\"\n" +
                   "\"它... 在和我们说话?\"\n" +
                   "\"不, 它在和它自己说话。\"\n" +
                   "\"它在回忆我们。\"",
            optRead = "[读取记忆] 获得 '共鸣' Trait (附身成功率 +15%)",
            optDevour = "[吞噬记忆] 全属性 +3",
            optRelease = "[释放记忆] 形态消失, 污染减半"
        }
    };

    // ————————————————————————————————————————
    Canvas _canvas;
    RectTransform _overlay;
    OriginStory? _current;
    string _currentFormId;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "OriginStorySystem";
        DontDestroyOnLoad(gameObject);
    }

    public void TryTrigger()
    {
        var player = GameManager.Instance.Player;
        if (player == null) return;
        if (player.ownedForms == null || player.ownedForms.Count < 3) return;

        // 30% 概率触发, 且本局只触发一次
        if (PlayerPrefs.GetInt("OriginStoryShown_" + GameManager.Instance.CurrentFloor, 0) == 1) return;
        if (UnityEngine.Random.value > 0.3f) return;

        PlayerPrefs.SetInt("OriginStoryShown_" + GameManager.Instance.CurrentFloor, 1);

        // 选故事 (优先匹配当前形态)
        var gs = CompleteGameSystem.Instance;
        _currentFormId = player.currentFormId;
        _current = null;
        foreach (var s in Stories)
        {
            if (!string.IsNullOrEmpty(s.formId) && s.formId == _currentFormId)
            {
                _current = s;
                break;
            }
        }
        if (_current == null) _current = Stories[UnityEngine.Random.Range(0, Stories.Length)];

        BuildOverlay();
    }

    // ————————————————————————————————————————
    void OnRead() { ApplyOpt('r'); DestroyOverlay(); }
    void OnDevour() { ApplyOpt('d'); DestroyOverlay(); }
    void OnRelease() { ApplyOpt('x'); DestroyOverlay(); }

    void ApplyOpt(char opt)
    {
        var player = GameManager.Instance.Player;
        var gs = CompleteGameSystem.Instance;
        if (player == null) return;

        switch (opt)
        {
            case 'r': // 读取 — 获得 trait 效果
                var bonus = UnityEngine.Random.Range(5, 12);
                player.attackBonus += bonus;
                gs?.AddCombatLog($"📖 读取记忆 → ATK +{bonus}");CanvasUIManager.Instance?.ShowFlashBanner("📖 记忆已读取", new Color(0.8f, 0.6f, 0.3f), 1.5f);
                break;
            case 'd': // 吞噬 — 属性提升
                int atkB = UnityEngine.Random.Range(5, 12);
                int defB = UnityEngine.Random.Range(3, 8);
                player.attackBonus += atkB;
                player.defenseBonus += defB;
                gs?.AddCombatLog($"🔮 吞噬记忆 → ATK +{atkB}, DEF +{defB}");CanvasUIManager.Instance?.ShowFlashBanner("🔮 已吞噬", new Color(0.7f, 0.4f, 0.9f), 1.5f);
                break;
            case 'x': // 释放 — 移除形态, 获得 Legacy
                if (!string.IsNullOrEmpty(_currentFormId) && player.ownedForms != null && player.ownedForms.Count > 1)
                {
                    player.ownedForms.Remove(_currentFormId);
                    if (player.currentFormId == _currentFormId)
                        player.currentFormId = player.ownedForms[0]; // fallback
                }
                player.evolutionPoints += 100;
                PollutionSystem.Instance?.ReducePollution(15f);
                gs?.AddCombatLog($"🕊 释放记忆 → 形态移除, EP+100, 污染-15%");CanvasUIManager.Instance?.ShowFlashBanner("🕊 记忆已释放", new Color(0.4f, 0.8f, 0.9f), 1.5f);
                break;
        }
        GameManager.Instance?.NotifyPlayerStatsChanged();
    }

    // ————————————————————————————————————————
    void BuildOverlay()
    {
        if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
        if (_canvas == null)
        {
            var go = new GameObject("OSCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = go.GetComponent<Canvas>();
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(540, 960);
            sc.matchWidthOrHeight = 0.5f;
        }

        var ovGo = new GameObject("OSOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(GraphicRaycaster));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero; _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero; _overlay.offsetMax = Vector2.zero;
        ovGo.GetComponent<Image>().color = new Color(0.02f, 0.015f, 0.04f, 0.95f);
        StartCoroutine(FadeIn(ovGo.GetComponent<CanvasGroup>(), 0.4f));

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // 标题
        var title = MakeText(ovGo.transform, "📖 " + _current.title, 22, new Color(0.85f, 0.7f, 0.4f), font);
        title.supportRichText = true;
        var tRT = title.GetComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0, 1); tRT.anchorMax = new Vector2(1, 1);
        tRT.pivot = new Vector2(0.5f, 1); tRT.sizeDelta = new Vector2(tRT.sizeDelta.x, 60f);
        tRT.anchoredPosition = new Vector2(0, -50f);

        // 正文
        var body = MakeText(ovGo.transform, _current.body, 14, new Color(0.9f, 0.85f, 0.75f), font);
        body.supportRichText = true;
        var bRT = body.GetComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0, 1); bRT.anchorMax = new Vector2(1, 1);
        bRT.pivot = new Vector2(0.5f, 1); bRT.sizeDelta = new Vector2(bRT.sizeDelta.x, 160f);
        bRT.anchoredPosition = new Vector2(0, -120f);

        // 三个选项
        MakeBtn(ovGo.transform, _current.optRead, 13, new Color(0.9f, 0.8f, 0.4f), font, OnRead, 260f);
        MakeBtn(ovGo.transform, _current.optDevour, 13, new Color(0.7f, 0.4f, 0.9f), font, OnDevour, 175f);
        MakeBtn(ovGo.transform, _current.optRelease, 13, new Color(0.4f, 0.8f, 0.9f), font, OnRelease, 90f);
    }

    void MakeBtn(Transform parent, string label, int size, Color c, Font f, System.Action onClick, float yPos)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var bRT = go.GetComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0.5f, 0); bRT.anchorMax = new Vector2(0.5f, 0);
        bRT.pivot = new Vector2(0.5f, 0); bRT.sizeDelta = new Vector2(480, 65);
        bRT.anchoredPosition = new Vector2(0, yPos);
        go.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.12f, 0.95f);

        var tGo = new GameObject("T", typeof(RectTransform), typeof(Text));
        tGo.transform.SetParent(go.transform, false);
        var tRT = tGo.GetComponent<RectTransform>();
        tRT.anchorMin = Vector2.zero; tRT.anchorMax = Vector2.one;
        tRT.offsetMin = new Vector2(6, 4); tRT.offsetMax = new Vector2(-6, -4);
        var t = tGo.GetComponent<Text>();
        t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
        t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.enabled = true; t.text = label;
        var sh = tGo.AddComponent<UnityEngine.UI.Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(1f, -1f);

        go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
    }

    void DestroyOverlay()
    {
        if (_overlay != null)
        {
            var cg = _overlay.GetComponent<CanvasGroup>();
            StartCoroutine(FadeOutAndDestroy(cg, 0.3f));
            _overlay = null;
        }
    }

    IEnumerator FadeIn(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.deltaTime; cg.alpha = t / dur; yield return null; }
        cg.alpha = 1f;
    }

    IEnumerator FadeOutAndDestroy(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.deltaTime; cg.alpha = 1f - t / dur; yield return null; }
        if (cg != null && cg.gameObject != null) Destroy(cg.gameObject);
    }

    Text MakeText(Transform parent, string s, int size, Color c, Font f)
    {
        var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.text = s; t.font = f; t.fontSize = size; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        var o = go.AddComponent<UnityEngine.UI.Shadow>();
        o.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o.effectDistance = new Vector2(1f, -1f);
        o.effectDistance = new Vector2(1f, 1f);
        return t;
    }
}
