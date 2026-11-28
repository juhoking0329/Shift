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
        [SerializeField, Tooltip("일시정지 용지 그림과 계속하기 문구 아래의 종이 질감입니다.")]
        private RawImage pauseMenu, resumeLabelPaper;
        [SerializeField, Tooltip("일시정지 메뉴의 기본 상태와 계속하기를 눌렀을 때의 그림입니다.")]
        private Texture pausedArtwork, resumingArtwork;
        [SerializeField, Tooltip("계속하기, 설정, 재시작, 스테이지 선택, 타이틀 메뉴 순서입니다.")]
        private Button[] pauseButtons;
        [SerializeField, Tooltip("일시정지 버튼과 같은 순서의 빨간색 선택 표시입니다.")]
        private Graphic[] pauseHighlights;
        [SerializeField, Tooltip("계속하기 그림에 인쇄된 기본 테두리를 덮는 종이와 재생 아이콘입니다.")]
        private GameObject unmarkedResumePaper;
        [SerializeField, Tooltip("일시정지 제목과 메뉴 버튼에 사용되는 문구입니다.")]
        private Text[] menuLabels;
        [SerializeField, Tooltip("일시정지 메뉴의 한국어 글꼴입니다.")]
        private Font koreanMenuFont;
        [SerializeField] private GameObject resumeCountdownPanel;
        [SerializeField] private Text resumeCountdown;
        private PauseAction selectedAction;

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
                    if (button.IsInteractable()) Select(action);
                });
                EventTrigger trigger = button.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
                trigger.triggers.Add(hover);
            }
        }

        internal void Select(PauseAction action) => selectedAction = action;

        internal void MoveSelection(int columns, int rows)
        {
            if (selectedAction == PauseAction.Resume)
            {
                if (columns > 0) Select(PauseAction.Restart);
                else if (columns < 0 || rows > 0) Select(PauseAction.Settings);
                return;
            }

            int slot = (int)selectedAction - 1;
            int row = slot / 2 + rows;
            int column = Mathf.Clamp(slot % 2 + columns, 0, 1);
            Select(row < 0 ? PauseAction.Resume : (PauseAction)(1 + Mathf.Min(row, 1) * 2 + column));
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

        internal void PresentPause(bool resuming, string countdown)
        {
            tutorialResultPanel.SetActive(false);
            pauseMenu.gameObject.SetActive(true);
            pauseMenu.texture = resumeLabelPaper.texture = resuming ? resumingArtwork : pausedArtwork;
            unmarkedResumePaper.SetActive(!resuming);
            for (int index = 0; index < pauseHighlights.Length; index++)
                pauseHighlights[index].enabled = !resuming && index == (int)selectedAction;
            resumeCountdownPanel.SetActive(resuming);
            if (resuming)
                resumeCountdown.text = countdown;
            foreach (Button button in pauseButtons)
                button.interactable = !resuming;
        }

        internal void PresentTutorialResult(string title, string detail, string keys)
        {
            pauseMenu.gameObject.SetActive(false);
            tutorialResultPanel.SetActive(true);
            modeTitle.text = title;
            bool showDetail = !string.IsNullOrEmpty(detail);
            if (showDetail) modeDetail.text = detail;
            modeDetail.gameObject.SetActive(showDetail);
            modeKeys.text = keys;
        }
    }
}
