using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmMenuView : MonoBehaviour
    {
        private enum CurtainStyle
        {
            [InspectorName("종이 덮개")] Paper,
            [InspectorName("픽셀 암전")] Pixels
        }

        [Header("공통 UI와 번역")]
        [SerializeField] private EventSystem eventSystem;
        [SerializeField, Tooltip("한국어 · 영어 · 일본어 · 중국어 간체 순서의 번역표입니다.")]
        private TextAsset translations;
        [SerializeField, Tooltip("선택 사항입니다. 언어별 글꼴을 한국어 · 영어 · 일본어 · 중국어 간체 순서로 교체합니다.")]
        private Font[] fontOverrides;
        [SerializeField, Tooltip("결과 영수증의 글꼴을 한국어 · 영어 · 일본어 · 중국어 간체 순서로 지정합니다.")]
        private Font[] receiptFonts;

        [Header("전환 효과")]
        [SerializeField, Tooltip("종이 덮개와 픽셀 암전 중 하나를 선택합니다.")]
        private CurtainStyle curtainStyle;
        [SerializeField] private RectTransform curtainRoot, paperLeft, paperRight;
        [SerializeField] private Image pixelCurtain, simpleCurtain;
        [SerializeField, Tooltip("튜토리얼을 중단하기 전에 표시하는 확인창입니다.")]
        private GameObject tutorialExitDialog;
        [SerializeField, Tooltip("중단 확인 문구와 예, 아니요 버튼에 표시하는 글자입니다.")]
        private Text tutorialExitQuestion, tutorialExitYesLabel, tutorialExitNoLabel;
        [SerializeField, Tooltip("튜토리얼 중단을 확정하거나 취소하는 버튼입니다.")]
        private Button tutorialExitYes, tutorialExitNo;

        private Material pixelMaterial;

        internal RhythmWords Words { get; private set; }
        internal EventSystem Events => eventSystem;

        internal void Bind(System.Action confirmTutorialExit, System.Action cancelTutorialExit)
        {
            Words = new RhythmWords(translations);
            tutorialExitYes.onClick.AddListener(() => confirmTutorialExit());
            tutorialExitNo.onClick.AddListener(() => cancelTutorialExit());
            if (pixelCurtain.material.HasProperty("_Coverage"))
            {
                pixelMaterial = new Material(pixelCurtain.material);
                pixelCurtain.material = pixelMaterial;
            }
        }

        internal void ShowTutorialExit(bool visible, bool returnsToSettings = false)
        {
            if (visible)
            {
                Font font = LanguageFont(Words.Language);
                if (font != null)
                    tutorialExitQuestion.font = tutorialExitYesLabel.font = tutorialExitNoLabel.font = font;
                tutorialExitQuestion.text = Words.Get(returnsToSettings ? "lesson.exit.question.settings" : "lesson.exit.question");
                tutorialExitYesLabel.text = Words.Get("lesson.exit.yes");
                tutorialExitNoLabel.text = Words.Get("lesson.exit.no");
            }
            Set(tutorialExitDialog, visible);
        }

        internal Font ApplyLanguage(RhythmLanguage language, RhythmScenes scenes)
        {
            Words.Language = language;
            Font font = LanguageFont(language);
            scenes.ApplyLanguage(Words, font);
            int index = (int)language;
            if (receiptFonts != null && index < receiptFonts.Length && receiptFonts[index] != null)
                scenes.Find<RhythmStageBoxView>(RhythmScreen.StageResults).ApplyReceiptFont(receiptFonts[index]);
            return font;
        }

        internal Font LanguageFont(RhythmLanguage language)
        {
            int index = (int)language;
            Font font = fontOverrides != null && index < fontOverrides.Length ? fontOverrides[index] : null;
            return font != null ? font : Words.SystemFont(language);
        }

        internal void ResetNavigation()
        {
            eventSystem.sendNavigationEvents = false;
            eventSystem.SetSelectedGameObject(null);
        }

        internal void SetCurtain(float coverage, bool reduceFlash)
        {
            Set(curtainRoot.gameObject, coverage > 0);
            simpleCurtain.raycastTarget = false;
            bool paper = curtainStyle == CurtainStyle.Paper;
            bool pixels = !reduceFlash && curtainStyle == CurtainStyle.Pixels && pixelMaterial != null;
            Set(paperLeft.gameObject, paper);
            Set(paperRight.gameObject, paper);
            Set(pixelCurtain.gameObject, pixels);
            Set(simpleCurtain.gameObject, !paper && !pixels);
            if (paper)
            {
                float travel = curtainRoot.rect.width * 0.5f * (1f - coverage);
                paperLeft.anchoredPosition = Vector2.left * travel;
                paperRight.anchoredPosition = Vector2.right * travel;
            }
            if (pixels)
                pixelMaterial.SetFloat("_Coverage", coverage);
            if (!paper && !pixels)
                simpleCurtain.color = new Color(0.06f, 0.055f, 0.08f, coverage);
        }

        internal void SetBlackFade(float coverage)
        {
            Set(paperLeft.gameObject, false);
            Set(paperRight.gameObject, false);
            Set(pixelCurtain.gameObject, false);
            Set(simpleCurtain.gameObject, true);
            simpleCurtain.color = new Color(0f, 0f, 0f, coverage);
            simpleCurtain.raycastTarget = true;
            Set(curtainRoot.gameObject, true);
        }

        private static void Set(GameObject target, bool visible)
        {
            if (target.activeSelf != visible)
                target.SetActive(visible);
        }

        private void OnDestroy()
        {
            Words?.Dispose();
            if (pixelMaterial != null)
                Destroy(pixelMaterial);
        }
    }
}
