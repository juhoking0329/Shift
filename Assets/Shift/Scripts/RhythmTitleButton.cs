using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class RhythmTitleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private enum Decoration { Gear, Box, ExitSign }

        private const float SelectedScale = 1.1f;
        private const float BoxOpenDegrees = 118f;
        private const float GearTurnDegrees = 11.25f;

        [SerializeField, Tooltip("선택했을 때 움직일 아이콘 종류입니다.")]
        private Decoration decoration;
        [SerializeField, Tooltip("선택하면 X와 Y가 1.1배로 커지는 아이콘 전체입니다.")]
        private RectTransform icon;
        [SerializeField, Tooltip("서로 반대 방향으로 회전하는 큰 톱니바퀴와 작은 톱니바퀴입니다.")]
        private RectTransform largeGear, smallGear;
        [SerializeField, Tooltip("상자 아이콘의 왼쪽과 오른쪽 뚜껑입니다.")]
        private RectTransform leftFlap, rightFlap;
        [SerializeField, Tooltip("종료 표지판에 불이 들어오는 부분입니다.")]
        private Image lamp;
        [SerializeField, Tooltip("점등과 함께 밝기가 바뀌는 EXIT 글자입니다.")]
        private Text lampLabel;
        [SerializeField] private Color lampOn = new Color32(116, 253, 153, 255);
        [SerializeField, Min(0.05f), Tooltip("EXIT 점등 애니메이션 한 프레임의 길이입니다. 단위는 초입니다.")]
        private float lampFrameSeconds = 0.1f;

        private Quaternion largeGearRotation, smallGearRotation, leftRotation, rightRotation;
        private Vector3 iconScale;
        private Color lampOff, lampLabelOff;
        private bool selected;
        private int lampFrame;
        private double selectionStartedAt, nextLampFrameAt;
        private Action<RhythmTitleButton, bool> pointerChanged;

        internal Button Control { get; private set; }

        internal void Capture(Action<RhythmTitleButton, bool> onPointerChanged)
        {
            Control = GetComponent<Button>();
            pointerChanged = onPointerChanged;
            iconScale = icon.localScale;
            if (largeGear != null) largeGearRotation = largeGear.localRotation;
            if (smallGear != null) smallGearRotation = smallGear.localRotation;
            if (leftFlap != null) leftRotation = leftFlap.localRotation;
            if (rightFlap != null) rightRotation = rightFlap.localRotation;
            if (lamp != null)
            {
                lampOff = lamp.color;
                if (lampLabel == null)
                    lampLabel = icon.GetComponentInChildren<Text>(true);
            }
            if (lampLabel != null) lampLabelOff = lampLabel.color;
        }

        public void OnPointerEnter(PointerEventData eventData) => pointerChanged?.Invoke(this, true);
        public void OnPointerExit(PointerEventData eventData) => pointerChanged?.Invoke(this, false);

        internal void SetSelected(bool value, bool reduceFlash)
        {
            if (selected == value)
                return;

            selected = value;
            selectionStartedAt = Time.unscaledTimeAsDouble;
            lampFrame = 0;
            nextLampFrameAt = selectionStartedAt + lampFrameSeconds;
            icon.localScale = selected ? new Vector3(iconScale.x * SelectedScale, iconScale.y * SelectedScale, iconScale.z) : iconScale;
            Present(reduceFlash);
        }

        internal void Present(bool reduceFlash)
        {
            double now = Time.unscaledTimeAsDouble;
            double elapsed = now - selectionStartedAt;
            bool actionPose = selected && (int)(elapsed * 6.0) % 2 == 0;
            switch (decoration)
            {
                case Decoration.Gear:
                    float angle = actionPose ? GearTurnDegrees : 0f;
                    largeGear.localRotation = largeGearRotation * Quaternion.AngleAxis(angle, Vector3.forward);
                    smallGear.localRotation = smallGearRotation * Quaternion.AngleAxis(-angle, Vector3.forward);
                    break;
                case Decoration.Box:
                    leftFlap.localRotation = leftRotation * Quaternion.AngleAxis(actionPose ? BoxOpenDegrees : 0f, Vector3.forward);
                    rightFlap.localRotation = rightRotation * Quaternion.AngleAxis(actionPose ? -BoxOpenDegrees : 0f, Vector3.forward);
                    break;
                case Decoration.ExitSign:
                    if (selected && lampFrame < 6 && now >= nextLampFrameAt)
                    {
                        lampFrame++;
                        nextLampFrameAt = now + lampFrameSeconds;
                    }
                    bool lit = selected && (lampFrame == 0 || lampFrame == 2 || lampFrame == 6);
                    float brightness = lit ? (reduceFlash ? 0.60f : 1f) : 0f;
                    lamp.color = Color.Lerp(lampOff, lampOn, brightness);
                    if (lampLabel != null)
                        lampLabel.color = Color.Lerp(lampLabelOff, Color.white, brightness);
                    break;
            }
        }
    }
}
