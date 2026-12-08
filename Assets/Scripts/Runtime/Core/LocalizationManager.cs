using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// 轻量多语言词库层 (中文 + 英语)。
/// 词库: Resources/Localization/ui_strings.csv — 每行 "zh,en" (CSV 引号转义, zh 列即 key)。
/// 两级翻译: ① 精确匹配 (静态文案) ② 模板匹配 ("HP {0}/{1}" 类动态拼接串, 运行时正则反解参数后套英文模板)。
/// 未命中的串原样返回 (中文兜底), 因此词库可以增量补齐, 永不白屏。
/// 语言偏好沿用项目既有的 LocalizationData.UseEnglish (PlayerPrefs["PT_UseEnglish"]) — 设置页按钮已接好。
/// </summary>
public static class LocalizationManager
{
        public const string LangZh = "zh";
        public const string LangEn = "en";

        static string _lang;
        static Dictionary<string, string> _exact = new Dictionary<string, string>();     // zh → en
        static List<Tmpl> _tmpl = new List<Tmpl>();                                      // 模板按长度降序, 长模板优先防误吞
        static bool _loaded;

        struct Tmpl
        {
            public Regex re;      // 由 "HP {0}/{1}" 推导: ^HP\s(.+?)/(.+?)$
            public string en;     // 英文模板 "HP {0}/{1}"
            public string zh;     // 中文模板 (调试用)
        }

        /// <summary>当前语言 ("zh"/"en") — 跟随 LocalizationData.UseEnglish</summary>
        public static string Lang
        {
            get { Ensure(); return _lang; }
        }

        public static bool IsEn
        {
            get { return Lang == LangEn; }
        }

        static void Ensure()
        {
            if (_lang == null || _lang != (LocalizationData.UseEnglish ? LangEn : LangZh))
                _lang = LocalizationData.UseEnglish ? LangEn : LangZh;
            if (!_loaded) Load();
        }

        /// <summary>加载词库 (Resources/Localization/ui_strings.csv), 失败静默 — T() 全部原样返回中文</summary>
        public static void Load()
        {
            _loaded = true;
            _exact.Clear();
            _tmpl.Clear();
            try
            {
                var ta = Resources.Load<TextAsset>("Localization/ui_strings");
                if (ta == null) return;
                ParseCsv(ta.text);
            }
            catch (Exception ex)
            {
                LogHelper.Warn($"[L10n] 词库加载失败: {ex.Message}");
            }
        }

        /// <summary>切换语言 (委托给 LocalizationData.UseEnglish 并持久化)。返回 true 表示语言发生了变化。</summary>
        public static bool SetLanguage(string lang)
        {
            Ensure();
            bool toEn = lang == LangEn;
            if (toEn == LocalizationData.UseEnglish) return false;
            LocalizationData.UseEnglish = toEn;
            PlayerPrefs.SetInt("PT_UseEnglish", toEn ? 1 : 0);
            PlayerPrefs.Save();
            _lang = toEn ? LangEn : LangZh;
            return true;
        }

        /// <summary>切换到另一种语言 (zh↔en)。返回 true 表示发生了变化。</summary>
        public static bool Toggle()
        {
            return SetLanguage(IsEn ? LangZh : LangEn);
        }

        /// <summary>
        /// 翻译入口。幂等: 传英文串进来原样返回。
        /// ① 精确匹配 ② 模板匹配 ({N} 占位串, 按长度降序防短模板吞长串) ③ 兜底原样返回
        /// </summary>
        public static string T(string zh)
        {
            return TInner(zh, 0);
        }

        /// <summary>depth: 模板参数递归层数限制 (0=入口, 1=参数最多再翻一层, 防循环)</summary>
        static string TInner(string zh, int depth)
        {
            if (string.IsNullOrEmpty(zh)) return zh;
            Ensure();
            if (!IsEn || _exact.Count == 0 && _tmpl.Count == 0) return zh;

            string en;
            if (_exact.TryGetValue(zh, out en)) return en;

            for (int i = 0; i < _tmpl.Count; i++)
            {
                var m = _tmpl[i].re.Match(zh);
                if (!m.Success) continue;
                try
                {
                    var args = new object[m.Groups.Count - 1];
                    for (int g = 0; g < args.Length; g++)
                    {
                        var raw = m.Groups[g + 1].Value;
                        // 参数若是中文串 (怪物名/来源名/楼层名等) 再翻一层; 数字/英文原样返回
                        if (depth == 0 && raw.Length > 0 && Regex.IsMatch(raw, @"[\u4e00-\u9fa5]"))
                            args[g] = TInner(raw, 1);
                        else
                            args[g] = raw;
                    }
                    return string.Format(_tmpl[i].en, args);
                }
                catch { return zh; }
            }
            return zh;
        }

        // ═══ CSV 解析: 支持 "引号内逗号/换行/"" 转义" ═══
        static void ParseCsv(string text)
        {
            var rows = SplitCsvRows(text);
            for (int r = 0; r < rows.Count; r++)
            {
                var cols = rows[r];
                if (cols == null || cols.Count < 2) continue;
                string zh = cols[0], en = cols[1];
                if (string.IsNullOrEmpty(zh) || zh.StartsWith("# ")) continue;   // "# " 注释/表头行 ("#tag" 词条不受影响)
                if (en == null) en = "";
                if (en.Length == 0) continue;                                    // 未翻译条目 → 中文兜底
                if (zh.Contains("{") && en.Contains("{"))
                {
                    // 模板条目: "HP {0}/{1}" → ^HP (.+?)/(.+?)$
                    string pattern = Regex.Escape(zh);
                    pattern = Regex.Replace(pattern, @"\\\{\d+\\\}", "(.+?)");
                    try
                    {
                        _tmpl.Add(new Tmpl { re = new Regex("^" + pattern + "$", RegexOptions.Compiled), en = en, zh = zh });
                    }
                    catch { /* 非法正则跳过 */ }
                }
                else
                {
                    _exact[zh] = en;
                }
            }
            // 长模板优先 — 防止 "ATK {0}" 吞掉 "ATK {0} · DEF {1} · EP {2}"
            _tmpl.Sort((a, b) => b.zh.Length.CompareTo(a.zh.Length));
        }

        static List<List<string>> SplitCsvRows(string text)
        {
            var result = new List<List<string>>();
            var cur = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool inQuote = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuote)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; }
                        else inQuote = false;
                    }
                    else sb.Append(c);
                }
                else
                {
                    if (c == '"') inQuote = true;
                    else if (c == ',') { cur.Add(sb.ToString()); sb.Length = 0; }
                    else if (c == '\r') { /* skip */ }
                    else if (c == '\n')
                    {
                        cur.Add(sb.ToString()); sb.Length = 0;
                        result.Add(cur); cur = new List<string>();
                    }
                    else sb.Append(c);
                }
            }
            if (sb.Length > 0 || cur.Count > 0) { cur.Add(sb.ToString()); result.Add(cur); }
            return result;
        }
    }
