using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmPackingLine : MonoBehaviour
    {
        [Serializable]
        private sealed class Worker
        {
            public RhythmSpriteSheet walk, carry;
        }

        [SerializeField, Tooltip("오른쪽에서 왼쪽으로 흐르는 벨트 표면 한 칸입니다.")]
        private RectTransform treadTile;
        [SerializeField, Tooltip("작업대에서 벨트의 상자를 집는 강아지입니다.")]
        private RawImage dog;
        [SerializeField, Tooltip("차례대로 들어오는 작업자의 스프라이트를 표시합니다.")]
        private RawImage visitingWorker;
        [SerializeField, Tooltip("출근 순서에 맞춘 빈손 걷기와 상자 운반 스프라이트 시트입니다.")]
        private Worker[] workers;
        [SerializeField, Tooltip("벨트 위 상자들과 두 작업자가 주고받는 상자입니다.")]
        private RawImage[] parcels;
        [SerializeField] private RawImage handoffParcel;
        [SerializeField] private RhythmSpriteSheet dogGive;
        [SerializeField, Min(1f), Tooltip("상자 하나를 받아 전달하는 데 걸리는 시간입니다. 단위는 초입니다.")]
        private float cycleSeconds = 4.2f;
        [SerializeField, Min(0.01f), Tooltip("벨트가 1초 동안 이동하는 거리입니다. 화면 너비를 1로 계산합니다.")]
        private float beltSpeed = 0.155f;
        [SerializeField, Range(0f, 1f), Tooltip("메뉴 높이를 1로 했을 때 상자가 놓이는 벨트 높이입니다.")]
        private float beltHeight = 0.185f;
        // The parcel's authored Y offset lowers the belt and pickup pose together.
        private float beltOffsetY;
        private float ParcelBeltHeight => beltHeight + beltOffsetY / Mathf.Max(1f, frame.rect.height);

        private const float WalkIn = 0.04f;
        private const float Pickup = 0.18f;
        private const float Lifted = 0.32f;
        private const float Arrive = 0.48f;
        private const float TurnToWorker = 0.43f;
        private const float Receive = 0.55f;
        private const float PickupX = 0.32f;
        private const float WalkRate = 15f;
        private const float PickupPose = 0.34f;
        private const float ReturnTurnStart = 0.62f;
        private const float ReturnTurnEnd = 0.80f;

        private static readonly Vector2 Entrance = new Vector2(-0.10f, 0.165f);
        private const float ReceiverY = 0.195f;
        private const float TurnAfterReceive = 0.62f;
        private const float WalkOut = 0.96f;
        private const float HandoffOffsetX = 0.02f;
        private const float HandoffY = 0.24f;

        private RectTransform frame;
        private RectTransform[] treads;
        private double startedAt;
        private float dogReveal, firstWalkIn;
        private Vector2 dogRestPosition;
        private float workerRestX, workerAnchorX;
        private int pickedCycle, nextServingCycle;
        private bool serving;

        private void Awake()
        {
            beltOffsetY = parcels[0].rectTransform.anchoredPosition.y;
            frame = (RectTransform)transform;
            dogRestPosition = dog.rectTransform.anchoredPosition;
            workerRestX = visitingWorker.rectTransform.anchoredPosition.x;
            workerAnchorX = visitingWorker.rectTransform.anchorMin.x;
        }

        private void OnEnable()
        {
            startedAt = Time.unscaledTimeAsDouble;
            pickedCycle = int.MinValue;
            serving = false;
        }

        private void OnDisable()
        {
            dog.enabled = false;
            handoffParcel.enabled = false;
        }

        internal void SetServing(bool active, float revealSeconds = 0f)
        {
            if (active && !serving)
            {
                double time = (Time.unscaledTimeAsDouble - startedAt) / cycleSeconds;
                nextServingCycle = (int)Math.Ceiling(time + revealSeconds / cycleSeconds - Pickup);
                firstWalkIn = Mathf.Max(WalkIn, (float)(time - nextServingCycle));
            }
            serving = active;
        }

        internal void SetDogReveal(float progress) => dogReveal = progress;

        private void LateUpdate()
        {
            double elapsed = Time.unscaledTimeAsDouble - startedAt;
            int cycle = (int)(elapsed / cycleSeconds);
            float t = (float)(elapsed / cycleSeconds - cycle);

            bool presentingHandoff = serving && cycle >= nextServingCycle && dogReveal > 0f;
            if (presentingHandoff && dogReveal >= 1f && t >= Pickup && t < Lifted)
                pickedCycle = cycle;

            DrawTread(elapsed);
            DrawBeltParcels(elapsed);

            float remaining = 1f - dogReveal;
            dog.rectTransform.anchoredPosition = dogRestPosition - Vector2.up * (remaining * remaining * remaining * dog.rectTransform.rect.height);
            float receiverX = workerAnchorX + workerRestX / Mathf.Max(1f, frame.rect.width);
            float reach = 0f;
            float flip = 1f;
            if (presentingHandoff)
            {
                reach = PickupPose * Mathf.InverseLerp(0f, Lifted, t);
                if (pickedCycle == cycle)
                {
                    float give = Mathf.InverseLerp(TurnToWorker, Receive, t);
                    float reset = Mathf.InverseLerp(ReturnTurnStart, ReturnTurnEnd, t);
                    float turnToWorker = Turn(t, Lifted, TurnToWorker);
                    if (turnToWorker < 0f)
                        reach = give * (1f - reset);
                    flip = turnToWorker * Turn(t, ReturnTurnStart, ReturnTurnEnd);
                }
            }
            if (serving || dogReveal <= 0f)
                DrawDog(dogReveal > 0f ? Mathf.RoundToInt(dogGive.LastFrame * reach * dogReveal) : -1, flip);

            bool delivering = pickedCycle == cycle;
            DrawHandoff(t, presentingHandoff && delivering, receiverX);
            visitingWorker.enabled = (presentingHandoff || delivering && t >= Receive) && t < WalkOut;
            if (visitingWorker.enabled)
                DrawWorker(workers[cycle % workers.Length], t, cycle == nextServingCycle ? firstWalkIn : WalkIn, delivering, receiverX);
        }

        private void DrawBeltParcels(double elapsed)
        {
            double phase = elapsed / cycleSeconds - Pickup;
            int passed = (int)Math.Floor(phase);
            float spacing = beltSpeed * cycleSeconds;
            float firstX = PickupX - (float)(phase - passed) * spacing;
            float halfWidth = parcels[0].rectTransform.rect.width * 0.5f / Mathf.Max(1f, frame.rect.width);
            for (int i = 0; i < parcels.Length; i++)
            {
                float x = firstX + i * spacing;
                parcels[i].enabled = passed + i != pickedCycle && x >= -halfWidth && x <= 1f + halfWidth;
                Place(parcels[i], new Vector2(x, ParcelBeltHeight));
            }
        }

        private void DrawHandoff(float t, bool holding, float receiverX)
        {
            handoffParcel.enabled = holding && t < Receive;
            if (!handoffParcel.enabled) return;

            Vector2 onBelt = new Vector2(PickupX, ParcelBeltHeight);
            float dogX = dog.rectTransform.anchorMin.x + dog.rectTransform.anchoredPosition.x / Mathf.Max(1f, frame.rect.width);
            Vector2 rightHand = new Vector2(dogX + 0.042f, 0.263f);
            Vector2 leftHand = new Vector2(dogX - 0.042f, 0.263f);
            Vector2 position;
            if (t < Lifted)
                position = Vector2.Lerp(onBelt, rightHand, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Pickup, Lifted, t)));
            else if (t < TurnToWorker)
                position = Vector2.LerpUnclamped(rightHand, leftHand, (1f - Turn(t, Lifted, TurnToWorker)) * 0.5f);
            else
                position = Vector2.Lerp(leftHand, new Vector2(receiverX + HandoffOffsetX, HandoffY), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnToWorker, Receive, t)));
            Place(handoffParcel, position);
            float lift = Mathf.InverseLerp(Pickup, Lifted, t);
            handoffParcel.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.2f, 1.5f, lift);
        }

        private void DrawWorker(Worker worker, float t, float walkIn, bool carrying, float receiverX)
        {
            Vector2 receiver = new Vector2(receiverX, ReceiverY);
            float facing = 1f;
            Vector2 position;
            int frameIndex;
            RhythmSpriteSheet frames;
            if (t < Arrive)
            {
                frames = worker.walk;
                position = Vector2.Lerp(Entrance, receiver, Mathf.InverseLerp(walkIn, Arrive, t));
                frameIndex = WalkFrame(frames, Mathf.Max(0f, t - walkIn));
            }
            else if (t < Receive)
            {
                frames = worker.walk;
                position = receiver;
                frameIndex = 0;
            }
            else
            {
                frames = carrying ? worker.carry : worker.walk;
                facing = Turn(t, Receive, TurnAfterReceive);
                position = Vector2.Lerp(receiver, Entrance, Mathf.InverseLerp(TurnAfterReceive, WalkOut, t));
                frameIndex = WalkFrame(frames, Mathf.Max(0f, t - TurnAfterReceive));
            }

            Place(visitingWorker, position);
            frames.Show(visitingWorker, frameIndex, facing < 0f);
            visitingWorker.rectTransform.localScale = new Vector3(Mathf.Max(0.03f, Mathf.Abs(facing)), 1f, 1f);
        }

        private int WalkFrame(RhythmSpriteSheet frames, float cycleProgress) =>
            (int)(cycleProgress * cycleSeconds * WalkRate) % (frames.LastFrame + 1);

        private void DrawTread(double elapsed)
        {
            float width = Mathf.Max(1f, treadTile.rect.width);
            int count = Mathf.CeilToInt(frame.rect.width / width) + 2;
            if (treads == null || treads.Length < count)
            {
                int oldCount = treads?.Length ?? 0;
                Array.Resize(ref treads, count);
                if (oldCount == 0)
                {
                    treads[0] = treadTile;
                    oldCount = 1;
                }
                for (int i = oldCount; i < count; i++)
                {
                    treads[i] = Instantiate(treadTile, frame);
                    treads[i].SetSiblingIndex(treadTile.GetSiblingIndex() + 1);
                }
            }

            float offset = (float)(elapsed * (frame.rect.width * beltSpeed) % width);
            for (int i = 0; i < treads.Length; i++)
                treads[i].anchoredPosition = new Vector2(i * width - offset, 0f);
        }

        private void Place(RawImage image, Vector2 normalized)
        {
            RectTransform rect = image.rectTransform;
            rect.anchoredPosition = Vector2.Scale(normalized - rect.anchorMin, frame.rect.size);
        }

        private static float Turn(float t, float from, float to) =>
            Mathf.Cos(Mathf.PI * Mathf.InverseLerp(from, to, t));

        private void DrawDog(int frame, float facing)
        {
            dogGive.Show(dog, frame, facing < 0f);
            dog.rectTransform.localScale = new Vector3(Mathf.Max(0.03f, Mathf.Abs(facing)), 1f, 1f);
        }
    }
}
