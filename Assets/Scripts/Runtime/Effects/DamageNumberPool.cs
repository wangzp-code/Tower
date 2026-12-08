using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class DamageNumberPool : SingletonBase<DamageNumberPool>
{
    Canvas _canvas;
    readonly List<FloatingText> _pool = new List<FloatingText>();

    class FloatingText
    {
        public GameObject go;
        public Text text;
        public RectTransform rt;
        public float timer;
        public float duration;
        public Vector2 velocity;
        public Color startColor;
    }

    protected override void Awake()
    {
        base.Awake();
    }

    void Start()
    {
        _canvas = FindObjectOfType<Canvas>();
    }

    public void Spawn(string text, Color color, bool large = false)
    {
        if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
        if (_canvas == null) return;

        var ft = GetFromPool();
        ft.text.text = text;
        ft.text.fontSize = large ? 32 : 18;
        ft.startColor = color;
        ft.text.color = color;
        ft.timer = 0f;
        ft.duration = large ? 1.6f : 1.2f;
        ft.rt.anchoredPosition = new Vector2(
            Random.Range(-80f, 80f),
            Random.Range(100f, 200f)
        );
        // 暴击飘字更慢更高 — 让玩家看清暴击
        ft.velocity = large
            ? new Vector2(Random.Range(-15f, 15f), 55f)
            : new Vector2(Random.Range(-20f, 20f), 80f);
        ft.go.SetActive(true);

        // 发光 Shadow — 按颜色语义匹配
        var glowShadow = ft.go.GetComponent<UnityEngine.UI.Shadow>();
        if (glowShadow != null)
        {
            // 金色暴击用金色发光, 红色伤害用红发光, 治疗用绿发光
            if (color.r > 0.85f && color.g > 0.6f && color.b < 0.5f)
                glowShadow.effectColor = ParasiteTowerColorScheme.TextCritGoldGlow;
            else if (color.r > 0.7f && color.g < 0.4f)
                glowShadow.effectColor = ParasiteTowerColorScheme.TextCriticalGlow;
            else if (color.g > 0.6f && color.r < 0.3f)
                glowShadow.effectColor = ParasiteTowerColorScheme.TextBrightGlow;
            else
                glowShadow.effectColor = new Color(1, 1, 1, large ? 0.28f : 0.18f);
            glowShadow.effectDistance = large ? new Vector2(2f, 2f) : new Vector2(1.5f, 1.5f);
        }
    }

    public void SpawnDamage(int amount, bool crit)
    {
        // 暴击 = 金色 + 大字号 + 慢飘 (与普通白色快速飘字语义区分)
        Color c = crit
            ? ParasiteTowerColorScheme.WarningYellow  // 金色暴击
            : Color.white;
        string txt = crit ? $"★ -{amount}!" : $"-{amount}";
        Spawn(txt, c, crit);
    }

    public void SpawnHeal(int amount)
    {
        Spawn($"+{amount}", new Color(0f, 1f, 0.6f), false);
    }

    public void SpawnPollution(float amount)
    {
        if (amount > 0)
            Spawn($"+{amount:F0}辐", new Color(0.78f, 0.70f, 0.38f), false);
    }

    FloatingText GetFromPool()
    {
        foreach (var ft in _pool)
        {
            if (!ft.go.activeSelf) return ft;
        }

        var go = new GameObject("FloatTxt", typeof(RectTransform), typeof(Text), typeof(Outline), typeof(UnityEngine.UI.Shadow));
        go.transform.SetParent(_canvas.transform, false);
        var t = go.GetComponent<Text>();
        // 统一走 ThemeUIFonts,保证中文字体覆盖一致
        t.font = ThemeUIFonts.Get(18);
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        go.GetComponent<Outline>().effectDistance = new Vector2(1, 1);
        go.GetComponent<UnityEngine.UI.Shadow>().effectColor = new Color(1, 1, 1, 0.18f);
        go.GetComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(1.5f, 1.5f);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(150, 40);

        var ft2 = new FloatingText { go = go, text = t, rt = rt };
        _pool.Add(ft2);
        return ft2;
    }

    void Update()
    {
        foreach (var ft in _pool)
        {
            if (!ft.go.activeSelf) continue;

            ft.timer += Time.deltaTime;
            float progress = ft.timer / ft.duration;

            if (progress >= 1f)
            {
                ft.go.SetActive(false);
                continue;
            }

            ft.rt.anchoredPosition += ft.velocity * Time.deltaTime;
            ft.velocity.y -= 120f * Time.deltaTime;

            var c = ft.startColor;
            c.a = 1f - progress;
            ft.text.color = c;

            float scale = progress < 0.1f ? Mathf.Lerp(0.5f, 1.2f, progress / 0.1f) :
                          progress < 0.2f ? Mathf.Lerp(1.2f, 1f, (progress - 0.1f) / 0.1f) : 1f;
            ft.rt.localScale = Vector3.one * scale;
        }
    }

    protected override void OnDestroy()
    {
        foreach (var ft in _pool)
        {
            if (ft.go != null) Destroy(ft.go);
        }
        _pool.Clear();
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        foreach (var ft in _pool)
        {
            if (ft.go != null) ft.go.SetActive(false);
        }
        base.OnDisable();
    }
}
