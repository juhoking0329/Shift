using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmMenuView : MonoBehaviour
    {
        private const float FanOpeningSeconds = 0.24f;

        private enum CurtainStyle
        {
            [InspectorName("종이 덮개")] Paper,
            [InspectorName("픽셀 암전")] Pixels
        }

        [Serializable]
        private sealed class Caption
        {
            [SerializeField, Tooltip("번역이 들어가는 씬 Text입니다.")] internal Text label;
            [SerializeField, Tooltip("번역표의 행 이름입니다.")] internal string key;
        }

        [Serializable]
        private sealed class StageCard
        {
            [SerializeField] internal Button button;
            [SerializeField] internal Text name;
            [SerializeField] internal Text status;
        }

        [Header("화면과 번역")]
        [SerializeField] private GameObject titleScreen, titlePrompt, titleButtonsGroup;
        [SerializeField] private GameObject settingsScreen, stageScreen, tutorialScreen, loadingScreen;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField, Tooltip("한국어 · 영어 · 일본어 · 중국어 간체 순서의 번역표입니다.")]
        private TextAsset translations;
        [SerializeField, Tooltip("선택 사항입니다. 언어별 글꼴을 한국어 · 영어 · 일본어 · 중국어 간체 순으로 교체합니다.")]
        private Font[] fontOverrides;
        [SerializeField, Tooltip("화면에 고정된 안내 문구와 번역 키입니다.")]
        private Caption[] captions;

        [Header("타이틀과 스테이지")]
        [SerializeField] private Button standbyStart;
        [SerializeField] private Button[] titleButtons;
        [SerializeField, Tooltip("챕터 1의 5개 카드에 버튼과 글자를 연결합니다.")]
        private StageCard[] stageCards;
        [SerializeField] private Text chapterProgress, stageDetailTitle, stageDetail;
        [SerializeField] private Button stageStart, stageBack, stageTutorial;
        [SerializeField, Tooltip("선택한 메뉴, 근무 카드, 언어 버튼을 강조하는 색입니다.")]
        private Color selectedColor = new Color32(240, 200, 125, 255);
        [SerializeField, Tooltip("선택하지 않은 버튼과 열려 있는 근무 카드의 색입니다.")]
        private Color unselectedColor = new Color32(250, 240, 215, 255);
        [SerializeField, Tooltip("잠겨 있는 근무 카드의 색입니다.")]
        private Color lockedColor = new Color32(206, 196, 175, 255);

        [Header("설정")]
        [SerializeField, Tooltip("전체 음량 · 배경 음악 · 효과음 순서입니다.")]
        private Slider[] volumeSliders;
        [SerializeField] private Text[] volumeValues;
        [SerializeField] private Button[] keyButtons, languageButtons;
        [SerializeField] private Text[] keyValues, languageValues;
        [SerializeField] private Text settingsMessage, offsetValue, flashValue;
        [SerializeField] private Button preset, flash, offsetDown, offsetUp, calibrate, reset, save, settingsBack;

        [Header("튜토리얼과 로딩")]
        [SerializeField] private Text[] lessonLabels, calibrationBeats;
        [SerializeField] private GameObject calibrationIndicators;
        [SerializeField] private Text tutorialTitle, tutorialDetail, tutorialContinueLabel, tutorialSkipLabel;
        [SerializeField] private Button tutorialContinue, tutorialSkip;
        [SerializeField] private GameObject liveLesson;
        [SerializeField] private Text liveLessonTitle;
        [SerializeField] private Button liveSkip;
        [SerializeField] private Text loadingStage;
        [SerializeField] private Image loadingProgress;

        [Header("전환 효과")]
        [SerializeField, Tooltip("종이 덮개와 픽셀 암전 중 하나를 선택합니다.")]
        private CurtainStyle curtainStyle;
        [SerializeField] private RectTransform curtainRoot, paperLeft, paperRight;
        [SerializeField] private Image pixelCurtain, simpleCurtain;

        private RhythmWords words;
        private Material pixelMaterial;
        private Text[] allText;
        private Vector2[] titleButtonPositions;
        private Quaternion[] titleButtonRotations;
        private float titleOpenedAt;
        private bool openingFan;

        public int StageCapacity => stageCards.Length;
        internal RhythmWords Words => words;

        internal void Bind(BoxFoldingPrototype game)
        {
            words = new RhythmWords(translations);
            allText = GetComponentsInChildren<Text>(true);
            if (pixelCurtain.material.HasProperty("_Coverage"))
            {
                pixelMaterial = new Material(pixelCurtain.material);
                pixelCurtain.material = pixelMaterial;
            }

            standbyStart.onClick.AddListener(game.OpenTitle);
            titleButtons[0].onClick.AddListener(game.OpenSettings);
            titleButtons[1].onClick.AddListener(game.OpenStages);
            titleButtons[2].onClick.AddListener(game.ExitGame);
            titleButtonPositions = new Vector2[titleButtons.Length];
            titleButtonRotations = new Quaternion[titleButtons.Length];
            for (int index = 0; index < titleButtons.Length; index++)
            {
                var rect = (RectTransform)titleButtons[index].transform;
                titleButtonPositions[index] = rect.anchoredPosition;
                titleButtonRotations[index] = rect.localRotation;
            }
            stageStart.onClick.AddListener(game.StartSelectedStage);
            stageBack.onClick.AddListener(game.OpenTitle);
            stageTutorial.onClick.AddListener(game.OpenTutorial);
            for (int index = 0; index < stageCards.Length; index++)
            {
                int stage = index + 1;
                stageCards[index].button.onClick.AddListener(() => game.SelectStageCard(stage));
            }

            for (int index = 0; index < volumeSliders.Length; index++)
            {
                int volume = index;
                volumeSliders[index].onValueChanged.AddListener(value => game.ChangeVolume(volume, Mathf.RoundToInt(value)));
            }
            for (int index = 0; index < keyButtons.Length; index++)
            {
                int input = index;
                keyButtons[index].onClick.AddListener(() => game.BeginRebind(input));
            }
            for (int index = 0; index < languageButtons.Length; index++)
            {
                var language = (RhythmLanguage)index;
                languageButtons[index].onClick.AddListener(() => game.ChooseLanguage(language));
            }

            preset.onClick.AddListener(game.ToggleFoldingPreset);
            flash.onClick.AddListener(game.ToggleFlash);
            offsetDown.onClick.AddListener(() => game.AdjustOffset(-5));
            offsetUp.onClick.AddListener(() => game.AdjustOffset(5));
            calibrate.onClick.AddListener(game.CalibrateInSettings);
            reset.onClick.AddListener(game.ResetSettings);
            save.onClick.AddListener(game.SaveSettings);
            settingsBack.onClick.AddListener(game.CancelSettings);
            tutorialContinue.onClick.AddListener(game.ContinueTutorial);
            tutorialSkip.onClick.AddListener(game.SkipTutorial);
            liveSkip.onClick.AddListener(game.SkipTutorial);
        }

        internal Font ApplyLanguage(RhythmLanguage language)
        {
            words.Language = language;
            Font font = LanguageFont(language);
            if (font != null)
            {
                foreach (Text label in allText)
                    label.font = font;
            }
            foreach (Caption caption in captions)
                caption.label.text = words.Get(caption.key);
            for (int index = 0; index < languageValues.Length; index++)
            {
                languageValues[index].text = RhythmWords.NativeName(index);
                Font nativeFont = LanguageFont((RhythmLanguage)index);
                if (nativeFont != null)
                    languageValues[index].font = nativeFont;
            }

            return font;
        }

        private Font LanguageFont(RhythmLanguage language)
        {
            int index = (int)language;
            Font font = fontOverrides != null && index < fontOverrides.Length ? fontOverrides[index] : null;
            return font != null ? font : words.SystemFont(language);
        }

        internal void Show(FoldingMode mode)
        {
            Set(titleScreen, mode is FoldingMode.Standby or FoldingMode.Title);
            Set(titlePrompt, mode == FoldingMode.Standby);
            Set(titleButtonsGroup, mode == FoldingMode.Title);
            Set(settingsScreen, mode == FoldingMode.Settings);
            Set(stageScreen, mode == FoldingMode.StageSelect);
            Set(tutorialScreen, mode is FoldingMode.TutorialIntro or FoldingMode.Calibration);
            Set(loadingScreen, mode == FoldingMode.Loading);
            Set(calibrationIndicators, mode == FoldingMode.Calibration);
            if (mode != FoldingMode.Playing)
                Set(liveLesson, false);
            tutorialContinue.interactable = mode == FoldingMode.TutorialIntro;
            eventSystem.sendNavigationEvents = mode == FoldingMode.Settings;
            eventSystem.SetSelectedGameObject(mode == FoldingMode.Settings ? volumeSliders[0].gameObject : null);
            openingFan = mode == FoldingMode.Title;
            if (openingFan)
            {
                titleOpenedAt = Time.unscaledTime;
                AnimateTitle();
            }
        }

        internal void SetInputListening(bool listening, int binding)
        {
            eventSystem.sendNavigationEvents = !listening;
            eventSystem.SetSelectedGameObject(listening ? null : keyButtons[binding].gameObject);
        }

        internal void HighlightTitle(int selection)
        {
            for (int index = 0; index < titleButtons.Length; index++)
                titleButtons[index].image.color = index == selection ? selectedColor : unselectedColor;
        }

        internal void AnimateTitle()
        {
            if (!openingFan) return;

            float time = Mathf.Clamp01((Time.unscaledTime - titleOpenedAt) / FanOpeningSeconds);
            float remaining = 1f - time;
            float spread = 1f - remaining * remaining * remaining;
            Vector2 origin = titleButtonPositions[titleButtons.Length / 2] + Vector2.down * 12f;
            for (int index = 0; index < titleButtons.Length; index++)
            {
                var rect = (RectTransform)titleButtons[index].transform;
                rect.anchoredPosition = Vector2.Lerp(origin, titleButtonPositions[index], spread);
                rect.localRotation = Quaternion.Slerp(Quaternion.identity, titleButtonRotations[index], spread);
            }
            openingFan = time < 1f;
        }

        internal void ShowStages(BoxFoldingPrototype game, int selected, int stages)
        {
            int cleared = 0;
            int stamps = 0;
            for (int index = 0; index < stageCards.Length; index++)
            {
                StageCard card = stageCards[index];
                int stage = index + 1;
                Set(card.button.gameObject, stage <= stages);
                if (stage > stages)
                    continue;

                bool unlocked = game.IsStageUnlocked(stage);
                float best = RhythmProgress.Best(stage);
                bool perfect = RhythmProgress.Perfect(stage);
                if (RhythmProgress.Cleared(stage))
                    cleared++;
                if (perfect)
                    stamps++;
                card.name.text = game.StageTitle(stage);
                card.status.text = !unlocked ? words.Get("stage.locked")
                    : perfect ? words.Get("stage.perfect")
                    : best < 0 ? words.Get("stage.available") : words.Get("stage.best", best);
                card.button.image.color = stage == selected
                    ? unlocked ? selectedColor : Color.Lerp(lockedColor, selectedColor, 0.4f)
                    : unlocked ? unselectedColor : lockedColor;
            }

            chapterProgress.text = words.Get("stage.progress", cleared, stages, stamps);
            stageDetailTitle.text = $"1-{selected}  {game.StageTitle(selected)}";
            bool canStart = game.IsStageUnlocked(selected);
            stageDetail.text = canStart ? words.Get($"stage.desc.{selected}", game.StageTempo(selected)) : words.Get("stage.requirement", selected - 1);
            stageStart.interactable = canStart;
        }

        internal void ShowSettings(RhythmOptions options, string message)
        {
            var volumes = new[] { options.Master, options.Music, options.Effects };
            for (int index = 0; index < volumes.Length; index++)
            {
                volumeSliders[index].SetValueWithoutNotify(volumes[index]);
                volumeValues[index].text = $"{volumes[index]}%";
            }
            keyValues[0].text = RhythmWords.KeyName(options.Left);
            keyValues[1].text = RhythmWords.KeyName(options.Right);
            keyValues[2].text = RhythmWords.KeyName(options.Tape);
            flashValue.text = words.Get(options.ReduceFlash ? "settings.on" : "settings.off");
            offsetValue.text = $"{options.TimingOffset:+0;-0;0} ms";
            settingsMessage.text = message;
            for (int i = 0; i < languageButtons.Length; i++)
                languageButtons[i].image.color = i == (int)options.Language ? selectedColor : unselectedColor;
        }

        internal void ShowLesson(int step, string title, string detail, string action)
        {
            for (int index = 0; index < lessonLabels.Length; index++)
                lessonLabels[index].color = index == step ? new Color32(115, 56, 28, 255) : new Color32(105, 98, 82, 255);
            tutorialTitle.text = title;
            tutorialDetail.text = detail;
            tutorialContinueLabel.text = action;
            tutorialSkipLabel.text = words.Get("lesson.skip");
        }

        internal void ShowCalibration(int beat, int received, int currentOffset, bool countIn, bool standalone)
        {
            ShowLesson(0, words.Get("cal.title"), words.Get(countIn ? "cal.countin" : "cal.tap", received, currentOffset),
                words.Get("cal.listening"));
            tutorialSkipLabel.text = words.Get(standalone ? "cal.cancel" : "lesson.skip");
            for (int i = 0; i < calibrationBeats.Length; i++)
                calibrationBeats[i].color = i == beat ? new Color32(148, 68, 36, 255) : new Color32(110, 105, 88, 255);
        }

        internal void ShowLiveLesson(bool visible, int step)
        {
            Set(liveLesson, visible);
            if (visible)
                liveLessonTitle.text = words.Get($"lesson.{step}.title");
        }

        internal void PulseStandby(bool reduced)
        {
            float shade = reduced ? 1f : Mathf.Lerp(0.7f, 1, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3));
            Color color = standbyStart.image.color;
            color.a = shade;
            standbyStart.image.color = color;
        }

        internal void ShowLoading(string stage, float fraction)
        {
            loadingStage.text = stage;
            loadingProgress.rectTransform.localScale = new Vector3(Mathf.Clamp01(fraction), 1f, 1f);
        }

        internal void SetCurtain(float coverage, bool reduceFlash)
        {
            Set(curtainRoot.gameObject, coverage > 0);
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

        private static void Set(GameObject target, bool visible)
        {
            if (target.activeSelf != visible)
                target.SetActive(visible);
        }

        private void OnDestroy()
        {
            words?.Dispose();
            if (pixelMaterial != null)
                Destroy(pixelMaterial);
        }
    }
}
