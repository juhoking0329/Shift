using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal sealed class RhythmOptions
    {
        private const string Prefix = "Shift.Options.";
        private const string LegacyTimingKey = "Shift.Prototype.TimingOffsetMs";
        private const string TimingKey = Prefix + "TimingOffsetTenthsMs";
        private const string LegacyStampBinding = "Tape";

        public int Master = 100;
        public int Background = 80;
        public int Music = 70;
        public int Effects = 90;
        private int timingTenths;
        private int mutedChannels;
        public double TimingOffset
        {
            get => timingTenths / 10.0;
            set => timingTenths = Mathf.Clamp((int)System.Math.Round(value * 10), -3000, 3000);
        }
        public RhythmLanguage Language = RhythmLanguage.English;
        public bool ReduceFlash = true;
        public Key Left = Key.LeftShift;
        public Key Right = Key.RightShift;
        public Key Stamp = Key.Space;
        public Key AlternateLeft = Key.F;
        public Key AlternateRight = Key.J;
        public Key AlternateStamp = Key.G;

        public RhythmOptions Copy() => (RhythmOptions)MemberwiseClone();

        public void ResetTab(RhythmSettingsTab tab)
        {
            var defaults = new RhythmOptions();
            switch (tab)
            {
                case RhythmSettingsTab.Timing:
                    timingTenths = defaults.timingTenths;
                    break;
                case RhythmSettingsTab.Audio:
                    Background = defaults.Background;
                    Music = defaults.Music;
                    Effects = defaults.Effects;
                    Master = defaults.Master;
                    mutedChannels = defaults.mutedChannels;
                    break;
                case RhythmSettingsTab.Input:
                    Left = defaults.Left;
                    Right = defaults.Right;
                    Stamp = defaults.Stamp;
                    AlternateLeft = defaults.AlternateLeft;
                    AlternateRight = defaults.AlternateRight;
                    AlternateStamp = defaults.AlternateStamp;
                    break;
                case RhythmSettingsTab.Other:
                    Language = defaults.Language;
                    ReduceFlash = defaults.ReduceFlash;
                    break;
            }
        }

        public static RhythmOptions Load()
        {
            var options = new RhythmOptions();
            options.Master = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "MasterVolume", options.Master), 0, 100);
            int oldBackground = PlayerPrefs.GetInt(Prefix + "Master", options.Background);
            options.Background = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Background", oldBackground), 0, 100);
            options.Music = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Music", options.Music), 0, 100);
            options.Effects = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Effects", options.Effects), 0, 100);
            int legacyTiming = Mathf.Clamp(PlayerPrefs.GetInt(LegacyTimingKey, 0), -300, 300);
            options.timingTenths = Mathf.Clamp(PlayerPrefs.GetInt(TimingKey, legacyTiming * 10), -3000, 3000);
            int oldMutes = PlayerPrefs.GetInt(Prefix + "MutedChannels", 0);
            options.mutedChannels = PlayerPrefs.GetInt(Prefix + "VolumeMutes", (oldMutes & 7) << 1);
            options.ReduceFlash = PlayerPrefs.GetInt(Prefix + "ReduceFlash", 1) != 0;
            int language = PlayerPrefs.GetInt(Prefix + "Language", (int)options.Language);
            if (language >= 0 && language < 4)
                options.Language = (RhythmLanguage)language;
            options.Left = ReadKey("Left", options.Left);
            options.Right = ReadKey("Right", options.Right);
            options.Stamp = ReadKey(LegacyStampBinding, options.Stamp);
            if (options.Left == options.Right || options.Left == options.Stamp || options.Right == options.Stamp)
                options.ResetTab(RhythmSettingsTab.Input);
            Key alternateLeft = ReadKey("AlternateLeft", Key.F, allowUnbound: true);
            Key alternateRight = ReadKey("AlternateRight", Key.J, allowUnbound: true);
            Key alternateStamp = ReadKey("AlternateStamp", Key.G, allowUnbound: true);
            options.AlternateLeft = options.AlternateRight = options.AlternateStamp = Key.None;
            options.TryBind(3, alternateLeft);
            options.TryBind(4, alternateRight);
            options.TryBind(5, alternateStamp);

            return options;
        }

        public void Save()
        {
            PlayerPrefs.SetInt(Prefix + "MasterVolume", Master);
            PlayerPrefs.SetInt(Prefix + "Background", Background);
            PlayerPrefs.SetInt(Prefix + "Music", Music);
            PlayerPrefs.SetInt(Prefix + "Effects", Effects);
            PlayerPrefs.SetInt(TimingKey, timingTenths);
            PlayerPrefs.SetInt(Prefix + "VolumeMutes", mutedChannels);
            PlayerPrefs.SetInt(Prefix + "ReduceFlash", ReduceFlash ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Language", (int)Language);
            PlayerPrefs.SetInt(Prefix + "Left", (int)Left);
            PlayerPrefs.SetInt(Prefix + "Right", (int)Right);
            PlayerPrefs.SetInt(Prefix + LegacyStampBinding, (int)Stamp);
            PlayerPrefs.SetInt(Prefix + "AlternateLeft", (int)AlternateLeft);
            PlayerPrefs.SetInt(Prefix + "AlternateRight", (int)AlternateRight);
            PlayerPrefs.SetInt(Prefix + "AlternateStamp", (int)AlternateStamp);
            PlayerPrefs.Save();
        }

        public bool TryBind(int slot, Key key)
        {
            if (!AvailableKey(key)) return false;
            for (int index = 0; index < 6; index++)
                if (slot != index && KeyAt(index) == key)
                    return false;

            switch (slot)
            {
                case 0: Left = key; break;
                case 1: Right = key; break;
                case 2: Stamp = key; break;
                case 3: AlternateLeft = key; break;
                case 4: AlternateRight = key; break;
                case 5: AlternateStamp = key; break;
                default: return false;
            }
            return true;
        }

        public void AdjustTiming(int tenths) => timingTenths = Mathf.Clamp(timingTenths + tenths, -3000, 3000);

        public bool Muted(int channel) => (mutedChannels & (1 << channel)) != 0;

        public float MixVolume(int channel, int volume) =>
            Muted(0) || Muted(channel) ? 0f : Master * volume / 10000f;

        public void SetMuted(int channel, bool value)
        {
            int mask = 1 << channel;
            mutedChannels = value ? mutedChannels | mask : mutedChannels & ~mask;
        }

        public Key KeyAt(int index) => index switch
        {
            0 => Left, 1 => Right, 2 => Stamp,
            3 => AlternateLeft, 4 => AlternateRight, 5 => AlternateStamp,
            _ => Key.None
        };

        private static Key ReadKey(string name, Key fallback, bool allowUnbound = false)
        {
            Key key = (Key)PlayerPrefs.GetInt(Prefix + name, (int)fallback);
            return AvailableKey(key) || (allowUnbound && key == Key.None) ? key : fallback;
        }

        private static bool AvailableKey(Key key)
        {
            return System.Enum.IsDefined(typeof(Key), key)
                && key is not (Key.None or Key.Escape or Key.Enter or Key.NumpadEnter or Key.Backspace or Key.Tab
                    or Key.LeftArrow or Key.RightArrow or Key.UpArrow or Key.DownArrow or Key.N or Key.T);
        }
    }

    internal sealed class RhythmProgress
    {
        private const int BossStage = 5;
        private const int LastBonusStage = 10;
        private const string HiddenStageKey = "Shift.Progress.HiddenStage";
        internal const int FirstHiddenStage = BossStage + 1;
        private const string TutorialKey = "Shift.Prototype.TutorialComplete";
        private const string IntroKey = "Shift.Prototype.TutorialSeen";
        private static readonly RhythmProgress Easy = new RhythmProgress("Shift.");
        private static readonly RhythmProgress Hard = new RhythmProgress("Shift.Hard.");
        private readonly string prefix;

        private RhythmProgress(string prefix) => this.prefix = prefix;

        internal static RhythmProgress ForMode(bool hard) => hard ? Hard : Easy;
        private string HighestUnlockedStageKey => prefix + "Progress.HighestUnlockedStage";
        private string PendingUnlockStageKey => prefix + "Progress.PendingUnlockStage";

        public static bool TutorialCompleted => PlayerPrefs.GetInt(TutorialKey, 0) != 0;
        public static bool TutorialSeen => PlayerPrefs.GetInt(IntroKey, 0) != 0 || TutorialCompleted;

        public static void FinishTutorial(bool completed)
        {
            PlayerPrefs.SetInt(IntroKey, 1);
            if (completed)
                PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
        }

        private int HighestUnlockedStage => PlayerPrefs.GetInt(HighestUnlockedStageKey, 1);

        // 보스 이후 스테이지는 클리어가 아니라 스테이지 선택의 숨은 버튼으로만 열리며 두 모드가 함께 씁니다.
        public bool IsStageUnlocked(int stage) => stage >= 1 && (stage <= BossStage
            ? stage <= HighestUnlockedStage
            : stage <= LastBonusStage && stage <= PlayerPrefs.GetInt(HiddenStageKey, 0));

        internal static void UnlockHiddenStage(int stage)
        {
            if (stage <= PlayerPrefs.GetInt(HiddenStageKey, 0)) return;
            PlayerPrefs.SetInt(HiddenStageKey, Mathf.Min(stage, LastBonusStage));
            PlayerPrefs.Save();
        }

        public int PendingUnlock(int stageCount)
        {
            int next = HighestUnlockedStage + 1;
            return next > 1 && next <= Mathf.Min(stageCount, BossStage) && Cleared(next - 1) ? next : 0;
        }

        internal static void RestoreStageProgress(int stageCount)
        {
            Easy.RestoreLegacyUnlocks(stageCount);
            const string imported = "Shift.Progress.ImportedHardResults";
            if (PlayerPrefs.GetInt(imported, 0) != 0)
                return;

            for (int stage = 1; stage <= stageCount; stage++)
            {
                string last = Hard.LastGrade(stage);
                if (last == null && !Hard.Cleared(stage)) continue;
                string grade = Hard.ClearGrade(stage);
                if (grade != null)
                {
                    if (GradeRank(grade) > GradeRank(Easy.ClearGrade(stage)))
                        PlayerPrefs.SetString(Easy.GradeKey(stage), grade);
                    PlayerPrefs.SetInt(Easy.ClearKey(stage), 1);
                }
                PlayerPrefs.SetFloat(Easy.BestKey(stage), Mathf.Max(Easy.Best(stage), Hard.Best(stage)));
                if (Hard.Perfect(stage)) PlayerPrefs.SetInt(Easy.PerfectKey(stage), 1);
                if (last != null && !PlayerPrefs.HasKey(Easy.LastGradeKey(stage)))
                    PlayerPrefs.SetString(Easy.LastGradeKey(stage), last);
            }
            Easy.StoreUnlock(Hard.HighestUnlockedStage);
            PlayerPrefs.SetInt(imported, 1);
            PlayerPrefs.Save();
        }

        private void RestoreLegacyUnlocks(int stageCount)
        {
            if (PlayerPrefs.HasKey(HighestUnlockedStageKey)) return;

            int highestUnlocked = 1;
            for (int stage = stageCount; stage >= 1; stage--)
            {
                if (!Cleared(stage)) continue;
                highestUnlocked = Mathf.Min(stage + 1, stageCount);
                break;
            }
            UnlockThrough(highestUnlocked);
        }

        public void UnlockThrough(int stage)
        {
            StoreUnlock(stage);
            if (this == Hard) Easy.StoreUnlock(stage);
            PlayerPrefs.Save();
        }

        internal static void UnlockEverything(int stageCount)
        {
            if (stageCount < 1) return;

            for (int stage = 1; stage <= stageCount; stage++)
            {
                if (!Easy.Cleared(stage)) PlayerPrefs.SetInt(Easy.ClearKey(stage), 1);
                if (!Hard.Cleared(stage)) PlayerPrefs.SetInt(Hard.ClearKey(stage), 1);
            }
            // Hard also raises Easy's unlock boundary and saves both modes once.
            Hard.UnlockThrough(stageCount);
            UnlockHiddenStage(stageCount);
        }

        private void StoreUnlock(int stage)
        {
            PlayerPrefs.SetInt(HighestUnlockedStageKey, Mathf.Max(HighestUnlockedStage, stage));
            if (PlayerPrefs.GetInt(PendingUnlockStageKey, 0) <= HighestUnlockedStage)
                PlayerPrefs.DeleteKey(PendingUnlockStageKey);
        }

        public bool Perfect(int stage) => PlayerPrefs.GetInt(PerfectKey(stage), 0) != 0;
        public bool Cleared(int stage) => Best(stage) >= BoxFoldingRun.ClearPercent || PlayerPrefs.GetInt(ClearKey(stage), 0) != 0;
        public float Best(int stage) => Perfect(stage) ? 100f : PlayerPrefs.GetFloat(BestKey(stage), -1f);

        public string ClearGrade(int stage)
        {
            if (!Cleared(stage)) return null;
            if (Perfect(stage)) return "Perfect";
            string saved = PlayerPrefs.GetString(GradeKey(stage), "C");
            string fromBest = GradeFromPercent(Best(stage));
            return GradeRank(fromBest) > GradeRank(saved) ? fromBest : saved;
        }

        internal string LastGrade(int stage) => PlayerPrefs.HasKey(LastGradeKey(stage))
            ? PlayerPrefs.GetString(LastGradeKey(stage)) : Best(stage) >= 0f ? ClearGrade(stage) ?? "F" : null;

        internal static string GradeFor(BoxFoldingRun run) => run.PerfectRun ? "Perfect" :
            run.AllPerfectJudgements ? "S" : GradeFromPercent(run.DeliveryPercent);

        private static string GradeFromPercent(float percent) => percent switch
        {
            >= 95f => "A+",
            >= 85f => "A",
            >= 80f => "B+",
            >= 70f => "B",
            >= BoxFoldingRun.ClearPercent => "C",
            _ => "F"
        };

        private static int GradeRank(string grade) => grade switch
        {
            "Perfect" => 7,
            "S" => 6,
            "A+" => 5,
            "A" => 4,
            "B+" => 3,
            "B" => 2,
            "C" => 1,
            _ => 0
        };

        public bool Record(int stage, int stageCount, BoxFoldingRun result)
        {
            bool improved = StoreResult(stage, stageCount, result);
            if (this == Hard) Easy.StoreResult(stage, stageCount, result);
            PlayerPrefs.Save();
            return improved;
        }

        private bool StoreResult(int stage, int stageCount, BoxFoldingRun result)
        {
            string previous = ClearGrade(stage);
            string earned = GradeFor(result);
            bool improved = result.Cleared && GradeRank(earned) > GradeRank(previous);
            PlayerPrefs.SetFloat(BestKey(stage), Mathf.Max(Best(stage), result.DeliveryPercent));
            PlayerPrefs.SetString(LastGradeKey(stage), earned);
            if (result.Cleared)
            {
                PlayerPrefs.SetInt(ClearKey(stage), 1);
                PlayerPrefs.SetString(GradeKey(stage), improved ? earned : previous);
                if (stage < Mathf.Min(stageCount, BossStage) && !IsStageUnlocked(stage + 1))
                    PlayerPrefs.SetInt(PendingUnlockStageKey, stage + 1);
            }
            if (result.PerfectRun)
                PlayerPrefs.SetInt(PerfectKey(stage), 1);
            return improved;
        }

#if UNITY_EDITOR
        public void RecordPerfect(int stage)
        {
            StorePerfect(stage);
            if (this == Hard) Easy.StorePerfect(stage);
            PlayerPrefs.Save();
        }

        private void StorePerfect(int stage)
        {
            PlayerPrefs.SetInt(PerfectKey(stage), 1);
            PlayerPrefs.SetInt(ClearKey(stage), 1);
            PlayerPrefs.SetFloat(BestKey(stage), 100f);
            PlayerPrefs.SetString(GradeKey(stage), "Perfect");
            PlayerPrefs.SetString(LastGradeKey(stage), "Perfect");
        }

        public void ClearStageRecords(int stageCount)
        {
            PlayerPrefs.SetInt(HighestUnlockedStageKey, 1);
            PlayerPrefs.DeleteKey(PendingUnlockStageKey);
            PlayerPrefs.DeleteKey(HiddenStageKey);
            for (int stage = 1; stage <= stageCount; stage++)
            {
                PlayerPrefs.DeleteKey(GradeKey(stage));
                PlayerPrefs.DeleteKey(LastGradeKey(stage));
                PlayerPrefs.DeleteKey(PerfectKey(stage));
                PlayerPrefs.DeleteKey(ClearKey(stage));
                PlayerPrefs.DeleteKey(BestKey(stage));
            }
            PlayerPrefs.Save();
        }
#endif

        private string GradeKey(int stage) => $"{prefix}Progress.ClearGrade.{stage}";
        private string LastGradeKey(int stage) => $"{prefix}Progress.LastGrade.{stage}";
        private string PerfectKey(int stage) => $"{prefix}Prototype.Perfect.{stage}";
        private string ClearKey(int stage) => $"{prefix}Progress.Cleared.{stage}";
        private string BestKey(int stage) => $"{prefix}Progress.Best.{stage}";
    }
}
