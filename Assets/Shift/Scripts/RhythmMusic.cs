using UnityEngine;

namespace Shift
{
    internal static class RhythmMusic
    {
        public const float MenuBeatSeconds = 0.6f;
        private static WorkshopBand band;
        private static int bandRate;

        private static WorkshopBand Instruments(int rate)
        {
            if (band == null || rate != bandRate)
            {
                band = new WorkshopBand(rate);
                bandRate = rate;
            }
            return band;
        }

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
                    Instruments(run.SampleRate).WriteBeat(samples, start, length, beat, false);
            }

            return Create(click ? "Rhythm Machine Metronome" : "Rhythm Machine Work Loop", run.SampleRate, samples);
        }

        public static AudioClip ChartVoiceTrack(BoxFoldingRun run, AudioClip[] recordings, AudioClip slow, AudioClip fast)
        {
            var cues = run.Cues;
            if (recordings == null || cues.Count == 0) return null;

            int lastSample = run.SampleForTime(cues[cues.Count - 1].time + 1d);
            var samples = new float[Mathf.Min(run.EndSample, lastSample)];
            for (int index = 0; index < cues.Count; index++)
            {
                RhythmChartCue cue = cues[index];
                if (cue.kind == ChartCueKind.Stop) continue;
                int voice = (int)cue.kind;
                if (voice < 0 || voice >= recordings.Length) continue;
                AudioClip recording = cue.kind switch
                {
                    ChartCueKind.Slow when slow != null => slow,
                    ChartCueKind.Fast when fast != null => fast,
                    _ => recordings[voice]
                };
                if (recording == null) continue;
                int start = run.SampleForTime(cue.time);
                int end = index + 1 < cues.Count ? run.SampleForTime(cues[index + 1].time + .025f) : samples.Length;
                int duration = Mathf.Min(Mathf.Min(end, samples.Length) - start, Mathf.CeilToInt(recording.length * run.SampleRate));
                AddVoice(samples, start, duration, run.SampleRate, recording);
            }
            return Create("Rhythm Machine Chart Voices", run.SampleRate, samples);
        }

        private static void AddVoice(float[] track, int start, int duration, int rate, AudioClip recording)
        {
            if (start < 0 || duration <= 0) return;
            int channels = recording.channels;
            float[] audio = new float[recording.samples * channels];
            if (!recording.GetData(audio, 0)) return;

            double sampleStep = recording.frequency / (double)rate;
            int fade = Mathf.Max(1, Mathf.RoundToInt(rate * .025f));
            for (int index = 0; index < duration; index++)
            {
                double position = index * sampleStep;
                int frame = Mathf.Min((int)position, recording.samples - 1);
                int next = Mathf.Min(frame + 1, recording.samples - 1);
                float amount = (float)(position - frame);
                float sum = 0f;
                for (int channel = 0; channel < channels; channel++)
                    sum += Mathf.Lerp(audio[frame * channels + channel], audio[next * channels + channel], amount);
                float envelope = Mathf.Min(1f, (duration - index) / (float)fade);
                track[start + index] += sum / channels * envelope;
            }
        }

        public static AudioClip Menu(int rate)
        {
            int stride = Mathf.RoundToInt(rate * MenuBeatSeconds);
            const int beats = 16;
            float[] samples = new float[stride * beats];
            for (int i = 0; i < beats; i++)
                Instruments(rate).WriteBeat(samples, i * stride, stride, i, true);
            return Create("Rhythm Machine Menu Loop", rate, samples);
        }

        public static AudioClip TutorialLoop(BoxFoldingRun run)
        {
            int stride = run.SampleAt(0) / BoxFoldingRun.BeatsPerBox;
            const int beats = 16;
            var samples = new float[stride * beats];
            for (int beat = 0; beat < beats; beat++)
                Instruments(run.SampleRate).WriteBeat(samples, beat * stride, stride, beat, false);
            return Create("Rhythm Machine Tutorial Loop", run.SampleRate, samples);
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

        public static AudioClip Segment(AudioClip source, float startSeconds, float endSeconds, bool padToEnd = false)
        {
            if (source == null) return null;
            int start = Mathf.RoundToInt(startSeconds * source.frequency);
            int length = Mathf.RoundToInt((endSeconds - startSeconds) * source.frequency);
            if (length <= 0 || start < 0 || start >= source.samples) return null;
            int available = Mathf.Min(length, source.samples - start);
            if (!padToEnd && available < length) return null;

            var data = new float[available * source.channels];
            if (!source.GetData(data, start)) return null;
            if (available < length)
                System.Array.Resize(ref data, length * source.channels);
            AudioClip clip = AudioClip.Create(source.name + " Segment", length, source.channels, source.frequency, false);
            clip.SetData(data, 0);
            return clip;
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
