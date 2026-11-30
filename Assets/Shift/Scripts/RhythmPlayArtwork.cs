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
        [SerializeField, Tooltip("상자 내부에 순서대로 표시하는 소품입니다.")]
        private Texture[] parcelContents;
        [SerializeField, Tooltip("상자 내부와 대기 중인 왼쪽·오른쪽 팔 레이어입니다.")]
        private RawImage contents, leftIdleArm, rightIdleArm;
        [SerializeField, Tooltip("도장 동작이 끝날 때 상자에 남는 성공과 실패 자국입니다.")]
        private Texture finalHit, finalMiss;
        [SerializeField] private float entryDistance = 1530f;
        [SerializeField] private float exitDistance = 1530f;
        [SerializeField, Tooltip("앞발이 도장에 닿도록 이동하는 거리입니다. 앞발 프레임의 너비와 높이에 대한 비율입니다.")]
        private Vector2 stampReach = new Vector2(0.18f, -0.06f);
        [SerializeField, Min(0.01f), Tooltip("도장을 찍은 뒤 앞발이 홀드 위치로 돌아오는 시간입니다. 단위는 초입니다.")]
        private float stampSlideSeconds = 0.10f;
        [Header("4행 4열 동작 시트")]
        [SerializeField] private RhythmSpriteSheet leftFold, leftMistake, rightFold, rightMistake;
        [SerializeField] private RhythmSpriteSheet inkHit, inkMiss, dispatch;
        [SerializeField] private RhythmSpriteSheet pawFold, pawMissFold, pawStamp, pawMissStamp, pawDispatch;

        private const float FoldSeconds = 0.12f;
        private const float FoldPawSeconds = 0.25f;
        private const float StampReachPose = 6f / 15f;
        private const float StampHeldPose = 8f / 15f;
        private RectTransform leftPawRect;
        private Vector2 restPosition;
        private Vector2 contentsRestPosition, contentsRestSize;
        private Vector2 inkRestPosition, leftPawRestPosition;
        private Vector3 inkRestScale;

        internal bool InitializeDisplay()
        {
            bool ready = parcel != null && leftFlap != null && rightFlap != null && ink != null
                && leftFold.IsAvailable && rightFold.IsAvailable;
            if (ready)
            {
                restPosition = parcel.anchoredPosition;
                if (contents != null)
                {
                    contentsRestPosition = contents.rectTransform.anchoredPosition;
                    contentsRestSize = contents.rectTransform.sizeDelta;
                }
                inkRestPosition = ink.rectTransform.anchoredPosition;
                inkRestScale = ink.rectTransform.localScale;
                leftPawRect = leftPaw != null ? leftPaw.rectTransform : null;
                if (leftPawRect != null) leftPawRestPosition = leftPawRect.anchoredPosition;
            }
            gameObject.SetActive(ready);
            return ready;
        }

        internal void Present(BoxFoldingRun run, int index, double time, bool visible, float arrival, float departure,
            float swipeContact, float stampSeconds, float stampContact)
        {
            if (!visible)
            {
                HideParcel();
                return;
            }
            if (!parcel.gameObject.activeSelf) parcel.gameObject.SetActive(true);

            BoxPattern pattern = run.PatternAt(index);
            FoldingBeat left = run.LeftFoldAt(index);
            FoldingBeat right = run.BeatAt(index, 1);
            FoldingBeat stamp = run.BeatAt(index, 2);
            bool leftOpen = pattern is BoxPattern.BothOpen or BoxPattern.LeftOpen;
            bool rightOpen = pattern is BoxPattern.BothOpen or BoxPattern.RightOpen;
            float flight = Mathf.InverseLerp(swipeContact, 1f, departure);
            bool showDispatch = flight > 0f && dispatch.IsAvailable && stamp.HasInput && stamp.Passed &&
                (!leftOpen || left.Passed) && (!rightOpen || right.Passed) && run.BeatAt(index, 3).Passed;

            float reach = EaseOut(flight);
            float halfViewport = ((RectTransform)parcel.parent).rect.width * 0.5f;
            float halfParcel = parcel.rect.size.magnitude * parcel.localScale.x * 0.5f;
            float extraTravel = Mathf.Max(0f, halfViewport + halfParcel - Mathf.Min(entryDistance, exitDistance));
            float x = Mathf.Lerp(entryDistance + extraTravel, 0f, EaseOut(arrival)) -
                ((showDispatch ? exitDistance * 0.82f : exitDistance) + extraTravel) * reach;
            float y = Mathf.Sin((flight > 0f ? flight : arrival) * Mathf.PI) * 20f;
            parcel.anchoredPosition = restPosition + new Vector2(x, y);
            parcel.localRotation = Quaternion.Euler(0, 0, 9f * (1f - arrival) + 9f * reach);

            RhythmSpriteSheet leftArt = Select(left, leftOpen, leftFold, leftMistake);
            RhythmSpriteSheet rightArt = Select(right, rightOpen, rightFold, rightMistake);
            leftArt.Show(leftFlap, showDispatch ? -1 : FoldFrame(leftArt, leftOpen, left, time));
            rightArt.Show(rightFlap, showDispatch ? -1 : FoldFrame(rightArt, rightOpen, right, time));
            dispatch.Show(sentParcel, showDispatch ? Mathf.RoundToInt(Mathf.Min(8, dispatch.LastFrame) * flight) : -1);

            float stampProgress = Age(stamp, time, stampSeconds);
            float impactPose = stamp.Passed ? StampReachPose : stampContact;
            bool stamped = stampProgress >= impactPose || (stampProgress >= 0f && departure > 0f);
            RhythmSpriteSheet inkArt = Select(stamp, true, inkHit, inkMiss);
            float leftProgress = FoldProgress(left, leftOpen, time);
            float rightProgress = FoldProgress(right, rightOpen, time);
            ShowContents(index, showDispatch, leftProgress, rightProgress);
            float fold = Mathf.Min(leftProgress, rightProgress);
            float inkProgress = Mathf.InverseLerp(impactPose, 1f, stampProgress);
            int inkFrame = Frame(inkArt, stamp.Passed ? Mathf.Min(inkProgress, fold) : inkProgress);
            RectTransform mark = ink.rectTransform;
            float scale = stamp.Passed ? Mathf.Lerp(0.72f, 1f, fold) : 1f;
            mark.localScale = inkRestScale * scale;
            // 원본 자국이 타일 왼쪽 위에 있으므로 실제 그려진 자국을 상자 중앙에 맞춘다.
            Vector2 centerCorrection = stamp.Passed ? new Vector2(0.138f, -0.070f) : new Vector2(0.122f, -0.052f);
            mark.anchoredPosition = inkRestPosition + Vector2.Scale(mark.rect.size, centerCorrection) * scale;
            bool showInk = stamped && !showDispatch;
            Texture finalImprint = stamp.Passed ? finalHit : finalMiss;
            if (showInk && inkFrame == inkArt.LastFrame && finalImprint != null)
            {
                ink.enabled = true;
                ink.texture = finalImprint;
                ink.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            else
                inkArt.Show(ink, showInk ? inkFrame : -1);

            float leftAge = leftOpen ? Age(left, time, FoldPawSeconds) : -1f;
            float rightAge = rightOpen ? Age(right, time, FoldPawSeconds) : -1f;
            RhythmSpriteSheet leftPawArt = Select(left, true, pawFold, pawMissFold);
            RhythmSpriteSheet rightPawArt = Select(right, true, pawFold, pawMissFold);
            int leftPawFrame = ActiveFrame(leftPawArt, leftAge);
            int rightPawFrame = ActiveFrame(rightPawArt, rightAge);
            float stampPawProgress = FoldingLineVisual.StampPawProgress(stamp, time, stampSeconds, StampHeldPose);
            Vector2 leftPawPosition = leftPawRestPosition;
            if (stampPawProgress >= 0f && stampPawProgress < 1f)
            {
                leftPawArt = Select(stamp, true, pawStamp, pawMissStamp);
                leftPawFrame = ActiveFrame(leftPawArt, stampPawProgress);
                if (stamp.Passed && leftPawRect != null)
                {
                    float reachProgress = Mathf.InverseLerp(2f / 15f, StampReachPose, stampProgress);
                    float slideProgress = Mathf.Clamp01((stampProgress - StampReachPose) * stampSeconds / stampSlideSeconds);
                    float offset = Mathf.SmoothStep(0f, 1f, reachProgress) * Mathf.SmoothStep(1f, 0f, slideProgress);
                    leftPawPosition += Vector2.Scale(leftPawRect.rect.size, stampReach) * offset;
                    if (time < stamp.ReleaseTime && stampPawProgress >= StampHeldPose)
                    {
                        float shake = Mathf.Sin((float)(time - stamp.InputTime) * 57f);
                        leftPawPosition += new Vector2(shake * 1.5f, -1.2f + shake * 0.7f);
                    }
                    else if (time >= stamp.ReleaseTime)
                        leftPawPosition += Vector2.up * (18f * Mathf.InverseLerp(StampHeldPose, 1f, stampPawProgress));
                }
            }
            if (departure > 0f && run.BeatAt(index, 3).HasInput)
            {
                rightPawArt = pawDispatch;
                rightPawFrame = ActiveFrame(rightPawArt, departure);
            }
            if (leftPawRect != null && leftPawRect.anchoredPosition != leftPawPosition)
                leftPawRect.anchoredPosition = leftPawPosition;
            leftPawArt.Show(leftPaw, leftPawFrame);
            rightPawArt.Show(rightPaw, rightPawFrame, mirrored: true);
            ShowIdleArms(leftPawFrame < 0, rightPawFrame < 0);
        }

        internal void HideParcel()
        {
            if (parcel.gameObject.activeSelf) parcel.gameObject.SetActive(false);
            ShowIdleArms(true, true);
        }

        private void ShowContents(int index, bool dispatched, float leftFoldProgress, float rightFoldProgress)
        {
            if (contents == null || parcelContents == null || parcelContents.Length == 0)
                return;

            // 양쪽 뚜껑이 덮는 만큼 그림과 UV를 함께 잘라 상자 안쪽에만 소품을 남긴다.
            float start = leftFoldProgress * 0.5f;
            float end = 1f - rightFoldProgress * 0.5f;
            contents.enabled = !dispatched && end > start;
            if (!contents.enabled)
                return;

            contents.texture = parcelContents[index % parcelContents.Length];
            contents.uvRect = new Rect(start, 0f, end - start, 1f);
            RectTransform rect = contents.rectTransform;
            rect.sizeDelta = new Vector2(contentsRestSize.x * (end - start), contentsRestSize.y);
            rect.anchoredPosition = contentsRestPosition + Vector2.right * ((start + end - 1f) * 0.5f * contentsRestSize.x);
        }

        private void ShowIdleArms(bool left, bool right)
        {
            if (leftIdleArm != null)
                leftIdleArm.enabled = left;
            if (rightIdleArm != null)
                rightIdleArm.enabled = right;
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
