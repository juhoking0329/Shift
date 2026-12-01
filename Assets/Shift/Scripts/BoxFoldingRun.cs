using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shift
{
    public enum BoxPattern
    {
        [InspectorName("양쪽 열림")] BothOpen,
        [InspectorName("왼쪽만 열림")] LeftOpen,
        [InspectorName("오른쪽만 열림")] RightOpen,
        [InspectorName("양쪽 닫힘")] Closed
    }

    internal enum FoldingAction
    {
        Rest,
        FoldLeft,
        FoldRight,
        StampPress,
        SwipeRelease
    }

    internal enum BoxResult
    {
        Pending,
        Delivered,
        Perfect,
        Rejected
    }

    internal struct FoldingBeat
    {
        public FoldingBeat(FoldingAction action)
        {
            Action = action;
            Judgement = TimingJudgement.OutsideWindow;
            Resolved = false;
            OffsetMs = 0;
            InputTime = 0;
            ReleaseTime = double.PositiveInfinity;
        }

        public FoldingAction Action { get; }
        public TimingJudgement Judgement { get; private set; }
        public bool Resolved { get; private set; }
        public double OffsetMs { get; private set; }
        public double InputTime { get; private set; }
        public double ReleaseTime { get; private set; }

        public bool HasInput => Judgement != TimingJudgement.OutsideWindow;
        public bool Passed => Judgement is TimingJudgement.Perfect or TimingJudgement.Early or TimingJudgement.Late;

        public void Resolve(TimingJudgement result, double offsetMs = 0, double inputTime = 0)
        {
            Resolved = true;
            Judgement = result;
            OffsetMs = offsetMs;
            InputTime = inputTime;
        }

        public void Release(double time) => ReleaseTime = Math.Max(time, InputTime);
    }

    internal sealed class BoxFoldingRun
    {
        public const int BeatsPerBox = 4;
        public const int ClearPercent = 60;

        private readonly JudgementSettings judgement;
        private readonly BoxPattern[] boxes;
        private readonly FoldingBeat[] beats;
        private readonly BoxResult[] results;
        private readonly int[] beatSamples;
        private readonly int[] tempos;
        private readonly int countInStride;
        private readonly bool requiresRelease;
        private readonly int[] chartNotes;
        private readonly int[] nextChartNote;
        private readonly RhythmChartCue[] chartCues;
        private int nextBeatToClose;
        private int perfectBoxes;
        private int exactBoxes;
        private int heldStampBox = -1;
        private int lastStampBox = -1;

        public BoxFoldingRun(BoxPattern[] patterns, JudgementSettings judgement, int openingBpm, int closingBpm, int sampleRate,
            bool requiresRelease = false)
        {
            this.judgement = judgement;
            this.requiresRelease = requiresRelease;
            SampleRate = sampleRate;
            boxes = (BoxPattern[])patterns.Clone();
            beats = new FoldingBeat[boxes.Length * BeatsPerBox];
            results = new BoxResult[boxes.Length];
            tempos = new int[boxes.Length];
            beatSamples = new int[beats.Length + 1];
            countInStride = SamplesPerBeat(openingBpm);
            beatSamples[0] = countInStride * BeatsPerBox;

            for (int box = 0; box < boxes.Length; box++)
            {
                int start = box * BeatsPerBox;
                double progress = boxes.Length > 1 ? (double)box / (boxes.Length - 1) : 0;
                tempos[box] = (int)Math.Round(openingBpm + (closingBpm - openingBpm) * progress);
                int stride = SamplesPerBeat(tempos[box]);
                for (int step = 0; step < BeatsPerBox; step++)
                    beatSamples[start + step + 1] = beatSamples[start + step] + stride;

                beats[start] = new FoldingBeat(boxes[box] == BoxPattern.BothOpen ? FoldingAction.FoldLeft : FoldingAction.Rest);
                beats[start + 1] = new FoldingBeat(boxes[box] switch
                {
                    BoxPattern.BothOpen or BoxPattern.RightOpen => FoldingAction.FoldRight,
                    BoxPattern.LeftOpen => FoldingAction.FoldLeft,
                    _ => FoldingAction.Rest
                });
                beats[start + 2] = new FoldingBeat(FoldingAction.StampPress);
                beats[start + 3] = new FoldingBeat(FoldingAction.SwipeRelease);
            }
        }

        public BoxFoldingRun(RhythmChart chart, double songSeconds, JudgementSettings judgement, int sampleRate)
        {
            this.judgement = judgement;
            requiresRelease = true;
            SampleRate = sampleRate;
            boxes = new BoxPattern[chart.boxes.Length];
            beats = new FoldingBeat[boxes.Length * BeatsPerBox];
            results = new BoxResult[boxes.Length];
            tempos = new int[boxes.Length];
            beatSamples = new int[beats.Length + 1];
            countInStride = SamplesPerBeat(chart.boxes[0].bpm);
            chartCues = chart.cues ?? Array.Empty<RhythmChartCue>();
            MeasureTimes = chart.measureTimes;
            ScrollPoints = chart.scroll;
            var notes = new List<int>(beats.Length);

            for (int box = 0; box < boxes.Length; box++)
            {
                RhythmChartBox authored = chart.boxes[box];
                int first = box * BeatsPerBox;
                boxes[box] = authored.Pattern;
                tempos[box] = authored.bpm;
                AddChartNote(first, authored.left, FoldingAction.FoldLeft, notes);
                AddChartNote(first + 1, authored.right, FoldingAction.FoldRight, notes);
                AddChartNote(first + 2, authored.stamp, FoldingAction.StampPress, notes);
                AddChartNote(first + 3, authored.release, FoldingAction.SwipeRelease, notes);
            }

            chartNotes = notes.ToArray();
            beatSamples[TotalBeats] = Math.Max(SampleForTime(songSeconds), beatSamples[TotalBeats - 1] + 1);
            nextChartNote = new int[TotalBeats];
            int next = TotalBeats;
            for (int index = TotalBeats - 1; index >= 0; index--)
            {
                nextChartNote[index] = next;
                if (beats[index].Action == FoldingAction.Rest)
                    beatSamples[index] = beatSamples[next];
                else next = index;
            }
        }

        private void AddChartNote(int index, float time, FoldingAction action, List<int> notes)
        {
            beats[index] = new FoldingBeat(time < 0f ? FoldingAction.Rest : action);
            if (time < 0f) return;
            beatSamples[index] = SampleForTime(time);
            notes.Add(index);
        }

        public int SampleRate { get; }
        public JudgementSettings Timing => judgement;
        public int TotalBeats => beats.Length;
        public int EndSample => beatSamples[TotalBeats];
        public double EndTime => TimeAt(TotalBeats);
        public int TotalBoxes => boxes.Length;
        public bool UsesSongChart => chartNotes != null;
        public IReadOnlyList<RhythmChartCue> Cues => chartCues;
        public IReadOnlyList<float> MeasureTimes { get; }
        public IReadOnlyList<RhythmScrollPoint> ScrollPoints { get; }
        public int Delivered { get; private set; }
        public int Rejected { get; private set; }
        public int DeliveryStreak { get; private set; }
        public int PerfectDeliveries => perfectBoxes;
        public bool PerfectRun => TotalBoxes > 0 && exactBoxes == TotalBoxes;
        public bool AllPerfectJudgements => TotalBoxes > 0 && perfectBoxes == TotalBoxes;
        public float DeliveryPercent => (float)(Delivered * 100d / TotalBoxes);
        public bool Cleared => (long)Delivered * 100 >= (long)TotalBoxes * ClearPercent;

        public BoxPattern PatternAt(int box) => boxes[box];
        public BoxResult ResultAt(int box) => results[box];
        public FoldingBeat BeatAt(int box, int step) => beats[box * BeatsPerBox + step];
        public int TempoAt(int box) => tempos[box];
        public FoldingBeat LeftFoldAt(int box) =>
            BeatAt(box, 0).Action == FoldingAction.FoldLeft ? BeatAt(box, 0) : BeatAt(box, 1);
        public int SampleAt(int beat) => beat < 0 ? beatSamples[0] + beat * countInStride : beatSamples[beat];
        public int SampleForTime(double seconds) => (int)Math.Round(seconds * SampleRate);
        public double TimeAt(int beat) => (double)SampleAt(beat) / SampleRate;

        public int FirstBeatAtOrAfter(double time)
        {
            int first = 0, end = TotalBeats;
            while (first < end)
            {
                int middle = first + (end - first) / 2;
                if (TimeAt(middle) < time) first = middle + 1;
                else end = middle;
            }
            return first;
        }

        public double NextNoteTime(int beat) => TimeAt(UsesSongChart ? nextChartNote[beat] : beat + 1);
        public double BeatLengthAt(int beat) => NextNoteTime(beat) - TimeAt(beat);
        public double BeatDeadline(int beat)
        {
            double deadline = TimeAt(beat) + judgement.RecognitionWindowMs / 1000d;
            return judgement.IsEasy ? deadline : Math.Min(deadline, Midpoint(beat));
        }

        public int CountInNumber(double time)
        {
            int beat = (int)Math.Floor(time * SampleRate / countInStride);
            return Math.Min(BeatsPerBox, Math.Max(1, beat + 1));
        }

        public int NearestBeat(double time)
        {
            if (UsesSongChart)
                return NearestChartNote(time);
            if (time < Midpoint(-1))
                return -1;

            int before = 0;
            int after = TotalBeats;
            while (after - before > 1)
            {
                int middle = (before + after) / 2;
                if (time < TimeAt(middle))
                    after = middle;
                else
                    before = middle;
            }

            return time < Midpoint(before) ? before : after;
        }

        private int NearestChartNote(double time)
        {
            int first = chartNotes[0];
            if (time < TimeAt(first) - judgement.RecognitionWindowMs / 1000d)
                return -1;

            int before = 0;
            int after = chartNotes.Length;
            while (after - before > 1)
            {
                int middle = (before + after) / 2;
                if (time < TimeAt(chartNotes[middle])) after = middle;
                else before = middle;
            }

            int earlier = chartNotes[before];
            int later = after < chartNotes.Length ? chartNotes[after] : TotalBeats;
            return time <= (TimeAt(earlier) + TimeAt(later)) * 0.5 ? earlier : later;
        }

        public bool IsActionNear(int beat, double time) => beat >= 0 && beat < TotalBeats
            && (!UsesSongChart || Math.Abs(time - TimeAt(beat)) <= Math.Max(0.13, judgement.RecognitionWindowMs / 1000d));

        public bool TryCueAt(double time, out ChartCueKind kind)
        {
            if (chartCues != null)
            {
                for (int index = chartCues.Length - 1; index >= 0; index--)
                {
                    RhythmChartCue cue = chartCues[index];
                    if (time < cue.time) continue;
                    kind = cue.kind;
                    double duration = kind is ChartCueKind.Stop or ChartCueKind.Slow or ChartCueKind.Fast ? 1.15 : 0.55;
                    return time - cue.time < duration;
                }
            }
            kind = default;
            return false;
        }

        public double BoxStart(int box) => Midpoint(box * BeatsPerBox - 1);

        public float BoxProgress(int box, double time)
        {
            double start = BoxStart(box);
            return Mathf.Clamp01((float)((time - start) / (BoxStart(box + 1) - start)));
        }

        private int SamplesPerBeat(int bpm) => Math.Max(1, (int)Math.Round(SampleRate * 60d / Math.Max(1, bpm)));
        private double Midpoint(int beat) => (TimeAt(beat) + (beat < 0 ? TimeAt(beat + 1) : NextNoteTime(beat))) * 0.5;

        internal static double JudgementTime(double songTime, double timingOffsetMs) => songTime - timingOffsetMs / 1000d;

        public bool RecordInput(FoldingAction action, double time, double timingOffsetMs = 0)
        {
            double correctedTime = JudgementTime(time, timingOffsetMs);
            int index = judgement.IsEasy ? NearestEasyInput(action, correctedTime) : NearestBeat(correctedTime);
            if (action == FoldingAction.SwipeRelease)
            {
                int pressedBox = heldStampBox;
                ReleaseStamp(time);
                if (UsesSongChart && (index < 0 || index / BeatsPerBox != pressedBox))
                    return false;
            }
            if (action == FoldingAction.Rest || index < 0 || index >= beats.Length)
                return false;

            if (action == FoldingAction.StampPress && !CanStamp(index / BeatsPerBox))
                return false;

            ref FoldingBeat beat = ref beats[index];
            if (beat.Resolved || beat.Action != action)
                return false;

            // Remove floating-point noise at the millisecond window boundaries.
            double offsetMs = Math.Round((correctedTime - TimeAt(index)) * 1000, 6);
            TimingJudgement result = judgement.Evaluate(offsetMs);
            if (result == TimingJudgement.OutsideWindow)
                return false;
            beat.Resolve(result, offsetMs, time);
            if (action == FoldingAction.StampPress && beat.Passed)
            {
                ReleaseStamp(time);
                lastStampBox = heldStampBox = index / BeatsPerBox;
            }
            return true;
        }

        private int NearestEasyInput(FoldingAction action, double time)
        {
            if (UsesSongChart && action == FoldingAction.SwipeRelease)
                return heldStampBox < 0 ? -1 : heldStampBox * BeatsPerBox + BeatsPerBox - 1;

            int best = -1;
            double distance = judgement.RecognitionWindowMs / 1000d + 0.000000001d;
            for (int index = nextBeatToClose; index < beats.Length; index++)
            {
                double delta = TimeAt(index) - time;
                if (delta > distance) break;
                if (Math.Abs(delta) >= distance || beats[index].Resolved || beats[index].Action != action) continue;
                if (action == FoldingAction.StampPress && !CanStamp(index / BeatsPerBox)) continue;
                best = index;
                distance = Math.Abs(delta);
            }
            return best;
        }

        public void ReleaseStamp(double time)
        {
            if (heldStampBox < 0) return;
            beats[heldStampBox * BeatsPerBox + 2].Release(time);
            heldStampBox = -1;
        }

        public FoldingBeat RecentStamp => lastStampBox < 0 ? new FoldingBeat(FoldingAction.Rest) : BeatAt(lastStampBox, 2);

        public void Advance(double time, int deliveryLimit = int.MaxValue)
        {
            // Assign each input to one beat, including when a large window overlaps the next beat.
            while (Delivered < deliveryLimit && nextBeatToClose < beats.Length &&
                (UsesSongChart && beats[nextBeatToClose].Action == FoldingAction.Rest || time > BeatDeadline(nextBeatToClose)))
            {
                ref FoldingBeat beat = ref beats[nextBeatToClose];
                if (!beat.Resolved && beat.Action != FoldingAction.Rest)
                    beat.Resolve(TimingJudgement.OutsideWindow);

                nextBeatToClose++;
                if (nextBeatToClose % BeatsPerBox == 0)
                    FinishBox(nextBeatToClose / BeatsPerBox - 1);
            }
        }

        private bool CanStamp(int box) => FoldCompleted(BeatAt(box, 0)) && FoldCompleted(BeatAt(box, 1));

        private static bool FoldCompleted(FoldingBeat beat) => beat.Action == FoldingAction.Rest || beat.Passed;

        private void FinishBox(int box)
        {
            int successful = 0;
            int required = 0;
            int perfectInputs = 0;
            int exactInputs = 0;
            for (int step = 0; step < BeatsPerBox; step++)
            {
                FoldingBeat beat = BeatAt(box, step);
                if (beat.Action != FoldingAction.Rest) required++;
                if (beat.Passed) successful++;
                if (beat.Judgement == TimingJudgement.Perfect)
                {
                    perfectInputs++;
                    if (beat.OffsetMs == 0d) exactInputs++;
                }
            }

            bool released = BeatAt(box, BeatsPerBox - 1).Passed;
            if (requiresRelease ? !released || successful < Math.Max(2, required - 1) : successful + BeatsPerBox - required <= 2)
            {
                results[box] = BoxResult.Rejected;
                Rejected++;
                DeliveryStreak = 0;
                return;
            }

            bool perfect = perfectInputs == required;
            results[box] = perfect ? BoxResult.Perfect : BoxResult.Delivered;
            if (perfect)
                perfectBoxes++;
            if (exactInputs == required)
                exactBoxes++;

            Delivered++;
            DeliveryStreak++;
        }
    }
}
