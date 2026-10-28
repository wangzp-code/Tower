using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>QTE 结算档</summary>
public enum QTEResult
{
    Perfect,   // 全对, 完整觉醒
    Fail,      // 点完了但有错, 半觉醒
    Timeout    // 超时没点完, 连接断裂
}

/// <summary>
/// Possession QTE 觉醒系统 — 玩家主动点击光点序列
/// Perfect : 全对 → 继承敌人 Trait + 污染减半 + 锚点解锁
/// Fail    : 有错但点完 → 普通附身, 污染微增, 敌人存活一半血
/// Timeout : 没点完 → 附身失败 + 污染暴涨 + 敌人反击
/// 
/// 通过 EventBus 订阅 Possession 事件触发, 不侵入 CompleteGameSystem 核心流程
/// </summary>
public class PossessionQTESystem : MonoBehaviour
{
    public static PossessionQTESystem Instance { get; private set; }

    [Header("QTE 配置")]
    public float qteDuration = 6.0f;           // 玩家操作阶段总时间 (秒)
    public int minSpots = 3;                   // 最少 3 个光点
    public int maxSpots = 5;                   // 最多 5 个光点
    public float spotShowInterval = 0.55f;     // 光点闪现间隔 (展示阶段)

    // 运行时状态
    bool _active;
    Canvas _canvas;
    RectTransform _overlay;
    RectTransform _spotContainer;
    Text _instructionText;
    Text _timerText;
    Text _resultText;
    Image _scanline;
    readonly List<Image> _spots = new List<Image>();
    List<int> _sequence;       // 正确顺序
    int _currentIndex;
    float _timer;
    bool _qteSolved;           // true=全对, false=有错
    Coroutine _qteCoroutine;

    // 回调
    System.Action<QTEResult> _onComplete;
    string _enemyName;
    string _enemyId;

