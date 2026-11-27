using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmPlayArtwork : MonoBehaviour
    {
        [Header("상자와 앞발 레이어")]
        [SerializeField] private RectTransform parcel;
        [SerializeField] private RawImage leftFlap, rightFlap, ink, sentParcel, leftPaw, rightPaw;
        [SerializeField] private float entryDistance = 1530f;
        [SerializeField] private float exitDistance = 1530f;
        [Header("4행 4열 동작 시트")]
        [SerializeField] private RhythmSpriteSheet leftFold, leftMistake, rightFold, rightMistake;
        [SerializeField] private RhythmSpriteSheet inkHit, inkMiss, dispatch;
        [SerializeField] private RhythmSpriteSheet pawFold, pawMissFold, pawStamp, pawMissStamp, pawDispatch;

        private const float FoldSeconds = 0.12f;
        private const float FoldPawSeconds = 0.25f;
        private Vector2 restPosition;
        private Vector2 inkRestPosition;
        private Vector3 inkRestScale;

        internal bool InitializeDisplay()
        {
            bool ready = parcel != null && leftFlap != null && rightFlap != null && leftFold.IsAvailable && rightFold.IsAvailable;
            if (ready)
            {
                restPosition = parcel.anchoredPosition;
                inkRestPosition = ink.rectTransform.anchoredPosition;
                inkRestScale = ink.rectTransform.localScale;
            }
            gameObject.SetActive(ready);
            return ready;
        }

        internal void Present(BoxFoldingRun run, int index, double time, bool visible, float arrival, float departure,
            float swipeContact, float stampSeconds, float stampContact)
        {
            if (parcel.gameObject.activeSelf != visible) parcel.gameObject.SetActive(visible);
            if (!visible)
                return;

            BoxPattern pattern = run.PatternAt(index);
            FoldingBeat left = run.BeatAt(index, pattern == BoxPattern.LeftOpen ? 1 : 0);
            FoldingBeat right = run.BeatAt(index, 1);
            FoldingBeat stamp = run.BeatAt(index, 2);
            bool leftOpen = pattern is BoxPattern.BothOpen or BoxPattern.LeftOpen;
            bool rightOpen = pattern is BoxPattern.BothOpen or BoxPattern.RightOpen;
            float flight = Mathf.InverseLerp(swipeContact, 1f, departure);
            bool showDispatch = flight > 0f && dispatch.IsAvailable && stamp.HasInput && stamp.Passed &&
                (!leftOpen || left.Passed) && (!rightOpen || right.Passed) && run.BeatAt(index, 3).Passed;

            float reach = EaseOut(flight);
            float x = Mathf.Lerp(entryDistance, 0f, EaseOut(arrival)) - (showDispatch ? exitDistance * .82f : exitDistance) * reach;
            float y = Mathf.Sin((flight > 0f ? flight : arrival) * Mathf.PI) * 20f;
            parcel.anchoredPosition = restPosition + new Vector2(x, y);
            parcel.localRotation = Quaternion.Euler(0, 0, 9f * (1f - arrival) + 9f * reach);

            RhythmSpriteSheet leftArt = Select(left, leftOpen, leftFold, leftMistake);
            RhythmSpriteSheet rightArt = Select(right, rightOpen, rightFold, rightMistake);
            leftArt.Show(leftFlap, showDispatch ? -1 : FoldFrame(leftArt, leftOpen, left, time));
            rightArt.Show(rightFlap, showDispatch ? -1 : FoldFrame(rightArt, rightOpen, right, time));
            dispatch.Show(sentParcel, showDispatch ? Mathf.RoundToInt(Mathf.Min(8, dispatch.LastFrame) * flight) : -1);

            float stampProgress = Age(stamp, time, stampSeconds);
            bool stamped = stampProgress >= stampContact || (stampProgress >= 0f && departure > 0f);
            RhythmSpriteSheet inkArt = Select(stamp, true, inkHit, inkMiss);
            float fold = Mathf.Min(FoldProgress(left, leftOpen, time), FoldProgress(right, rightOpen, time));
            float inkProgress = Mathf.InverseLerp(stampContact, 1f, stampProgress);
            int inkFrame = Frame(inkArt, stamp.Passed ? Mathf.Min(inkProgress, fold) : inkProgress);
            RectTransform mark = ink.rectTransform;
            float scale = stamp.Passed ? Mathf.Lerp(0.72f, 1f, fold) : 1f;
            mark.localScale = inkRestScale * scale;
            // 성공 시트의 도안은 타일 중앙보다 왼쪽 위에 있다.
            Vector2 correction = Vector2.Scale(mark.rect.size, new Vector2(0.1361f, -0.0698f));
            mark.anchoredPosition = inkRestPosition + (stamp.Passed ? correction * scale : Vector2.zero);
            inkArt.Show(ink, stamped && !showDispatch ? inkFrame : -1);

            float leftAge = leftOpen ? Age(left, time, FoldPawSeconds) : -1f;
            float rightAge = rightOpen ? Age(right, time, FoldPawSeconds) : -1f;
            RhythmSpriteSheet leftPawArt = Select(left, true, pawFold, pawMissFold);
            RhythmSpriteSheet rightPawArt = Select(right, true, pawFold, pawMissFold);
            int leftPawFrame = ActiveFrame(leftPawArt, leftAge);
            int rightPawFrame = ActiveFrame(rightPawArt, rightAge);
            if (stampProgress >= 0f && stampProgress < 1f && departure <= 0f)
            {
                leftPawArt = Select(stamp, true, pawStamp, pawMissStamp);
                leftPawFrame = ActiveFrame(leftPawArt, stampProgress);
            }
            if (departure > 0f && run.BeatAt(index, 3).HasInput)
            {
                rightPawArt = pawDispatch;
                rightPawFrame = ActiveFrame(rightPawArt, departure);
            }
            leftPawArt.Show(leftPaw, leftPawFrame);
            rightPawArt.Show(rightPaw, rightPawFrame, mirrored: true);
        }

        private static RhythmSpriteSheet Select(FoldingBeat beat, bool available, RhythmSpriteSheet success, RhythmSpriteSheet failure) =>
            available && beat.HasInput && !beat.Passed && failure.IsAvailable ? failure : success;

        private static float Age(FoldingBeat beat, double time, float duration) =>
            beat.HasInput ? (float)((time - beat.InputTime) / duration) : -1f;

        private static float FoldProgress(FoldingBeat beat, bool startsOpen, double time) =>
            startsOpen ? (beat.Passed ? Mathf.Clamp01(Age(beat, time, FoldSeconds)) : 0f) : 1f;

        private static int FoldFrame(RhythmSpriteSheet sheet, bool startsOpen, FoldingBeat beat, double time) =>
            startsOpen ? Frame(sheet, Age(beat, time, FoldSeconds)) : sheet.LastFrame;

        private static int Frame(RhythmSpriteSheet sheet, float progress) =>
            Mathf.RoundToInt(Mathf.Clamp01(progress) * sheet.LastFrame);

        private static int ActiveFrame(RhythmSpriteSheet sheet, float progress) =>
            progress >= 0f && progress < 1f ? Frame(sheet, progress) : -1;

        private static float EaseOut(float progress) => 1f - (1f - progress) * (1f - progress);
    }
}
