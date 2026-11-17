using UnityEngine;

namespace Shift
{
    internal static class RhythmMusic
    {
        public const float MenuBeatSeconds = 0.6f;
        // Two simple chord shapes keep the generated music subordinate to the click track.
        private static readonly float[] Notes = { 130.81f, 164.81f, 196f, 220f, 110f, 130.81f, 164.81f, 196f };

        public static AudioClip Track(BoxFoldingRun run, bool click)
        {
            float[] samples = new float[run.EndSample];
            for (int beat = -BoxFoldingRun.BeatsPerBox; beat < run.TotalBeats; beat++)
            {
                bool accent = beat % BoxFoldingRun.BeatsPerBox == 0;
                int start = run.SampleAt(beat);
                int length = run.SampleAt(beat + 1) - start;
                if (click)
                    AddTone(samples, start, length, run.SampleRate, accent ? 1175f : 784f, 0.65f, 85f, 0.055f);
                else if (beat >= 0)
                    AddTone(samples, start, length, run.SampleRate, Notes[beat % Notes.Length],
                        accent ? 0.24f : 0.17f, 7f, 0.34f);
            }

            return Create(click ? "Rhythm Machine Metronome" : "Rhythm Machine Work Loop", run.SampleRate, samples);
        }

        public static AudioClip Menu(int rate)
        {
            int stride = Mathf.RoundToInt(rate * MenuBeatSeconds);
            float[] samples = new float[stride * Notes.Length];
            for (int i = 0; i < Notes.Length; i++)
                AddTone(samples, i * stride, stride, rate, Notes[i], 0.18f, 6f, 0.42f);
            return Create("Rhythm Machine Menu Loop", rate, samples);
        }

        public static AudioClip PreviewClick(int rate)
        {
            var samples = new float[Mathf.RoundToInt(rate * 0.07f)];
            AddTone(samples, 0, samples.Length, rate, 990f, 0.65f, 70f, 0.07f);
            return Create("Rhythm Machine Effect Preview", rate, samples);
        }

        public static AudioClip TimingLoop(int rate)
        {
            var samples = new float[Mathf.RoundToInt(rate * MenuBeatSeconds)];
            AddTone(samples, 0, samples.Length, rate, 990f, 0.65f, 70f, 0.07f);
            return Create("Rhythm Machine Timing Preview", rate, samples);
        }

        private static void AddTone(float[] samples, int start, int window, int rate, float frequency, float amplitude, float decay, float seconds)
        {
            int length = Mathf.Min(window, Mathf.RoundToInt(rate * seconds));
            for (int index = 0; index < length; index++)
            {
                float time = (float)index / rate;
                float release = Mathf.Clamp01((length - index) / (rate * 0.012f));
                float envelope = Mathf.Min(1f, time * 1000f) * Mathf.Exp(-decay * time) * release;
                samples[start + index] += amplitude * envelope * Mathf.Sin(2f * Mathf.PI * frequency * time);
            }
        }

        private static AudioClip Create(string name, int rate, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
