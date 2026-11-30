using System;

namespace Shift
{
    internal enum ChartCueKind { Stop, Three, Two, One, Go, Slow, Fast }

    [Serializable]
    internal struct RhythmChartCue
    {
        public float time;
        public ChartCueKind kind;
    }

    [Serializable]
    internal struct RhythmChartBox
    {
        public float left, right, stamp, release;
        public int bpm;

        public BoxPattern Pattern => (left >= 0f, right >= 0f) switch
        {
            (true, true) => BoxPattern.BothOpen,
            (true, false) => BoxPattern.LeftOpen,
            (false, true) => BoxPattern.RightOpen,
            _ => BoxPattern.Closed
        };
    }

    [Serializable]
    internal struct RhythmScrollPoint
    {
        public float time, scale;
        public bool ramp, slow;
    }

    [Serializable]
    internal sealed class RhythmChart
    {
        public RhythmChartBox[] boxes;
        public RhythmChartCue[] cues;
        public float[] measureTimes;
        public RhythmScrollPoint[] scroll;
    }
}
