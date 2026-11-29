using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class RhythmTitleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private enum Decoration { Gear, Box, Door }

        [SerializeField, Tooltip("선택했을 때 움직일 아이콘 종류입니다.")]
        private Decoration decoration;
        [SerializeField, Tooltip("에디터에서 기본 크기를 정하는 아이콘 전체입니다.")]
        private RectTransform icon;
        [SerializeField, Min(1f), Tooltip("선택하면 아이콘의 X와 Y에 곱하는 배율입니다.")]
        private float selectedScale = 1.25f;
        [SerializeField, Min(0.01f), Tooltip("아이콘 크기가 바뀌는 시간입니다. 단위는 초입니다.")]
        private float scaleSeconds = 0.20f;
        [SerializeField, Tooltip("설정 버튼의 큰 톱니바퀴와 작은 톱니바퀴입니다.")]
        private RectTransform gear, smallGear;
        [SerializeField, Tooltip("톱니바퀴의 회전 속도입니다. 단위는 초당 각도입니다.")]
        private float gearDegreesPerSecond = 80f;
        [SerializeField, Tooltip("경첩을 기준으로 펼쳐지는 시작 아이콘의 왼쪽과 오른쪽 뚜껑입니다.")]
        private RhythmPaperLid leftLid, rightLid;
        [SerializeField] private GameObject originalBox;
        [SerializeField] private RawImage animatedBox;
        [SerializeField] private RhythmSpriteSheet boxFrames;
        [SerializeField, Min(0.01f), Tooltip("시작 아이콘의 상자가 열리거나 닫히는 시간입니다. 단위는 초입니다.")]
        private float boxMotionSeconds = 0.62f;
        [SerializeField, Tooltip("왼쪽 경첩을 중심으로 열리는 종료 문의 문짝입니다.")]
        private RectTransform door;
        [SerializeField] private Text label;
        [SerializeField] private Image selectionRing;
        [SerializeField, Tooltip("선택 표시를 그리는 색연필 프레임입니다.")]
        private RawImage animatedSelectionRing;
        [SerializeField] private RhythmSpriteSheet selectionRingFrames;

        private const float DoorAngle = 30f;
        private const float DoorOpenSeconds = 0.24f;
        private const float DoorCloseSeconds = 0.28f;
        private const float RingDrawSeconds = 0.25f;

        private Vector3 iconScale;
        private Quaternion gearStart, smallGearStart, doorClosed;
        private bool selected, keyboardFocused;
        private float scaleAmount, scaleStartAmount, boxAmount, boxStartAmount;
        private float doorAngle, doorStartAngle;
        private double selectionStartedAt, ringStartedAt;
        private Action<RhythmTitleButton, bool> pointerChanged;

        private bool HasRingFrames => animatedSelectionRing != null && selectionRingFrames.IsAvailable;

        internal Button Control { get; private set; }
        internal float SelectionDrawRemaining => selected && !keyboardFocused
            ? Mathf.Max(0f, RingDrawSeconds - (float)(Time.unscaledTimeAsDouble - ringStartedAt)) : 0f;

        internal void Capture(Action<RhythmTitleButton, bool> onPointerChanged)
        {
            Control = GetComponent<Button>();
            pointerChanged = onPointerChanged;
            iconScale = icon.localScale;
            if (door != null)
                doorClosed = door.localRotation;
            selectionRing.enabled = !HasRingFrames;
            selectionRing.fillAmount = 0f;
            selectionRingFrames.Show(animatedSelectionRing, -1);
            if (originalBox != null) originalBox.SetActive(animatedBox == null || !boxFrames.IsAvailable);
        }

        public void OnPointerEnter(PointerEventData eventData) => pointerChanged?.Invoke(this, true);
        public void OnPointerExit(PointerEventData eventData) => pointerChanged?.Invoke(this, false);

        internal void SetSelected(bool value, bool focused)
        {
            double now = Time.unscaledTimeAsDouble;
            if (value && !focused && (!selected || keyboardFocused))
                ringStartedAt = now;
            keyboardFocused = focused;
            if (selected == value)
                return;

            scaleStartAmount = scaleAmount;
            boxStartAmount = boxAmount;
            if (gear != null)
            {
                gearStart = gear.localRotation;
                smallGearStart = smallGear.localRotation;
            }
            doorStartAngle = doorAngle;
            selected = value;
            selectionStartedAt = now;
            Present();
        }

        internal void Present()
        {
            double now = Time.unscaledTimeAsDouble;
            float elapsed = (float)(now - selectionStartedAt);
            float scaleProgress = Mathf.Clamp01(elapsed / scaleSeconds);
            scaleAmount = Mathf.SmoothStep(scaleStartAmount, selected ? 1f : 0f, scaleProgress);
            float scale = Mathf.Lerp(1f, selectedScale, scaleAmount);
            icon.localScale = new Vector3(iconScale.x * scale, iconScale.y * scale, iconScale.z);
            float ringProgress = keyboardFocused ? 1f : Mathf.Clamp01((float)(now - ringStartedAt) / RingDrawSeconds);
            bool showRing = selected || keyboardFocused;
            if (HasRingFrames)
            {
                if (showRing) selectionRingFrames.ShowProgress(animatedSelectionRing, ringProgress);
                else selectionRingFrames.Show(animatedSelectionRing, -1);
            }
            else
                selectionRing.fillAmount = showRing ? ringProgress : 0f;
            if (showRing)
            {
                RectTransform ring = selectionRing.rectTransform;
                float width = Mathf.Min(label.preferredWidth + 68f, label.rectTransform.rect.width);
                ring.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                ring.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Clamp(width * 0.45f, 98f, 134f));
            }

            switch (decoration)
            {
                case Decoration.Gear:
                    if (selected)
                    {
                        float degrees = elapsed * gearDegreesPerSecond;
                        gear.localRotation = gearStart * Quaternion.AngleAxis(degrees % 360f, Vector3.forward);
                        smallGear.localRotation = smallGearStart * Quaternion.AngleAxis(-degrees * (8f / 6f) % 360f, Vector3.forward);
                    }
                    break;
                case Decoration.Box:
                    boxAmount = Mathf.SmoothStep(boxStartAmount, selected ? 1f : 0f, elapsed / boxMotionSeconds);
                    if (animatedBox != null && boxFrames.IsAvailable)
                        boxFrames.ShowProgress(animatedBox, boxAmount);
                    else
                    {
                        leftLid.Present(boxAmount);
                        rightLid.Present(boxAmount);
                    }
                    break;
                case Decoration.Door:
                    float travelSeconds = selected ? DoorOpenSeconds : DoorCloseSeconds;
                    doorAngle = Mathf.SmoothStep(doorStartAngle, selected ? DoorAngle : 0f, elapsed / travelSeconds);
                    door.localRotation = doorClosed * Quaternion.AngleAxis(-doorAngle, Vector3.up);
                    break;
            }
        }

    }
}
