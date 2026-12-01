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
        private const double LogoSwaySeconds = 2;
        private const float LogoSwayDegrees = 5f;

        [SerializeField, Tooltip("종이 타이틀과 메뉴 버튼을 담는 프레임입니다. 로고의 편집 모드 위치가 메뉴에서의 최종 위치입니다.")]
        private RectTransform logo, layout;
        [SerializeField, Tooltip("오프닝과 메뉴에서 공유하는 공장 배경 레이어입니다.")]
        private RectTransform factoryBackground;
        [SerializeField, Tooltip("메인메뉴의 컨베이어와 전달 작업자입니다.")]
        private RhythmPackingLine packingLine;
        [SerializeField, Tooltip("상자에서 타이틀이 나온 뒤의 위치입니다.")]
        private RectTransform standbyAnchor;
        [SerializeField, Tooltip("타이틀이 상자 앞면을 뚫고 보이지 않도록 아래를 가립니다.")]
        private RectMask2D logoReveal;
        [SerializeField] private CanvasGroup menuGroup;
        [SerializeField] private RectMask2D receiptMask;
        [SerializeField, Tooltip("게임 시작, 설정, 종료 버튼 순서입니다.")]
        private RhythmTitleButton[] buttons;
        [SerializeField, Tooltip("세 메뉴 항목을 붙여 놓은 게시판입니다.")]
        private RectTransform menuPaper;
        [SerializeField, Range(0.1f, 1f), Tooltip("타이틀이 상자에서 나오기 시작할 때의 크기 비율입니다.")]
        private float riseStartScale = 0.5f;
        [SerializeField, Min(0f), Tooltip("타이틀이 나타난 뒤 게시판이 내려오기 시작할 때까지의 시간입니다. 단위는 초입니다.")]
        private float receiptDelay = 0.24f;
        [SerializeField, Min(0.05f), Tooltip("게시판이 제자리에 닿기까지 걸리는 시간입니다. 단위는 초입니다.")]
        private float receiptTravelSeconds = 0.84f;

        private Vector2 receiptPosition;
        private RectTransform receipt;
        private Vector3 logoScale, layoutScale;
        private Quaternion logoRestRotation;
        private double shownAt, logoSwayStartedAt;
        private float menuAnimationTime;
        private int selectedIndex = -1;
        private bool menuReady, animateMenu, selectedByPointer;
        private FoldingMode shownMode;
        private Coroutine pendingActivation;

        internal RectTransform FactoryBackground => factoryBackground;

        private float MenuRevealSeconds => receiptDelay + receiptTravelSeconds;
        private float DogTravelSeconds => receiptTravelSeconds * 0.62f;
        private float DogRevealSeconds => receiptDelay + DogTravelSeconds / 0.75f;

        internal void Bind(BoxFoldingPrototype game)
        {
            logoScale = logo.localScale;
            logoRestRotation = logo.localRotation;
            layoutScale = layout.localScale;
            receipt = (RectTransform)menuGroup.transform;
            receiptPosition = receipt.anchoredPosition;

            foreach (RhythmTitleButton button in buttons)
                button.Capture(OnPointerChanged);

            buttons[0].Control.onClick.AddListener(() => ConfirmButton(buttons[0], game.StartFromTitle));
            buttons[1].Control.onClick.AddListener(() => ConfirmButton(buttons[1], game.OpenSettings));
            buttons[2].Control.onClick.AddListener(() => ConfirmButton(buttons[2], game.ExitGame));
        }

        internal void Show(FoldingMode mode)
        {
            CancelActivation();
            animateMenu = shownMode == FoldingMode.Opening && mode == FoldingMode.Title;
            shownMode = mode;
            shownAt = Time.unscaledTimeAsDouble;
            SetMenuReady(false);
            ChangeSelection(-1);

            bool menu = mode is FoldingMode.Title or FoldingMode.Settings;
            if (packingLine != null)
            {
                packingLine.gameObject.SetActive(mode == FoldingMode.Opening || menu);
                packingLine.SetServing(menu, animateMenu ? DogRevealSeconds : 0f);
                packingLine.SetDogReveal(menu && !animateMenu ? 1f : 0f);
            }
            layout.localScale = layoutScale;
            logoReveal.padding = Vector4.zero;
            logo.gameObject.SetActive(menu);
            menuGroup.gameObject.SetActive(menu);
            if (menu)
                PlaceLogo(standbyAnchor.anchoredPosition, 1f);
            if (animateMenu)
                logoSwayStartedAt = shownAt;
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

        internal void MoveSelection(int horizontal, int vertical)
        {
            if (!menuReady || pendingActivation != null)
                return;

            int current = selectedIndex < 0 ? DefaultSelection : selectedIndex;
            int next = (current, horizontal, vertical) switch
            {
                (0, -1, 0) or (0, 0, -1) or (2, -1, 0) => 1,
                (0, 1, 0) or (1, 1, 0) => 2,
                (1, 0, 1) or (2, 0, 1) => 0,
                _ => current
            };
            ChangeSelection(next, keyboardFocus: true);
        }

        internal void ActivateSelection()
        {
            if (menuReady)
                buttons[selectedIndex < 0 ? DefaultSelection : selectedIndex].Control.onClick.Invoke();
        }

        internal void Present(FoldingMode mode)
        {
            double now = Time.unscaledTimeAsDouble;
            if (mode == FoldingMode.Title)
                PresentLogoSway(now);

            float elapsed = (float)(now - shownAt);
            float settings = mode == FoldingMode.Settings ? Mathf.SmoothStep(0f, 1f, elapsed / 0.23f) : 0f;
            layout.localScale = layoutScale * Mathf.Lerp(1f, 0.78f, settings);

            bool revealing = mode == FoldingMode.Title && animateMenu;
            PresentTitleFraming(revealing ? Mathf.SmoothStep(0f, 1f, elapsed / 0.58f) : 1f);
            float revealSeconds = MenuRevealSeconds;
            menuAnimationTime = revealing ? Mathf.Min(elapsed, revealSeconds) : revealSeconds;
            SetMenuReady(mode == FoldingMode.Title && menuAnimationTime >= revealSeconds);
            PresentMenu(menuAnimationTime);
        }

        private void PresentTitleFraming(float amount)
        {
            if (factoryBackground == null) return;
            float zoom = 1f + .08f * amount;
            Vector2 titlePoint = factoryBackground.parent.InverseTransformPoint(standbyAnchor.position);
            factoryBackground.localScale = new Vector3(zoom, zoom, 1f);
            factoryBackground.anchoredPosition = -titlePoint * (zoom - 1f);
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
            RectTransform viewport = receiptMask.rectTransform;
            float drop = Mathf.SmoothStep(0f, 1f, (time - receiptDelay) / receiptTravelSeconds);
            if (packingLine != null)
            {
                packingLine.SetDogReveal(Mathf.InverseLerp(receiptDelay, DogRevealSeconds, time));
            }
            float travel = viewport.rect.height - (menuPaper.anchoredPosition.y - menuPaper.rect.height * 0.5f
                - viewport.rect.yMin) + 8f;
            receipt.anchoredPosition = receiptPosition + Vector2.up * (travel * (1f - drop));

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

        private void ChangeSelection(int index, bool fromPointer = false, bool keyboardFocus = false)
        {
            selectedByPointer = fromPointer;
            selectedIndex = index;
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].SetSelected(i == index && (fromPointer || keyboardFocus));
        }
    }
}
