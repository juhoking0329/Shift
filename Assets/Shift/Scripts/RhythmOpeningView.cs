using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmOpeningView : MonoBehaviour
    {
        private enum Phase { Waiting, PullingBack, LeaningIn, Rattling, Settling, OpeningLids, Rising, Finished }

        private static readonly float[] ShakePoses = { -0.5f, -1f, -0.5f, 0.5f, 1f, 0.5f, 0f };
        [Header("탑뷰 시점 전환")]
        [SerializeField, Tooltip("배경 위에서 탑뷰부터 정면까지 움직이는 상자 프레임입니다.")]
        private RawImage pullbackArtwork;
        [SerializeField, Range(0.1f, 0.9f), Tooltip("첫 프레임에서 테이프 중심의 가로 위치입니다. 프레임 왼쪽은 0, 오른쪽은 1입니다.")]
        private float closeupTapeCenter = 0.453125f;
        [SerializeField, Tooltip("왼쪽 위부터 순서대로 배치한 탑뷰 시점 전환 프레임입니다.")]
        private RhythmSpriteSheet pullbackFrames;
        [SerializeField, Min(0.05f), Tooltip("클릭 후 시점 전환을 재생하는 시간입니다. 단위는 초입니다.")]
        private float pullbackSeconds = 1.45f;
        [SerializeField, Min(0.01f), Tooltip("마지막 풀백 프레임에서 상자가 열리기 전까지의 대기 시간입니다. 단위는 초입니다.")]
        private float handoffSeconds = 0.12f;

        [SerializeField, Tooltip("흔들리는 종이 상자와 클릭 영역입니다.")]
        private RectTransform boxMotion, boxHitArea;
        [SerializeField, Tooltip("풀백이 끝나면 작업대 위에 보이는 종이 상자입니다.")]
        private CanvasGroup boxArtwork;
        [SerializeField, Tooltip("상자가 흔들릴 때 보이는 종이 표시입니다.")]
        private GameObject shakeMarks;
        [SerializeField, Tooltip("상자의 경첩을 기준으로 펼쳐지는 좌우 종이 뚜껑입니다.")]
        private RhythmPaperLid leftLid, rightLid;
        [SerializeField] private GameObject originalBox;
        [SerializeField] private RawImage animatedBox;
        [SerializeField] private RhythmSpriteSheet boxFrames;
        [SerializeField] private RawImage openingPuff;
        [SerializeField] private Texture2D[] puffFrames;
        [SerializeField, Tooltip("타이틀을 가리는 상자 앞면의 윗선입니다.")]
        private RectTransform boxRim;

        [SerializeField, Min(0.1f), Tooltip("대기 중 상자가 흔들리는 간격입니다. 단위는 초입니다.")]
        private float idleShakeIntervalSeconds = 2f;
        [SerializeField, Min(1f), Tooltip("상자의 흔들림 자세를 재생하는 초당 프레임 수입니다.")]
        private float shakeFramesPerSecond = 20f;
        [SerializeField, Min(0f), Tooltip("대기 중 상자가 기울어지는 최대 각도입니다.")]
        private float idleShakeDegrees = 5f;
        [SerializeField, Min(0.05f), Tooltip("상자가 가까이 다가오는 데 걸리는 시간입니다.")]
        private float leanInSeconds = 0.42f;
        [SerializeField, Min(0.05f), Tooltip("상자가 열리기 전 쉼 없이 흔들리는 시간입니다.")]
        private float rapidShakeSeconds = 1f;
        [SerializeField, Min(0f), Tooltip("빠른 흔들림에서 상자가 기울어지는 최대 각도입니다.")]
        private float rapidShakeDegrees = 2f;
        [SerializeField, Min(0f), Tooltip("흔들림 뒤 뚜껑을 열기 전 멈춰 있는 시간입니다.")]
        private float stillSeconds = 1f;
        [SerializeField, Min(0.05f), Tooltip("좌우 뚜껑을 닫힌 자세에서 완전히 여는 시간입니다. 단위는 초입니다.")]
        private float lidOpenSeconds = 0.76f;
        [SerializeField, Min(0.05f), Tooltip("타이틀이 종이 상자에서 올라오는 시간입니다.")]
        private float riseSeconds = 0.92f;

        private Phase phase;
        private double phaseStartedAt, nextShakeAt, nextShakePoseAt;
        private int shakePose;
        private Vector2 boxPosition;
        private Vector3 boxScale;
        private Quaternion boxRotation;
        private RhythmTitleView title;
        private Action titleAppeared;
        private bool HasPullback => pullbackArtwork != null && pullbackFrames.IsAvailable;

        internal void Bind(RhythmTitleView titleView, Action onTitleAppeared)
        {
            boxPosition = boxMotion.anchoredPosition;
            boxScale = boxMotion.localScale;
            boxRotation = boxMotion.localRotation;
            title = titleView;
            titleAppeared = onTitleAppeared;
        }

        internal void Show(FoldingMode mode)
        {
            bool opening = mode == FoldingMode.Opening;
            bool showPullback = opening && HasPullback;
            PresentFactoryPullback(showPullback ? 0f : 1f);
            pullbackFrames.Show(pullbackArtwork, showPullback ? 0 : -1);
            if (!opening && mode is not (FoldingMode.Title or FoldingMode.Settings))
                return;

            phase = opening ? Phase.Waiting : Phase.Finished;
            nextShakeAt = Time.unscaledTimeAsDouble + idleShakeIntervalSeconds;
            shakePose = ShakePoses.Length;
            boxMotion.anchoredPosition = boxPosition;
            boxMotion.localScale = boxScale;
            boxArtwork.alpha = opening && !showPullback ? 1f : 0f;
            SetLids(opening ? 0f : 1f);
            SetRoll(0f);
        }

        internal void BeginOpening()
        {
            if (phase != Phase.Waiting)
                return;

            phase = HasPullback ? Phase.PullingBack : Phase.LeaningIn;
            phaseStartedAt = Time.unscaledTimeAsDouble;
        }

        internal void BeginOpeningAt(Vector2 screenPoint)
        {
            if (HasPullback || RectTransformUtility.RectangleContainsScreenPoint(boxHitArea, screenPoint))
                BeginOpening();
        }

        internal bool Present()
        {
            double now = Time.unscaledTimeAsDouble;
            switch (phase)
            {
                case Phase.Waiting:
                    if (HasPullback)
                    {
                        PresentFactoryPullback(0f);
                        break;
                    }
                    if (now >= nextShakeAt)
                    {
                        nextShakeAt = now + idleShakeIntervalSeconds;
                        StartShake(now, idleShakeDegrees);
                    }
                    else AdvanceShake(now, idleShakeDegrees, false);
                    break;
                case Phase.PullingBack:
                    PresentPullback(now);
                    break;
                case Phase.LeaningIn:
                    float lean = Progress(now, leanInSeconds);
                    boxMotion.localScale = boxScale * Mathf.SmoothStep(1f, 1.12f, lean);
                    SetRoll(0f);
                    if (lean >= 1f)
                    {
                        phase = Phase.Rattling;
                        phaseStartedAt = now;
                        StartShake(now, rapidShakeDegrees);
                    }
                    break;
                case Phase.Rattling:
                    if (now - phaseStartedAt < rapidShakeSeconds)
                        AdvanceShake(now, rapidShakeDegrees, true);
                    else
                    {
                        phase = Phase.Settling;
                        phaseStartedAt = now;
                        SetRoll(0f);
                    }
                    break;
                case Phase.Settling:
                    if (now - phaseStartedAt >= stillSeconds)
                    {
                        phase = Phase.OpeningLids;
                        phaseStartedAt = now;
                        boxMotion.localScale = boxScale;
                        SetLids(0f);
                    }
                    break;
                case Phase.OpeningLids:
                    float lid = Progress(now, lidOpenSeconds);
                    SetLids(Mathf.SmoothStep(0f, 1f, lid));
                    if (lid >= 1f)
                    {
                        phase = Phase.Rising;
                        phaseStartedAt = now;
                        titleAppeared?.Invoke();
                        PresentRise(0f);
                    }
                    break;
                case Phase.Rising:
                    float rise = Progress(now, riseSeconds);
                    PresentRise(rise);
                    if (rise >= 1f)
                        phase = Phase.Finished;
                    break;
            }

            return phase == Phase.Finished;
        }

        private void PresentPullback(double now)
        {
            float elapsed = (float)(now - phaseStartedAt);
            int lastFrame = pullbackFrames.LastFrame;
            int frameIndex = Mathf.RoundToInt(Mathf.Clamp01(elapsed / pullbackSeconds) * lastFrame);
            pullbackFrames.Show(pullbackArtwork, frameIndex);
            PresentFactoryPullback(frameIndex / (float)Mathf.Max(1, lastFrame));
            if (elapsed < pullbackSeconds + handoffSeconds) return;

            pullbackFrames.Show(pullbackArtwork, -1);
            PresentFactoryPullback(1f);
            boxArtwork.alpha = 1f;
            phase = Phase.OpeningLids;
            phaseStartedAt = now;
        }

        private void PresentFactoryPullback(float progress)
        {
            float framingScale = 1f;
            float framingOffsetX = 0f;
            if (HasPullback)
            {
                RectTransform artwork = pullbackArtwork.rectTransform;
                var frame = (RectTransform)artwork.parent;
                var viewport = (RectTransform)frame.parent;
                float width = frame.rect.width;
                float height = frame.rect.height;
                if (width > 0f && height > 0f)
                {
                    float tapeSide = Mathf.Min(closeupTapeCenter, 1f - closeupTapeCenter);
                    float cover = Mathf.Max(viewport.rect.width / (width * 2f * tapeSide), viewport.rect.height / height);
                    float closeup = Mathf.SmoothStep(1f, 0f, progress / 0.22f);
                    framingScale = Mathf.Lerp(1f, Mathf.Max(1f, cover * 1.01f), closeup);
                    framingOffsetX = (0.5f - closeupTapeCenter) * width * framingScale * closeup;
                }
                artwork.localScale = new Vector3(framingScale, framingScale, 1f);
                artwork.anchoredPosition = Vector2.right * framingOffsetX;
            }

            RectTransform background = title.FactoryBackground;
            if (background == null) return;

            // 상자 프레임을 그릴 때 사용한 줌과 카메라 중심을 배경에도 적용한다.
            const float closeupZoom = 7.3f;
            Vector2 closeupCenter = new Vector2(245.48f / 960f, 190f / 540f);
            Vector2 frameCenter = new Vector2(0.5f, 0.5f);
            float zoom = Mathf.Pow(closeupZoom, Mathf.Pow(1f - progress, 2.15f));
            float pan = Mathf.SmoothStep(0f, 1f, progress / 0.95f);
            Vector2 viewCenter = Vector2.Lerp(closeupCenter, frameCenter, pan);
            zoom *= framingScale;
            background.localScale = new Vector3(zoom, zoom, 1f);
            background.anchoredPosition = Vector2.Scale(frameCenter - viewCenter, background.rect.size) * zoom
                + Vector2.right * framingOffsetX;
        }

        private void PresentRise(float progress)
        {
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 1f, progress));
            float height = ((RectTransform)boxMotion.parent).rect.height;
            boxMotion.anchoredPosition = boxPosition - Vector2.up * (height * 0.48f * drop);
            boxArtwork.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 1f, progress));
            title.PresentRise(progress, boxRim.position);
            if (openingPuff != null && puffFrames != null && puffFrames.Length > 0)
            {
                float puff = Mathf.Clamp01(progress / 0.52f);
                openingPuff.enabled = puff < 1f;
                openingPuff.texture = puffFrames[Mathf.Min(Mathf.FloorToInt(puff * puffFrames.Length), puffFrames.Length - 1)];
                openingPuff.color = new Color(1f, 1f, 1f, 1f - puff);
            }
        }

        private float Progress(double now, float duration) => Mathf.Clamp01((float)((now - phaseStartedAt) / Math.Max(0.001, duration)));

        private void StartShake(double now, float degrees)
        {
            shakePose = 0;
            nextShakePoseAt = now + 1.0 / shakeFramesPerSecond;
            SetRoll(ShakePoses[0] * degrees);
        }

        private void AdvanceShake(double now, float degrees, bool repeat)
        {
            if (shakePose >= ShakePoses.Length || now < nextShakePoseAt)
                return;

            shakePose++;
            if (repeat && shakePose == ShakePoses.Length)
                shakePose = 0;
            nextShakePoseAt = now + 1.0 / shakeFramesPerSecond;
            SetRoll(shakePose < ShakePoses.Length ? ShakePoses[shakePose] * degrees : 0f);
        }

        private void SetRoll(float degrees)
        {
            boxMotion.localRotation = boxRotation * Quaternion.AngleAxis(degrees, Vector3.forward);
            shakeMarks.SetActive(degrees != 0f);
        }

        private void SetLids(float progress)
        {
            if (openingPuff != null) openingPuff.enabled = false;
            bool useSheet = animatedBox != null && boxFrames.IsAvailable;
            if (originalBox != null) originalBox.SetActive(!useSheet);
            boxFrames.ShowProgress(animatedBox, progress);
            if (useSheet) return;

            leftLid.Present(progress);
            rightLid.Present(progress);
        }
    }
}
