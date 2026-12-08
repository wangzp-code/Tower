using UnityEngine;

/// <summary>
/// 主题字体加载：优先 Resources，其次系统中文字体。
/// 同时提供 EmojiFont —— 专用于只显示 emoji 的 Text 组件。
/// Legacy UI.Text 一个组件只能有一个 Font，无法 fallback，
/// 所以所有 emoji-only Text（slot icon / combo icon）必须显式用 EmojiFont。
/// </summary>
public static class ThemeUIFonts
{
    static Font _cached;
    static Font _emojiCached;

    static readonly string[] PreferredFonts =
    {
        "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei UI",
        "Noto Sans CJK SC", "Source Han Sans SC", "Arial Unicode MS",
        "Roboto", "Arial"
    };

    static readonly string[] PreferredEmojiFonts =
    {
        "Apple Color Emoji",       // macOS / iOS
        "Segoe UI Emoji",          // Windows
        "Noto Color Emoji",        // Android / Linux
        "Noto Emoji",              // 黑白 fallback
        "Symbola"                  // 终极 fallback
    };

    public static Font Get(int size = 16)
    {
        if (_cached != null) return _cached;

        Font mainFont = null;

        // 1) Resources 优先
        var themeFont = Resources.Load<Font>("Fonts/ThemeFont");
        if (themeFont != null) mainFont = themeFont;

        // 2) 否则系统字体
        if (mainFont == null)
        {
            foreach (var name in PreferredFonts)
            {
                var f = Font.CreateDynamicFontFromOSFont(name, size);
                if (f != null) { mainFont = f; break; }
            }
        }
        if (mainFont == null)
        {
            var all = Font.GetOSInstalledFontNames();
            if (all.Length > 0)
                mainFont = Font.CreateDynamicFontFromOSFont(all[0], size);
        }

        _cached = mainFont;
        return _cached;
    }

    /// <summary>
    /// Emoji 专用字体。用于只显示 emoji 字符（ DEF ATK ）的 Text 组件。
    /// 不要给中英文混合的 Text 用这个 — 它不支持中文。
    /// </summary>
    public static Font GetEmoji(int size = 24)
    {
        if (_emojiCached != null) return _emojiCached;

        Font emojiFont = null;

        foreach (var name in PreferredEmojiFonts)
        {
            var f = Font.CreateDynamicFontFromOSFont(name, size);
            if (f != null) { emojiFont = f; break; }
        }

        if (emojiFont == null) emojiFont = Get(size);  // 退回到主字体（可能显示方块）

        _emojiCached = emojiFont;
        return emojiFont;
    }
}
