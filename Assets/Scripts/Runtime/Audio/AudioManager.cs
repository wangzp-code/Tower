using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class AudioManager : SingletonBase<AudioManager>
{
    const int SfxPoolSize = 5;
    const float CrossfadeDuration = 2f;
    const float DefaultDuckFactor = 0.5f;   // ★ SFX 时 BGM 压制减轻 (0.3→0.5): 整体听感更响, BGM 不被音效压没
    const float SfxRateLimitWindow = 0.05f;

    float _masterVol = 1f;
    float _bgmVol = 1f;   // ★ BGM 默认拉满 (0.7→0.9→1.0): 用户连续反馈背景音乐太小, Unity AudioSource volume 上限即 1.0
    float _sfxVol = 1f;

    AudioSource _bgmSourceA;
    AudioSource _bgmSourceB;
    AudioSource _activeBgmSource;
    AudioSource _uiSfxSource;
    AudioSource _sfxPrimary;
    AudioSource[] _sfxPool;
    int _sfxPoolIdx;

    // ★ 污染紧张层 — 程序化生成的不和谐氛围循环, 污染越高音量越大 (悬疑→激进渐进)
    AudioSource _tensionLowSrc;
    AudioSource _tensionHighSrc;
    float _tensionLowCur, _tensionHighCur;
    float _lastTensionCheck = -999f;

    readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> _lastPlayTimes = new Dictionary<string, float>();
    readonly List<float> _duckRequests = new List<float>();
    Coroutine _bgmCoroutine;
    bool _bgmPlaying;
    Coroutine _duckCoroutine;

    static readonly HashSet<string> UiSfxNames = new HashSet<string>
    {
        "click", "error"
    };

    static readonly HashSet<string> RateLimitedSfx = new HashSet<string>
    {
        "move", "hit", "type"
    };

    static readonly Dictionary<string, float> SfxRateLimits = new Dictionary<string, float>
    {
        { "move", 0.06f },
        { "hit", 0.04f },
        { "type", 0.045f }   // 打字机哒哒声 — 限频防爆音
    };

    static readonly Dictionary<CompleteGameSystem.RunScreen, int> ScreenBgmMap
        = new Dictionary<CompleteGameSystem.RunScreen, int>
        {
            { CompleteGameSystem.RunScreen.MainMenu, 0 },
            { CompleteGameSystem.RunScreen.CharacterSelect, 0 },
            { CompleteGameSystem.RunScreen.Exploration, 1 },
            { CompleteGameSystem.RunScreen.Combat, 2 },
            { CompleteGameSystem.RunScreen.Victory, 0 },
            { CompleteGameSystem.RunScreen.Defeat, 2 },
            { CompleteGameSystem.RunScreen.RunEnd, 0 },
            { CompleteGameSystem.RunScreen.GameOver, 0 },
            { CompleteGameSystem.RunScreen.Ending, 0 },
            { CompleteGameSystem.RunScreen.StageTransition, 1 },
        };

    void Awake()
    {
        base.Awake();
        LoadVolumeSettings();
        InitAudioSources();
        GenerateAllClips();
        InitTensionLayer();
    }

    /// <summary>紧张氛围层 — 两段程序化循环: 低音悬疑 (污染>0 渐入) + 高音激进 (污染>45% 渐入)</summary>
    void InitTensionLayer()
    {
        if (_tensionLowSrc != null) _tensionLowSrc.clip = MakeTensionLoop("tension_low", false);
        if (_tensionHighSrc != null) _tensionHighSrc.clip = MakeTensionLoop("tension_high", true);
    }

    void Update()
    {
        // ★ 污染紧张度: 0% 静谧 → 低音悬疑渐入 → 45%+ 高音激进层叠加, 污染越高越压抑急促
        if (Time.unscaledTime - _lastTensionCheck < 0.2f) return;
        _lastTensionCheck = Time.unscaledTime;
        float pollution01 = Mathf.Clamp01((GameManager.Instance?.Player?.pollution ?? 0f) / 100f);
        UpdateTensionLayer(pollution01);
    }

    void UpdateTensionLayer(float p01)
    {
        float baseVol = 0.35f + 0.65f * _bgmVol;   // 跟随 BGM 音量滑条
        float lowTarget = p01 * 0.5f * baseVol;
        float highTarget = Mathf.Clamp01((p01 - 0.45f) / 0.55f) * 0.55f * baseVol;
        UpdateTensionSource(_tensionLowSrc, ref _tensionLowCur, lowTarget);
        UpdateTensionSource(_tensionHighSrc, ref _tensionHighCur, highTarget);
    }

    void UpdateTensionSource(AudioSource src, ref float cur, float target)
    {
        if (src == null) return;
        if (target > 0.001f)
        {
            if (!src.isPlaying) { cur = 0f; src.volume = 0f; src.Play(); }
            cur = Mathf.Lerp(cur, target, 0.18f);   // 每 0.2s 平滑逼近, ~1.5s 渐入
            src.volume = cur;
        }
        else if (src.isPlaying)
        {
            cur = Mathf.Lerp(cur, 0f, 0.22f);
            src.volume = cur;
            if (cur < 0.01f) { src.Stop(); src.volume = 0f; cur = 0f; }
        }
    }

    void LoadVolumeSettings()
    {
        _masterVol = PlayerPrefs.GetFloat("PT_MasterVol", 1f);
        _bgmVol = PlayerPrefs.GetFloat("PT_BGMVol", 1f);
        // ★ 一次性迁移: 旧版默认 0.7 / 上版 0.9 均视为玩家未调过音量, 统一提升到满值 1.0
        //   (用户连续反馈 BGM 太小 — 软件层 AudioSource volume 已到 Unity 上限)
        if (Mathf.Approximately(_bgmVol, 0.7f) || Mathf.Approximately(_bgmVol, 0.9f))
        {
            _bgmVol = 1f;
            PlayerPrefs.SetFloat("PT_BGMVol", _bgmVol);
            PlayerPrefs.Save();
        }
        _sfxVol = PlayerPrefs.GetFloat("PT_SFXVol", 1f);
        AudioListener.volume = _masterVol;
    }

    void InitAudioSources()
    {
        _bgmSourceA = gameObject.AddComponent<AudioSource>();
        _bgmSourceA.loop = true;
        _bgmSourceA.playOnAwake = false;
        _bgmSourceA.volume = 0f;

        _bgmSourceB = gameObject.AddComponent<AudioSource>();
        _bgmSourceB.loop = true;
        _bgmSourceB.playOnAwake = false;
        _bgmSourceB.volume = 0f;

        _activeBgmSource = _bgmSourceA;

        _uiSfxSource = gameObject.AddComponent<AudioSource>();
        _uiSfxSource.loop = false;
        _uiSfxSource.playOnAwake = false;
        _uiSfxSource.volume = _sfxVol;

        _sfxPool = new AudioSource[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
        {
            _sfxPool[i] = gameObject.AddComponent<AudioSource>();
            _sfxPool[i].loop = false;
            _sfxPool[i].playOnAwake = false;
            _sfxPool[i].volume = _sfxVol;
        }
        _sfxPrimary = _sfxPool[0];

        _tensionLowSrc = gameObject.AddComponent<AudioSource>();
        _tensionLowSrc.loop = true;
        _tensionLowSrc.playOnAwake = false;
        _tensionLowSrc.volume = 0f;

        _tensionHighSrc = gameObject.AddComponent<AudioSource>();
        _tensionHighSrc.loop = true;
        _tensionHighSrc.playOnAwake = false;
        _tensionHighSrc.volume = 0f;

        bgmSource = _bgmSourceA;
        sfxSource = _sfxPrimary;
    }

    [Header("Audio Sources")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    [Header("BGM")]
    public AudioClip[] bgmTracks;

    [Header("SFX")]
    public AudioClip[] sfxClips;

    #region Procedural Clip Generation

    static float SoftLimit(float sample, float ceiling = 0.95f)
    {
        if (Mathf.Abs(sample) <= ceiling) return sample;
        float sign = Mathf.Sign(sample);
        float overflow = Mathf.Abs(sample) - ceiling;
        return sign * (ceiling + overflow * 0.15f);
    }

    static AudioClip MakeTone(string name, float freq, float duration, float volume = 0.15f)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = Mathf.Lerp(volume, 0.01f, t / duration);
            // ★ 谐波增厚: 纯正弦偏"电子提示音", 叠加 2/3 次谐波 → 器官共鸣质感, 贴血肉主题
            float s = (Mathf.Sin(2f * Mathf.PI * freq * t)
                       + 0.35f * Mathf.Sin(2f * Mathf.PI * freq * 2f * t)
                       + 0.12f * Mathf.Sin(2f * Mathf.PI * freq * 3f * t)) * envelope;
            data[i] = SoftLimit(s);
        }
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeSweep(string name, float f1, float f2, float duration, float volume = 0.2f)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float ratio = t / duration;
            float freq = f1 * Mathf.Pow(f2 / f1, ratio);
            float envelope = Mathf.Lerp(volume, 0.01f, ratio);
            // ★ 同步谐波增厚
            float s = (Mathf.Sin(2f * Mathf.PI * freq * t)
                       + 0.35f * Mathf.Sin(2f * Mathf.PI * freq * 2f * t)
                       + 0.12f * Mathf.Sin(2f * Mathf.PI * freq * 3f * t)) * envelope;
            data[i] = SoftLimit(s);
        }
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeChord(string name, float[] freqs, float duration, float volume = 0.1f)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        float[] data = new float[samples];
        float perNote = volume / freqs.Length;
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = Mathf.Lerp(1f, 0.01f, t / duration);
            float sum = 0f;
            foreach (float f in freqs)
            {
                sum += Mathf.Sin(2f * Mathf.PI * f * t);
                // ★ 和弦音符也叠谐波 — 亮而不薄
                sum += 0.30f * Mathf.Sin(2f * Mathf.PI * f * 2f * t);
            }
            float s = sum * perNote * envelope;
            data[i] = SoftLimit(s);
        }
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeNoise(string name, float duration, float volume = 0.1f)
    {
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = Mathf.Lerp(volume, 0.01f, t / duration);
            float s = (Random.value * 2f - 1f) * envelope;
            data[i] = SoftLimit(s);
        }
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>机械键盘"哒"声 — 噪声脆响 + 高频ping, 极快衰减 (打字机音效用)</summary>
    static AudioClip MakeTypeClick(string name, float volume = 0.11f)
    {
        int sampleRate = 44100;
        float duration = 0.03f;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        float[] data = new float[samples];
        float clickFreq = 1900f + Random.value * 500f;   // 每次启动微随机, 键帽质感
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 140f);
            float s = (Random.value * 2f - 1f) * 0.55f + Mathf.Sin(2f * Mathf.PI * clickFreq * t) * 0.45f;
            data[i] = SoftLimit(s * env * volume);
        }
        clip.SetData(data, 0);
        return clip;
    }

    static float HeartThump(float t, float offset, float amp)
    {
        float lt = t - offset;
        if (lt < 0f) return 0f;
        return Mathf.Sin(2f * Mathf.PI * 55f * lt) * Mathf.Exp(-lt * 22f) * amp;
    }

    /// <summary>程序化生成 4s 无缝循环紧张氛围层.
    /// low=false: 低音悬疑层 (55/58Hz 不和谐拍频 + 心跳); low=true: 高音激进层 (小二度咆哮 + 急促击打)</summary>
    static AudioClip MakeTensionLoop(string name, bool high)
    {
        const float duration = 4f;
        int sampleRate = 44100;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[samples];

        if (!high)
        {
            // 低音悬疑: 55/58Hz 拍频 (3Hz 摆动 = 压迫感) + 每秒双跳心跳
            float[] freqs = { 55f, 58f, 110f, 165f };
            float[] amps = { 0.30f, 0.20f, 0.13f, 0.06f };
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float s = 0f;
                for (int f = 0; f < freqs.Length; f++)
                    s += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * amps[f];
                float beatT = t % 1f;
                s += HeartThump(beatT, 0f, 0.55f);
                s += HeartThump(beatT, 0.35f, 0.32f);
                data[i] = SoftLimit(s * 0.55f);
            }
        }
        else
        {
            // 高音激进: 小二度堆叠 (25Hz 差拍 = 咆哮) + 每 0.5s 一记短促击打 + 1.5Hz 慢摆动
            float[] freqs = { 233.25f, 246.5f, 466.5f, 933f };
            float[] amps = { 0.12f, 0.10f, 0.10f, 0.04f };
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float s = 0f;
                for (int f = 0; f < freqs.Length; f++)
                    s += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * amps[f];
                float stabT = t % 0.5f;
                s += Mathf.Sin(2f * Mathf.PI * 349.25f * stabT) * Mathf.Exp(-stabT * 30f) * 0.45f;
                float wobble = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 1.5f * t);
                data[i] = SoftLimit(s * wobble * 0.5f);
            }
        }

        var clip = AudioClip.Create(name, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip ConcatClips(string name, params (AudioClip clip, float delayBefore)[] parts)
    {
        int sampleRate = 44100;
        int totalSamples = 0;
        foreach (var (clip, delay) in parts)
            totalSamples = Mathf.Max(totalSamples, Mathf.CeilToInt(delay * sampleRate) + clip.samples);

        var result = AudioClip.Create(name, totalSamples, 1, sampleRate, false);
        float[] data = new float[totalSamples];
        foreach (var (clip, delay) in parts)
        {
            float[] partData = new float[clip.samples];
            clip.GetData(partData, 0);
            int offset = Mathf.CeilToInt(delay * sampleRate);
            for (int i = 0; i < partData.Length && offset + i < totalSamples; i++)
                data[offset + i] += partData[i];
        }
        for (int i = 0; i < data.Length; i++)
            data[i] = SoftLimit(data[i]);
        result.SetData(data, 0);
        return result;
    }

    void GenerateAllClips()
    {
        _clips["hit"] = MakeTone("hit", 200, 0.05f);
        _clips["crit"] = MakeSweep("crit", 400, 800, 0.15f);
        _clips["heal"] = MakeChord("heal", new[] { 600f, 750f }, 0.1f);
        _clips["death"] = MakeSweep("death", 200, 50, 0.4f);
        _clips["possess"] = ConcatClips("possess",
            (MakeSweep("p1", 200, 800, 0.3f), 0f),
            (MakeSweep("p2", 800, 400, 0.5f), 0.3f));
        _clips["move"] = MakeTone("move", 300, 0.03f);
        _clips["trait"] = MakeTone("trait", 500, 0.06f);
        _clips["comboUp"] = MakeChord("comboUp", new[] { 500f, 750f, 1000f }, 0.12f);
        _clips["comboBreak"] = MakeSweep("comboBreak", 600, 100, 0.2f);
        _clips["pickup"] = MakeChord("pickup", new[] { 800f, 1000f, 1200f }, 0.08f);
        _clips["boss"] = ConcatClips("boss",
            (MakeChord("b1", new[] { 100f, 150f, 200f }, 0.5f), 0f),
            (MakeSweep("b2", 150, 400, 0.3f), 0.3f),
            (MakeChord("b3", new[] { 200f, 300f, 400f }, 0.4f), 0.6f));
        _clips["levelUp"] = ConcatClips("levelUp",
            (MakeChord("l1", new[] { 400f, 500f, 600f }, 0.1f), 0f),
            (MakeChord("l2", new[] { 600f, 750f, 900f }, 0.15f), 0.12f),
            (MakeChord("l3", new[] { 800f, 1000f, 1200f }, 0.2f), 0.26f));
        _clips["shop"] = ConcatClips("shop",
            (MakeChord("s1", new[] { 600f, 800f }, 0.06f), 0f),
            (MakeTone("s2", 1000, 0.08f), 0.08f));
        _clips["floorUp"] = MakeSweep("floorUp", 300, 800, 0.25f);
        _clips["floorDown"] = MakeSweep("floorDown", 800, 300, 0.25f);
        _clips["alert"] = ConcatClips("alert",
            (MakeTone("a1", 600, 0.05f), 0f),
            (MakeTone("a2", 800, 0.05f), 0.08f));
        _clips["error"] = ConcatClips("error",
            (MakeTone("e1", 150, 0.1f), 0f),
            (MakeTone("e2", 100, 0.15f), 0.12f));
        _clips["defend"] = ConcatClips("defend",
            (MakeChord("d1", new[] { 400f, 500f }, 0.08f), 0f),
            (MakeNoise("d2", 0.05f), 0f));
        _clips["evade"] = MakeSweep("evade", 600, 1200, 0.1f);
        _clips["click"] = MakeTone("click", 800, 0.02f, 0.08f);
        _clips["evolve"] = ConcatClips("evolve",
            (MakeChord("ev1", new[] { 300f, 450f }, 0.15f), 0f),
            (MakeChord("ev2", new[] { 450f, 600f }, 0.15f), 0.15f),
            (MakeChord("ev3", new[] { 600f, 900f, 1200f }, 0.3f), 0.3f));
        _clips["possession_success"] = ConcatClips("possession_success",
            (MakeChord("ps1", new[] { 400f, 600f, 800f }, 0.12f), 0f),
            (MakeSweep("ps2", 500, 1000, 0.3f), 0.12f),
            (MakeChord("ps3", new[] { 600f, 900f, 1200f }, 0.2f), 0.4f));
        _clips["possessFail"] = ConcatClips("possessFail",
            (MakeSweep("pf1", 400, 100, 0.25f), 0f),
            (MakeNoise("pf2", 0.15f), 0.05f));

        // —— QTE 专用音效 ——
        _clips["qte_beat"] = MakeSweep("qte_beat", 120, 60, 0.15f, 0.18f);        // 心跳: 低频短促
        _clips["qte_spot_show"] = MakeTone("qte_spot_show", 880, 0.08f, 0.12f);   // 光点亮: 高音短
        _clips["qte_spot_hide"] = MakeTone("qte_spot_hide", 440, 0.06f, 0.06f);   // 光点灭: 低音更短
        _clips["qte_hit"] = ConcatClips("qte_hit",                                // 点对: 清脆叮
            (MakeTone("qh1", 1200, 0.04f, 0.15f), 0f),
            (MakeTone("qh2", 1800, 0.06f, 0.12f), 0.02f));
        _clips["qte_perfect"] = ConcatClips("qte_perfect",                        // Perfect: 三连升阶
            (MakeChord("qp1", new[] { 600f, 900f }, 0.1f, 0.15f), 0f),
            (MakeChord("qp2", new[] { 800f, 1200f }, 0.12f, 0.15f), 0.1f),
            (MakeChord("qp3", new[] { 1000f, 1500f, 2000f }, 0.25f, 0.18f), 0.24f));
        _clips["qte_timeout"] = ConcatClips("qte_timeout",                        // Timeout: 下跌+噪声
            (MakeSweep("qt1", 400, 80, 0.4f, 0.2f), 0f),
            (MakeNoise("qt2", 0.2f, 0.12f), 0.05f));

        // —— 打字机哒哒声 (开场剧情逐字显示) ——
        _clips["type"] = MakeTypeClick("type");
    }

    #endregion

    #region BGM

    static readonly string[] BgmTrackNames = {
        "Audio/bgm_dark_theme",
        "Audio/bgm_dungeon",
        "Audio/bgm_creepy",
        "Audio/bgm_boss"    // track 3: Boss 战专属曲 (仅 PlayBossBGM 手动触发, 不参与普通轮换)
    };

    AudioClip[] _bgmClips;
    int _bgmTrackIdx;

    void LoadBGMClips()
    {
        if (_bgmClips != null) return;
        _bgmClips = new AudioClip[BgmTrackNames.Length];
        // ★ 启动只加载 track 0-2 (氛围曲); 8.2MB 的 Boss 曲延迟 2 秒后台加载,
        //   避免启动首帧同步读大文件造成黑屏卡顿 (PlayBossBGM 在战斗开始后才需要它)
        for (int i = 0; i < BgmTrackNames.Length - 1; i++)
        {
            _bgmClips[i] = Resources.Load<AudioClip>(BgmTrackNames[i]);
            if (_bgmClips[i] == null)
                LogHelper.Warn($"[AudioManager] BGM clip not found: {BgmTrackNames[i]}");
        }
        StartCoroutine(PreloadBossBgmCo());
    }

    IEnumerator PreloadBossBgmCo()
    {
        yield return new WaitForSeconds(2f);  // 主菜单渲染稳定后再加载
        if (_bgmClips != null && _bgmClips.Length > 3 && _bgmClips[3] == null)
            _bgmClips[3] = Resources.Load<AudioClip>(BgmTrackNames[3]);
    }

    IEnumerator BGMCrossfadeLoop()
    {
        LoadBGMClips();
        yield return null;

        while (_bgmPlaying)
        {
            if (_bgmClips == null || _bgmClips.Length == 0)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            var currentClip = _bgmClips[_bgmTrackIdx];
            if (currentClip == null)
            {
                _bgmTrackIdx = (_bgmTrackIdx + 1) % _bgmClips.Length;
                yield return new WaitForSeconds(0.5f);
                continue;
            }

            var src = _activeBgmSource;
            bool alreadyPlaying = src != null && src.isPlaying && src.clip == currentClip;

            if (!alreadyPlaying)
            {
                src.clip = currentClip;
                src.volume = 0f;
                src.Play();
                yield return FadeBgmVolume(src, GetEffectiveBGMVolume(), CrossfadeDuration);
            }

            float holdTime = Mathf.Max(0.5f, currentClip.length - CrossfadeDuration * 2f);
            float elapsed = 0f;
            // ★ 加 src.isPlaying 条件 — Boss 切曲强制 Stop 时立即退出 hold, 而不是等满 holdTime
            while (elapsed < holdTime && _bgmPlaying && src.clip == currentClip && src.isPlaying)
            {
                elapsed += Time.deltaTime;
                src.volume = GetEffectiveBGMVolume();
                yield return null;
            }

            if (!_bgmPlaying) break;

            yield return FadeBgmVolume(src, 0f, CrossfadeDuration);

            src.Stop();
            _bgmTrackIdx = (_bgmTrackIdx + 1) % _bgmClips.Length;
            if (_bgmTrackIdx == 3) _bgmTrackIdx = 0;  // ★ Boss 曲只由 Boss 战手动触发, 轮换时跳过
        }
    }

    float GetEffectiveBGMVolume()
    {
        float minDuck = 1f;
        foreach (float f in _duckRequests)
            if (f < minDuck) minDuck = f;
        return _bgmVol * minDuck;
    }

    /// <summary>Boss 战专属 BGM — 强制切到 bgm_boss track.
    /// 立即 Stop 当前源, BGMCrossfadeLoop 协程下一帧检测到并交叉淡入 Boss 曲.</summary>
    public void PlayBossBGM()
    {
        LoadBGMClips();
        if (_bgmClips.Length < 4 || _bgmClips[3] == null) return;
        if (_bgmTrackIdx == 3) return;
        _bgmTrackIdx = 3;
        if (_activeBgmSource != null && _activeBgmSource.isPlaying)
            _activeBgmSource.Stop();
    }

    /// <summary>Boss 战结束切回战斗曲目 (track 2)</summary>
    public void StopBossBGM()
    {
        if (_bgmTrackIdx != 3) return;
        _bgmTrackIdx = 2;
        if (_activeBgmSource != null && _activeBgmSource.isPlaying)
            _activeBgmSource.Stop();
    }

    public void DuckBGM(float factor = DefaultDuckFactor, float duration = -1f)
    {
        _duckRequests.Add(factor);
        if (duration > 0f)
        {
            if (_duckCoroutine != null)
            {
                StopCoroutine(_duckCoroutine);
                _duckCoroutine = null;
            }
            _duckCoroutine = StartCoroutine(DuckTimeoutCoroutine(factor, duration));
        }
    }

    public void RestoreBGM(float factor = -1f)
    {
        if (factor < 0f)
        {
            _duckRequests.Clear();
        }
        else
        {
            _duckRequests.Remove(factor);
        }
        if (_duckRequests.Count == 0 && _duckCoroutine != null)
        {
            StopCoroutine(_duckCoroutine);
            _duckCoroutine = null;
        }
    }

    IEnumerator DuckTimeoutCoroutine(float factor, float duration)
    {
        yield return new WaitForSeconds(duration);
        _duckRequests.Remove(factor);
        _duckCoroutine = null;
    }

    IEnumerator FadeBgmVolume(AudioSource src, float targetVol, float duration)
    {
        float startVol = src.volume;
        float t = 0f;
        while (t < duration && src != null)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            src.volume = Mathf.Lerp(startVol, targetVol, p);
            yield return null;
        }
        if (src != null) src.volume = targetVol;
    }

    public void StartBGM()
    {
        if (_bgmPlaying) return;
        _bgmPlaying = true;
        _bgmTrackIdx = 0;
        _duckRequests.Clear();
        _bgmCoroutine = StartCoroutine(BGMCrossfadeLoop());
    }

    public void StopBGM()
    {
        _bgmPlaying = false;
        if (_bgmCoroutine != null)
        {
            StopCoroutine(_bgmCoroutine);
            _bgmCoroutine = null;
        }
        if (_duckCoroutine != null)
        {
            StopCoroutine(_duckCoroutine);
            _duckCoroutine = null;
        }
        if (_bgmSourceA != null) _bgmSourceA.Stop();
        if (_bgmSourceB != null) _bgmSourceB.Stop();
    }

    public void PlayBGM(int trackIndex)
    {
        if (_bgmClips == null) LoadBGMClips();
        if (_bgmClips != null && trackIndex >= 0 && trackIndex < _bgmClips.Length && _bgmClips[trackIndex] != null)
        {
            _bgmTrackIdx = trackIndex;
            CrossfadeToTrack(trackIndex);
        }
        else if (bgmTracks != null && trackIndex >= 0 && trackIndex < bgmTracks.Length && bgmSource != null)
        {
            bgmSource.clip = bgmTracks[trackIndex];
            bgmSource.Play();
        }
        else
        {
            StartBGM();
        }
    }

    public void SetScreenBGM(CompleteGameSystem.RunScreen screen)
    {
        if (ScreenBgmMap.TryGetValue(screen, out int trackIdx))
        {
            PlayBGM(trackIdx);
        }
    }

    void CrossfadeToTrack(int targetIdx)
    {
        var oldSrc = _activeBgmSource;
        var newSrc = oldSrc == _bgmSourceA ? _bgmSourceB : _bgmSourceA;

        var clip = _bgmClips != null && targetIdx < _bgmClips.Length ? _bgmClips[targetIdx] : null;
        if (clip == null) return;

        if (_bgmCoroutine != null)
        {
            StopCoroutine(_bgmCoroutine);
            _bgmCoroutine = null;
        }

        _activeBgmSource = newSrc;
        _bgmTrackIdx = targetIdx;
        _bgmCoroutine = StartCoroutine(CrossfadeCoroutine(oldSrc, newSrc, clip));
    }

    IEnumerator CrossfadeCoroutine(AudioSource oldSrc, AudioSource newSrc, AudioClip newClip)
    {
        _bgmPlaying = true;

        if (oldSrc != null && oldSrc.isPlaying)
        {
            yield return FadeBgmVolume(oldSrc, 0f, CrossfadeDuration);
            oldSrc.Stop();
        }

        newSrc.clip = newClip;
        newSrc.volume = 0f;
        newSrc.Play();
        yield return FadeBgmVolume(newSrc, GetEffectiveBGMVolume(), CrossfadeDuration);

        _bgmCoroutine = StartCoroutine(BGMCrossfadeLoop());
    }

    #endregion

    #region SFX Playback

    AudioSource GetAvailableSfxSource()
    {
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            int idx = (_sfxPoolIdx + i) % _sfxPool.Length;
            if (_sfxPool[idx] != null && !_sfxPool[idx].isPlaying)
            {
                _sfxPoolIdx = (idx + 1) % _sfxPool.Length;
                return _sfxPool[idx];
            }
        }
        var src = _sfxPool[_sfxPoolIdx];
        _sfxPoolIdx = (_sfxPoolIdx + 1) % _sfxPool.Length;
        return src;
    }

    bool IsRateLimited(string sfxName)
    {
        if (!RateLimitedSfx.Contains(sfxName)) return false;
        float limit = SfxRateLimits.TryGetValue(sfxName, out float v) ? v : SfxRateLimitWindow;
        if (_lastPlayTimes.TryGetValue(sfxName, out float lastTime))
        {
            if (Time.time - lastTime < limit) return true;
        }
        return false;
    }

    void RecordPlayTime(string sfxName)
    {
        if (RateLimitedSfx.Contains(sfxName))
            _lastPlayTimes[sfxName] = Time.time;
    }

    float RandomPitch()
    {
        return 0.88f + Random.value * 0.24f;
    }

    public void PlaySFX(string sfxName)
    {
        PlaySFX(sfxName, 1f, -1f);
    }

    public void PlaySFX(string sfxName, float volumeScale, float pitch = -1f)
    {
        if (IsRateLimited(sfxName)) return;

        if (_clips.TryGetValue(sfxName, out var clip))
        {
            AudioSource src;
            if (UiSfxNames.Contains(sfxName))
            {
                src = _uiSfxSource;
            }
            else
            {
                src = GetAvailableSfxSource();
            }

            if (src != null)
            {
                float vol = _sfxVol * Mathf.Clamp(volumeScale, 0f, 2f);
                float p = pitch > 0f ? pitch : RandomPitch();
                src.pitch = p;
                src.PlayOneShot(clip, vol);
                RecordPlayTime(sfxName);
            }
            return;
        }

        if (sfxClips != null)
        {
            foreach (var c in sfxClips)
            {
                if (c != null && c.name == sfxName)
                {
                    AudioSource src = UiSfxNames.Contains(sfxName) ? _uiSfxSource : GetAvailableSfxSource();
                    if (src != null)
                    {
                        float vol = _sfxVol * Mathf.Clamp(volumeScale, 0f, 2f);
                        float p = pitch > 0f ? pitch : RandomPitch();
                        src.pitch = p;
                        src.PlayOneShot(c, vol);
                        RecordPlayTime(sfxName);
                    }
                    return;
                }
            }
        }
    }

    public void PlaySFXIfExists(string sfxName)
    {
        if (_clips.ContainsKey(sfxName))
            PlaySFX(sfxName);
    }

    #endregion

    #region Volume Control

    public void SetMasterVolume(float volume)
    {
        _masterVol = Mathf.Clamp01(volume);
        AudioListener.volume = _masterVol;
        PlayerPrefs.SetFloat("PT_MasterVol", _masterVol);
        PlayerPrefs.Save();
    }

    public void SetBGMVolume(float volume)
    {
        _bgmVol = Mathf.Clamp01(volume);
        float eff = GetEffectiveBGMVolume();
        if (_bgmSourceA != null) _bgmSourceA.volume = _bgmSourceA.isPlaying ? eff : 0f;
        if (_bgmSourceB != null) _bgmSourceB.volume = _bgmSourceB.isPlaying ? eff : 0f;
        if (bgmSource != null) bgmSource.volume = eff;
        PlayerPrefs.SetFloat("PT_BGMVol", _bgmVol);
        PlayerPrefs.Save();
    }

    public void SetSFXVolume(float volume)
    {
        _sfxVol = Mathf.Clamp01(volume);
        if (_sfxPool != null)
        {
            foreach (var src in _sfxPool)
                if (src != null) src.volume = _sfxVol;
        }
        if (_uiSfxSource != null) _uiSfxSource.volume = _sfxVol;
        if (sfxSource != null) sfxSource.volume = _sfxVol;
        PlayerPrefs.SetFloat("PT_SFXVol", _sfxVol);
        PlayerPrefs.Save();
    }

    public float GetMasterVolume() => _masterVol;
    public float GetBGMVolume() => _bgmVol;
    public float GetSFXVolume() => _sfxVol;

    #endregion

    protected override void OnDestroy()
    {
        StopBGM();
        StopAllCoroutines();
        if (_bgmSourceA != null) _bgmSourceA.Stop();
        if (_bgmSourceB != null) _bgmSourceB.Stop();
        if (_uiSfxSource != null) _uiSfxSource.Stop();
        if (_tensionLowSrc != null) _tensionLowSrc.Stop();
        if (_tensionHighSrc != null) _tensionHighSrc.Stop();
        if (_sfxPool != null)
        {
            foreach (var src in _sfxPool)
                if (src != null) src.Stop();
        }
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        _bgmPlaying = false;
        if (_bgmCoroutine != null)
        {
            StopCoroutine(_bgmCoroutine);
            _bgmCoroutine = null;
        }
        if (_duckCoroutine != null)
        {
            StopCoroutine(_duckCoroutine);
            _duckCoroutine = null;
        }
        if (_bgmSourceA != null) _bgmSourceA.Stop();
        if (_bgmSourceB != null) _bgmSourceB.Stop();
        if (_uiSfxSource != null) _uiSfxSource.Stop();
        if (_tensionLowSrc != null) _tensionLowSrc.Stop();
        if (_tensionHighSrc != null) _tensionHighSrc.Stop();
        if (_sfxPool != null)
        {
            foreach (var src in _sfxPool)
                if (src != null) src.Stop();
        }
        base.OnDisable();
    }
}