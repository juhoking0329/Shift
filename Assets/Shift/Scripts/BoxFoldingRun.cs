using System;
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
        }

        public FoldingAction Action { get; }
        public TimingJudgement Judgement { get; private set; }
        public bool Resolved { get; private set; }
        public double OffsetMs { get; private set; }
        public double InputTime { get; private set; }

        public bool HasInput => Judgement != TimingJudgement.OutsideWindow;
        public bool Passed => Judgement is TimingJudgement.Perfect or TimingJudgement.Early or TimingJudgement.Late;

        public void Resolve(TimingJudgement result, double offsetMs = 0, double inputTime = 0)
        {
            Resolved = true;
            Judgement = result;
            OffsetMs = offsetMs;
            InputTime = inputTime;
        }
    }

    internal sealed class BoxFoldingRun
    {
        public const int BeatsPerBox = 4;

        private readonly JudgementSettings judgement;
        private readonly BoxPattern[] boxes;
        private readonly FoldingBeat[] beats;
        private readonly BoxResult[] results;
        private readonly int[] beatSamples;
        private readonly int[] tempos;
        private readonly int countInStride;
        private int nextBeatToClose;
        private int perfectBoxes;

        public BoxFoldingRun(BoxPattern[] patterns, JudgementSettings judgement, int openingBpm, int closingBpm, int sampleRate)
        {
            this.judgement = judgement;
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

        public int SampleRate { get; }
        public int TotalBeats => beats.Length;
        public int EndSample => beatSamples[TotalBeats];
        public double EndTime => TimeAt(TotalBeats);
        public int TotalBoxes => boxes.Length;
        public int Delivered { get; private set; }
        public int Rejected { get; private set; }
        public int DeliveryStreak { get; private set; }
        public int PerfectDeliveries => perfectBoxes;
        public bool PerfectRun => perfectBoxes == TotalBoxes;
        public float DeliveryPercent => (float)Delivered / TotalBoxes * 100f;
        public bool Cleared => (long)Delivered * 5 >= (long)TotalBoxes * 4;

        public BoxPattern PatternAt(int box) => boxes[box];
        public BoxResult ResultAt(int box) => results[box];
        public FoldingBeat BeatAt(int box, int step) => beats[box * BeatsPerBox + step];
        public int TempoAt(int box) => tempos[box];
        public int SampleAt(int beat) => beat < 0 ? beatSamples[0] + beat * countInStride : beatSamples[beat];
        public double TimeAt(int beat) => (double)SampleAt(beat) / SampleRate;
        public double BeatLengthAt(int beat) => TimeAt(beat + 1) - TimeAt(beat);
        public double BeatDeadline(int beat) => Math.Min(TimeAt(beat) + judgement.RecognitionWindowMs / 1000d, Midpoint(beat));

        public int CountInNumber(double time)
        {
            int beat = (int)Math.Floor(time * SampleRate / countInStride);
            return Math.Min(BeatsPerBox, Math.Max(1, beat + 1));
        }

        public int NearestBeat(double time)
        {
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

        public double BoxStart(int box) => Midpoint(box * BeatsPerBox - 1);

        public float BoxProgress(int box, double time)
        {
            double start = BoxStart(box);
            return Mathf.Clamp01((float)((time - start) / (BoxStart(box + 1) - start)));
        }

        private int SamplesPerBeat(int bpm) => Math.Max(1, (int)Math.Round(SampleRate * 60d / Math.Max(1, bpm)));
        private double Midpoint(int beat) => (TimeAt(beat) + TimeAt(beat + 1)) * 0.5;

        public bool RecordInput(FoldingAction action, double time, double timingOffsetMs = 0)
        {
            double correctedTime = time - timingOffsetMs / 1000d;
            int index = NearestBeat(correctedTime);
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
            return true;
        }

        public void Advance(double time)
        {
            // Assign each input to one beat, including when a large window overlaps the next beat.
            while (nextBeatToClose < beats.Length && time > BeatDeadline(nextBeatToClose))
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
            for (int step = 0; step < BeatsPerBox; step++)
                if (FoldCompleted(BeatAt(box, step)))
                    successful++;

            if (successful <= 2)
            {
                results[box] = BoxResult.Rejected;
                Rejected++;
                DeliveryStreak = 0;
                return;
            }

            bool perfect = successful == BeatsPerBox;
            results[box] = perfect ? BoxResult.Perfect : BoxResult.Delivered;
            if (perfect)
                perfectBoxes++;

            Delivered++;
            DeliveryStreak++;
        }
    }
}
