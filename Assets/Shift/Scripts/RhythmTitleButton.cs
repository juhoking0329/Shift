using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class RhythmTitleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private enum Decoration { Gear, Box, ExitSign }

        [SerializeField, Tooltip("선택했을 때 움직일 아이콘 종류입니다.")]
        private Decoration decoration;
        [SerializeField, Tooltip("에디터에서 기본 크기를 정하는 아이콘 전체입니다.")]
        private RectTransform icon;
        [SerializeField, Min(1f), Tooltip("선택하면 아이콘의 X와 Y에 곱하는 배율입니다.")]
        private float selectedScale = 1.25f;
        [SerializeField, Min(0.01f), Tooltip("아이콘 크기가 바뀌는 시간입니다. 단위는 초입니다.")]
        private float scaleSeconds = 0.20f;
        [SerializeField, Tooltip("설정 버튼 위에서 회전하는 한 개의 톱니바퀴입니다.")]
        private RectTransform gear;
        [SerializeField, Tooltip("톱니바퀴의 회전 속도입니다. 단위는 초당 각도입니다.")]
        private float gearDegreesPerSecond = 80f;
        [SerializeField, Tooltip("경첩을 기준으로 펼쳐지는 시작 아이콘의 왼쪽과 오른쪽 뚜껑입니다.")]
        private RhythmPaperLid leftLid, rightLid;
        [SerializeField, Min(0.01f), Tooltip("시작 아이콘의 상자가 열리거나 닫히는 시간입니다. 단위는 초입니다.")]
        private float boxMotionSeconds = 0.62f;
        [SerializeField, Tooltip("종료 표지판에서 밝기가 바뀌는 종이 화살표입니다.")]
        private Graphic lamp;
        [SerializeField] private Color lampOn = new Color32(255, 236, 159, 255);
        [SerializeField, Min(0.05f), Tooltip("EXIT 점등 애니메이션 한 프레임의 길이입니다. 단위는 초입니다.")]
        private float lampFrameSeconds = 0.1f;

        private RectTransform tile;
        private CanvasGroup tileGroup;
        private Vector2 tilePosition;
        private Vector3 tileScale, iconScale;
        private Quaternion gearRest, gearStart;
        private Color lampOff;
        private bool selected;
        private int lampFrame;
        private float scaleAmount, scaleStartAmount, boxAmount, boxStartAmount;
        private double selectionStartedAt, nextLampFrameAt;
        private Action<RhythmTitleButton, bool> pointerChanged;

        internal Button Control { get; private set; }

        internal void Capture(Action<RhythmTitleButton, bool> onPointerChanged)
        {
            Control = GetComponent<Button>();
            pointerChanged = onPointerChanged;
            tile = (RectTransform)transform;
            tileGroup = GetComponent<CanvasGroup>();
            tilePosition = tile.anchoredPosition;
            tileScale = tile.localScale;
            iconScale = icon.localScale;
            if (gear != null) gearStart = gearRest = gear.localRotation;
            if (lamp != null)
                lampOff = lamp.color;
        }

        public void OnPointerEnter(PointerEventData eventData) => pointerChanged?.Invoke(this, true);
        public void OnPointerExit(PointerEventData eventData) => pointerChanged?.Invoke(this, false);

        internal void RevealFrom(Vector2 origin, float amount)
        {
            float travel = Mathf.SmoothStep(0f, 1f, amount);
            tile.anchoredPosition = Vector2.Lerp(origin, tilePosition, travel);
            tile.localScale = tileScale * Mathf.Lerp(0.16f, 1f, travel);
            tileGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.48f, amount));
        }

        internal void SetSelected(bool value, bool reduceFlash)
        {
            if (selected == value)
                return;

            scaleStartAmount = scaleAmount;
            boxStartAmount = boxAmount;
            if (gear != null)
                gearStart = gear.localRotation;
            selected = value;
            selectionStartedAt = Time.unscaledTimeAsDouble;
            lampFrame = 0;
            nextLampFrameAt = selectionStartedAt + lampFrameSeconds;
            Present(reduceFlash);
        }

        internal void Present(bool reduceFlash)
        {
            double now = Time.unscaledTimeAsDouble;
            float elapsed = (float)(now - selectionStartedAt);
            float scaleProgress = Mathf.Clamp01(elapsed / scaleSeconds);
            scaleAmount = Mathf.SmoothStep(scaleStartAmount, selected ? 1f : 0f, scaleProgress);
            float scale = Mathf.Lerp(1f, selectedScale, scaleAmount);
            icon.localScale = new Vector3(iconScale.x * scale, iconScale.y * scale, iconScale.z);
            switch (decoration)
            {
                case Decoration.Gear:
                    gear.localRotation = selected
                        ? gearStart * Quaternion.AngleAxis(elapsed * gearDegreesPerSecond % 360f, Vector3.forward)
                        : Quaternion.Slerp(gearStart, gearRest, Mathf.SmoothStep(0f, 1f, scaleProgress));
                    break;
                case Decoration.Box:
                    boxAmount = Mathf.SmoothStep(boxStartAmount, selected ? 1f : 0f, elapsed / boxMotionSeconds);
                    leftLid.Present(boxAmount);
                    rightLid.Present(boxAmount);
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
                    break;
            }
        }
    }
}
