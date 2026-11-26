using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryStage : MonoBehaviour
    {
        [SerializeField, Tooltip("카드 중심에서 작업자가 도착하는 곳까지의 거리입니다. 기준 픽셀 단위입니다.")]
        private Vector2 arrivalOffset = new Vector2(0f, 72f);
        [SerializeField] private Text number, title;
        [SerializeField, Tooltip("잠금 아이콘의 표시와 임시 해제 애니메이션을 제어합니다.")]
        private CanvasGroup lockIcon;
        [SerializeField] private GameObject unlockAccent;
        [SerializeField, FormerlySerializedAs("labelInk"), Tooltip("잠긴 스테이지에서 흐리게 보이는 스테이지 카드입니다.")]
        private CanvasGroup cardInk;
        [SerializeField, Tooltip("카드를 선택했을 때 보이는 종이 포인트입니다.")]
        private GameObject selection;
        [SerializeField, Tooltip("이 스테이지로 이어지는 점들의 투명도를 조절하는 그룹입니다.")]
        private CanvasGroup incomingPath;
        [SerializeField, Tooltip("스테이지가 열릴 때 순서대로 채우는 점입니다.")]
        private RectTransform[] pathFills;
        [SerializeField, Tooltip("스테이지 이름 위에 남는 클리어 등급과 움직이는 도장의 등급입니다.")]
        private Text clearGrade;
        [SerializeField, Tooltip("카드에 닿아 등급을 남기는 인장 이미지입니다.")]
        private RectTransform strikingSeal;

        private Vector3[] fillScales;
        private bool available, progressKnown;
        private float fillProgress;

        internal RectTransform Card => (RectTransform)transform;
        internal Vector2 Arrival => Card.anchoredPosition + arrivalOffset;

        internal void Initialize(RhythmWords words, Font font, int index)
        {
            incomingPath.gameObject.SetActive(index > 1);
            number.text = index.ToString();
            title.text = words.GetOrDefault($"stage.name.{index}", words.Get("paper.stage", index));
            if (font != null)
            {
                number.font = font;
                title.font = font;
            }

            if (fillScales != null)
                return;

            fillScales = new Vector3[pathFills.Length];
            for (int dot = 0; dot < pathFills.Length; dot++)
                fillScales[dot] = pathFills[dot].localScale;
        }

        internal void Focus(bool selected) => selection.SetActive(selected);

        internal void Refresh(bool unlocked)
        {
            if (progressKnown && available == unlocked)
                return;

            fillProgress = unlocked && !progressKnown ? 1f : 0f;
            available = unlocked;
            progressKnown = true;
            cardInk.alpha = unlocked ? 1f : 0.5f;
            incomingPath.alpha = unlocked ? 1f : 0.2f;
            number.enabled = unlocked;
            lockIcon.gameObject.SetActive(!unlocked);
            RenderPath();
        }

        internal bool Locked => !available;

        internal IEnumerator RevealLock()
        {
            RectTransform icon = (RectTransform)lockIcon.transform;
            Vector2 start = icon.anchoredPosition;
            Refresh(true);
            lockIcon.gameObject.SetActive(true);
            RawImage artwork = lockIcon.GetComponent<RawImage>();
            Rect closedFrame = artwork.uvRect;
            const int columns = 3;
            const int rows = 3;
            const float frameSize = 1f / columns;
            var frameDuration = new WaitForSecondsRealtime(0.07f);
            for (int frame = 0; frame < columns * rows; frame++)
            {
                artwork.uvRect = new Rect((frame % columns) * frameSize,
                    (rows - 1 - frame / columns) * frameSize, frameSize, frameSize);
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
            lockIcon.gameObject.SetActive(false);
            if (unlockAccent != null) unlockAccent.SetActive(false);
            lockIcon.alpha = 1f;
            icon.anchoredPosition = start;
            artwork.uvRect = closedFrame;
        }

        internal void ShowGrade(string grade)
        {
            clearGrade.text = grade ?? string.Empty;
            clearGrade.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(grade));
        }

        internal IEnumerator Stamp(string grade, RectTransform viewport, Action impact)
        {
            if (string.IsNullOrEmpty(grade)) yield break;

            RectTransform stamp = strikingSeal;
            Vector3 restingPosition = stamp.localPosition;
            Vector3 target = stamp.parent.InverseTransformPoint(clearGrade.transform.parent.position);
            Quaternion restingAngle = stamp.localRotation;
            Vector3 restScale = stamp.localScale;
            float belowViewport = stamp.parent.InverseTransformPoint(viewport.TransformPoint(
                new Vector3(viewport.rect.center.x, viewport.rect.yMin, 0f))).y;
            Vector3 offscreen = new Vector3(target.x, belowViewport - stamp.rect.height * 1.6f, target.z);
            Vector3 arcControl = target + Vector3.up * 175f;
            Quaternion tilted = restingAngle * Quaternion.Euler(0f, -10f, -10f);
            stamp.gameObject.SetActive(true);
            yield return MoveStamp(stamp, offscreen, arcControl, target, tilted, restingAngle, restScale * 1.5f, restScale, 0.42f);
            ShowGrade(grade);
            impact?.Invoke();
            yield return MoveStamp(stamp, target, arcControl, offscreen, restingAngle, tilted, restScale, restScale * 1.5f, 0.28f);
            stamp.gameObject.SetActive(false);
            stamp.localPosition = restingPosition;
            stamp.localRotation = restingAngle;
            stamp.localScale = restScale;
        }

        private static IEnumerator MoveStamp(RectTransform stamp, Vector3 from, Vector3 control, Vector3 to,
            Quaternion fromAngle, Quaternion toAngle, Vector3 fromScale, Vector3 toScale, float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float amount = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
                Vector3 rise = Vector3.Lerp(from, control, amount);
                Vector3 fall = Vector3.Lerp(control, to, amount);
                stamp.localPosition = Vector3.Lerp(rise, fall, amount);
                stamp.localRotation = Quaternion.Slerp(fromAngle, toAngle, amount);
                stamp.localScale = Vector3.Lerp(fromScale, toScale, amount);
                yield return null;
            }
            stamp.localPosition = to;
            stamp.localRotation = toAngle;
            stamp.localScale = toScale;
        }

        internal void AnimatePath(float deltaTime)
        {
            if (!available || fillProgress >= 1f)
                return;
            fillProgress = Mathf.MoveTowards(fillProgress, 1f, deltaTime / 0.65f);
            RenderPath();
        }

        private void RenderPath()
        {
            for (int dot = 0; dot < pathFills.Length; dot++)
            {
                float amount = Mathf.Clamp01(fillProgress * (pathFills.Length + 1) - dot);
                RectTransform fill = pathFills[dot];
                fill.gameObject.SetActive(amount > 0f);
                Vector3 scale = fillScales[dot];
                fill.localScale = new Vector3(scale.x * amount, scale.y * amount, scale.z);
            }
        }
    }
}
