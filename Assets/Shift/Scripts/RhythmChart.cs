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
        public bool ramp;
    }

    [Serializable]
    internal sealed class RhythmChart
    {
        public RhythmChartBox[] boxes;
        public RhythmChartCue[] cues;
        public float[] measureTimes;
        // 시각 오름차순의 수동 배율입니다. 첫 지점부터 BPM 유도 배율을 덮어씁니다.
        // ramp 지점은 직전 전환의 배율에서 해당 시각의 배율까지 보간합니다.
        public RhythmScrollPoint[] scroll;
    }
}