    // ————————————————————————————————————————
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        gameObject.name = "PossessionQTESystem";
        DontDestroyOnLoad(gameObject);
    }


    // ————————————————————————————————————————
    // 阻塞式 API — 用协程 yield 等待
    public QTEResult LastStatus { get; private set; }
    public bool LastResult => LastStatus == QTEResult.Perfect;
    public int LastWrongCount { get; private set; }
    public bool IsRunning => _active;

    public System.Collections.IEnumerator RunQTEAndWait(string enemyName, string enemyId)
    {
        LastStatus = QTEResult.Timeout;
        LastWrongCount = 99;
        bool done = false;
        QTEResult res = QTEResult.Timeout;
        TryStart(enemyName, enemyId, qr =>
        {
            res = qr;
            done = true;
        });
        while (!done)
            yield return null;
        LastStatus = res;
        LastWrongCount = res == QTEResult.Perfect ? 0 : 1;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ————————————————————————————————————————
    /// <summary>启动 QTE. 返回 true 表示已接管, false 表示跳过(不支持).</summary>
    public bool TryStart(string enemyName, string enemyId, System.Action<QTEResult> onComplete)
    {
        if (_active) return false;
        _enemyName = enemyName;
        _enemyId = enemyId;
        _onComplete = onComplete;
        StartCoroutine(RunQTE());
        return true;
    }

    // ————————————————————————————————————————
    IEnumerator RunQTE()
    {
        _active = true;
        _qteSolved = true; // 默认全对, 点错会变 false
        _currentIndex = 0;

        BuildOverlay();  // ← 先构建 _sequence

        // 根据光点数量动态算玩家操作时间: 基础 2s + 每个光点 1.5s
        // 3 光点 = 6.5s,  5 光点 = 9.5s
        float dynamicDuration = 2f + _sequence.Count * 1.5f;
        _timer = dynamicDuration;

        _instructionText.text = $"⚡ 神经连接 · 点击 {_sequence.Count} 个突触光斑";
        _timerText.text = dynamicDuration.ToString("0.0") + "s";

        // 倒计时开场
        float intro = 0.8f;
        while (intro > 0)
        {
            intro -= Time.deltaTime;
            if (_scanline != null)
                _scanline.color = new Color(0.2f, 0.8f, 0.7f, Mathf.Lerp(0.1f, 0.6f, 1f - intro / 0.8f));
            yield return null;
        }
        if (_scanline != null)
            _scanline.color = new Color(0.2f, 0.8f, 0.7f, 0.3f);

        // Simon Says: 按打乱后的 _sequence 顺序闪，玩家必须按同样顺序点击
        // 这样 5 个光点按随机顺序依次亮一下 → 玩家记住并重述
        foreach (int spotIdx in _sequence)
        {
            ShowSpot(spotIdx);
            yield return new WaitForSeconds(0.22f);
            HideSpot(spotIdx);
            yield return new WaitForSeconds(spotShowInterval - 0.22f);
        }

        // 玩家操作倒计时
        float timerMax = _timer;
        while (_timer > 0 && _currentIndex < _sequence.Count)
        {
            _timer -= Time.deltaTime;
            if (_timerText != null)
            {
                _timerText.text = _timer.ToString("0.0") + "s";
                // 最后 2 秒开始变红警告
                _timerText.color = _timer < 2f ? new Color(1f, 0.3f, 0.3f) : new Color(0.8f, 0.9f, 1f);
            }
            yield return null;
        }

        // 结算: 3 档
        QTEResult finalStatus;
        if (_currentIndex < _sequence.Count)
        {
            finalStatus = QTEResult.Timeout;
            if (_resultText != null) { _resultText.text = "❌ 连接超时"; _resultText.color = new Color(1f, 0.3f, 0.3f); }
        }
        else if (_qteSolved)
        {
            finalStatus = QTEResult.Perfect;
            if (_resultText != null) { _resultText.text = "✨ 神经觉醒完美"; _resultText.color = new Color(0.3f, 1f, 0.7f); }
        }
        else
        {
            finalStatus = QTEResult.Fail;
            if (_resultText != null) { _resultText.text = "⚠ 连接有噪点"; _resultText.color = new Color(1f, 0.85f, 0.3f); }
        }
        if (_resultText != null) _resultText.gameObject.SetActive(true);

        // 锁定: QTE 结束后禁止继续点击
        _active = false;

        yield return new WaitForSeconds(1.2f);
        CleanupOverlay();

        _onComplete?.Invoke(finalStatus);
    }

    // ————————————————————————————————————————
    void OnSpotClicked(int idx)
    {
        if (!_active) return;
        if (_spots == null || _spots.Count == 0) return;
        if (_currentIndex >= _sequence.Count) return;
        if (idx < 0 || idx >= _spots.Count) return;

        int expected = _sequence[_currentIndex];
        if (expected == idx)
        {
            // 正确: 绿色 + 推进
            var img = _spots[idx];
            if (img != null) img.color = new Color(0.3f, 1f, 0.5f, 0.9f);
            _currentIndex++;
        }
        else
        {
            // 错误: 红色 + 标记不完美, 但让玩家继续按剩余顺序
            _qteSolved = false;
            var img = _spots[idx];
            if (img != null) img.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            // 不推进 _currentIndex —— 让玩家点错位置后必须回到正确位置
        }
    }

    // ————————————————————————————————————————
    void BuildOverlay()
    {
        if (_canvas == null)
        {
            // 优先找 CanvasUIManager 的主 Canvas (确保渲染顺序正确)
            var uiMgr = CanvasUIManager.Instance;
            if (uiMgr != null)
            {
                var mainCanvasField = uiMgr.GetType().GetField("_canvas", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (mainCanvasField != null)
                    _canvas = mainCanvasField.GetValue(uiMgr) as Canvas;
            }
            if (_canvas == null)
                _canvas = FindObjectOfType<Canvas>(true); // 包含 inactive
            if (_canvas == null)
            {
                var go = new GameObject("QTECanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas = go.GetComponent<Canvas>();
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(540, 960);
            sc.matchWidthOrHeight = 0.5f;
            }
        }

        // Overlay 根
        var ovGo = new GameObject("QTEOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero;
        _overlay.offsetMax = Vector2.zero;
        var ovImg = ovGo.GetComponent<Image>();
        ovImg.color = new Color(0.02f, 0.01f, 0.05f, 0.88f);
        var ovCg = ovGo.GetComponent<CanvasGroup>();
        ovCg.alpha = 0f;
        StartCoroutine(FadeIn(ovCg, 0.35f));

        // 扫描线
        var scanGo = new GameObject("Scanline", typeof(RectTransform), typeof(Image));
        scanGo.transform.SetParent(_overlay, false);
        var scanRT = scanGo.GetComponent<RectTransform>();
        scanRT.anchorMin = new Vector2(0, 0.5f);
        scanRT.anchorMax = new Vector2(1, 0.5f);
        scanRT.sizeDelta = new Vector2(scanRT.sizeDelta.x, 3f);
        scanRT.offsetMin = new Vector2(0, -2f);
        scanRT.offsetMax = new Vector2(0, 2f);
        _scanline = scanGo.GetComponent<Image>();
        _scanline.color = new Color(0.2f, 0.8f, 0.7f, 0.3f);
        StartCoroutine(ScanlineAnim(scanRT));

        // 标题
        var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
        titleGo.transform.SetParent(_overlay, false);
        var titleRT = titleGo.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0, 1);
        titleRT.anchorMax = new Vector2(1, 1);
        titleRT.pivot = new Vector2(0.5f, 1);
        titleRT.sizeDelta = new Vector2(titleRT.sizeDelta.x, 60f);
        titleRT.anchoredPosition = new Vector2(0, -30f);
        var titleTxt = titleGo.GetComponent<Text>();
        titleTxt.text = "⚡ 神经连接 · 觉醒时刻";
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = new Color(0.6f, 0.8f, 0.9f);
        titleTxt.fontSize = 22;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var o1 = titleGo.AddComponent<UnityEngine.UI.Shadow>();
        o1.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o1.effectDistance = new Vector2(1f, -1f);
        o1.effectDistance = new Vector2(1f, 1f);

        // 计时器
        var timerGo = new GameObject("Timer", typeof(RectTransform), typeof(Text));
        timerGo.transform.SetParent(_overlay, false);
        var timerRT = timerGo.GetComponent<RectTransform>();
        timerRT.anchorMin = new Vector2(0.5f, 0);
        timerRT.anchorMax = new Vector2(0.5f, 0);
        timerRT.pivot = new Vector2(0.5f, 0);
        timerRT.sizeDelta = new Vector2(timerRT.sizeDelta.x, 40f);
        timerRT.anchoredPosition = new Vector2(0, 30f);
        _timerText = timerGo.GetComponent<Text>();
        _timerText.text = qteDuration.ToString("0.0") + "s";
        _timerText.alignment = TextAnchor.MiddleCenter;
        _timerText.color = new Color(0.8f, 0.9f, 1f);
        _timerText.fontSize = 36;
        _timerText.fontStyle = FontStyle.Bold;
        _timerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var o2 = timerGo.AddComponent<UnityEngine.UI.Shadow>();
        o2.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o2.effectDistance = new Vector2(1f, -1f);
        o2.effectDistance = new Vector2(1f, 1f);

        // 指令
        var instrGo = new GameObject("Instruction", typeof(RectTransform), typeof(Text));
        instrGo.transform.SetParent(_overlay, false);
        var instrRT = instrGo.GetComponent<RectTransform>();
        instrRT.anchorMin = new Vector2(0, 0);
        instrRT.anchorMax = new Vector2(1, 0);
        instrRT.pivot = new Vector2(0.5f, 0);
        instrRT.sizeDelta = new Vector2(instrRT.sizeDelta.x, 40f);
        instrRT.anchoredPosition = new Vector2(0, 80f);
        _instructionText = instrGo.GetComponent<Text>();
        _instructionText.text = "";
        _instructionText.alignment = TextAnchor.MiddleCenter;
        _instructionText.color = new Color(0.95f, 0.98f, 1f, 1f);
        _instructionText.fontSize = 14;
        _instructionText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var o3 = instrGo.AddComponent<UnityEngine.UI.Shadow>();
        o3.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o3.effectDistance = new Vector2(1f, -1f);
        o3.effectDistance = new Vector2(1f, 1f);

        // 结果
        var resGo = new GameObject("Result", typeof(RectTransform), typeof(Text));
        resGo.transform.SetParent(_overlay, false);
        var resRT = resGo.GetComponent<RectTransform>();
        resRT.anchorMin = new Vector2(0.5f, 0.5f);
        resRT.anchorMax = new Vector2(0.5f, 0.5f);
        resRT.pivot = new Vector2(0.5f, 0.5f);
        resRT.sizeDelta = new Vector2(300, 80);
        _resultText = resGo.GetComponent<Text>();
        _resultText.text = "";
        _resultText.alignment = TextAnchor.MiddleCenter;
        _resultText.fontSize = 32;
        _resultText.fontStyle = FontStyle.Bold;
        _resultText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var o4 = resGo.AddComponent<UnityEngine.UI.Shadow>();
        o4.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o4.effectDistance = new Vector2(1f, -1f);
        o4.effectDistance = new Vector2(1f, 1f);
        _resultText.gameObject.SetActive(false);

        // 容器
        var contGo = new GameObject("Spots", typeof(RectTransform));
        contGo.transform.SetParent(_overlay, false);
        _spotContainer = contGo.GetComponent<RectTransform>();
        _spotContainer.anchorMin = new Vector2(0.5f, 0.5f);
        _spotContainer.anchorMax = new Vector2(0.5f, 0.5f);
        _spotContainer.sizeDelta = new Vector2(440, 360);
        _spotContainer.anchoredPosition = new Vector2(0, 40f);

        // 生成光点 (随机位置 + 随机顺序)
        int count = Random.Range(minSpots, maxSpots + 1);
        _sequence = new List<int>();
        for (int i = 0; i < count; i++) _sequence.Add(i);
        // 打乱顺序
        for (int i = _sequence.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (_sequence[i], _sequence[j]) = (_sequence[j], _sequence[i]);
        }

        // GraphicRaycaster 必须加在 Canvas 上 (不是子对象)
        if (_canvas != null && _canvas.GetComponent<GraphicRaycaster>() == null)
            _canvas.gameObject.AddComponent<GraphicRaycaster>();

        // 生成光点位置
        float angleStep = 360f / count;
        float radius = 140f;
        var center = new Vector2(220, 180); // 容器中心 (540, 960)

        for (int i = 0; i < count; i++)
        {
            float angle = (i * angleStep + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            var pos = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

            var spotGo = new GameObject($"Spot{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            spotGo.transform.SetParent(_spotContainer, false);
            var spotRT = spotGo.GetComponent<RectTransform>();
            spotRT.anchorMin = spotRT.anchorMax = new Vector2(0, 0);
            spotRT.sizeDelta = new Vector2(56, 56);
            spotRT.anchoredPosition = pos - new Vector2(28, 28);

            var spotImg = spotGo.GetComponent<Image>();
            spotImg.color = new Color(0.15f, 0.3f, 0.4f, 0.85f);
            spotImg.raycastTarget = true;

            var btn = spotGo.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int captured = i;
            btn.onClick.AddListener(() => OnSpotClicked(captured));

            _spots.Add(spotImg);
        }
    }

    void ShowSpot(int idx)
    {
        if (idx < 0 || idx >= _spots.Count) return;
        _spots[idx].color = new Color(0.4f, 1f, 0.8f, 1f);
    }

    void HideSpot(int idx)
    {
        if (idx < 0 || idx >= _spots.Count) return;
        _spots[idx].color = new Color(0.15f, 0.3f, 0.4f, 0.85f);
    }

    void CleanupOverlay()
    {
        if (_overlay != null)
        {
            StartCoroutine(FadeOutAndDestroy(_overlay.GetComponent<CanvasGroup>(), 0.3f));
            _overlay = null;
        }
        _spots.Clear();
        _scanline = null;
        _timerText = null;
        _instructionText = null;
        _resultText = null;
        _spotContainer = null;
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

    IEnumerator ScanlineAnim(RectTransform rt)
    {
        while (rt != null)
        {
            float y = Mathf.PingPong(Time.time * 400f, 360f) - 180f;
            rt.anchoredPosition = new Vector2(0, y);
            yield return null;
        }
    }
}
