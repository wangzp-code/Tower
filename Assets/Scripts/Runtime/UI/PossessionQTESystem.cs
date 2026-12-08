using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>QTE 结算档</summary>
public enum QTEResult
{
    Perfect,   // 全对, 完整觉醒
    Fail,      // 连完但有错, 半觉醒
    Timeout    // 超时没连完, 连接断裂
}

/// <summary>
/// Possession QTE — 神经连接版 (方向 C: 拖拽连线)
/// 
/// 机器展示敌人的神经通路 (节点序列 + 神经线流动), 玩家复刻拖拽连线
/// Perfect : 路径全对 → 继承敌人 Trait + 污染减半 + 锚点解锁
/// Fail    : 连完但有错 → 普通附身, 污染微增
/// Timeout : 没连完 → 附身失败 + 污染暴涨 + 敌人反击
/// 
/// 通过 EventBus 订阅 Possession 事件触发, 不侵入 CompleteGameSystem 核心流程
/// </summary>
public class PossessionQTESystem : MonoBehaviour
{
    public static PossessionQTESystem Instance { get; private set; }

    [Header("QTE 配置")]
    public float qteDuration = 12.0f;          // 玩家操作阶段总时间 (秒) — 连线比记顺序慢, 时间多给
    public int minSpots = 4;                   // 最少 4 个节点 (3 段路径)
    public int maxSpots = 6;                   // 最多 6 个节点 (5 段路径)
    public float wireShowInterval = 0.45f;     // 机器展示时每段神经线间隔 — ★ 0.55→0.45 压缩入场等待

    // 运行时状态
    bool _active;
    bool _tutorialFirstRun;  // ★ 首次教程 QTE: 难度降低 + Timeout 保底 Fail (不卡教程)
    Canvas _canvas;
    RectTransform _overlay;
    RectTransform _spotContainer;
    Text _instructionText;
    Text _timerText;
    Text _resultText;
    Image _scanline;

    // 节点层
    readonly List<Image> _spots = new List<Image>();   // 外环层
    readonly List<Image> _irises = new List<Image>();  // 核心层
    RectTransform[] _nodeRTs;

    // 连线层
    RectTransform _wireContainer;                           // 神经线容器 (节点下方)
    readonly List<Image> _neuralWires = new List<Image>();  // 已固定的神经线
    Image _tempWire;                                        // 玩家拖拽中的临时线

    int _pathCount;              // 节点总数
    List<int> _path;             // 正确的神经连接路径 (节点索引序列, 长度 = _pathCount)
    int _currentSegment;         // 当前需要连的线段索引 (0 = 第一段 from _path[0]→_path[1])

    float _timer;
    bool _qteSolved;             // true=全对, false=有错
    Coroutine _qteCoroutine;

    // 拖拽状态
    bool _isDragging;
    int _dragFromNode = -1;

    // 预生成 Sprites
    Sprite _coreDim;   // 待机
    Sprite _coreLit;   // 激活
    Sprite _coreErr;   // 错误
    Sprite _wireDim;   // 神经线: 暗淡 (机器展示用)
    Sprite _wireLit;   // 神经线: 发光激活 (玩家连对后)

    enum DemonEyeState { Dim, Lit, Err }

    // 节点 EventTrigger 缓存 — 每个节点挂 PointerDown/Drag/Up
    readonly EventTrigger[] _nodeTriggers = new EventTrigger[8];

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

    public System.Collections.IEnumerator RunQTEAndWait(string enemyName, string enemyId, bool tutorialFirstRun = false)
    {
        LastStatus = QTEResult.Timeout;
        LastWrongCount = 99;
        bool done = false;
        QTEResult res = QTEResult.Timeout;
        TryStart(enemyName, enemyId, tutorialFirstRun, qr =>
        {
            res = qr;
            done = true;
        });
        while (!done)
            yield return null;
        LastStatus = res;
        LastWrongCount = res == QTEResult.Perfect ? 0 : 1;
    }

    void OnDestroy()
    {
        if (_canvas != null)
        {
            var canvasGo = _canvas.gameObject;
            if (canvasGo != null && canvasGo.name.Contains("QTE_Canvas"))
                Destroy(canvasGo);
        }
        if (Instance == this) Instance = null;
    }

    // ————————————————————————————————————————
    /// <summary>启动 QTE. 返回 true 表示已接管, false 表示跳过(不支持).</summary>
    public bool TryStart(string enemyName, string enemyId, bool tutorialFirstRun, System.Action<QTEResult> onComplete)
    {
        if (_active) return false;
        _enemyName = enemyName;
        _enemyId = enemyId;
        _tutorialFirstRun = tutorialFirstRun;  // ★ 记住教程模式
        _onComplete = onComplete;
        StartCoroutine(RunQTE());
        return true;
    }

