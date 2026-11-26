using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTitleView : MonoBehaviour
    {
        private const int DefaultSelection = 0;
        private const double PromptBlinkSeconds = 0.5;
        private const double LogoSwaySeconds = 2;
        private const float LogoSwayDegrees = 5f;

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
        [SerializeField] private RectMask2D receiptMask;
        [SerializeField, Tooltip("게임 시작, 설정, 종료 버튼 순서입니다.")]
        private RhythmTitleButton[] buttons;
        [SerializeField, Tooltip("세 메뉴 항목 뒤에서 타이틀과 함께 나오는 종이입니다.")]
        private RectTransform menuPaper;
        [SerializeField, Range(0.1f, 1f), Tooltip("타이틀이 상자에서 나오기 시작할 때의 크기 비율입니다.")]
        private float riseStartScale = 0.5f;
        [SerializeField, Min(0.05f), Tooltip("타이틀을 눌렀을 때 위로 올라가는 시간입니다. 단위는 초입니다.")]
        private float logoSlideSeconds = 0.92f;
        [SerializeField, Min(0f), Tooltip("타이틀을 누른 뒤 영수증 출력이 시작되기까지의 시간입니다. 단위는 초입니다.")]
        private float receiptDelay = 0.24f;
        [SerializeField, Min(0.05f), Tooltip("영수증이 전부 출력되기까지 걸리는 시간입니다. 단위는 초입니다.")]
        private float receiptTravelSeconds = 0.84f;

        private Vector2 menuLogoPosition, receiptPosition;
        private RectTransform receipt;
        private Vector3 logoScale, layoutScale;
        private Quaternion logoRestRotation;
        private double shownAt, logoSwayStartedAt;
        private float menuAnimationTime;
        private int selectedIndex = -1;
        private bool menuReady, animateMenu, hidingMenu, selectedByPointer;
        private FoldingMode shownMode;
        private Coroutine pendingActivation;

        private float MenuRevealSeconds => Mathf.Max(logoSlideSeconds,
            receiptDelay + receiptTravelSeconds);

        internal void Bind(BoxFoldingPrototype game)
        {
            logoScale = logo.localScale;
            logoRestRotation = logo.localRotation;
            layoutScale = layout.localScale;
            menuLogoPosition = logo.anchoredPosition;
            receipt = (RectTransform)menuGroup.transform;
            receiptPosition = receipt.anchoredPosition;

            foreach (RhythmTitleButton button in buttons)
                button.Capture(OnPointerChanged);

            standbyButton.onClick.AddListener(game.OpenTitle);
            buttons[0].Control.onClick.AddListener(() => ConfirmButton(buttons[0], game.StartFromTitle));
            buttons[1].Control.onClick.AddListener(() => ConfirmButton(buttons[1], game.OpenSettings));
            buttons[2].Control.onClick.AddListener(() => ConfirmButton(buttons[2], game.ExitGame));
        }

        internal void Show(FoldingMode mode)
        {
            CancelActivation();
            animateMenu = shownMode == FoldingMode.Standby && mode == FoldingMode.Title;
            shownMode = mode;
            shownAt = Time.unscaledTimeAsDouble;
            hidingMenu = false;
            SetMenuReady(false);
            ChangeSelection(-1);

            bool standby = mode == FoldingMode.Standby;
            bool menu = mode is FoldingMode.Title or FoldingMode.Settings;
            layout.localScale = layoutScale;
            logoReveal.padding = Vector4.zero;
            logo.gameObject.SetActive(standby || menu);
            standbyButton.gameObject.SetActive(standby);
            standbyPrompt.SetActive(standby);
            menuGroup.gameObject.SetActive(menu);
            if (standby)
            {
                logoSwayStartedAt = shownAt;
                PlaceLogo(standbyAnchor.anchoredPosition, 1f);
            }
            if (!animateMenu) logo.localRotation = logoRestRotation;
            if (menu)
                Present(mode);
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
            if (!menuReady || pendingActivation != null)
                return;

            int current = selectedIndex < 0 ? DefaultSelection : selectedIndex;
            int next = (current + direction + buttons.Length) % buttons.Length;
            ChangeSelection(next);
        }

        internal void ActivateSelection()
        {
            if (menuReady)
                buttons[selectedIndex < 0 ? DefaultSelection : selectedIndex].Control.onClick.Invoke();
        }

        internal void Present(FoldingMode mode)
        {
            if (hidingMenu)
                return;

            double now = Time.unscaledTimeAsDouble;
            if (mode is FoldingMode.Standby or FoldingMode.Title)
                PresentLogoSway(now);
            if (mode == FoldingMode.Standby)
            {
                bool promptVisible = (long)((now - shownAt) / PromptBlinkSeconds) % 2 == 0;
                if (standbyPrompt.activeSelf != promptVisible) standbyPrompt.SetActive(promptVisible);
                return;
            }

            float elapsed = (float)(now - shownAt);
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
            CancelActivation();
            hidingMenu = true;
            SetMenuReady(false);
            ChangeSelection(-1);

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
            if (available && !menuReady)
                ChangeSelection(DefaultSelection);
            menuReady = available;
            menuGroup.blocksRaycasts = available;
            menuGroup.interactable = available;
        }

        private void PresentMenu(float time)
        {
            float slide = Mathf.SmoothStep(0f, 1f, time / logoSlideSeconds);
            PlaceLogo(Vector2.Lerp(standbyAnchor.anchoredPosition, menuLogoPosition, slide), 1f);

            RectTransform mask = receiptMask.rectTransform;
            Rect paper = menuPaper.rect;
            float paperHeight = paper.height * menuPaper.localScale.y;
            float printed = Mathf.SmoothStep(0f, 1f, (time - receiptDelay) / receiptTravelSeconds);
            float unprintedHeight = paperHeight * (1f - printed);
            receipt.anchoredPosition = receiptPosition + Vector2.up * unprintedHeight;
            Vector3 paperTop = menuPaper.TransformPoint(0f, paper.yMax, 0f);
            float slotY = mask.InverseTransformPoint(paperTop).y - unprintedHeight;
            receiptMask.padding = new Vector4(0f, 0f, 0f, Mathf.Max(0f, mask.rect.yMax - slotY));

            foreach (RhythmTitleButton button in buttons)
                button.Present();
        }

        private void PresentLogoSway(double now)
        {
            float phase = (float)((now - logoSwayStartedAt) % LogoSwaySeconds / LogoSwaySeconds);
            float angle = Mathf.Sin(phase * 2f * Mathf.PI) * LogoSwayDegrees;
            logo.localRotation = logoRestRotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }

        private void PlaceLogo(Vector2 position, float scale)
        {
            logo.anchoredPosition = position;
            logo.localScale = new Vector3(logoScale.x * scale, logoScale.y * scale, logoScale.z);
        }

        private void OnPointerChanged(RhythmTitleButton button, bool hovered)
        {
            if (!menuReady || pendingActivation != null)
                return;

            int index = Array.IndexOf(buttons, button);
            if (hovered)
                ChangeSelection(index, fromPointer: true);
            else if (selectedByPointer && selectedIndex == index)
                ChangeSelection(DefaultSelection);
        }

        private void ConfirmButton(RhythmTitleButton button, Action action)
        {
            if (!menuReady || pendingActivation != null)
                return;

            ChangeSelection(Array.IndexOf(buttons, button));
            float remaining = button.SelectionDrawRemaining;
            if (remaining <= 0f)
                action();
            else
                pendingActivation = StartCoroutine(ConfirmAfterDrawing(remaining, action));
        }

        private IEnumerator ConfirmAfterDrawing(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            pendingActivation = null;
            action();
        }

        private void CancelActivation()
        {
            if (pendingActivation == null)
                return;

            StopCoroutine(pendingActivation);
            pendingActivation = null;
        }

        private void ChangeSelection(int index, bool fromPointer = false)
        {
            selectedByPointer = fromPointer;
            selectedIndex = index;
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].SetSelected(i == index);
        }
    }
}
