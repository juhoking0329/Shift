using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmOpeningView : MonoBehaviour
    {
        private enum Phase { Waiting, LeaningIn, Rattling, Settling, OpeningLids, Rising, Finished }

        private static readonly float[] ShakePoses = { -0.5f, -1f, -0.5f, 0.5f, 1f, 0.5f, 0f };
        [SerializeField, Tooltip("아트가 배치된 16:9 기준 프레임입니다.")]
        private RectTransform frame;
        [SerializeField, Tooltip("흔들리는 종이 상자와 클릭 영역입니다.")]
        private RectTransform boxMotion, boxHitArea;
        [SerializeField, Tooltip("공장 배경으로 넘어갈 때 사라지는 배경 종이와 상자 그림입니다.")]
        private CanvasGroup openingPaper, boxArtwork;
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

        internal void Bind(RhythmTitleView titleView)
        {
            boxPosition = boxMotion.anchoredPosition;
            boxScale = boxMotion.localScale;
            boxRotation = boxMotion.localRotation;
            title = titleView;
        }

        internal void Show(FoldingMode mode)
        {
            if (mode != FoldingMode.Opening)
                return;

            phase = Phase.Waiting;
            nextShakeAt = Time.unscaledTimeAsDouble + idleShakeIntervalSeconds;
            shakePose = ShakePoses.Length;
            boxMotion.anchoredPosition = boxPosition;
            boxMotion.localScale = boxScale;
            openingPaper.alpha = 1f;
            boxArtwork.alpha = 1f;
            SetLids(0f);
            SetRoll(0f);
        }

        internal void BeginOpening()
        {
            if (phase != Phase.Waiting)
                return;

            phase = Phase.LeaningIn;
            phaseStartedAt = Time.unscaledTimeAsDouble;
        }

        internal void BeginOpeningAt(Vector2 screenPoint)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(boxHitArea, screenPoint))
                BeginOpening();
        }

        internal bool Present()
        {
            double now = Time.unscaledTimeAsDouble;
            switch (phase)
            {
                case Phase.Waiting:
                    if (now >= nextShakeAt)
                    {
                        nextShakeAt = now + idleShakeIntervalSeconds;
                        StartShake(now, idleShakeDegrees);
                    }
                    else AdvanceShake(now, idleShakeDegrees, false);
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

        private void PresentRise(float progress)
        {
            float height = frame.rect.height;
            boxMotion.localScale = boxScale * Mathf.Lerp(1.12f, 1f, progress);
            boxMotion.anchoredPosition = boxPosition - Vector2.up * (height * 0.48f * progress);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 1f, progress));
            openingPaper.alpha = 1f - fade;
            boxArtwork.alpha = 1f - fade;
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