    // ————————————————————————————————————————
    IEnumerator RunQTE()
    {
        _active = true;
        _qteSolved = true; // 默认全对, 有错会变 false
        _currentSegment = 0;

        // ★ 教程首次附身: 难度大幅降低 — 让新手学会玩法但不卡死
        int effMinSpots = _tutorialFirstRun ? 3 : minSpots;
        int effMaxSpots = _tutorialFirstRun ? 3 : maxSpots;
        float effDuration = _tutorialFirstRun ? 20.0f : qteDuration;
        float effShowInterval = _tutorialFirstRun ? 0.6f : wireShowInterval;

        // 双保险: QTE 运行期间强制隐藏 BioAssemblyHUD (防止 HUD 穿透模态层)
        var hud = BioAssemblyHUD.Instance;
        bool hudWasVisible = hud != null && hud.gameObject.activeSelf;
        if (hud != null) hud.gameObject.SetActive(false);

        BuildOverlay(effMinSpots, effMaxSpots);  // ← 动态节点数

        float totalSegments = _path.Count - 1;
        _timer = effDuration;

        _instructionText.text = $"神经连接 · 复刻神经通路 ({totalSegments} 段)";
        _timerText.text = "准备中...";

        // ═══════════════════════════════════════════════════════════
        // Phase 0: 心跳开场 — ★ 压缩节奏 (用户反馈: 震动多次迟迟不开始画线)
        // ═══════════════════════════════════════════════════════════
        float[] beatIntervals = { 0.4f, 0.3f, 0.25f };
        float beatAlpha = 0.5f;
        foreach (float bi in beatIntervals)
        {
            yield return StartCoroutine(BeatPulse(beatAlpha));
            PlaySfx("qte_beat", 0.9f);
            Vibe(10);
            yield return new WaitForSeconds(bi);
            beatAlpha *= 0.85f;
        }

        // ═══════════════════════════════════════════════════════════
        // Phase 1: 机器展示神经通路 — 逐段点亮节点 + 画神经线
        // ═══════════════════════════════════════════════════════════
        _instructionText.text = "敌人神经通路 · 观察中...";

        // 先把起点节点 Lit
        int firstNode = _path[0];
        SetNodeLit(firstNode);
        yield return new WaitForSeconds(wireShowInterval * 0.3f);

        for (int seg = 0; seg < totalSegments; seg++)
        {
            int a = _path[seg];
            int b = _path[seg + 1];

            // 点亮终点节点 (Lit 但不稳定, 神经线连过去后才稳定)
            SetNodeLit(b);
            PlaySfx("qte_spot_show", 0.7f);

            // 在 a→b 之间画神经线 (Dim 态, 然后 fade 成 Lit)
            var wireGo = CreateWire(a, b);
            StartCoroutine(WireFade(wireGo.GetComponent<Image>(), lit: true));
            PlaySfx("qte_spot_show", 0.5f);
            Vibe(6);

            // 扫描线加速脉冲 — 让"神经连接中"的感觉更强
            if (_scanline != null)
                StartCoroutine(ScanlineBurst(_scanline.rectTransform, 1.5f));

            yield return new WaitForSeconds(wireShowInterval);
        }

        // 展示完成 → Destroy 展示用的神经线, 让玩家从零开始画 (这是"复刻"不是"激活")
        foreach (var w in _neuralWires)
            if (w != null) Destroy(w.gameObject);
        _neuralWires.Clear();

        _instructionText.text = "神经连接 · 复刻开始！拖拽节点依次连接";
        _instructionText.color = new Color(0.35f, 1f, 0.75f);

        // ★ Phase 2 开始时才开启节点 raycastTarget — 展示阶段隐藏防误触
        foreach (var sp in _spots) sp.raycastTarget = true;
        foreach (var iris in _irises) iris.raycastTarget = true;

        // ═══════════════════════════════════════════════════════════
        // Phase 2: 玩家复刻 — 拖拽节点连神经线
        // ═══════════════════════════════════════════════════════════
        float perSegmentWindow = 2.5f;  // 每段 2.5s 未连上 → timer 变红警告
        float perSegTimer = perSegmentWindow;

        while (_timer > 0 && _currentSegment < totalSegments)
        {
            _timer -= Time.unscaledDeltaTime;
            perSegTimer -= Time.unscaledDeltaTime;

            if (_timerText != null)
            {
                _timerText.text = _timer.ToString("0.0") + "s";
                if (perSegTimer < 0.8f)
                    _timerText.color = Color.Lerp(new Color(1f, 0.5f, 0.5f), new Color(1f, 0.2f, 0.2f),
                        Mathf.Clamp01(1f - perSegTimer / 0.8f));
                else if (_timer < 3f)
                    _timerText.color = new Color(1f, 0.5f, 0.3f);
                else
                    _timerText.color = new Color(0.8f, 0.9f, 1f);
            }

            // 每连对一段 → 重置 perSegTimer
            if (_currentSegment > totalSegments) { break; }

            // 拖拽状态下实时更新临时线
            if (_isDragging && _dragFromNode >= 0)
                UpdateTempWire();

            yield return null;
        }

        // ═══════════════════════════════════════════════════════════
        // Phase 3: 结算
        // ═══════════════════════════════════════════════════════════
        bool timeoutFail = _currentSegment < totalSegments;
        QTEResult finalStatus;
        Color resultColor;

        if (timeoutFail)
        {
            // ★ 教程首次附身 Timeout → 保底 Fail (附身成功, 觉醒缺失), 不卡死教程
            if (_tutorialFirstRun)
            {
                finalStatus = QTEResult.Fail;
                resultColor = new Color(1f, 0.88f, 0.3f);
                if (_resultText != null) _resultText.text = "连接有噪点 (已简化 — 教程模式)";
            }
            else
            {
                finalStatus = QTEResult.Timeout;
                resultColor = new Color(1f, 0.3f, 0.3f);
                if (_resultText != null) _resultText.text = "✗ 连接断裂";
            }
        }
        else if (_qteSolved)
        {
            finalStatus = QTEResult.Perfect;
            resultColor = new Color(0.35f, 1f, 0.75f);
            if (_resultText != null) _resultText.text = "神经觉醒完美！";
        }
        else
        {
            finalStatus = QTEResult.Fail;
            resultColor = new Color(1f, 0.88f, 0.3f);
            if (_resultText != null) _resultText.text = "连接有噪点 (路径有错)";
        }

        if (_resultText != null)
        {
            _resultText.color = resultColor;
            _resultText.gameObject.SetActive(true);
            var resRT = _resultText.rectTransform;
            StartCoroutine(ResultFlash(resRT, resultColor));
        }

        // 结算特效
        if (finalStatus == QTEResult.Perfect)
        {
            PlaySfx("qte_perfect", 1.0f);
            Vibe(20); yield return new WaitForSeconds(0.08f); Vibe(20); yield return new WaitForSeconds(0.08f); Vibe(30);
            yield return StartCoroutine(PerfectCelebration());
            StartCoroutine(ScreenShake(0.06f, 3));
        }
        else if (finalStatus == QTEResult.Fail)
        {
            PlaySfx("possessFail", 0.9f);
            Vibe(30);
            yield return StartCoroutine(FailWarn());
        }
        else // Timeout
        {
            PlaySfx("qte_timeout", 1.0f);
            Vibe(80);
            yield return StartCoroutine(FailWarn(0.4f));
            StartCoroutine(ScreenShake(0.12f, 6));
        }

        // 锁定 + 清理
        _active = false;

        yield return new WaitForSeconds(1.4f);
        CleanupOverlay();

        if (hud != null && hudWasVisible)
        {
            hud.gameObject.SetActive(true);
            hud.ForceRefresh();
        }

        _onComplete?.Invoke(finalStatus);
    }

    // ————————————————————————————————————————
    // 玩家拖拽交互
    // ————————————————————————————————————————

