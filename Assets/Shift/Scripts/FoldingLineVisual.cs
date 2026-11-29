using System;
using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class FoldingLineVisual : MonoBehaviour
    {
        private const float StampContact = 0.21f;
        private const float SwipeContact = 0.20f;

        internal static float StampPawProgress(FoldingBeat press, double time, float duration, float contactPose)
        {
            if (!press.HasInput) return -1f;
            float progress = (float)((time - press.InputTime) / duration);
            if (!press.Passed || progress < contactPose) return progress;
            double releaseStart = Math.Max(press.InputTime + contactPose * duration, press.ReleaseTime);
            return contactPose + Mathf.Max(0f, (float)((time - releaseStart) / duration));
        }

        [SerializeField] private RhythmPlayArtwork playArtwork;
        private bool usePlayArtwork;

        [Header("상자와 컨베이어")]
        [SerializeField, Tooltip("날개와 발도장을 포함해 함께 움직이는 상자입니다.")]
        private Transform box;

        [SerializeField, Tooltip("상자가 멈춰서 접기와 도장을 하는 작업 위치입니다.")]
        private Transform workPosition;

        [SerializeField, Tooltip("다음 상자가 날아오기 시작하는 화면 오른쪽 위치입니다.")]
        private Transform boxEntry;

        [SerializeField, Tooltip("쳐낸 상자가 사라지는 화면 왼쪽 위치입니다.")]
        private Transform boxExit;

        [SerializeField, Tooltip("왼쪽 날개 회전축입니다. 닫힌 자세가 되도록 날개 메시를 피벗 안쪽에 배치합니다.")]
        private Transform leftHinge;

        [SerializeField, Tooltip("오른쪽 날개 회전축입니다.")]
        private Transform rightHinge;

        [SerializeField, Range(90, 180), Tooltip("열린 날개의 각도입니다. 180도에 가까울수록 좌우로 넓게 펼쳐집니다.")]
        private float openAngle = 145f;

        [Header("발도장과 쳐내기")]
        [SerializeField, Tooltip("3박에 내리찍는 앞발입니다. 씬에 놓인 위치가 상자에 닿는 자세입니다.")]
        private Transform stampPaw;

        [SerializeField, Tooltip("4박에 상자를 오른쪽에서 왼쪽으로 쳐내는 앞발입니다. 씬에 놓인 위치가 상자에 닿는 자세입니다.")]
        private Transform swipePaw;

        [SerializeField, Tooltip("상자에 남아 상자와 함께 이동하는 발도장입니다.")]
        private Transform pawPrint;

        [SerializeField, Min(0.01f), Tooltip("앞발이 내려와 도장을 찍고 올라가는 시간입니다. 단위는 초입니다.")]
        private float stampSeconds = 0.28f;

        [SerializeField, Min(0.01f), Tooltip("상자를 쳐서 왼쪽으로 보내는 최대 시간입니다. 다음 박자에 맞춰 줄어듭니다. 단위는 초입니다.")]
        private float swipeSeconds = 0.22f;

        [SerializeField, Min(0.01f), Tooltip("다음 상자가 오른쪽에서 작업 위치까지 날아오는 최대 시간입니다. 단위는 초입니다.")]
        private float arrivalSeconds = 0.29f;

        [Header("판정 연출")]
        [SerializeField, Tooltip("판정 실패 시 색이 바뀌는 왼쪽 날개 메시입니다.")]
        private MeshRenderer leftFlap;

        [SerializeField, Tooltip("판정 실패 시 색이 바뀌는 오른쪽 날개 메시입니다.")]
        private MeshRenderer rightFlap;

        [SerializeField, Tooltip("최근 상자의 납품 결과를 색으로 표시하는 작업대 신호등입니다.")]
        private MeshRenderer signal;

        [SerializeField, Tooltip("실패한 날개와 반려 신호등에 쓰는 색입니다.")]
        private Color failureColor = new Color(0.95f, 0.32f, 0.28f);

        [SerializeField, Tooltip("납품 신호등에 쓰는 색입니다.")]
        private Color successColor = new Color(0.31f, 0.84f, 0.63f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock tint;
        private Vector3 stampPawContact, swipePawContact;
        private Vector3 swipePawScale, printScale;

        internal bool InitializeDisplay()
        {
            usePlayArtwork = playArtwork != null && playArtwork.InitializeDisplay();
            if (usePlayArtwork)
            {
                if (box != null) SetVisible(box, false);
                if (stampPaw != null) SetVisible(stampPaw, false);
                if (swipePaw != null) SetVisible(swipePaw, false);
                return true;
            }
            if (box == null || workPosition == null || boxEntry == null || boxExit == null || leftHinge == null || rightHinge == null
                || stampPaw == null || swipePaw == null || pawPrint == null || leftFlap == null || rightFlap == null || signal == null)
            {
                Debug.LogError("Gameplay 씬의 상자, 작업 위치, 앞발과 도장 연결을 확인해 주세요.", this);
                return false;
            }

            stampPawContact = stampPaw.localPosition;
            swipePawContact = swipePaw.localPosition;
            swipePawScale = swipePaw.localScale;
            printScale = pawPrint.localScale;
            tint = new MaterialPropertyBlock();
            SetVisible(stampPaw, false);
            SetVisible(swipePaw, false);
            SetVisible(pawPrint, false);
            return true;
        }

        internal bool HasDeparted(BoxFoldingRun run, int boxIndex, double time, double offsetSeconds) =>
            time >= TransferAfter(run, boxIndex, offsetSeconds).OffscreenAt;

        internal void Present(BoxFoldingRun run, int boxCount, double time, double offsetSeconds)
        {
            if (boxCount == 0)
            {
                if (usePlayArtwork) playArtwork.HideParcel();
                else SetVisible(box, false);
                return;
            }
            int beat = run.NearestBeat(time - offsetSeconds);
            int boxIndex = Mathf.Clamp(beat / BoxFoldingRun.BeatsPerBox, 0, boxCount - 1);
            if (boxIndex > 0 && !HasDeparted(run, boxIndex - 1, time, offsetSeconds))
                boxIndex--;

            var transfer = TransferAfter(run, boxIndex, offsetSeconds);
            if (time >= transfer.OffscreenAt && boxIndex + 1 < boxCount)
            {
                boxIndex++;
                transfer = TransferAfter(run, boxIndex, offsetSeconds);
            }

            bool waitsForPickup = run.UsesSongChart || time < run.TimeAt(0) + offsetSeconds;
            bool waitingForFirst = waitsForPickup && boxIndex == 0 &&
                time < run.TimeAt(0) + offsetSeconds - arrivalSeconds;
            bool visible = !waitingForFirst && time < transfer.OffscreenAt;
            float arrival = 1f;
            if (waitsForPickup && boxIndex == 0)
            {
                double firstNote = run.TimeAt(0) + offsetSeconds;
                arrival = Progress(time, firstNote - arrivalSeconds, firstNote);
            }
            else if (boxIndex > 0)
            {
                var previous = TransferAfter(run, boxIndex - 1, offsetSeconds);
                arrival = Progress(time, previous.OffscreenAt, previous.ReadyAt);
            }
            float departure = Progress(time, transfer.SwipeAt, transfer.OffscreenAt);
            if (usePlayArtwork)
            {
                playArtwork.Present(run, boxIndex, time, visible, arrival, departure, SwipeContact, stampSeconds, StampContact);
                return;
            }

            SetVisible(box, visible);
            if (visible)
                PresentBox(run, boxIndex, time, arrival, departure);
            else
            {
                SetVisible(stampPaw, false);
                SetVisible(swipePaw, false);
            }

            int completed = run.Delivered + run.Rejected;
            SetTint(signal, completed == 0 ? null
                : run.ResultAt(completed - 1) == BoxResult.Rejected ? failureColor : successColor);
        }

        private (double SwipeAt, double OffscreenAt, double ReadyAt) TransferAfter(BoxFoldingRun run, int boxIndex, double offsetSeconds)
        {
            const int lastStep = BoxFoldingRun.BeatsPerBox - 1;
            int beat = boxIndex * BoxFoldingRun.BeatsPerBox + lastStep;
            FoldingBeat release = run.BeatAt(boxIndex, lastStep);
            double swipeAt = release.HasInput ? release.InputTime : run.BeatDeadline(beat) + offsetSeconds;
            float total = swipeSeconds + arrivalSeconds;
            float available = (float)(run.NextNoteTime(beat) + offsetSeconds - swipeAt) * 0.94f;
            float duration = Mathf.Clamp(available, 0.01f, total);
            return (swipeAt, swipeAt + duration * (swipeSeconds / total), swipeAt + duration);
        }

        private void PresentBox(BoxFoldingRun run, int boxIndex, double time, float arrival, float departure)
        {
            Vector3 position = workPosition.position;
            Quaternion rotation = workPosition.rotation;
            if (departure >= SwipeContact)
            {
                float flight = Mathf.InverseLerp(SwipeContact, 1f, departure);
                position = Vector3.Lerp(position, boxExit.position, EaseOut(flight));
                position.y += Mathf.Sin(flight * Mathf.PI) * 0.36f;
                rotation *= Quaternion.Euler(0f, -16f * flight, 27f * flight);
            }
            else if (arrival < 1f)
            {
                position = Vector3.Lerp(boxEntry.position, position, EaseOut(arrival));
                position.y += Mathf.Sin(arrival * Mathf.PI) * 0.29f;
                rotation *= Quaternion.Euler(0f, 12f * (1f - arrival), 16f * (1f - arrival));
            }
            box.SetPositionAndRotation(position, rotation);

            BoxPattern pattern = run.PatternAt(boxIndex);
            FoldingBeat left = run.LeftFoldAt(boxIndex);
            FoldingBeat right = run.BeatAt(boxIndex, 1);
            UpdateFlap(leftHinge, leftFlap, left, pattern is BoxPattern.BothOpen or BoxPattern.LeftOpen, openAngle, time);
            UpdateFlap(rightHinge, rightFlap, right, pattern is BoxPattern.BothOpen or BoxPattern.RightOpen, -openAngle, time);

            PresentStamp(run.BeatAt(boxIndex, 2), time, departure > 0f);
            PresentSwipe(departure, run.BeatAt(boxIndex, 3).HasInput);
        }

        private void PresentStamp(FoldingBeat press, double time, bool departing)
        {
            bool pressed = press.HasInput && time >= press.InputTime;
            float progress = Progress(time, press.InputTime, press.InputTime + stampSeconds);
            bool landed = pressed && (progress >= StampContact || departing);
            SetVisible(pawPrint, landed);
            if (landed)
                pawPrint.localScale = printScale * Mathf.SmoothStep(1.23f, 1f, Mathf.InverseLerp(StampContact, 0.58f, progress));

            float pawProgress = StampPawProgress(press, time, stampSeconds, 0.41f);
            bool showPaw = pressed && !departing && pawProgress < 1f;
            SetVisible(stampPaw, showPaw);
            if (!showPaw)
                return;

            float lift = pawProgress < StampContact
                ? Mathf.SmoothStep(1f, 0f, pawProgress / StampContact)
                : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.41f, 1f, pawProgress));
            stampPaw.localPosition = stampPawContact + new Vector3(0f, 1.2f, -0.20f) * lift;
        }

        private void PresentSwipe(float departure, bool hasInput)
        {
            bool swiping = hasInput && departure > 0f;
            SetVisible(swipePaw, swiping);
            if (!swiping)
                return;

            if (departure < SwipeContact)
            {
                swipePaw.localPosition = swipePawContact + Vector3.right * Mathf.SmoothStep(1.7f, 0f, departure / SwipeContact);
                swipePaw.localScale = swipePawScale * Mathf.SmoothStep(0.4f, 1f, departure / SwipeContact);
            }
            else
            {
                float follow = Mathf.InverseLerp(SwipeContact, 1f, departure);
                swipePaw.localPosition = swipePawContact + new Vector3(-1.45f, 0.34f, -0.14f) * EaseOut(follow);
                swipePaw.localScale = swipePawScale * Mathf.SmoothStep(1f, 0.10f, Mathf.InverseLerp(0.35f, 1f, follow));
            }
        }

        private void UpdateFlap(Transform hinge, MeshRenderer surface, FoldingBeat beat, bool startsOpen, float angle, double time)
        {
            float fold = startsOpen ? 0f : 1f;
            if (startsOpen && beat.HasInput)
                fold = Mathf.SmoothStep(0, 1, (float)((time - beat.InputTime) / 0.12));

            hinge.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(angle, 0, fold));
            SetTint(surface, startsOpen && Failed(beat) ? failureColor : null);
        }

        private static bool Failed(FoldingBeat beat) => beat.HasInput && !beat.Passed;

        private static float Progress(double time, double start, double end) => Mathf.Clamp01((float)((time - start) / (end - start)));
        private static float EaseOut(float progress) => 1f - (1f - progress) * (1f - progress);

        private static void SetVisible(Transform element, bool visible)
        {
            if (element.gameObject.activeSelf != visible)
                element.gameObject.SetActive(visible);
        }

        private void SetTint(MeshRenderer surface, Color? color)
        {
            if (!color.HasValue)
            {
                surface.SetPropertyBlock(null);
                return;
            }

            tint.Clear();
            tint.SetColor(ColorId, color.Value);
            surface.SetPropertyBlock(tint);
        }
    }
}
