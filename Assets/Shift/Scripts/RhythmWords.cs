using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal enum RhythmLanguage { Korean, English, Japanese, Chinese }

    internal sealed class RhythmWords : IDisposable
    {
        private static readonly string[] NativeNames = { "한국어", "English", "日本語", "简体中文" };
        private static readonly string[] Cultures = { "ko-KR", "en-US", "ja-JP", "zh-CN" };

        private static readonly string[][] SystemFonts =
        {
            new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" },
            new[] { "Segoe UI", "Helvetica", "Noto Sans" },
            new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" },
            new[] { "Microsoft YaHei UI", "Microsoft YaHei", "DengXian", "SimSun", "PingFang SC", "Noto Sans CJK SC" }
        };

        private readonly Dictionary<string, string[]> cells = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly Font[] fonts = new Font[NativeNames.Length];
        private readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        public RhythmLanguage Language { get; set; }

        public RhythmWords(TextAsset strings)
        {
            foreach (string line in strings.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                string[] row = line.TrimEnd('\r').Split('\t');
                if (row.Length != NativeNames.Length + 1 || !cells.TryAdd(row[0], row))
                    Debug.LogError($"번역 행의 언어 수 또는 키를 확인해 주세요: {row[0]}");
            }
        }

        public string Get(string key, params object[] args)
        {
            if (!cells.TryGetValue(key, out string[] row))
            {
                if (warned.Add(key))
                    Debug.LogWarning($"번역 키를 찾지 못했습니다: {key}");
                return key;
            }

            string value = row[(int)Language + 1].Replace("\\n", "\n");
            return args.Length == 0 ? value : string.Format(CultureInfo.GetCultureInfo(Cultures[(int)Language]), value, args);
        }

        public string GetOrDefault(string key, string fallback) => cells.ContainsKey(key) ? Get(key) : fallback;

        public Font SystemFont(RhythmLanguage language)
        {
            int index = (int)language;
            if (fonts[index] == null)
            {
                var candidates = new List<string>(SystemFonts[index]);
                foreach (string[] fallback in SystemFonts)
                    candidates.AddRange(fallback);
                candidates.Add("Arial");
                fonts[index] = Font.CreateDynamicFontFromOSFont(candidates.ToArray(), 24);
            }

            return fonts[index];
        }

        public static string NativeName(int index) => NativeNames[index];

        public static string KeyName(Key key) => key switch
        {
            Key.LeftShift => "L SHIFT",
            Key.RightShift => "R SHIFT",
            Key.Space => "SPACE",
            _ => Keyboard.current != null && Keyboard.current[key] != null ? Keyboard.current[key].displayName.ToUpperInvariant()
                : key.ToString().ToUpperInvariant()
        };

        public void Dispose()
        {
            foreach (Font font in fonts)
                if (font != null)
                    UnityEngine.Object.Destroy(font);
        }
    }
}
