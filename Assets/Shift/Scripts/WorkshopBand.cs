using System;
using System.Collections.Generic;

namespace Shift
{
    internal sealed class WorkshopBand
    {
        // Upright bass, muted chords and a wooden mallet share a four-bar phrase.
        private static readonly int[] Roots = { 50, 47, 43, 45 };
        private static readonly int[,] Voicings =
        {
            { 66, 69, 73 }, { 62, 66, 69 }, { 59, 62, 66 }, { 61, 64, 67 }
        };
        private static readonly int[] Hook = { 78, 76, 73, 74, 71, 73, 76, 69 };
        private readonly Dictionary<int, float[]> bass = new Dictionary<int, float[]>();
        private readonly Dictionary<int, float[]> mallets = new Dictionary<int, float[]>();
        private readonly float[] kick, brush, rim;
        private readonly int sampleRate;

        public WorkshopBand(int rate)
        {
            sampleRate = rate;
            kick = Drum(0, .17);
            brush = Drum(1, .075);
            rim = Drum(2, .09);
        }

        public void WriteBeat(float[] track, int start, int length, int beat, bool menu)
        {
            int step = beat % 4;
            int bar = beat / 4 % 4;
            int root = Roots[bar];
            int upbeat = start + (int)(length * .53f);
            if (step == 0 || step == 2)
            {
                Add(track, start, kick, menu ? .23f : .33f);
                Add(track, start, Note(bass, step == 0 ? root : root + 7, true), .33f);
            }
            else
            {
                Add(track, start, rim, menu ? .13f : .21f);
                if (step == 3)
                    Add(track, upbeat, Note(bass, Roots[(bar + 1) % 4] + 2, true), .12f);
            }
            Add(track, upbeat, brush, step % 2 == 0 ? .15f : .09f);
            if (step == 1 || step == 3)
            {
                for (int n = 0; n < 3; n++)
                    Add(track, upbeat + n * sampleRate / 250, Note(mallets, Voicings[bar, n], false), .071f);
            }
            if (step == 0 || (step == 2 && (menu || bar % 2 == 1)))
            {
                int note = Hook[2 * bar + step / 2];
                Add(track, step == 0 ? start : upbeat, Note(mallets,note,false), menu ? .20f : .135f);
            }
        }

        private float[] Note(Dictionary<int, float[]> notes, int midi, bool low)
        {
            if (notes.TryGetValue(midi, out float[] cached)) return cached;
            double frequency = 440 * Math.Pow(2, (midi - 69) / 12.0);
            var data = new float[(int)(sampleRate * (low ? .38 : .30))];
            for (int i = 0; i < data.Length; i++)
            {
                double t = (double)i / sampleRate;
                double phase = 2 * Math.PI * frequency * t;
                double tone = low
                    ? .75 * Math.Sin(phase) + .23 * Math.Sin(phase * 2) * Math.Exp(-12*t)
                    : .67 * Math.Sin(phase) + .26 * Math.Sin(phase * 2.007) * Math.Exp(-11*t)
                        + .16 * Math.Sin(phase * 3.97) * Math.Exp(-35*t);
                double envelope = Math.Min(1,t/.004) * Math.Exp(-(low ? 9 : 13)*t) * Math.Min(1,(data.Length-i)/(sampleRate*.028));
                data[i] = (float)(tone*envelope);
            }
            notes.Add(midi,data);
            return data;
        }

        private float[] Drum(int voice, double duration)
        {
            var data = new float[(int)(duration * sampleRate)];
            var noise = new Random(142 + voice);
            double last = 0, filtered = 0;
            for (int i = 0; i < data.Length; i++)
            {
                double t = (double)i / sampleRate;
                double white = 2*noise.NextDouble()-1;
                double high = white-last;
                last = white;
                filtered += .19*(high-filtered);
                double signal = voice == 0 ? Math.Sin(2*Math.PI*(51*t + 1.2*(1-Math.Exp(-57*t)))) * Math.Exp(-23*t)
                    : voice == 1 ? (filtered+.32*high)*Math.Exp(-67*t)
                    : (.65*Math.Sin(2*Math.PI*690*t)+.25*Math.Sin(2*Math.PI*1139*t)+.18*high)*Math.Exp(-78*t);
                data[i] = (float)(signal*Math.Min(1,t/.002)*Math.Min(1,(duration-t)/.012));
            }
            return data;
        }

        private static void Add(float[] track, int start, float[] voice, float gain)
        {
            int count = Math.Min(voice.Length,track.Length-start);
            for (int i=0;i<count;i++) track[start+i] += gain*voice[i];
        }
    }
}