    void OnNodeDragStart(int nodeIdx)
    {
        if (!_active) return;
        if (_currentSegment >= _path.Count - 1) return;
        int expectedFrom = _path[_currentSegment];
        if (nodeIdx != expectedFrom)
        {
            // 不是当前应该从哪个节点开始 → 标红 + 震动
            SetNodeErr(nodeIdx);
            StartCoroutine(NodeErrShake(_nodeRTs[nodeIdx]));
            PlaySfx("error", 0.8f);
            Vibe(20);
            return;
        }

        _dragFromNode = nodeIdx;
        _isDragging = true;
        // 创建临时线 — anchor 对齐 wireContainer 中心
        _tempWire = CreateWireGo();
        var tempRT = _tempWire.rectTransform;
        tempRT.SetParent(_wireContainer, false);
        tempRT.anchorMin = tempRT.anchorMax = new Vector2(0.5f, 0.5f);
    }

    void OnNodeDragEnd(int nodeIdx)
    {
        if (!_active || !_isDragging) return;

        // ★ 不用捕获节点 nodeIdx, 而是检测当前屏幕位置落在哪个节点上
        // (Unity EventTrigger 的 PointerUp 永远发回给触发 PointerDown 的元素,
        //  我们需要知道玩家最终把线拖到了哪个节点上)
        int targetIdx = HitTestNode(Input.mousePosition);
        _isDragging = false;

        if (targetIdx < 0)
        {
            // 没拖到任何节点 → 取消这次拖拽 (临时线消失, 不算错)
            if (_tempWire != null) { Destroy(_tempWire.gameObject); _tempWire = null; }
            PlaySfx("error", 0.6f);
            return;
        }

        int expectedFrom = _path[_currentSegment];
        int expectedTo = _path[_currentSegment + 1];

        if (_dragFromNode == expectedFrom && targetIdx == expectedTo)
        {
            //  完美连接！
            _tempWire.sprite = _wireLit;
            _tempWire.color = new Color(0.35f, 1f, 0.75f, 0.95f);
            _neuralWires.Add(_tempWire);
            _tempWire = null;
            SetNodeLit(targetIdx);
            StartCoroutine(WirePulse(_neuralWires[_neuralWires.Count - 1].rectTransform));
            PlaySfx("qte_hit", 1.0f);
            Vibe(15);
            _currentSegment++;
        }
        else if (_dragFromNode == expectedFrom && targetIdx != expectedTo)
        {
            // ✗ 起点对但终点错 → Fail + 临时线变红消失
            _qteSolved = false;
            if (_tempWire != null)
            {
                _tempWire.color = new Color(1f, 0.2f, 0.3f, 0.9f);
                StartCoroutine(DestroyTempWireDelayed(_tempWire, 0.25f));
                _tempWire = null;
            }
            SetNodeErr(targetIdx);
            SetNodeErr(_dragFromNode);
            PlaySfx("error", 1.0f);
            Vibe(40);
            StartCoroutine(ClickErrorFlash());
        }
        else
        {
            // ✗ 起点就错了 → 临时线直接消失, 不标记 Fail (让玩家重试)
            if (_tempWire != null) { Destroy(_tempWire.gameObject); _tempWire = null; }
            SetNodeErr(_dragFromNode);
            PlaySfx("error", 0.6f);
        }

        _dragFromNode = -1;
    }

    /// <summary>屏幕坐标命中测试 → 返回落在哪个节点索引上, -1=没命中</summary>
    int HitTestNode(Vector2 screenPos)
    {
        if (_nodeRTs == null) return -1;
        for (int i = 0; i < _nodeRTs.Length; i++)
        {
            if (_nodeRTs[i] == null) continue;
            var rect = _nodeRTs[i].rect;
            var localPos = _nodeRTs[i].InverseTransformPoint(screenPos);
            if (rect.Contains(new Vector2(localPos.x, localPos.y)))
                return i;
        }
        return -1;
    }

    IEnumerator DestroyTempWireDelayed(Image wire, float delay)
    {
        if (wire == null) yield break;
        yield return new WaitForSeconds(delay);
        if (wire != null) Destroy(wire.gameObject);
    }

    void OnNodeDragMove()
    {
        if (!_isDragging || _tempWire == null || _dragFromNode < 0) return;
        UpdateTempWire();
    }

    /// <summary>
    /// 节点中心 → wireContainer.local
    /// spotContainer 和 wireContainer 同级且配置完全相同 (anchor/pivot/size/anchoredPosition 都一致),
    /// 同一套 local 坐标系直接复用.
    /// </summary>
    Vector2 NodeCenterInWireLocal(int idx)
    {
        var nodeRT = _nodeRTs[idx];
        // nodeRT.position 是 world position, 直接转 wireContainer local space (原点=wireContainer pivot=center)
        return (Vector2)_wireContainer.InverseTransformPoint(nodeRT.position);
    }

    /// <summary>更新临时线从起点到当前鼠标/手指位置</summary>
    void UpdateTempWire()
    {
        if (_dragFromNode < 0 || _tempWire == null || _nodeRTs == null) return;

        Vector2 localFrom = NodeCenterInWireLocal(_dragFromNode);
        Vector2 localTo;
        var screenPos = Input.mousePosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _wireContainer, screenPos, null, out localTo);

