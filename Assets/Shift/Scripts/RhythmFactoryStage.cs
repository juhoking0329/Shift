using System.Collections;
using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryStage : MonoBehaviour
    {
        [SerializeField] private Text number, title;
        [SerializeField, Tooltip("잠금 아이콘의 표시와 임시 해제 애니메이션을 제어합니다.")]
        private CanvasGroup lockIcon;
        [SerializeField] private GameObject unlockAccent;
        [SerializeField, FormerlySerializedAs("labelInk"), Tooltip("잠긴 스테이지에서 흐리게 보이는 스테이지 카드입니다.")]
        private CanvasGroup cardInk;
        [SerializeField, Tooltip("선택 슬롯의 강조 이미지입니다.")]
        private RawImage selectionRing;
        [SerializeField] private RhythmSpriteSheet selectionFrames;
        [SerializeField, Tooltip("선택 테두리 오른쪽 위에 표시할 강조선 이미지입니다.")]
        private RawImage selectionAccent;
        [SerializeField, Tooltip("강조선의 4×4 애니메이션 시트입니다.")]
        private RhythmSpriteSheet accentFrames;
        [SerializeField, Min(0.01f), Tooltip("선택 테두리가 완성되는 시간입니다. 단위는 초입니다.")]
        private float selectionSeconds = 0.5f;
        [SerializeField, Tooltip("스테이지 이름 위에 남는 클리어 등급과 움직이는 도장의 등급입니다.")]
        private Text clearGrade;
        [SerializeField, Tooltip("퍼펙트 기록에 사용하는 별도 도장 잉크 색입니다.")]
        private Color perfectInk = new Color32(19, 103, 95, 255);

        private bool available, progressKnown, focused;
        private double selectionStartedAt;
        private Graphic gradeOutline;
        private Color normalGradeInk, normalOutlineInk;

        internal RectTransform Card => (RectTransform)transform;
        internal RectTransform GradeStampPoint => (RectTransform)clearGrade.transform.parent;

        private void Awake()
        {
            gradeOutline = GradeStampPoint.GetComponent<RhythmOvalOutline>();
            normalGradeInk = clearGrade.color;
            if (gradeOutline != null) normalOutlineInk = gradeOutline.color;
        }

        internal void Initialize(RhythmWords words, Font font, Font gradeFont, int index)
        {
            number.text = index.ToString();
            title.text = words.GetOrDefault($"stage.name.{index}", words.Get("paper.stage", index));
            if (font != null)
            {
                number.font = font;
                title.font = font;
            }
            if (gradeFont != null) clearGrade.font = gradeFont;
        }

        internal void Focus(bool selected)
        {
            if (focused == selected)
                return;

            focused = selected;
            selectionStartedAt = Time.unscaledTimeAsDouble;
            selectionFrames.Show(selectionRing, selected ? 0 : -1);
            accentFrames.Show(selectionAccent, selected ? 0 : -1);
        }

        private void LateUpdate()
        {
            if (!focused)
                return;

            float progress = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - selectionStartedAt) / selectionSeconds);
            selectionFrames.ShowProgress(selectionRing, progress);
            accentFrames.ShowProgress(selectionAccent, progress);
        }

        internal void Refresh(bool unlocked)
        {
            if (progressKnown && available == unlocked)
                return;

            available = unlocked;
            progressKnown = true;
            cardInk.alpha = unlocked ? 1f : 0.5f;
            number.enabled = unlocked;
            lockIcon.gameObject.SetActive(!unlocked);
        }

        internal bool Locked => !available;

        internal IEnumerator RevealLock(Action unlocked)
        {
            RectTransform icon = (RectTransform)lockIcon.transform;
            Vector2 start = icon.anchoredPosition;
            RawImage artwork = lockIcon.GetComponent<RawImage>();
            Rect closedFrame = artwork.uvRect;
            const int columns = 3;
            const int rows = 3;
            const float frameSize = 1f / columns;
            var frameDuration = new WaitForSecondsRealtime(0.07f);
            try
            {
                for (int frame = 0; frame < columns * rows; frame++)
                {
                    artwork.uvRect = new Rect((frame % columns) * frameSize,
                        (rows - 1 - frame / columns) * frameSize, frameSize, frameSize);
                    if (frame == 4) unlocked?.Invoke();
                    yield return frameDuration;
                }

                if (unlockAccent != null) unlockAccent.SetActive(true);
                const float seconds = 0.32f;
                for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
                {
                    float progress = Mathf.Clamp01(elapsed / seconds);
                    icon.anchoredPosition = start + Vector2.up * (36f * progress);
                    lockIcon.alpha = 1f - progress;
                    yield return null;
                }
            }
            finally
            {
                if (unlockAccent != null) unlockAccent.SetActive(false);
                lockIcon.alpha = 1f;
                icon.anchoredPosition = start;
                artwork.uvRect = closedFrame;
            }
            Refresh(true);
        }

        internal void ShowGrade(string grade)
        {
            bool perfect = grade == "Perfect";
            clearGrade.text = perfect ? "P" : grade ?? string.Empty;
            clearGrade.color = perfect ? perfectInk : normalGradeInk;
            if (gradeOutline != null) gradeOutline.color = perfect ? perfectInk : normalOutlineInk;
            clearGrade.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(grade));
        }
    }
}
