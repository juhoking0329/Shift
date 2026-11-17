using System;
using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmOpeningView : MonoBehaviour
    {
        private enum Phase { Waiting, LeaningIn, Rattling, Settling, OpeningLids, Rising, Finished }

        private static readonly float[] ShakePoses = { -0.5f, -1f, -0.5f, 0.5f, 1f, 0.5f, 0f };
        private const int LidOpeningFrames = 5;

        [Header("오프닝 카메라")]
        [SerializeField] private Camera openingCamera, gameplayCamera;
        [SerializeField, Tooltip("첫 Space 뒤에 카메라가 가까이 이동해 바라보는 위치와 각도입니다.")]
        private Transform closeView;
        [SerializeField, Range(15f, 65f), Tooltip("가까이 들여다볼 때의 시야각입니다.")]
        private float closeFieldOfView = 39f;
        [SerializeField, Min(0f), Tooltip("타이틀이 올라오는 동안 카메라가 정속으로 이동하는 월드 Y 거리입니다.")]
        private float cameraRiseHeight = 3.55f;

        [Header("상자와 연출")]
        [SerializeField, Tooltip("로컬 Z로 흔들리는 상자와 양쪽 뚜껑의 경첩입니다.")]
        private Transform box, leftLid, rightLid;
        [SerializeField, Tooltip("닫힌 상자를 클릭할 수 있는 영역의 로컬 너비, 높이, 깊이입니다.")]
        private Vector3 boxClickSize = new Vector3(2.05f, 1.45f, 1.53f);
        [SerializeField, Tooltip("상자가 열린 뒤 타이틀이 올라오기 시작하는 상자 안쪽 지점입니다.")]
        private Transform titleOrigin;
        [SerializeField, Tooltip("올라오는 타이틀을 가리는 상자 앞쪽 윗면입니다.")]
        private Transform titleRevealEdge;
        [SerializeField, Min(0.1f), Tooltip("대기 중 상자가 흔들리는 간격입니다. 단위는 초입니다.")]
        private float idleShakeIntervalSeconds = 2f;
        [SerializeField, Min(1f), Tooltip("상자의 7개 흔들림 자세를 재생하는 초당 프레임 수입니다.")]
        private float shakeFramesPerSecond = 20f;
        [SerializeField, Min(0f), Tooltip("대기 중 상자가 로컬 Z축으로 기울어지는 최대 각도입니다.")]
        private float idleShakeDegrees = 5f;
        [SerializeField, Min(0.05f), Tooltip("첫 Space 뒤 상자를 가까이 보는 데 걸리는 시간입니다.")]
        private float leanInSeconds = 0.42f;
        [SerializeField, Min(0.05f), Tooltip("뚜껑이 열리기 전에 쉼 없이 흔들리는 시간입니다.")]
        private float rapidShakeSeconds = 1f;
        [SerializeField, Min(0f), Tooltip("상자를 선택한 뒤 연속으로 흔들릴 때의 로컬 Z축 최대 각도입니다.")]
        private float rapidShakeDegrees = 2f;
        [SerializeField, Min(0f), Tooltip("흔들림이 끝나고 뚜껑을 열기 전까지 멈춰 있는 시간입니다. 단위는 초입니다.")]
        private float stillSeconds = 1f;
        [SerializeField, Range(0f, 170f), Tooltip("상자 뚜껑이 양쪽으로 활짝 열리는 각도입니다.")]
        private float lidOpenDegrees = 126f;
        [SerializeField, Min(0.05f), Tooltip("타이틀과 카메라가 최종 위치에 도달하는 데 걸리는 시간입니다.")]
        private float riseSeconds = 0.92f;

        private Phase phase;
        private double phaseStartedAt, nextShakeAt, nextShakePoseAt;
        private int phaseStartFrame, shakePose;
        private Vector3 widePosition, boxPosition;
        private Quaternion wideRotation, boxRotation, leftRotation, rightRotation;
        private float wideFieldOfView, roll, beforeLeanRoll, boxHalfWidth;
        private bool visible, gameplayCameraWasEnabled;

        private bool IsWaiting => phase == Phase.Waiting;
        internal bool TitleVisible => phase is Phase.Rising or Phase.Finished;
        internal float RiseProgress { get; private set; }

        internal void Capture()
        {
            Transform cameraTransform = openingCamera.transform;
            widePosition = cameraTransform.position;
            wideRotation = cameraTransform.rotation;
            wideFieldOfView = openingCamera.fieldOfView;
            boxPosition = box.localPosition;
            boxRotation = box.localRotation;
            boxHalfWidth = Mathf.Abs(rightLid.localPosition.x - leftLid.localPosition.x) * 0.5f;
            leftRotation = leftLid.localRotation;
            rightRotation = rightLid.localRotation;
        }

        internal void SetVisible(bool value)
        {
            if (visible == value)
                return;

            visible = value;
            if (value)
            {
                gameplayCameraWasEnabled = gameplayCamera.enabled;
                gameplayCamera.enabled = false;
                gameObject.SetActive(true);
                openingCamera.enabled = true;
            }
            else
            {
                openingCamera.enabled = false;
                gameplayCamera.enabled = gameplayCameraWasEnabled;
                gameObject.SetActive(false);
            }
        }

        internal void ResetOpening(double now)
        {
            phase = Phase.Waiting;
            nextShakeAt = now + idleShakeIntervalSeconds;
            shakePose = ShakePoses.Length;
            RiseProgress = 0f;
            SetRoll(0f);
            SetLids(0f);
            openingCamera.transform.SetPositionAndRotation(widePosition, wideRotation);
            openingCamera.fieldOfView = wideFieldOfView;
        }

        internal void Begin(double now)
        {
            if (!IsWaiting)
                return;

            phase = Phase.LeaningIn;
            phaseStartedAt = now;
            beforeLeanRoll = roll;
        }

        internal void BeginAt(Vector2 screenPoint, double now)
        {
            if (!IsWaiting || !openingCamera.pixelRect.Contains(screenPoint))
                return;

            Ray ray = openingCamera.ScreenPointToRay(screenPoint);
            var localRay = new Ray(box.InverseTransformPoint(ray.origin), box.InverseTransformVector(ray.direction));
            var closedBox = new Bounds(Vector3.up * (boxClickSize.y * 0.5f), boxClickSize);
            if (closedBox.IntersectRay(localRay))
                Begin(now);
        }

        internal Vector2 ProjectTitleOrigin(RectTransform layout) => ProjectInLayout(titleOrigin, layout);

        internal float ProjectTitleEdge(RectTransform layout) => ProjectInLayout(titleRevealEdge, layout).y;

        private Vector2 ProjectInLayout(Transform point, RectTransform layout)
        {
            Vector3 screenPoint = openingCamera.WorldToScreenPoint(point.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layout, screenPoint, null, out Vector2 localPoint);
            return localPoint;
        }

        internal bool Present(double now, int frame)
        {
            switch (phase)
            {
                case Phase.Waiting:
                    if (now >= nextShakeAt)
                    {
                        nextShakeAt = now + idleShakeIntervalSeconds;
                        StartShake(now, idleShakeDegrees);
                    }
                    else
                        AdvanceShake(now, idleShakeDegrees, false);
                    break;
                case Phase.LeaningIn:
                    float lean = Progress(now, leanInSeconds);
                    float eased = Mathf.SmoothStep(0f, 1f, lean);
                    openingCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(widePosition, closeView.position, eased),
                        Quaternion.Slerp(wideRotation, closeView.rotation, eased));
                    openingCamera.fieldOfView = Mathf.Lerp(wideFieldOfView, closeFieldOfView, eased);
                    SetRoll(Mathf.Lerp(beforeLeanRoll, 0f, eased));
                    if (lean >= 1f)
                    {
                        phase = Phase.Rattling;
                        phaseStartedAt = now;
                        StartShake(now, rapidShakeDegrees);
                    }
                    break;
                case Phase.Rattling:
                    if (now - phaseStartedAt < rapidShakeSeconds)
                    {
                        AdvanceShake(now, rapidShakeDegrees, true);
                    }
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
                        phaseStartFrame = frame;
                        SetLids(1f / LidOpeningFrames);
                    }
                    break;
                case Phase.OpeningLids:
                    float lidProgress = Mathf.Clamp01((frame - phaseStartFrame + 1f) / LidOpeningFrames);
                    SetLids(lidProgress);
                    if (lidProgress >= 1f)
                    {
                        phase = Phase.Rising;
                        phaseStartedAt = now;
                    }
                    break;
                case Phase.Rising:
                    RiseProgress = Progress(now, riseSeconds);
                    openingCamera.transform.position = closeView.position + Vector3.up * (cameraRiseHeight * RiseProgress);
                    if (RiseProgress >= 1f)
                        phase = Phase.Finished;
                    break;
            }

            return phase == Phase.Finished;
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
            roll = degrees;
            box.localRotation = boxRotation * Quaternion.AngleAxis(degrees, Vector3.forward);
            float lift = boxHalfWidth * Mathf.Abs(Mathf.Sin(degrees * Mathf.Deg2Rad));
            box.localPosition = boxPosition + Vector3.up * lift;
        }

        private void SetLids(float progress)
        {
            float degrees = lidOpenDegrees * progress;
            leftLid.localRotation = leftRotation * Quaternion.AngleAxis(degrees, Vector3.forward);
            rightLid.localRotation = rightRotation * Quaternion.AngleAxis(-degrees, Vector3.forward);
        }
    }
}
