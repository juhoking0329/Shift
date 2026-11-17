using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTitleView : MonoBehaviour
    {
        private const int DefaultSelection = 1;
        private const int RevealFramesPerButton = 2;

        [SerializeField, Tooltip("별도 카메라와 상자로 오프닝을 연출하는 오브젝트입니다.")]
        private RhythmOpeningView opening;
        [SerializeField, Tooltip("클릭하면 메뉴가 열리는 타이틀입니다.")]
        private Button logo;
        [SerializeField, Tooltip("상자의 앞면 아래에 있는 타이틀이 보이지 않도록 가립니다.")]
        private RectMask2D titleReveal;
        [SerializeField] private CanvasGroup logoGroup, menuGroup;
        [SerializeField] private GameObject startHint, menuHint, backgroundArtwork;
        [SerializeField] private RectTransform layout;
        [SerializeField, Tooltip("설정, 게임 시작, 종료 버튼 순서입니다.")]
        private RhythmTitleButton[] buttons;

        private RectTransform logoRect;
        private RectTransform[] buttonRects;
        private Vector2[] menuPositions;
        private Vector2 logoPosition, logoRiseOrigin;
        private Vector3 logoScale, layoutScale;
        private Color selectedTint, idleTint;
        private double shownAt;
        private int menuStartFrame, selectedIndex = -1;
        private bool menuReady, pointerSelection, animateMenu, titleRiseStarted, currentReduceFlash = true;
        private FoldingMode shownMode;

        internal void Bind(BoxFoldingPrototype game, Color selected, Color idle)
        {
            selectedTint = selected;
            idleTint = idle;
            logoRect = (RectTransform)logo.transform;
            logoPosition = logoRect.anchoredPosition;
            logoScale = logoRect.localScale;
            layoutScale = layout.localScale;
            opening.Capture();

            buttonRects = new RectTransform[buttons.Length];
            menuPositions = new Vector2[buttons.Length];
            for (int index = 0; index < buttons.Length; index++)
            {
                buttons[index].Capture(PointerChanged);
                buttonRects[index] = (RectTransform)buttons[index].transform;
                menuPositions[index] = buttonRects[index].anchoredPosition;
            }

            logo.onClick.AddListener(game.OpenTitle);
            buttons[0].Control.onClick.AddListener(game.OpenSettings);
            buttons[1].Control.onClick.AddListener(game.OpenStages);
            buttons[2].Control.onClick.AddListener(game.ExitGame);
        }

        internal void Show(FoldingMode mode)
        {
            bool visible = mode is FoldingMode.Opening or FoldingMode.Standby or FoldingMode.Title or FoldingMode.Settings;
            animateMenu = shownMode == FoldingMode.Standby && mode == FoldingMode.Title;
            shownMode = mode;
            shownAt = Time.unscaledTimeAsDouble;
            menuStartFrame = Time.frameCount;
            menuReady = false;
            ChangeSelection(-1, false);
            opening.SetVisible(visible);
            Set(gameObject, visible);
            if (!visible)
                return;

            if (mode == FoldingMode.Opening)
            {
                opening.ResetOpening(shownAt);
                titleRiseStarted = false;
            }

            Set(backgroundArtwork, mode != FoldingMode.Opening);
            Set(logo.gameObject, mode != FoldingMode.Opening);
            Set(startHint, mode == FoldingMode.Standby);
            Set(menuHint, false);
            Set(menuGroup.gameObject, mode is FoldingMode.Title or FoldingMode.Settings);
            titleReveal.enabled = mode == FoldingMode.Opening;
            logo.interactable = mode == FoldingMode.Standby;
            logoGroup.blocksRaycasts = logo.interactable;
            Present(mode, 0f, true);
        }

        internal void HideOpeningSet() => opening.SetVisible(false);
        internal void BeginOpening() => opening.Begin(Time.unscaledTimeAsDouble);
        internal void BeginOpeningAt(Vector2 screenPoint) => opening.BeginAt(screenPoint, Time.unscaledTimeAsDouble);

        internal void MoveSelection(int direction)
        {
            if (!menuReady)
                return;

            int current = selectedIndex < 0 ? DefaultSelection : selectedIndex;
            int next = (current + direction + buttons.Length) % buttons.Length;
            ChangeSelection(next, false);
        }

        internal void ActivateSelection()
        {
            if (menuReady)
                buttons[selectedIndex < 0 ? DefaultSelection : selectedIndex].Control.onClick.Invoke();
        }

        internal bool Present(FoldingMode mode, float musicBeat, bool reduceFlash)
        {
            currentReduceFlash = reduceFlash;
            double now = Time.unscaledTimeAsDouble;
            float elapsed = (float)(now - shownAt);
            if (mode == FoldingMode.Opening)
                return PresentOpening(now);

            float lift = mode == FoldingMode.Standby ? 0f : animateMenu ? EaseOut(elapsed / 0.24f) : 1f;
            float settings = mode == FoldingMode.Settings ? EaseOut(elapsed / 0.23f) : 0f;
            float beatDecay = 1f - Mathf.Clamp01(musicBeat);
            float pulse = beatDecay * beatDecay * (reduceFlash ? 0.007f : 0.016f);

            logoGroup.alpha = 1f;
            logoRect.anchoredPosition = logoPosition + Vector2.up * (34f * lift);
            logoRect.localScale = logoScale * (1f + pulse);
            layout.localScale = layoutScale * Mathf.Lerp(1f, 0.78f, settings);
            if (mode is FoldingMode.Title or FoldingMode.Settings)
                PresentMenu(mode, reduceFlash);

            return false;
        }

        private bool PresentOpening(double now)
        {
            bool finished = opening.Present(now, Time.frameCount);
            layout.localScale = layoutScale;
            Set(logo.gameObject, opening.TitleVisible);
            if (!opening.TitleVisible)
            {
                logoGroup.alpha = 0f;
                return false;
            }

            if (!titleRiseStarted)
            {
                logoRiseOrigin = opening.ProjectTitleOrigin(layout);
                titleRiseStarted = true;
            }

            float rise = EaseOut(opening.RiseProgress);
            float bottomPadding = Mathf.Clamp(opening.ProjectTitleEdge(layout) - layout.rect.yMin, 0f, layout.rect.height);
            titleReveal.padding = new Vector4(0f, bottomPadding, 0f, 0f);
            logoGroup.alpha = Mathf.Clamp01(rise * 3f);
            logoRect.anchoredPosition = Vector2.Lerp(logoRiseOrigin, logoPosition, rise);
            logoRect.localScale = logoScale * Mathf.Lerp(0.52f, 1f, rise);
            return finished;
        }

        private void PresentMenu(FoldingMode mode, bool reduceFlash)
        {
            int frame = Time.frameCount - menuStartFrame;
            bool revealing = mode == FoldingMode.Title && animateMenu;
            bool ready = mode == FoldingMode.Title && (!revealing || frame >= RevealFramesPerButton * buttons.Length - 1);
            bool justRevealed = ready && !menuReady;

            menuReady = ready;
            menuGroup.blocksRaycasts = ready;
            menuGroup.interactable = ready;
            Set(menuHint, ready);

            for (int index = 0; index < buttons.Length; index++)
            {
                int buttonFrame = frame - index * RevealFramesPerButton;
                Set(buttons[index].gameObject, !revealing || buttonFrame >= 0);
                buttonRects[index].anchoredPosition = menuPositions[index] + Vector2.up * (revealing && buttonFrame == 0 ? 52f : 0f);
            }

            if (justRevealed)
                ChangeSelection(DefaultSelection, false);
            if (ready && selectedIndex >= 0)
                buttons[selectedIndex].Present(reduceFlash);
        }

        private void PointerChanged(RhythmTitleButton button, bool entered)
        {
            if (!menuReady)
                return;

            int index = Array.IndexOf(buttons, button);
            if (entered)
                ChangeSelection(index, true);
            else if (pointerSelection && selectedIndex == index)
                ChangeSelection(-1, false);
        }

        private void ChangeSelection(int index, bool fromPointer)
        {
            pointerSelection = fromPointer;
            selectedIndex = index;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = i == index;
                buttons[i].Control.image.color = selected ? selectedTint : idleTint;
                buttons[i].SetSelected(selected, currentReduceFlash);
            }
        }

        private static void Set(GameObject target, bool active)
        {
            if (target.activeSelf != active)
                target.SetActive(active);
        }

        private static float EaseOut(float value)
        {
            float remaining = 1f - Mathf.Clamp01(value);
            return 1f - remaining * remaining * remaining;
        }
    }
}
