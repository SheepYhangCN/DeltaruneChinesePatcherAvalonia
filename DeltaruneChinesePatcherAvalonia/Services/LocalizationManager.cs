using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 本地化服务：解析 loc.csv（四种语言 en / zh_CN / zh_TW / ja），
/// 提供 Translate(key) 与运行时切换语言的能力。
/// </summary>
public static class LocalizationManager
{
    public const string DefaultLocale = "zh_CN";
    public static readonly string[] LocaleColumns = ["en", "zh_CN", "zh_TW", "ja"];

    static readonly Dictionary<string, Dictionary<string, string>> _table = new();
    static string _locale = DefaultLocale;

    /// <summary>语言切换后触发（UI 据此重载文本）。</summary>
    public static event Action? LocaleChanged;

    public static string Locale
    {
        get => _locale;
        set
        {
            if (value != _locale && _table.ContainsKey(value))
            {
                _locale = value;
                LocaleChanged?.Invoke();
            }
        }
    }

    public static IReadOnlyList<string> AvailableLocales => LocaleColumns;

    static LocalizationManager()
    {
        Load();
    }

    static void Load()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("DeltaruneChinesePatcherAvalonia.Localization.loc.csv");
        if (stream == null)
        {
            // 兜底：从文件系统读取（开发时）
            var fallback = Path.Combine(AppContext.BaseDirectory, "Localization", "loc.csv");
            if (File.Exists(fallback))
            {
                LoadFromText(File.ReadAllText(fallback));
            }
            return;
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        LoadFromText(reader.ReadToEnd());
    }

    static void LoadFromText(string text)
    {
        var rows = ParseCsv(text);
        foreach (var column in LocaleColumns)
        {
            _table[column] = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        bool first = true;
        foreach (var row in rows)
        {
            if (first) { first = false; continue; } // header
            if (row.Count < 5) continue;
            var key = row[0].Trim();
            if (key.Length == 0) continue;
            for (int i = 0; i < LocaleColumns.Length; i++)
            {
                var value = row[i + 1].Replace("\\n", "\n").Trim();
                _table[LocaleColumns[i]][key] = value;
            }
        }
    }

    /// <summary>
    /// 简易 CSV 解析：支持引号包裹、引号内逗号、双引号转义。
    /// 逐行解析（本文件中的换行均以字面 \n 存在于单元格内，故按行切分是安全的）。
    /// </summary>
    static List<List<string>> ParseCsv(string text)
    {
        var result = new List<List<string>>();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0) continue;

            var row = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            sb.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        row.Add(sb.ToString());
                        sb.Clear();
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
            }
            row.Add(sb.ToString());
            result.Add(row);
        }
        return result;
    }

    public static string Translate(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;
        if (_table.TryGetValue(_locale, out var current) && current.TryGetValue(key, out var v) && v.Length > 0)
            return v;
        // fallback zh_CN → en
        if (_table.TryGetValue(DefaultLocale, out var fallback) && fallback.TryGetValue(key, out var v2) && v2.Length > 0)
            return v2;
        if (_table.TryGetValue("en", out var en) && en.TryGetValue(key, out var v3) && v3.Length > 0)
            return v3;
        return key;
    }

    /// <summary>按系统语言初始化（zh_TW/zh_HK/zh_MO → 繁中，zh* → 简中，其余按语言代码匹配）。</summary>
    public static void InitFromSystem()
    {
        var culture = CultureInfo.CurrentUICulture;
        var name = culture.Name;
        if (name is "zh_TW" or "zh_HK" or "zh_MO")
        {
            Locale = "zh_TW";
        }
        else if (culture.TwoLetterISOLanguageName == "zh" || name is "zh_CN" or "zh_SG")
        {
            Locale = "zh_CN";
        }
        else if (culture.TwoLetterISOLanguageName == "ja")
        {
            Locale = "ja";
        }
        else if (_table.ContainsKey(name))
        {
            Locale = name;
        }
        else
        {
            Locale = "en";
        }
    }

    /// <summary>locLanguageName 对应的语言显示名。</summary>
    public static string GetLanguageDisplayName(string locale)
    {
        var key = "locLanguageName";
        if (_table.TryGetValue(locale, out var t) && t.TryGetValue(key, out var v))
            return v;
        return locale;
    }
}
