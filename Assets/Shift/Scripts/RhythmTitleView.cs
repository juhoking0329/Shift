using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTitleView : MonoBehaviour
    {
        private const int DefaultSelection = 1;

        [SerializeField, Tooltip("종이 타이틀과 메뉴 버튼을 담는 프레임입니다. 로고의 편집 모드 위치가 메뉴에서의 최종 위치입니다.")]
        private RectTransform logo, layout;
        [SerializeField, Tooltip("상자에서 타이틀이 다 나온 뒤 클릭을 기다리는 위치입니다.")]
        private RectTransform standbyAnchor;
        [SerializeField, Tooltip("타이틀이 상자 앞면을 뚫고 보이지 않도록 아래를 가립니다.")]
        private RectMask2D logoReveal;
        [SerializeField, Tooltip("타이틀을 눌러서 메뉴를 여는 버튼입니다.")]
        private Button standbyButton;
        [SerializeField, Tooltip("타이틀에서 클릭이나 Space를 기다리는 안내입니다.")]
        private GameObject standbyPrompt;
        [SerializeField] private CanvasGroup menuGroup;
        [SerializeField, Tooltip("설정, 게임 시작, 종료 버튼 순서입니다.")]
        private RhythmTitleButton[] buttons;
        [SerializeField, Tooltip("선택한 종이 버튼에 주는 색입니다.")]
        private Color selectedTint = new Color32(255, 232, 181, 255);
        [SerializeField, Range(0.1f, 1f), Tooltip("타이틀이 상자에서 나오기 시작할 때의 크기 비율입니다.")]
        private float riseStartScale = 0.5f;
        [SerializeField, Range(0.1f, 1f), Tooltip("메뉴에서 위로 이동한 타이틀의 크기 비율입니다.")]
        private float menuLogoScale = 0.8f;
        [SerializeField, Min(0.05f), Tooltip("타이틀을 눌렀을 때 줄어들며 위로 올라가는 시간입니다. 단위는 초입니다.")]
        private float logoSlideSeconds = 0.92f;
        [SerializeField, Min(0f), Tooltip("타이틀을 누른 뒤 첫 버튼이 나오기까지의 시간입니다. 단위는 초입니다.")]
        private float firstButtonDelay = 0.30f;
        [SerializeField, Min(0f), Tooltip("앞 버튼이 출발한 뒤 다음 버튼이 출발하기까지의 시간입니다. 단위는 초입니다.")]
        private float buttonStagger = 0.18f;
        [SerializeField, Min(0.05f), Tooltip("각 버튼이 타이틀 뒤에서 자기 위치까지 나오는 시간입니다. 단위는 초입니다.")]
        private float buttonTravelSeconds = 0.60f;

        private Vector2 menuLogoPosition;
        private Vector3 logoScale, layoutScale;
        private double shownAt;
        private float menuAnimationTime;
        private int selectedIndex = -1;
        private bool menuReady, pointerSelection, animateMenu, hidingMenu, currentReduceFlash = true;
        private FoldingMode shownMode;

        private float MenuRevealSeconds => Mathf.Max(logoSlideSeconds,
            firstButtonDelay + (buttons.Length - 1) * buttonStagger + buttonTravelSeconds);

        internal void Bind(BoxFoldingPrototype game)
        {
            Vector3 menuScale = logo.localScale;
            logoScale = new Vector3(menuScale.x / menuLogoScale, menuScale.y / menuLogoScale, menuScale.z);
            layoutScale = layout.localScale;
            menuLogoPosition = logo.anchoredPosition;

            foreach (RhythmTitleButton button in buttons)
                button.Capture(PointerChanged);

            standbyButton.onClick.AddListener(game.OpenTitle);
            buttons[0].Control.onClick.AddListener(game.OpenSettings);
            buttons[1].Control.onClick.AddListener(game.StartFromTitle);
            buttons[2].Control.onClick.AddListener(game.ExitGame);
        }

        internal void Show(FoldingMode mode)
        {
            animateMenu = shownMode == FoldingMode.Standby && mode == FoldingMode.Title;
            shownMode = mode;
            shownAt = Time.unscaledTimeAsDouble;
            hidingMenu = false;
            SetMenuReady(false);
            ChangeSelection(-1, false);

            bool standby = mode == FoldingMode.Standby;
            bool menu = mode is FoldingMode.Title or FoldingMode.Settings;
            layout.localScale = layoutScale;
            logoReveal.padding = Vector4.zero;
            logo.gameObject.SetActive(standby || menu);
            standbyButton.gameObject.SetActive(standby);
            standbyPrompt.SetActive(standby);
            menuGroup.gameObject.SetActive(menu);
            if (standby)
                PlaceLogo(standbyAnchor.anchoredPosition, 1f);
            if (menu)
                Present(mode, currentReduceFlash);
        }

        internal void PresentRise(float progress, Vector3 boxRim)
        {
            RectTransform mask = logoReveal.rectTransform;
            Vector2 rim = mask.InverseTransformPoint(boxRim);
            Vector2 from = rim - Vector2.up * (0.5f * logo.rect.height * logoScale.y * riseStartScale + 6f);
            float remaining = 1f - progress;
            float rise = 1f - remaining * remaining * remaining;
            PlaceLogo(Vector2.Lerp(from, standbyAnchor.anchoredPosition, rise), Mathf.SmoothStep(riseStartScale, 1f, progress));
            logoReveal.padding = new Vector4(0f, Mathf.Clamp(rim.y - mask.rect.yMin, 0f, mask.rect.height), 0f, 0f);
            logo.gameObject.SetActive(true);
        }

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

        internal void Present(FoldingMode mode, bool reduceFlash)
        {
            currentReduceFlash = reduceFlash;
            if (hidingMenu)
                return;

            float elapsed = (float)(Time.unscaledTimeAsDouble - shownAt);
            float settings = mode == FoldingMode.Settings ? Mathf.SmoothStep(0f, 1f, elapsed / 0.23f) : 0f;
            layout.localScale = layoutScale * Mathf.Lerp(1f, 0.78f, settings);

            bool revealing = mode == FoldingMode.Title && animateMenu;
            float revealSeconds = MenuRevealSeconds;
            menuAnimationTime = revealing ? Mathf.Min(elapsed, revealSeconds) : revealSeconds;
            SetMenuReady(mode == FoldingMode.Title && menuAnimationTime >= revealSeconds);
            PresentMenu(menuAnimationTime);
        }

        internal IEnumerator HideMenu()
        {
            hidingMenu = true;
            SetMenuReady(false);
            ChangeSelection(-1, false);

            float from = menuAnimationTime;
            double startedAt = Time.unscaledTimeAsDouble;
            do
            {
                float elapsed = (float)(Time.unscaledTimeAsDouble - startedAt);
                menuAnimationTime = Mathf.Max(0f, from - elapsed);
                PresentMenu(menuAnimationTime);
                yield return null;
            }
            while (menuAnimationTime > 0f);
        }

        private void SetMenuReady(bool available)
        {
            if (available && !menuReady && selectedIndex < 0)
                ChangeSelection(DefaultSelection, false);
            menuReady = available;
            menuGroup.blocksRaycasts = available;
            menuGroup.interactable = available;
        }

        private void PresentMenu(float time)
        {
            float slide = Mathf.SmoothStep(0f, 1f, time / logoSlideSeconds);
            PlaceLogo(Vector2.Lerp(standbyAnchor.anchoredPosition, menuLogoPosition, slide), Mathf.Lerp(1f, menuLogoScale, slide));

            for (int index = 0; index < buttons.Length; index++)
            {
                float departure = firstButtonDelay + index * buttonStagger;
                float travel = Mathf.Clamp01((time - departure) / buttonTravelSeconds);
                buttons[index].RevealFrom(logo.anchoredPosition, travel);
                buttons[index].Present(currentReduceFlash);
            }
        }

        private void PlaceLogo(Vector2 position, float scale)
        {
            logo.anchoredPosition = position;
            logo.localScale = new Vector3(logoScale.x * scale, logoScale.y * scale, logoScale.z);
        }

        private void PointerChanged(RhythmTitleButton button, bool entered)
        {
            if (!menuReady)
                return;

            int index = Array.IndexOf(buttons, button);
            if (entered)
                ChangeSelection(index, true);
            else if (pointerSelection && selectedIndex == index)
                ChangeSelection(DefaultSelection, false);
        }

        private void ChangeSelection(int index, bool fromPointer)
        {
            pointerSelection = fromPointer;
            selectedIndex = index;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = i == index;
                buttons[i].Control.targetGraphic.color = selected ? selectedTint : Color.white;
                buttons[i].SetSelected(selected, currentReduceFlash);
            }
        }
    }
}
