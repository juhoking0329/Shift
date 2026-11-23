using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryStage : MonoBehaviour
    {
        [SerializeField, Tooltip("카드 중심에서 작업자가 도착하는 곳까지의 거리입니다. 기준 픽셀 단위입니다.")]
        private Vector2 arrivalOffset = new Vector2(-310f, -95f);
        [SerializeField] private Text number, title, lockLabel;
        [SerializeField, FormerlySerializedAs("labelInk"), Tooltip("잠긴 스테이지에서 흐리게 보이는 스테이지 카드입니다.")]
        private CanvasGroup cardInk;
        [SerializeField, Tooltip("카드를 선택했을 때 보이는 종이 포인트입니다.")]
        private GameObject selection;
        [SerializeField, Tooltip("이 스테이지로 이어지는 점들의 투명도를 조절하는 그룹입니다.")]
        private CanvasGroup incomingPath;
        [SerializeField, Tooltip("스테이지가 열릴 때 순서대로 채우는 점입니다.")]
        private RectTransform[] pathFills;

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
            lockLabel.text = words.Get("stage.locked");
            if (font != null)
            {
                number.font = font;
                title.font = font;
                lockLabel.font = font;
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
            lockLabel.gameObject.SetActive(!unlocked);
            RenderPath();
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