        DrawWireBetween(_tempWire.rectTransform, localFrom, localTo);
    }

    // ————————————————————————————————————————
    // 神经线绘制辅助
    // ————————————————————————————————————————

    Image CreateWire(int fromIdx, int toIdx)
    {
        var wireGo = CreateWireGo();
        wireGo.rectTransform.SetParent(_wireContainer, false);
        _neuralWires.Add(wireGo);

        // wireRT anchor 对齐 wireContainer 中心
        var wireRT = wireGo.rectTransform;
        wireRT.anchorMin = wireRT.anchorMax = new Vector2(0.5f, 0.5f);

        // 节点中心 world pos → wireContainer local — 完全不依赖 anchor 配置
        Vector2 localFrom = NodeCenterInWireLocal(fromIdx);
        Vector2 localTo   = NodeCenterInWireLocal(toIdx);

        DrawWireBetween(wireRT, localFrom, localTo);
        return wireGo;
    }

    Image CreateWireGo()
    {
        var go = new GameObject("Wire", typeof(RectTransform), typeof(Image));
        var img = go.GetComponent<Image>();
        img.sprite = _wireDim;
        img.color = new Color(0.10f, 0.78f, 0.62f, 0.6f);
        img.raycastTarget = false;  // 关键: 线不能挡住节点 raycast
        // ★ 默认 anchor 收敛到父元素 (0,0) 左下角, 在 CreateWire/UpdateTempWire 里会统一改到 (0.5, 0.5)
        return img;
    }

    /// <summary>在两个本地坐标之间画一条神经线 Image (旋转 + 长度拉伸)</summary>
    void DrawWireBetween(RectTransform wireRT, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.magnitude;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        // 线的中心 = from + delta/2
        wireRT.anchoredPosition = from + delta * 0.5f;
        wireRT.sizeDelta = new Vector2(dist, 8f);  // 线宽 8px
        wireRT.localRotation = Quaternion.Euler(0, 0, angle);
    }

    // ————————————————————————————————————————
    // 节点状态切换
    // ————————————————————————————————————————

    void SetNodeLit(int idx)
    {
        if (idx < 0 || idx >= _irises.Count || _irises[idx] == null) return;
        _irises[idx].sprite = _coreLit;
    }

    void SetNodeErr(int idx)
    {
        if (idx < 0 || idx >= _irises.Count || _irises[idx] == null) return;
        _irises[idx].sprite = _coreErr;
        StartCoroutine(DelayedDim(idx, 0.5f));  // 0.5s 后回到 Dim
    }

    IEnumerator DelayedDim(int idx, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (idx >= 0 && idx < _irises.Count && _irises[idx] != null)
            _irises[idx].sprite = _coreDim;
    }

    // ————————————————————————————————————————
    // 心跳开场
    // ————————————————————————————————————————
    IEnumerator BeatPulse(float alpha)
    {
        if (_scanline != null)
        {
            var scanRT = _scanline.rectTransform;
            StartCoroutine(ScanlineBurst(scanRT, 2f));
            _scanline.color = new Color(0.10f, 0.78f, 0.62f, Mathf.Min(0.6f, alpha));
        }
        if (_spots != null)
        {
            foreach (var sp in _spots)
            {
                var rt = sp.rectTransform;
                float t = 0;
                while (t < 0.18f)
                {
                    t += Time.unscaledDeltaTime;
                    float s = 1f + Mathf.Lerp(0f, 0.12f, t / 0.18f) * Mathf.Sin(t * 20f);
                    rt.localScale = new Vector3(s, s, 1);
                    yield return null;
                }
            }
        }
    }

    IEnumerator ScanlineBurst(RectTransform scanRT, float speedMult)
    {
        if (scanRT == null) yield break;
        float origSpeed = 350f;
        float t = 0;
        Vector3 savedPos = scanRT.localPosition;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            float y = Mathf.PingPong(Time.time * origSpeed * speedMult, 520f) - 260f;
            scanRT.anchoredPosition = new Vector2(0, y);
            yield return null;
        }
    }

    IEnumerator WireFade(Image wire, bool lit)
    {
        if (wire == null) yield break;
        float dur = 0.35f;
        float t = 0;
        Color targetColor = lit
            ? new Color(0.35f, 1f, 0.75f, 0.95f)
            : new Color(0.10f, 0.78f, 0.62f, 0.35f);
        Sprite targetSprite = lit ? _wireLit : _wireDim;
        Color from = wire.color;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            wire.color = Color.Lerp(from, targetColor, p);
            if (p > 0.5f && wire.sprite != targetSprite) wire.sprite = targetSprite;
            yield return null;
        }
        wire.color = targetColor;
        wire.sprite = targetSprite;
    }

    IEnumerator WirePulse(RectTransform wireRT)
    {
        float dur = 0.3f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            // 宽度先膨胀到 16px 再收回到 8px — 像神经放电
            wireRT.sizeDelta = new Vector2(wireRT.sizeDelta.x, Mathf.Lerp(16f, 8f, p));
            yield return null;
        }
    }

    IEnumerator NodeErrShake(RectTransform rt)
    {
        Vector3 origPos = rt.localPosition;
        float t = 0;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            float shake = Mathf.Sin(t * 50f) * 8f * (1f - t / 0.25f);
            rt.localPosition = origPos + new Vector3(shake, shake * 0.5f, 0);
            yield return null;
        }
        rt.localPosition = origPos;
    }

    IEnumerator ClickErrorFlash()
    {
        if (_overlay != null)
        {
            Vector3 orig = _overlay.localPosition;
            float t = 0;
            while (t < 0.25f)
            {
                t += Time.unscaledDeltaTime;
                float p = t / 0.25f;
                float s = 1f - p;
                _overlay.localPosition = orig + new Vector3(Random.Range(-8, 8) * s, Random.Range(-4, 4) * s, 0);
                yield return null;
            }
            _overlay.localPosition = orig;
        }
        if (_scanline != null)
        {
            var origCol = _scanline.color;
            _scanline.color = new Color(1f, 0.2f, 0.3f, 0.5f);
            float t = 0;
            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                _scanline.color = Color.Lerp(new Color(1f, 0.2f, 0.3f, 0.5f), origCol, t / 0.2f);
                yield return null;
            }
            _scanline.color = origCol;
        }
    }

    // ————————————————————————————————————————
    // Perfect 庆祝 & Fail 警告
    // ————————————————————————————————————————
    IEnumerator PerfectCelebration()
    {
        if (_spots == null || _irises == null) yield break;
        foreach (var iris in _irises)
        {
            if (iris != null && _coreLit != null) iris.sprite = _coreLit;
        }
        float dur = 0.4f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            float s = 1f + Mathf.Sin(p * Mathf.PI) * 0.3f;
            foreach (var sp in _spots)
            {
                if (sp != null) sp.rectTransform.localScale = new Vector3(s, s, 1);
            }
            foreach (var w in _neuralWires)
            {
                if (w != null) w.color = new Color(0.35f, 1f, 0.75f, Mathf.Lerp(0.6f, 1f, p));
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator FailWarn(float intensity = 0.25f)
    {
        if (_overlay == null) yield break;
        Vector3 origPos = _overlay.localPosition;
        float dur = 0.4f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            float shakeX = (Mathf.Sin(p * 30f) + Mathf.Cos(p * 18f)) * intensity * 20f * (1f - p);
            _overlay.localPosition = origPos + new Vector3(shakeX, 0, 0);
            yield return null;
        }
        _overlay.localPosition = origPos;
    }

    IEnumerator ScreenShake(float intensity, int iterations)
    {
        if (_canvas != null && _overlay != null)
        {
            Vector3 origPos = _overlay.localPosition;
            float shakeTime = 0;
            while (shakeTime < intensity)
            {
                shakeTime += Time.unscaledDeltaTime;
                float p = shakeTime / intensity;
                float s = 1f - p;
                float shakeX = Random.Range(-1, 1) * 4f * s;
                float shakeY = Random.Range(-1, 1) * 4f * s;
                _overlay.localPosition = origPos + new Vector3(shakeX, shakeY, 0);
                yield return null;
            }
            _overlay.localPosition = origPos;
        }
        if (intensity > 0.1f)
            StartCoroutine(FlashScreen(Color.red, 0.15f));
        else
            StartCoroutine(FlashScreen(new Color(0.3f, 1f, 0.75f, 0.4f), 0.2f));
    }

    IEnumerator FlashScreen(Color color, float duration)
    {
        if (_canvas == null) yield break;
        var flashGo = new GameObject("QTE_Flash", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(_canvas.transform, false);
        var flashRT = flashGo.GetComponent<RectTransform>();
        flashRT.anchorMin = Vector2.zero;
        flashRT.anchorMax = Vector2.one;
        flashRT.offsetMin = Vector2.zero;
        flashRT.offsetMax = Vector2.zero;
        flashRT.SetAsLastSibling();
        var flashImg = flashGo.GetComponent<Image>();
        flashImg.color = new Color(color.r, color.g, color.b, color.a);
        flashImg.raycastTarget = false;

        float t = 0;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float p = t / duration;
            flashImg.color = new Color(color.r, color.g, color.b, color.a * (1f - p));
            yield return null;
        }
        Destroy(flashGo);
    }

    // ————————————————————————————————————————
    // 构建 Overlay
    // ————————————————————————————————————————
    void BuildOverlay(int minSpotsOverride, int maxSpotsOverride)
    {
        // 关键: 始终自建独立 Canvas (sortingOrder=2000)
        var canvasGo = new GameObject("QTE_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _canvas = canvasGo.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 2000;
        _canvas.overrideSorting = true;
        var sc = canvasGo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(540, 960);
        sc.matchWidthOrHeight = 0.5f;

        // Overlay 根
        var ovGo = new GameObject("QTEOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        ovGo.transform.SetParent(_canvas.transform, false);
        _overlay = ovGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero;
        _overlay.offsetMax = Vector2.zero;
        var ovImg = ovGo.GetComponent<Image>();
        ovImg.color = new Color(0.07f, 0.08f, 0.14f, 0.55f);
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
        _scanline.color = new Color(0.10f, 0.78f, 0.62f, 0.25f);
        StartCoroutine(ScanlineAnim(scanRT));

        // 标题
        var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
        titleGo.transform.SetParent(_overlay, false);
        var titleRT = titleGo.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0, 1);
        titleRT.anchorMax = new Vector2(1, 1);
        titleRT.pivot = new Vector2(0.5f, 1);
        titleRT.sizeDelta = new Vector2(titleRT.sizeDelta.x, 64f);
        titleRT.anchoredPosition = new Vector2(0, -60f);
        var titleTxt = titleGo.GetComponent<Text>();
        titleTxt.text = "神 经 链 接  ·  觉 醒 时 刻";
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = new Color(0.10f, 0.78f, 0.62f, 0.95f);
        titleTxt.fontSize = 26;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.font = ThemeUIFonts.Get();
        titleTxt.resizeTextForBestFit = true;
        titleTxt.resizeTextMinSize = 14; titleTxt.resizeTextMaxSize = 26;
        var o1 = titleGo.AddComponent<UnityEngine.UI.Shadow>();
        o1.effectColor = new Color(0f, 0f, 0f, 0.7f);
        o1.effectDistance = new Vector2(2f, 2f);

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
        _timerText.font = ThemeUIFonts.Get();
        _timerText.resizeTextForBestFit = true;
        _timerText.resizeTextMinSize = 18; _timerText.resizeTextMaxSize = 36;
        var o2 = timerGo.AddComponent<UnityEngine.UI.Shadow>();
        o2.effectColor = new Color(0f, 0f, 0f, 0.55f);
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
        _instructionText.font = ThemeUIFonts.Get();
        _instructionText.resizeTextForBestFit = true;
        _instructionText.resizeTextMinSize = 8; _instructionText.resizeTextMaxSize = 14;
        var o3 = instrGo.AddComponent<UnityEngine.UI.Shadow>();
        o3.effectColor = new Color(0f, 0f, 0f, 0.55f);
        o3.effectDistance = new Vector2(1f, 1f);

        // 结果
        var resGo = new GameObject("Result", typeof(RectTransform), typeof(Text), typeof(UnityEngine.UI.Outline), typeof(UnityEngine.UI.Shadow));
        resGo.transform.SetParent(_overlay, false);
        var resRT = resGo.GetComponent<RectTransform>();
        resRT.anchorMin = new Vector2(0.5f, 0.5f);
        resRT.anchorMax = new Vector2(0.5f, 0.5f);
        resRT.pivot = new Vector2(0.5f, 0.5f);
        resRT.sizeDelta = new Vector2(400, 90);
        resRT.anchoredPosition = new Vector2(0, 300f);
        _resultText = resGo.GetComponent<Text>();
        _resultText.text = "";
        _resultText.alignment = TextAnchor.MiddleCenter;
        _resultText.fontSize = 36;
        _resultText.fontStyle = FontStyle.Bold;
        _resultText.font = ThemeUIFonts.Get();
        _resultText.resizeTextForBestFit = true;
        _resultText.resizeTextMinSize = 20; _resultText.resizeTextMaxSize = 36;
        var resOl = resGo.GetComponent<UnityEngine.UI.Outline>();
        resOl.effectColor = new Color(0f, 0f, 0f, 0.85f);
        resOl.effectDistance = new Vector2(1.5f, 1.5f);
        var resSh = resGo.GetComponent<UnityEngine.UI.Shadow>();
        resSh.effectColor = new Color(0f, 0f, 0f, 0.5f);
        resSh.effectDistance = new Vector2(1f, -1f);
        _resultText.gameObject.SetActive(false);

        // ═══════════════════════════════════════════════════════════
        // 容器 — 节点在一层, 神经线在另一层 (节点上层, 线下层)
        // ═══════════════════════════════════════════════════════════
        var nodeContGo = new GameObject("Spots", typeof(RectTransform));
        nodeContGo.transform.SetParent(_overlay, false);
        _spotContainer = nodeContGo.GetComponent<RectTransform>();
        _spotContainer.anchorMin = new Vector2(0.5f, 0.5f);
        _spotContainer.anchorMax = new Vector2(0.5f, 0.5f);
        _spotContainer.sizeDelta = new Vector2(540, 480);
        _spotContainer.anchoredPosition = Vector2.zero;

        // 神经线容器 — 在节点容器下方一层 (SetAsFirstSibling 在 spotContainer 前)
        var wireContGo = new GameObject("Wires", typeof(RectTransform));
        wireContGo.transform.SetParent(_overlay, false);
        _wireContainer = wireContGo.GetComponent<RectTransform>();
        _wireContainer.anchorMin = new Vector2(0.5f, 0.5f);
        _wireContainer.anchorMax = new Vector2(0.5f, 0.5f);
        _wireContainer.sizeDelta = new Vector2(540, 480);
        _wireContainer.anchoredPosition = Vector2.zero;
        _wireContainer.SetAsFirstSibling();  // 最底层

        // 生成路径 & 节点 (用 override 参数, 让教程模式降难度)
        _pathCount = Random.Range(minSpotsOverride, maxSpotsOverride + 1);
        _path = new List<int>();
        for (int i = 0; i < _pathCount; i++) _path.Add(i);
        // 打乱路径 — 但不能让相邻节点距离过近 (防止短线太难看)
        ShufflePathWithDistance(_path);

        // GraphicRaycaster
        if (_canvas != null && _canvas.GetComponent<GraphicRaycaster>() == null)
            _canvas.gameObject.AddComponent<GraphicRaycaster>();

        // 预生成 Sprites
        int nodeSize = 96;
        var nodeSprite = MakeTechNodeSprite(nodeSize);
        _coreDim = MakeTechCoreSprite(nodeSize, DemonEyeState.Dim);
        _coreLit = MakeTechCoreSprite(nodeSize, DemonEyeState.Lit);
        _coreErr = MakeTechCoreSprite(nodeSize, DemonEyeState.Err);
        _wireDim = MakeNeuralWireSprite(width: 8, lit: false);
        _wireLit = MakeNeuralWireSprite(width: 10, lit: true);

        // 环形布局 — 半径随节点数自适应, 整体收拢靠近中心 (避免大偏移散到边缘)
        //   3 节点(教学): r=90 弦长 156 > 96 ✓ / 4 节点: r=100 弦长 141 ✓ / 5-6 节点: r=110 弦长 110 ✓ 不重叠
        float angleStep = 360f / _pathCount;
        float radius = _pathCount <= 3 ? 90f : _pathCount <= 4 ? 100f : 110f;
        var center = new Vector2(270, 240);
        _nodeRTs = new RectTransform[_pathCount];

        // HUD 雷达 (最底层)
        var radarGo = new GameObject("HUD_Radar", typeof(RectTransform), typeof(Image));
        radarGo.transform.SetParent(_spotContainer, false);
        var radarRT = radarGo.GetComponent<RectTransform>();
        radarRT.anchorMin = radarRT.anchorMax = new Vector2(0, 0);
        radarRT.sizeDelta = new Vector2(540, 480);
        radarRT.anchoredPosition = Vector2.zero;
        radarRT.SetAsFirstSibling();
        var radarImg = radarGo.GetComponent<Image>();
        radarImg.sprite = MakeHUDRadarSprite(540, 480, center, radius);
        radarImg.color = Color.white;

        for (int i = 0; i < _pathCount; i++)
        {
            float baseAng = i * angleStep;
            float jitter = Random.Range(-8f, 8f);
            float angle = (baseAng - 90f + jitter) * Mathf.Deg2Rad;
            var pos = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

            // 外环层
            var spotGo = new GameObject($"Node{i}", typeof(RectTransform), typeof(Image));
            spotGo.transform.SetParent(_spotContainer, false);
            var spotRT = spotGo.GetComponent<RectTransform>();
            spotRT.anchorMin = spotRT.anchorMax = new Vector2(0, 0);
            spotRT.sizeDelta = new Vector2(nodeSize, nodeSize);
            spotRT.anchoredPosition = pos - new Vector2(nodeSize / 2f, nodeSize / 2f);
            _nodeRTs[i] = spotRT;

            var nodeImg = spotGo.GetComponent<Image>();
            nodeImg.sprite = nodeSprite;
            nodeImg.color = Color.white;
            nodeImg.raycastTarget = true;

            // 核心层 (可交互)
            var coreGo = new GameObject("Core", typeof(RectTransform), typeof(Image));
            coreGo.transform.SetParent(spotGo.transform, false);
            var coreRT = coreGo.GetComponent<RectTransform>();
            coreRT.anchorMin = Vector2.zero; coreRT.anchorMax = Vector2.one;
            coreRT.offsetMin = Vector2.zero; coreRT.offsetMax = Vector2.zero;
            var coreImg = coreGo.GetComponent<Image>();
            coreImg.sprite = _coreDim;
            coreImg.color = Color.white;
            coreImg.raycastTarget = true;

            // 给 spotGo 加 EventTrigger — 处理拖拽
            var trigger = spotGo.AddComponent<EventTrigger>();
            var entryDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            int captured = i;
            entryDown.callback.AddListener(_ => OnNodeDragStart(captured));
            trigger.triggers.Add(entryDown);

            var entryDrag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entryDrag.callback.AddListener(_ => OnNodeDragMove());
            trigger.triggers.Add(entryDrag);

            var entryUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            entryUp.callback.AddListener(_ => OnNodeDragEnd(captured));
            trigger.triggers.Add(entryUp);

            var entryExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            entryExit.callback.AddListener(_ => {
                // 如果拖出了任何节点 → 不做任何事 (让 PointerUp 在最后悬停的节点上触发)
            });
            trigger.triggers.Add(entryExit);

            _spots.Add(nodeImg);
            _irises.Add(coreImg);
            _nodeTriggers[i] = trigger;

            StartCoroutine(SpotPulse(nodeImg));
        }

        // 隐藏所有节点 raycastTarget, 直到展示完才开启 (展示阶段防误触)
        foreach (var sp in _spots) sp.raycastTarget = false;
        foreach (var iris in _irises) iris.raycastTarget = false;
        // 这里我们在 Phase 2 开始时开启, 通过 _instructionText 切到"复刻开始"时触发

        // ★ 强制刷新 canvas layout — 确保 rect.center 等坐标值已计算好
        Canvas.ForceUpdateCanvases();
    }

    void CleanupOverlay()
    {
        if (_overlay != null)
        {
            StartCoroutine(FadeOutAndDestroy(_overlay.GetComponent<CanvasGroup>(), 0.3f));
            _overlay = null;
        }
        _spots.Clear();
        _irises.Clear();
        _neuralWires.Clear();
        _tempWire = null;
        _scanline = null;
        _timerText = null;
        _instructionText = null;
        _resultText = null;
        _spotContainer = null;
        _wireContainer = null;
        _nodeRTs = null;
        _wireDim = _wireLit = _coreDim = _coreLit = _coreErr = null;
        _path = null;
    }

    /// <summary>强制清理 — 游戏状态切换时中断 QTE</summary>
    public void ForceCleanup()
    {
        _active = false;
        if (_qteCoroutine != null)
        {
            StopCoroutine(_qteCoroutine);
            _qteCoroutine = null;
        }
        if (_overlay != null)
        {
            var canvasGo = _overlay.gameObject;
            if (canvasGo != null) Destroy(canvasGo);
            _overlay = null;
        }
        _spots.Clear();
        _irises.Clear();
        _neuralWires.Clear();
        _tempWire = null;
        _scanline = null;
        _timerText = null;
        _instructionText = null;
        _resultText = null;
        _spotContainer = null;
        _wireContainer = null;
        _nodeRTs = null;
        _wireDim = _wireLit = _coreDim = _coreLit = _coreErr = null;
        _path = null;

        var hud = BioAssemblyHUD.Instance;
        if (hud != null && !hud.gameObject.activeSelf)
        {
            hud.gameObject.SetActive(true);
            hud.ForceRefresh();
        }
    }

    IEnumerator FadeIn(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; cg.alpha = t / dur; yield return null; }
        cg.alpha = 1f;
    }

    IEnumerator FadeOutAndDestroy(CanvasGroup cg, float dur)
    {
        float t = 0;
        while (t < dur) { t += Time.unscaledDeltaTime; cg.alpha = 1f - t / dur; yield return null; }
        if (cg != null && cg.gameObject != null) Destroy(cg.gameObject);
    }

    IEnumerator ScanlineAnim(RectTransform rt)
    {
        while (rt != null)
        {
            float y = Mathf.PingPong(Time.time * 350f, 520f) - 260f;
            rt.anchoredPosition = new Vector2(0, y);
            yield return null;
        }
    }

    IEnumerator SpotPulse(Image img)
    {
        var rt = img.GetComponent<RectTransform>();
        while (img != null && rt != null && img.gameObject.activeSelf)
        {
            float t = Time.time;
            float pulse = 1f + Mathf.Sin(t * 4f) * 0.08f;
            rt.localScale = new Vector3(pulse, pulse, 1f);
            yield return null;
        }
    }

    IEnumerator ResultFlash(RectTransform rt, Color baseColor)
    {
        float dur = 1.5f;
        float t = 0;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = t / dur;
            float s = 1f + Mathf.Sin(p * Mathf.PI) * 0.15f;
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    // ————————————————————————————————————————
    // 路径打乱 — 保证相邻节点距离足够远 (避免短距离线段不好看)
    // ————————————————————————————————————————
    void ShufflePathWithDistance(List<int> path)
    {
        // 简单 Fisher-Yates + 距离检查: 如果相邻节点角度差 < 30° 则重排
        for (int attempt = 0; attempt < 30; attempt++)
        {
            for (int i = path.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (path[i], path[j]) = (path[j], path[i]);
            }
            // 检查: 相邻索引差 (环形布局)
            bool ok = true;
            for (int i = 0; i < path.Count - 1; i++)
            {
                int a = path[i], b = path[i + 1];
                if (Mathf.Abs(a - b) <= 1 && Mathf.Abs(path.Count - Mathf.Abs(a - b)) > 4)
                {
                    ok = false; break;
                }
            }
            if (ok) break;
        }
    }

    // ————————————————————————————————————————
    // Sprite 生成
    // ————————————————————————————————————————
    static Sprite MakeTechNodeSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        tex.filterMode = FilterMode.Bilinear;
        float cx = size / 2f, cy = size / 2f;
        float rOut = size / 2f - 1;
        float rRing = rOut * 0.92f;
        float rEye  = rOut * 0.60f;
        float rInner = rOut * 0.28f;

        float[,] horns = { { -135f, -45f }, { 45f, 135f } };

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (ang < 0) ang += 360;

                Color c = Color.clear;

                for (int h = 0; h < 2; h++)
                {
                    float a0 = horns[h, 0], a1 = horns[h, 1];
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float centerAng = (h == 0) ? (sign > 0 ? 45f : 135f) : (sign > 0 ? 315f : 225f);
                        float aDist = Mathf.Min(Mathf.Abs(ang - centerAng), 360 - Mathf.Abs(ang - centerAng));
                        if (aDist < 10f && dist > rRing && dist < rOut + 10f)
                        {
                            float hornAlpha = Mathf.Clamp01((rOut + 10f - dist) / 10f);
                            float hornR = 0.45f + 0.30f * Mathf.Sin(ang * 3f + 1.5f);
                            c = new Color(hornR, 0.08f, 0.18f + 0.20f * Mathf.Sin(ang * 2f), hornAlpha * 0.95f);
                            break;
                        }
                    }
                    if (c != Color.clear) break;
                }

                if (c == Color.clear && dist <= rRing && dist >= rRing - 3)
                {
                    float grad = Mathf.Sin(ang * 4f) * 0.3f + 0.7f;
                    c = new Color(0.55f * grad, 0.05f, 0.28f * grad, 0.92f);
                }
                if (c == Color.clear && dist <= rRing - 3 && dist >= rEye)
                {
                    float bloodWave = Mathf.Sin(ang * 6f + dist * 0.3f) * 0.5f + 0.5f;
                    float bloodAlpha = 0.35f + 0.35f * bloodWave;
                    c = new Color(0.38f + 0.25f * bloodWave, 0.06f + 0.04f * bloodWave, 0.18f + 0.10f * bloodWave, bloodAlpha);
                }
                if (c == Color.clear && dist <= rEye && dist >= rInner)
                {
                    float speckle = Mathf.Sin(dx * 0.4f + dy * 0.3f) * 0.5f + 0.5f;
                    c = new Color(0.35f + 0.10f * speckle, 0.32f + 0.10f * speckle, 0.45f + 0.12f * speckle, 0.55f);
                }
                if (c == Color.clear && dist <= rInner)
                    c = new Color(0.13f, 0.15f, 0.24f, 0.92f);

                pixels[y * size + x] = c;
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeTechCoreSprite(int size, DemonEyeState state)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        tex.filterMode = FilterMode.Bilinear;
        float cx = size / 2f, cy = size / 2f;
        float rOut = size / 2f - 1;
        float rGlow = rOut * 0.65f;
        float rSoft = rOut * 0.38f;
        float rHard = rOut * 0.22f;

        Color glowColor, hardColor;
        switch (state)
        {
            case DemonEyeState.Lit:
                glowColor = new Color(0.10f, 0.85f, 0.65f);
                hardColor = new Color(0.40f, 1f, 0.80f);
                break;
            case DemonEyeState.Err:
                glowColor = new Color(0.95f, 0.18f, 0.28f);
                hardColor = new Color(1f, 0.10f, 0.15f);
                break;
            default:
                glowColor = new Color(0.35f, 0.15f, 0.50f);
                hardColor = new Color(0.25f, 0.12f, 0.38f);
                break;
        }

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);

                Color c = Color.clear;

                if (dist <= rHard)
                {
                    if (state == DemonEyeState.Dim)
                        c = new Color(0.08f, 0.02f, 0.15f, 1f);
                    else if (state == DemonEyeState.Err)
                        c = new Color(hardColor.r, hardColor.g * 0.8f, hardColor.b * 0.8f, 1f);
                    else
                    {
                        float center = 1f - Mathf.Clamp01(dist / rHard);
                        c = Color.Lerp(hardColor, new Color(1f, 1f, 1f), center * 0.7f);
                    }
                }
                else if (dist <= rSoft)
                {
                    float t = Mathf.Clamp01((dist - rHard) / (rSoft - rHard));
                    if (state == DemonEyeState.Dim)
                    {
                        float wave = Mathf.Sin(ang * 5f + dist * 1.2f) * 0.3f + 0.7f;
                        c = Color.Lerp(new Color(0.15f, 0.06f, 0.28f, 0.9f), glowColor, t * 0.4f) * wave;
                        c.a = 0.65f * (1f - t);
                    }
                    else
                    {
                        float pulse = Mathf.Sin(ang * 6f + dist * 2f) * 0.15f + 0.85f;
                        c = new Color(glowColor.r * pulse * 0.7f, glowColor.g * pulse * 0.7f, glowColor.b * pulse * 0.7f, (1f - t) * 0.8f);
                    }
                }
                else if (dist <= rGlow)
                {
                    float a = (1f - Mathf.Clamp01(dist / rGlow));
                    float ringWave = Mathf.Sin(ang * 3f) * 0.2f + 0.8f;
                    c = new Color(glowColor.r, glowColor.g, glowColor.b, a * 0.45f * ringWave);
                }
                if (state == DemonEyeState.Lit && dist <= rSoft * 0.8f)
                {
                    bool onCross = (Mathf.Abs(dx) < 1.5f && Mathf.Abs(dy) < rSoft * 0.7f) ||
                                   (Mathf.Abs(dy) < 1.5f && Mathf.Abs(dx) < rSoft * 0.7f);
                    if (onCross) c = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - dist / rSoft));
                }

                pixels[y * size + x] = c;
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    /// <summary>神经线 Sprite — 细长发光青条, 中间亮边缘渐隐, lit=true 更亮更粗</summary>
    static Sprite MakeNeuralWireSprite(int width, bool lit)
    {
        int w = 256;    // 长度: 256px (拉伸时沿 x 方向)
        int h = width * 3;  // 高度 = 宽度 * 3 (给边缘渐隐留空间)
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[w * h];
        float cy = h / 2f;
        float coreHalf = width / 2f;  // 实心核心半宽
        float glowHalf = coreHalf * 3f;  // 光晕半宽

        Color coreCol = lit ? new Color(0.40f, 1f, 0.80f) : new Color(0.15f, 0.85f, 0.65f);
        Color glowCol = lit ? new Color(0.25f, 0.9f, 0.70f) : new Color(0.10f, 0.70f, 0.55f);

        for (int y = 0; y < h; y++)
        {
            float dy = y - cy;
            float d = Mathf.Abs(dy);
            Color rowCol;
            if (d <= coreHalf)
            {
                rowCol = coreCol;
            }
            else if (d <= glowHalf)
            {
                float t = (d - coreHalf) / (glowHalf - coreHalf);
                float alpha = Mathf.Clamp01(1f - t * t) * 0.6f;
                rowCol = new Color(glowCol.r, glowCol.g, glowCol.b, alpha);
            }
            else
            {
                rowCol = Color.clear;
            }

            // 起点/终点的淡出 (避免硬切)
            for (int x = 0; x < w; x++)
            {
                float edgeX = Mathf.Min(x, w - 1 - x) / 10f;  // 两端 10px 淡出
                float xFade = Mathf.Clamp01(edgeX);
                Color c = rowCol;
                c.a *= xFade;
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite MakeHUDRadarSprite(int w, int h, Vector2 radarCenter, float nodeRadius)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color[w * h];
        tex.filterMode = FilterMode.Bilinear;

        float[] rings = { nodeRadius * 0.50f, nodeRadius * 0.80f, nodeRadius * 1.08f };

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x - radarCenter.x, dy = y - radarCenter.y;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (ang < 0) ang += 360;

                Color c = Color.clear;

                if (dist <= rings[0] + 1.5f && dist >= rings[0] - 1.5f)
                    c = new Color(0.10f, 0.78f, 0.62f, 0.22f);
                else if (dist <= rings[1] + 1.5f && dist >= rings[1] - 1.5f)
                    c = new Color(0.10f, 0.78f, 0.62f, 0.14f);
                else if (dist <= rings[2] + 2f && dist >= rings[2] - 2f)
                    c = new Color(0.10f, 0.78f, 0.62f, 0.40f);

                float radialTickR = rings[2] + 8f;
                if (dist <= radialTickR + 1f && dist >= radialTickR - 1f)
                {
                    float tickAng = Mathf.Repeat(ang, 10f);
                    if (tickAng < 1.8f)
                        c = new Color(0.10f, 0.78f, 0.62f, 0.30f);
                }

                float crossSize = 18f;
                if ((Mathf.Abs(dx) < 1f && dx >= 0 && dy >= -1f && dy < crossSize) ||
                    (Mathf.Abs(dy) < 1f && dy >= 0 && dx >= -1f && dx < crossSize))
                    c = new Color(0.10f, 0.78f, 0.62f, 0.30f);

                pixels[y * w + x] = c;
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    // ————————————————————————————————————————
    void PlaySfx(string name, float volume = 1f, float pitch = -1f)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(name, volume, pitch);
    }

    void Vibe(int durationMs)
    {
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }
}
