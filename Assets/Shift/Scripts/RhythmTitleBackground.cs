using System;
using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTitleBackground : MonoBehaviour
    {
        private const float PickupPhase = 0.25f;
        private const float GripPhase = 0.32f;
        private const float SetDownPhase = 0.65f;
        private const float ReleasePhase = 0.71f;
        private const float WingGrabPhase = 0.83f;
        private const float RearParcelScale = 0.86f;

        [Serializable]
        private sealed class ScrollStrip
        {
            [SerializeField, Tooltip("창문이나 컨베이어 뒤에서 반복해서 움직일 띠입니다.")]
            private RectTransform strip;
            [SerializeField, Min(1f), Tooltip("띠의 그림이 한 번 반복되는 거리입니다. 단위는 UI 픽셀입니다.")]
            private float repeatWidth;
            [SerializeField, Tooltip("초당 이동 거리입니다. 양수는 오른쪽, 음수는 왼쪽입니다.")]
            private float speed;

            private Vector2 rest;

            internal void Capture() => rest = strip.anchoredPosition;

            internal void Present(double elapsed)
            {
                float width = Mathf.Max(1f, repeatWidth);
                float travel = (float)(elapsed * speed % width);
                strip.anchoredPosition = rest + Vector2.right * (travel < 0f ? travel + width : travel);
            }
        }

        [SerializeField, Tooltip("왼쪽 기계팔의 회전부, 손목 기준점, 수직 레일이 보이는 영역과 집게입니다.")]
        private RectTransform boom, wrist, clawLink, claw;
        [SerializeField, Tooltip("열린 자세로 배치한 좌우 집게발입니다.")]
        private RectTransform leftJaw, rightJaw;
        [SerializeField, Min(0f), Tooltip("집게가 컨베이어의 상자 옆면에 닿을 때까지 안으로 회전하는 각도입니다.")]
        private float conveyorGripDegrees = 11.5f;
        [SerializeField, Min(0f), Tooltip("뒤쪽으로 옮겨 작아진 상자의 옆면에 맞추는 집게 회전 각도입니다.")]
        private float rearGripDegrees = 17f;
        [SerializeField, Tooltip("상자를 집는 위치와 벨트 뒤에서 상자를 받는 받침대입니다.")]
        private RectTransform parcelPickup, receivingDeck;
        [SerializeField, Tooltip("오른쪽에서 들어와 기계팔에 순서대로 옮겨지는 상자입니다.")]
        private RectTransform[] conveyorParcels;
        [SerializeField, Min(1f), Tooltip("컨베이어 위 상자 사이의 간격입니다. 단위는 UI 픽셀입니다.")]
        private float parcelSpacing = 480f;
        [SerializeField, Min(0f), Tooltip("컨베이어까지 집게가 내려오는 거리입니다. 단위는 UI 픽셀입니다.")]
        private float clawTravel = 111f;
        [SerializeField, Range(0f, 60f), Tooltip("상자를 들고 벨트 뒤 받침대로 움직일 때 기계팔이 회전하는 각도입니다.")]
        private float boomSwing = 32f;
        [SerializeField, Min(0.1f), Tooltip("상자가 한 개씩 도착하고 기계팔이 한 번 움직이는 간격입니다. 단위는 초입니다.")]
        private float clawCycleSeconds = 6f;
        [SerializeField, Min(0f), Tooltip("내려놓은 상자가 왼쪽 기계 받침 뒤로 들어가는 거리입니다. 단위는 UI 픽셀입니다.")]
        private float receivingTravel = 152f;
        [SerializeField, Tooltip("받침대에서 상자를 집는 닭의 앞쪽과 뒤쪽 날개입니다. 기계 받침에 가려진 대기 자세를 배치합니다.")]
        private RectTransform nearReceivingWing, farReceivingWing;

        [SerializeField, Tooltip("목을 회전축으로 둔 강아지 머리, 앞쪽 작업자, 포장 작업자, 뒤쪽 운반 작업자입니다.")]
        private RectTransform dogHead, floorWorker, tapeWorker, carryWorker;
        [SerializeField, Range(0f, 20f), Tooltip("강아지 머리가 목을 중심으로 한쪽으로 기우는 최대 각도입니다.")]
        private float dogHeadTilt = 6f;
        [SerializeField, Min(0.1f), Tooltip("강아지가 머리를 한 번 좌우로 흔드는 시간입니다. 단위는 초입니다.")]
        private float dogHeadCycleSeconds = 3.2f;
        [SerializeField, Min(0f), Tooltip("상자를 든 닭이 벨트 위에서 왕복하는 편도 거리입니다. 단위는 UI 픽셀입니다.")]
        private float workerTravel = 900f;
        [SerializeField, Min(0.1f), Tooltip("상자를 든 닭이 한쪽 끝에서 다른 쪽 끝까지 걷는 시간입니다. 단위는 초입니다.")]
        private float workerWalkSeconds = 5.8f;
        [SerializeField, Min(0.1f), Tooltip("운반 작업자가 종이처럼 뒤집혀 방향을 바꾸는 시간입니다. 단위는 초입니다.")]
        private float workerTurnSeconds = 0.32f;
        [SerializeField, Tooltip("창문 구름과 컨베이어의 반복 이동 띠입니다.")]
        private ScrollStrip[] strips;

        private Quaternion boomRest, leftJawRest, rightJawRest, dogHeadRest, carryWorkerRotation;
        private Vector2 clawRest, wristRest, pickupPosition, dropPosition, gripOffset;
        private Vector2 nearWingRest, farWingRest;
        private Vector2 floorWorkerRest, tapeWorkerRest, carryWorkerRest;
        private Vector3 carryWorkerScale;
        private Vector3[] parcelScales;
        private RectTransform conveyorArea, workerArea;
        private float dropClawTravel, widestParcel;
        private double startedAt;

        private void Awake()
        {
            startedAt = Time.unscaledTimeAsDouble;
            boomRest = boom.localRotation;
            leftJawRest = leftJaw.localRotation;
            rightJawRest = rightJaw.localRotation;
            clawRest = claw.anchoredPosition;
            wristRest = WristInMachine();
            pickupPosition = parcelPickup.anchoredPosition;
            gripOffset = pickupPosition - (clawRest + Vector2.down * clawTravel);

            boom.localRotation = BoomRotation(1f);
            Vector2 wristAtDrop = WristInMachine() - wristRest;
            boom.localRotation = boomRest;
            dropPosition = new Vector2(pickupPosition.x + wristAtDrop.x, receivingDeck.anchoredPosition.y);
            dropClawTravel = clawRest.y + wristAtDrop.y + gripOffset.y - dropPosition.y;

            conveyorArea = (RectTransform)parcelPickup.parent;
            parcelScales = new Vector3[conveyorParcels.Length];
            for (int index = 0; index < conveyorParcels.Length; index++)
            {
                RectTransform parcel = conveyorParcels[index];
                parcelScales[index] = parcel.localScale;
                widestParcel = Mathf.Max(widestParcel, parcel.rect.width * Mathf.Abs(parcel.localScale.x));
            }

            nearWingRest = nearReceivingWing.anchoredPosition;
            farWingRest = farReceivingWing.anchoredPosition;
            dogHeadRest = dogHead.localRotation;
            floorWorkerRest = floorWorker.anchoredPosition;
            tapeWorkerRest = tapeWorker.anchoredPosition;
            carryWorkerRest = carryWorker.anchoredPosition;
            carryWorkerScale = carryWorker.localScale;
            carryWorkerRotation = carryWorker.localRotation;
            workerArea = (RectTransform)carryWorker.parent;
            foreach (ScrollStrip strip in strips)
                strip.Capture();
        }

        private void LateUpdate()
        {
            double elapsed = Time.unscaledTimeAsDouble - startedAt;
            double cycle = elapsed / clawCycleSeconds;
            double completed = Math.Floor(cycle);
            float phase = (float)(cycle - completed);
            float depth = Ease(phase, 0.42f, 0.55f);
            float withdraw = Ease(phase, WingGrabPhase, 0.99f);
            Vector2 handoff = new Vector2(-receivingTravel * withdraw, 14f * Mathf.Sin(Mathf.PI * withdraw));
            PresentCrane(phase, depth);
            PresentParcels(phase, completed, depth, handoff);
            PresentReceivingWings(phase, handoff);
            PresentWorkers(elapsed);
            foreach (ScrollStrip strip in strips)
                strip.Present(elapsed);
        }

        private Vector2 WristInMachine() => claw.parent.InverseTransformPoint(wrist.position);

        private Quaternion BoomRotation(float swing) =>
            boomRest * Quaternion.AngleAxis(swing * boomSwing, Vector3.forward);

        private void PresentCrane(float phase, float depth)
        {
            float pickupLower = Ease(phase, 0.08f, PickupPhase) - Ease(phase, GripPhase, 0.45f);
            float dropLower = Ease(phase, 0.55f, SetDownPhase) - Ease(phase, ReleasePhase, 0.79f);
            float swing = Ease(phase, 0.42f, 0.55f) - Ease(phase, 0.78f, 0.97f);
            float grip = Ease(phase, PickupPhase, GripPhase) - Ease(phase, SetDownPhase, ReleasePhase);
            boom.localRotation = BoomRotation(swing);
            Vector2 wristTravel = WristInMachine() - wristRest;
            float extension = pickupLower * clawTravel + dropLower * dropClawTravel;
            claw.anchoredPosition = clawRest + wristTravel + Vector2.down * extension;
            float gripAngle = Mathf.Lerp(conveyorGripDegrees, rearGripDegrees, depth) * grip;
            leftJaw.localRotation = leftJawRest * Quaternion.AngleAxis(gripAngle, Vector3.forward);
            rightJaw.localRotation = rightJawRest * Quaternion.AngleAxis(-gripAngle, Vector3.forward);

            float wristY = wristRest.y + wristTravel.y;
            clawLink.anchoredPosition = new Vector2(claw.anchoredPosition.x, wristY);
            // The mask reveals more of the fixed rail as the claw descends.
            clawLink.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(1f, wristY - claw.anchoredPosition.y));
        }

        private void PresentParcels(float phase, double completed, float depth, Vector2 handoff)
        {
            int count = conveyorParcels.Length;
            if (count == 0)
                return;

            int current = (int)(completed % count);
            float exitX = conveyorArea.rect.width + widestParcel * 0.5f;
            float spacing = Mathf.Max(parcelSpacing, (exitX - pickupPosition.x) / Mathf.Max(1, count - 1));
            for (int index = 0; index < count; index++)
            {
                int place = (index - current + count) % count;
                RectTransform parcel = conveyorParcels[index];
                Vector2 position = pickupPosition + Vector2.right * (spacing * Mathf.Max(0f, place + PickupPhase - phase));
                float size = 1f;
                if (place == 0 && phase >= GripPhase)
                {
                    size = Mathf.Lerp(1f, RearParcelScale, depth);
                    position = phase < SetDownPhase
                        ? claw.anchoredPosition + gripOffset
                        : dropPosition + handoff;
                }
                parcel.anchoredPosition = position;
                parcel.localScale = parcelScales[index] * size;
            }
        }

        private void PresentReceivingWings(float phase, Vector2 handoff)
        {
            float reach = Ease(phase, ReleasePhase, WingGrabPhase);
            Vector2 offset = Vector2.right * (receivingTravel * reach) + handoff;
            nearReceivingWing.anchoredPosition = nearWingRest + offset;
            farReceivingWing.anchoredPosition = farWingRest + offset;
        }

        private void PresentWorkers(double elapsed)
        {
            float dogPhase = (float)(elapsed % dogHeadCycleSeconds) / dogHeadCycleSeconds;
            float dogTilt = dogHeadTilt * Mathf.Sin(dogPhase * Mathf.PI * 2f);
            dogHead.localRotation = dogHeadRest * Quaternion.AngleAxis(dogTilt, Vector3.forward);

            float sway = Mathf.Sin((float)(elapsed % 2.8) * Mathf.PI / 1.4f);
            floorWorker.anchoredPosition = floorWorkerRest + new Vector2(11f * sway, 5f * Mathf.Abs(sway));
            floorWorker.localRotation = Quaternion.AngleAxis(-3f * sway, Vector3.forward);
            tapeWorker.anchoredPosition = tapeWorkerRest + Vector2.up * (3f * Mathf.Abs(sway));
            tapeWorker.localRotation = Quaternion.AngleAxis(2f * sway, Vector3.forward);

            float legSeconds = workerWalkSeconds + workerTurnSeconds;
            float cycle = (float)(elapsed % (legSeconds * 2f));
            bool leftward = cycle < legSeconds;
            float leg = leftward ? cycle : cycle - legSeconds;
            float walk = Ease(leg, 0f, workerWalkSeconds);
            float turn = Mathf.InverseLerp(workerWalkSeconds, legSeconds, leg);
            float flip = Mathf.Cos(turn * Mathf.PI) * (leftward ? 1f : -1f);
            float stepBlend = Mathf.Clamp01(Mathf.Min(leg, workerWalkSeconds - leg) / 0.24f);
            float step = Mathf.Sin(leg * Mathf.PI * 2f) * stepBlend;

            float margin = carryWorker.rect.width * Mathf.Abs(carryWorkerScale.x) * 0.5f + 12f;
            float right = Mathf.Clamp(carryWorkerRest.x, margin, Mathf.Max(margin, workerArea.rect.width - margin));
            float left = Mathf.Clamp(carryWorkerRest.x - workerTravel, margin, right);
            float x = Mathf.Lerp(right, left, leftward ? walk : 1f - walk);
            carryWorker.anchoredPosition = new Vector2(x, carryWorkerRest.y + 8f * Mathf.Abs(step));
            carryWorker.localScale = new Vector3(carryWorkerScale.x * flip, carryWorkerScale.y, carryWorkerScale.z);
            carryWorker.localRotation = carryWorkerRotation * Quaternion.AngleAxis(3f * step, Vector3.forward);
        }

        private static float Ease(float phase, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, phase));
    }
}
