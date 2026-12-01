using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Shift
{
    internal sealed class RhythmLyrics
    {
        private const int LanguageCount = 4;
        private readonly Dictionary<int, StringBuilder[]> stages = new Dictionary<int, StringBuilder[]>();

        internal RhythmLyrics(TextAsset source)
        {
            if (source == null) return;
            using var reader = new StringReader(source.text);
            StringBuilder[] current = null;
            int lineNumber = 0;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                if (line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]") &&
                    int.TryParse(line.Substring(1, line.Length - 2), out int stage) && stage > 0)
                {
                    current = new StringBuilder[LanguageCount];
                    for (int index = 0; index < LanguageCount; index++)
                        current[index] = new StringBuilder();
                    stages[stage] = current;
                    continue;
                }

                string[] columns = line.Split('\t');
                if (columns.Length != 1 && columns.Length != LanguageCount)
                {
                    Debug.LogError($"{source.name}:{lineNumber}: 가사는 한 칸 또는 네 칸이어야 합니다.", source);
                    continue;
                }
                if (current == null) continue;
                for (int index = 0; index < LanguageCount; index++)
                {
                    current[index].Append(columns.Length == 1 ? columns[0] : columns[index]);
                    current[index].Append('\n');
                }
            }
        }

        internal string Get(int stage, RhythmLanguage language)
        {
            int index = (int)language;
            return index >= 0 && index < LanguageCount && stages.TryGetValue(stage, out var lyrics)
                ? lyrics[index].ToString().Trim('\n') : string.Empty;
        }
    }
}
