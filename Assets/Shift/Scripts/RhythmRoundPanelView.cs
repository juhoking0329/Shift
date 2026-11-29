using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    internal enum PauseAction { Resume, Settings, Restart, Stages, Title }

    [DisallowMultipleComponent]
    public sealed class RhythmRoundPanelView : MonoBehaviour
    {
        [SerializeField, Tooltip("일시정지, 재개와 튜토리얼 결과에 표시할 제목, 설명, 조작 안내입니다.")]
        private Text modeTitle, modeDetail, modeKeys;

        [SerializeField, Tooltip("튜토리얼 종료 결과를 표시하는 기존 용지입니다.")]
        private GameObject tutorialResultPanel;
        [SerializeField] private RawImage pauseMenu;
        [SerializeField, Tooltip("일시정지 중에만 플레이 화면을 어둡게 하는 레이어입니다.")]
        private GameObject pauseShade;
        [SerializeField, Tooltip("계속하기, 설정, 재시작, 스테이지 선택, 타이틀 메뉴 순서입니다.")]
        private Button[] pauseButtons;
        [SerializeField, Tooltip("일시정지 버튼과 같은 순서의 빨간색 선택 표시입니다.")]
        private RawImage[] pauseHighlights;
        [SerializeField, Tooltip("빨간색 동그라미가 그려지는 스프라이트 시트입니다.")]
        private RhythmSpriteSheet highlightFrames;
        [SerializeField, Tooltip("일시정지 제목과 메뉴 버튼에 사용되는 문구입니다.")]
        private Text[] menuLabels;
        [SerializeField, Tooltip("일시정지 메뉴의 한국어 글꼴입니다.")]
        private Font koreanMenuFont;
        [SerializeField] private GameObject resumeCountdownPanel;
        [SerializeField] private Text resumeCountdown;
        [SerializeField, Tooltip("재개 카운트다운 그림을 표시합니다. 이미지를 연결하지 않으면 숫자를 표시합니다.")]
        private Image resumeCountdownArtwork;
        [SerializeField, Tooltip("3, 2, 1 순서로 표시할 카운트다운 스프라이트입니다.")]
        private Sprite[] resumeCountdownFrames = new Sprite[3];
        private PauseAction selectedAction;
        private PauseAction? hoveredAction;
        private bool keyboardFocused;
        private double hoveredAt;

        internal void Bind(Action<PauseAction> select)
        {
            for (int index = 0; index < pauseButtons.Length; index++)
            {
                PauseAction action = (PauseAction)index;
                Button button = pauseButtons[index];
                button.onClick.AddListener(() => select(action));
                var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                hover.callback.AddListener(_ =>
                {
                    if (!button.IsInteractable()) return;
                    Select(action);
                    hoveredAction = action;
                    hoveredAt = Time.unscaledTimeAsDouble;
                });
                EventTrigger trigger = button.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
                trigger.triggers.Add(hover);
                var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                leave.callback.AddListener(_ =>
                {
                    if (hoveredAction == action) Select(PauseAction.Resume);
                });
                trigger.triggers.Add(leave);
            }
        }

        internal void Select(PauseAction action)
        {
            selectedAction = action;
            hoveredAction = null;
            keyboardFocused = false;
        }

        internal void MoveSelection(int columns, int rows)
        {
            if (selectedAction == PauseAction.Resume)
            {
                if (columns > 0) selectedAction = PauseAction.Restart;
                else if (columns < 0 || rows > 0) selectedAction = PauseAction.Settings;
            }
            else
            {
                int slot = (int)selectedAction - 1;
                int row = slot / 2 + rows;
                int column = Mathf.Clamp(slot % 2 + columns, 0, 1);
                selectedAction = row < 0 ? PauseAction.Resume : (PauseAction)(1 + Mathf.Min(row, 1) * 2 + column);
            }
            hoveredAction = null;
            keyboardFocused = true;
        }

        internal void ConfirmSelection()
        {
            Button button = pauseButtons[(int)selectedAction];
            if (button.IsInteractable()) button.onClick.Invoke();
        }

        internal void ApplyLanguage(RhythmLanguage language)
        {
            if (language != RhythmLanguage.Korean || koreanMenuFont == null)
                return;

            foreach (Text label in menuLabels)
                label.font = koreanMenuFont;
        }

        internal void PresentPause()
        {
            tutorialResultPanel.SetActive(false);
            pauseMenu.gameObject.SetActive(true);
            pauseShade.SetActive(true);
            resumeCountdownPanel.SetActive(false);
            for (int index = 0; index < pauseHighlights.Length; index++)
            {
                if ((int?)hoveredAction == index)
                    highlightFrames.ShowProgress(pauseHighlights[index], Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - hoveredAt) / 0.25f));
                else
                    highlightFrames.Show(pauseHighlights[index], keyboardFocused && index == (int)selectedAction ? highlightFrames.LastFrame : -1);
            }
        }

        internal void PresentCountdown(int remaining)
        {
            tutorialResultPanel.SetActive(false);
            pauseMenu.gameObject.SetActive(false);
            pauseShade.SetActive(false);
            resumeCountdownPanel.SetActive(true);
            int index = 3 - remaining;
            Sprite frame = index >= 0 && index < resumeCountdownFrames.Length ? resumeCountdownFrames[index] : null;
            resumeCountdownArtwork.sprite = frame;
            resumeCountdownArtwork.enabled = frame != null;
            resumeCountdown.enabled = frame == null;
            resumeCountdown.text = remaining.ToString();
        }

        internal void HidePauseMenu()
        {
            pauseMenu.gameObject.SetActive(false);
            pauseShade.SetActive(false);
        }

        internal void PresentTutorialResult(string title, string detail, string keys)
        {
            pauseMenu.gameObject.SetActive(false);
            pauseShade.SetActive(true);
            resumeCountdownPanel.SetActive(false);
            tutorialResultPanel.SetActive(true);
            modeTitle.text = title;
            bool showDetail = !string.IsNullOrEmpty(detail);
            if (showDetail) modeDetail.text = detail;
            modeDetail.gameObject.SetActive(showDetail);
            modeKeys.text = keys;
        }
    }
}
