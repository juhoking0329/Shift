using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class TrialWorkstation : MonoBehaviour
    {
        [SerializeField, Tooltip("발송할 상자와 덮개를 함께 옮기는 기준점입니다.")]
        private RectTransform parcel;
        [SerializeField, Tooltip("좌우 덮개와 상단 발도장 표시입니다.")]
        private RawImage leftFlap, rightFlap, ink;
        [SerializeField, Tooltip("열림, 세움, 닫힘 순서의 왼쪽 덮개입니다.")]
        private Texture[] leftPoses;
        [SerializeField, Tooltip("열림, 세움, 닫힘 순서의 오른쪽 덮개입니다.")]
        private Texture[] rightPoses;
        [SerializeField, Tooltip("대기, 왼쪽 접기, 오른쪽 접기, 도장, 발송 순서의 앞발입니다.")]
        private RawImage[] paws;
        [SerializeField, Tooltip("동작 중 반대편에서 기다리는 앞발과 도장을 준비하는 발바닥입니다.")]
        private RawImage supportingPaw, stampWindup;
        [SerializeField, Tooltip("송장에 남는 우수 표시와 찌그러진 골판지 자국입니다.")]
        private RawImage qualityMark, damageMark;
        [SerializeField, Tooltip("작업대 옆에서 박자를 세는 반장입니다.")]
        private RectTransform foreman;
        [SerializeField, Tooltip("상자 접촉점에서 퍼지는 종잇조각입니다.")]
        private PaperContactBurst paperBurst;

        private const int Rest = 0, FoldLeft = 1, FoldRight = 2, Stamp = 3, Sweep = 4;
        private static readonly Vector2[] ContactPoints =
        {
            new(594,625), new(829,387), new(1088,392), new(954,390), new(1020,502)
        };
        private const double NoEvent = -1000;
        private RectTransform frame;
        private PaperFlapMotion leftMotion, rightMotion;
        private BoxFoldingRun lastRun;
        private int lastBox, seenSteps, deliveredOrRejected, eventStep, eventBox;
        private double previousTime, eventAt = NoEvent, outcomeAt = NoEvent;
        private bool failed, precise, damaged, lastRejected;

        private void Awake()
        {
            frame = (RectTransform)transform;
            leftMotion = leftFlap.GetComponent<PaperFlapMotion>();
            rightMotion = rightFlap.GetComponent<PaperFlapMotion>();
        }

        internal void Present(BoxFoldingRun run, int box, double time, bool preview)
        {
            int firstBeat = box * BoxFoldingRun.BeatsPerBox;
            float beatSeconds = (float)run.BeatLengthAt(firstBeat);
            float phase = Mathf.Repeat((float)((time - run.TimeAt(firstBeat)) / beatSeconds), 1f);
            float pulse = preview ? 0f : Mathf.Sin(Mathf.PI * phase) * Mathf.Exp(-3.8f * phase);
            float unit = frame.rect.width / 1920f;
            TrackJudgements(run, box, time, preview);

            BoxPattern pattern = run.PatternAt(box);
            FoldingBeat left = run.BeatAt(box, pattern == BoxPattern.LeftOpen ? 1 : 0);
            FoldingBeat right = run.BeatAt(box, 1);
            FoldingBeat press = run.BeatAt(box, 2);
            FoldingBeat release = run.BeatAt(box, 3);
            bool leftOpen = pattern is BoxPattern.BothOpen or BoxPattern.LeftOpen;
            bool rightOpen = pattern is BoxPattern.BothOpen or BoxPattern.RightOpen;
            Fold(leftFlap, leftMotion, leftPoses, true, leftOpen, left, time, beatSeconds);
            Fold(rightFlap, rightMotion, rightPoses, false, rightOpen, right, time, beatSeconds);
            if (ink.enabled != press.HasInput) ink.enabled = press.HasInput;
            float stampAge = (float)(time - press.InputTime);
            if (press.HasInput)
            {
                float settle = Mathf.Clamp01(stampAge / .21f);
                float spread = 1f + .20f * Mathf.Sin(settle * Mathf.PI) * (1f - settle);
                ink.rectTransform.localScale = new Vector3(spread, spread, 1f);
            }

            MoveCarton(run, box, time, preview, release, unit, beatSeconds);
            float handSeconds = Mathf.Min(.32f, beatSeconds * .68f);
            int pose = Rest;
            double gestureTime = time;
            if (release.HasInput) { pose = Sweep; gestureTime = release.InputTime; }
            else if (press.HasInput) { pose = Stamp; gestureTime = press.InputTime; }
            else if (rightOpen && right.HasInput && time - right.InputTime < handSeconds) { pose = FoldRight; gestureTime = right.InputTime; }
            else if (leftOpen && left.HasInput && time - left.InputTime < handSeconds) { pose = FoldLeft; gestureTime = left.InputTime; }
            float timeToStamp = (float)(run.TimeAt(firstBeat + 2) - time);
            MovePaws(pose, (float)(time - gestureTime), handSeconds, timeToStamp, press.Resolved, preview, pulse, unit);
            PresentFeedback(time, pulse, unit, run.ResultAt(box), release);
        }

        private void TrackJudgements(BoxFoldingRun run, int box, double time, bool preview)
        {
            if (run != lastRun || time + .05 < previousTime)
            {
                lastRun = run;
                lastBox = -1;
                eventAt = outcomeAt = NoEvent;
                deliveredOrRejected = 0;
            }
            previousTime = time;
            if (lastBox != box)
            {
                lastBox = box;
                seenSteps = 0;
                damaged = false;
            }
            if (preview) return;

            for (int i = 0; i < BoxFoldingRun.BeatsPerBox; i++)
            {
                int bit = 1 << i;
                if ((seenSteps & bit) != 0) continue;
                FoldingBeat beat = run.BeatAt(box, i);
                if (!beat.Resolved || beat.Action == FoldingAction.Rest) continue;
                seenSteps |= bit;
                eventAt = beat.HasInput ? beat.InputTime : time;
                failed = !beat.Passed;
                damaged |= failed;
                precise = beat.Judgement == TimingJudgement.Perfect;
                eventBox = box;
                eventStep = beat.Action switch
                {
                    FoldingAction.FoldLeft => FoldLeft, FoldingAction.FoldRight => FoldRight,
                    FoldingAction.TapePress => Stamp, _ => Sweep
                };
            }
            int completed = run.Delivered + run.Rejected;
            if (completed != deliveredOrRejected)
            {
                deliveredOrRejected = completed;
                outcomeAt = time;
                lastRejected = completed > 0 && run.ResultAt(completed - 1) == BoxResult.Rejected;
            }
        }

        private static void Fold(RawImage image, PaperFlapMotion motion, Texture[] poses,
            bool isLeft, bool startsOpen, FoldingBeat beat, double time, float beatSeconds)
        {
            float amount = startsOpen ? 0f : 1f;
            if (startsOpen && beat.HasInput)
            {
                float travel = Mathf.Clamp01((float)(time - beat.InputTime) / Mathf.Min(.22f, beatSeconds * .42f));
                amount = Mathf.SmoothStep(0f, 1f, travel);
            }
            int face = amount < .28f ? 0 : amount < .71f ? 1 : 2;
            image.texture = poses[face];
            if (motion != null) motion.SetPose(isLeft, amount, face);
        }

        private void MoveCarton(BoxFoldingRun run, int box, double time, bool preview, FoldingBeat release, float unit, float beatSeconds)
        {
            int beat = box * BoxFoldingRun.BeatsPerBox;
            double start = run.BoxStart(box);
            double end = run.BoxStart(box + 1);
            double arrival = run.TimeAt(beat);
            bool first = box == 0;
            double approach = first ? arrival - beatSeconds * 1.45 : start;
            double dock = arrival - beatSeconds * .12;
            float incoming = preview || (first && time < approach) ? 1f : Mathf.InverseLerp(0f, (float)(dock - approach), (float)(time - approach));
            // During the first count-in the carton is already visible in the right-hand chute.
            if (!preview && first && time < approach) incoming = 0f;
            float glide = 1f - incoming;
            float offsetX = glide * glide * glide * (first ? 495f : 1350f);
            float roll = -3f * glide;
            float height = 12f * Mathf.Sin(Mathf.PI * incoming);
            double sendTime = release.HasInput ? release.InputTime : end - Math.Min(.17, beatSeconds * .28);
            float sent = preview ? 0f : Mathf.Clamp01((float)((time - sendTime) / Math.Max(.035, end - sendTime)));
            float launch = sent * (.25f + .75f * sent);
            offsetX -= launch * 1470f;
            roll += (damaged ? 11f : 5.5f) * sent;
            height += 23f * Mathf.Sin(sent * Mathf.PI) - (damaged ? sent * 72f : 0f);

            float age = (float)(time - eventAt);
            float impact = 0f;
            if (!preview && eventBox == box && age >= 0f && age < .32f)
            {
                float weight = Mathf.Exp(-age * 16f);
                impact = Mathf.Cos(age * 31f) * weight * (eventStep == Stamp ? 1f : .53f);
                roll += weight * (failed ? -4f : eventStep == FoldLeft ? -2.8f : 2.8f);
            }
            parcel.anchoredPosition = new Vector2(offsetX, height - 12f * impact) * unit;
            parcel.localRotation = Quaternion.Euler(0, 0, roll);
            parcel.localScale = new Vector3(1f + .07f * impact, 1f - .10f * impact, 1f);
        }

        private void MovePaws(int pose, float age, float handSeconds, float timeToStamp, bool pressResolved,
            bool preview, float pulse, float unit)
        {
            for (int i = 0; i < paws.Length; i++)
                if (paws[i].enabled != (i == pose)) paws[i].enabled = i == pose;
            float direction = pose == FoldLeft ? -1f : 1f;
            float roll = 0f, scaleX = .76f, scaleY = .76f;
            Vector2 offset = Vector2.zero;
            switch (pose)
            {
                case FoldLeft:
                case FoldRight:
                    float reach = 1f - Mathf.SmoothStep(0, 1, age / .07f);
                    float recover = Mathf.SmoothStep(0, 1, (age - .11f) / (handSeconds - .11f));
                    float push = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .13f));
                    offset = new Vector2(direction * (125f * reach + 168f * recover - 23f * push), -53f * reach - 116f * recover);
                    roll = direction * (-13f * reach + 16f * push - 9f * recover);
                    scaleX += .055f * push;
                    scaleY -= .06f * push;
                    break;
                case Stamp:
                    float down = 1f - Mathf.SmoothStep(0, 1, age / .052f);
                    float peel = Mathf.SmoothStep(0, 1, (age - .115f) / .20f);
                    float press = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .15f));
                    offset = new Vector2(151f * peel, down * 92f - 60f * peel);
                    roll = -6f * down - 18f * peel;
                    scaleX += .105f * press;
                    scaleY -= .15f * press;
                    break;
                case Sweep:
                    float stroke = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / .23f), 2.5f);
                    offset = new Vector2(146f - 478f * stroke, -27f + 38f * Mathf.Sin(stroke * Mathf.PI));
                    roll = Mathf.Lerp(8f, -7f, stroke);
                    scaleX += .09f * Mathf.Sin(stroke * Mathf.PI);
                    break;
                default:
                    offset = new Vector2(-72f, -22f + 30f * pulse);
                    roll = 4f - 8f * pulse;
                    break;
            }
            RectTransform hand = paws[pose].rectTransform;
            hand.anchoredPosition = offset * unit;
            hand.localScale = new Vector3(scaleX, scaleY, 1);
            hand.localRotation = Quaternion.Euler(0f, 0f, roll);

            bool leftActs = pose == Rest || pose == FoldLeft;
            if (supportingPaw != null)
            {
                Vector2 idle = leftActs ? new Vector2(1418,645) : new Vector2(522,647);
                supportingPaw.rectTransform.sizeDelta = Vector2.one * (630f * unit);
                supportingPaw.rectTransform.anchoredPosition = (idle - new Vector2(960,540)) * new Vector2(unit,-unit)
                    + Vector2.up * (23f * pulse * unit);
                supportingPaw.rectTransform.localScale = new Vector3(leftActs ? -.71f : .71f,.71f,1f);
                supportingPaw.rectTransform.localRotation = Quaternion.Euler(0f,0f,(leftActs ? -1f : 1f) * (5f - 6f * pulse));
            }
            if (stampWindup != null)
            {
                bool ready = !preview && !pressResolved && timeToStamp < .20f && timeToStamp > -.12f;
                stampWindup.enabled = ready;
                if (ready)
                {
                    float rise = Mathf.SmoothStep(0,1,(.20f-timeToStamp)/.17f);
                    stampWindup.rectTransform.anchoredPosition = new Vector2(168f - 143f * rise, -33f + 95f * rise) * unit;
                    stampWindup.rectTransform.localRotation = Quaternion.Euler(0,0,-29f + rise * 24f);
                    if (supportingPaw != null && leftActs) supportingPaw.enabled = false;
                }
                if (supportingPaw != null && !(ready && leftActs)) supportingPaw.enabled = true;
            }
        }

        private void PresentFeedback(double time, float pulse, float unit, BoxResult result, FoldingBeat release)
        {
            if (damageMark != null) damageMark.enabled = damaged;
            if (qualityMark != null) qualityMark.enabled = !damaged && (result == BoxResult.Perfect || release.Judgement == TimingJudgement.Perfect);
            float age = (float)(time - eventAt);
            if (paperBurst != null)
            {
                Vector2 point = ContactPoints[eventStep];
                paperBurst.rectTransform.anchoredPosition = new Vector2(point.x - 960, 540 - point.y) * unit;
                paperBurst.Show(Mathf.Clamp01(age / (failed ? .29f : .38f)), eventBox * 4 + eventStep, failed, precise);
            }
            if (foreman != null)
            {
                float t = Mathf.Clamp01((float)(time - outcomeAt) / .43f);
                float hop = Mathf.Sin(t * Mathf.PI);
                foreman.anchoredPosition = Vector2.up * ((18f * pulse + (lastRejected ? -8f : 46f) * hop) * unit);
                foreman.localRotation = Quaternion.Euler(0,0,-3.5f * pulse + (lastRejected ? 11f : -6f) * hop);
            }
        }
    }
}
