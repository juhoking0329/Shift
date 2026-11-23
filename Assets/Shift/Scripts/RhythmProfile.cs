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

        public int Master = 80;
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
                    Master = defaults.Master;
                    Music = defaults.Music;
                    Effects = defaults.Effects;
                    mutedChannels = defaults.mutedChannels;
                    break;
                case RhythmSettingsTab.Input:
                    Left = defaults.Left;
                    Right = defaults.Right;
                    Stamp = defaults.Stamp;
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
            options.Master = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Master", options.Master), 0, 100);
            options.Music = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Music", options.Music), 0, 100);
            options.Effects = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Effects", options.Effects), 0, 100);
            int legacyTiming = Mathf.Clamp(PlayerPrefs.GetInt(LegacyTimingKey, 0), -300, 300);
            options.timingTenths = Mathf.Clamp(PlayerPrefs.GetInt(TimingKey, legacyTiming * 10), -3000, 3000);
            options.mutedChannels = PlayerPrefs.GetInt(Prefix + "MutedChannels", 0);
            options.ReduceFlash = PlayerPrefs.GetInt(Prefix + "ReduceFlash", 1) != 0;
            int language = PlayerPrefs.GetInt(Prefix + "Language", (int)options.Language);
            if (language >= 0 && language < 4)
                options.Language = (RhythmLanguage)language;
            options.Left = ReadKey("Left", options.Left);
            options.Right = ReadKey("Right", options.Right);
            options.Stamp = ReadKey(LegacyStampBinding, options.Stamp);
            if (options.Left == options.Right || options.Left == options.Stamp || options.Right == options.Stamp)
                options.SetFoldingPreset(false);

            return options;
        }

        public void Save()
        {
            PlayerPrefs.SetInt(Prefix + "Master", Master);
            PlayerPrefs.SetInt(Prefix + "Music", Music);
            PlayerPrefs.SetInt(Prefix + "Effects", Effects);
            PlayerPrefs.SetInt(TimingKey, timingTenths);
            PlayerPrefs.SetInt(Prefix + "MutedChannels", mutedChannels);
            PlayerPrefs.SetInt(Prefix + "ReduceFlash", ReduceFlash ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Language", (int)Language);
            PlayerPrefs.SetInt(Prefix + "Left", (int)Left);
            PlayerPrefs.SetInt(Prefix + "Right", (int)Right);
            PlayerPrefs.SetInt(Prefix + LegacyStampBinding, (int)Stamp);
            PlayerPrefs.Save();
        }

        public bool TryBind(int slot, Key key)
        {
            if (!AvailableKey(key) || (slot != 0 && key == Left)
                || (slot != 1 && key == Right) || (slot != 2 && key == Stamp))
                return false;

            switch (slot)
            {
                case 0: Left = key; break;
                case 1: Right = key; break;
                case 2: Stamp = key; break;
                default: return false;
            }
            return true;
        }

        public void AdjustTiming(int tenths) => timingTenths = Mathf.Clamp(timingTenths + tenths, -3000, 3000);

        public bool Muted(int channel) => (mutedChannels & (1 << channel)) != 0;

        public void SetMuted(int channel, bool value)
        {
            int mask = 1 << channel;
            mutedChannels = value ? mutedChannels | mask : mutedChannels & ~mask;
        }

        public void SetFoldingPreset(bool alternate)
        {
            Left = alternate ? Key.F : Key.LeftShift;
            Right = alternate ? Key.J : Key.RightShift;
            if (Stamp == Left || Stamp == Right)
                Stamp = Key.Space;
        }

        private static Key ReadKey(string name, Key fallback)
        {
            Key key = (Key)PlayerPrefs.GetInt(Prefix + name, (int)fallback);
            return AvailableKey(key) ? key : fallback;
        }

        private static bool AvailableKey(Key key)
        {
            return System.Enum.IsDefined(typeof(Key), key)
                && key is not (Key.None or Key.Escape or Key.Enter or Key.NumpadEnter or Key.Backspace or Key.Tab
                    or Key.LeftArrow or Key.RightArrow or Key.UpArrow or Key.DownArrow or Key.N or Key.T);
        }
    }

    internal static class RhythmProgress
    {
        private const string TutorialKey = "Shift.Prototype.TutorialComplete";
        private const string IntroKey = "Shift.Prototype.TutorialSeen";

        public static bool TutorialCompleted => PlayerPrefs.GetInt(TutorialKey, 0) != 0;
        public static bool TutorialSeen => PlayerPrefs.GetInt(IntroKey, 0) != 0 || TutorialCompleted;

        public static void FinishTutorial(bool completed)
        {
            PlayerPrefs.SetInt(IntroKey, 1);
            if (completed)
                PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
        }

        public static bool Perfect(int stage) => PlayerPrefs.GetInt(PerfectKey(stage), 0) != 0;
        public static bool Cleared(int stage) => Perfect(stage) || PlayerPrefs.GetInt(ClearKey(stage), 0) != 0;
        public static float Best(int stage) => Perfect(stage) ? 100f : PlayerPrefs.GetFloat(BestKey(stage), -1f);

        public static void Record(int stage, BoxFoldingRun result)
        {
            PlayerPrefs.SetFloat(BestKey(stage), Mathf.Max(Best(stage), result.DeliveryPercent));
            if (result.Cleared)
                PlayerPrefs.SetInt(ClearKey(stage), 1);
            if (result.PerfectRun)
                PlayerPrefs.SetInt(PerfectKey(stage), 1);
            PlayerPrefs.Save();
        }

        private static string PerfectKey(int stage) => $"Shift.Prototype.Perfect.{stage}";
        private static string ClearKey(int stage) => $"Shift.Progress.Cleared.{stage}";
        private static string BestKey(int stage) => $"Shift.Progress.Best.{stage}";
    }
}
