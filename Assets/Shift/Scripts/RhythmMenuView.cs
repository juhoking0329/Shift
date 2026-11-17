using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    internal enum RhythmSettingsTab { Timing, Audio, Input, Other }

    [DisallowMultipleComponent]
    public sealed class RhythmMenuView : MonoBehaviour
    {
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
        [SerializeField, Tooltip("오프닝 상자, 타이틀, 메인 메뉴 연출을 맡는 화면입니다.")]
        private RhythmTitleView title;
        [SerializeField] private GameObject settingsScreen, stageScreen, tutorialScreen, loadingScreen;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField, Tooltip("한국어 · 영어 · 일본어 · 중국어 간체 순서의 번역표입니다.")]
        private TextAsset translations;
        [SerializeField, Tooltip("선택 사항입니다. 언어별 글꼴을 한국어 · 영어 · 일본어 · 중국어 간체 순으로 교체합니다.")]
        private Font[] fontOverrides;
        [SerializeField, Tooltip("화면에 고정된 안내 문구와 번역 키입니다.")]
        private Caption[] captions;

        [Header("타이틀과 스테이지")]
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
        [SerializeField, Tooltip("판정, 소리, 입력, 기타 순서의 탭 버튼과 화면입니다.")]
        private Button[] tabButtons;
        [SerializeField] private GameObject[] tabPages;
        [SerializeField, Tooltip("설정에 들어갈 때 화면 위에서 내려오는 패널입니다.")]
        private CanvasGroup settingsPanel;
        [SerializeField, Tooltip("판정 탭의 노트가 왼쪽에서 오른쪽으로 움직이는 영역입니다.")]
        private RectTransform timingLane, timingNote;
        [SerializeField] private Text timingResult;
        [SerializeField, Tooltip("-1, -0.1, +0.1, +1 순서로 연결하며 단위는 밀리초입니다.")]
        private Button[] offsetButtons;
        [SerializeField] private Toggle[] volumeMutes;
        [SerializeField] private Text[] volumeValues;
        [SerializeField] private Button[] keyButtons, languageButtons;
        [SerializeField] private Text[] keyValues, keyPrompts, languageValues;
        [SerializeField] private Text settingsMessage, offsetValue, flashValue, replayHint;
        [SerializeField] private Button preset, flash, calibrate, reset, save, settingsBack, replayTutorial;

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
        private Vector2 settingsPanelPosition;
        private double settingsOpenedAt;
        private int listeningSlot = -1;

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

            title.Bind(game, selectedColor, unselectedColor);
            settingsPanelPosition = ((RectTransform)settingsPanel.transform).anchoredPosition;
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
                volumeMutes[index].onValueChanged.AddListener(value => game.SetMuted(volume, value));
            }
            for (int index = 0; index < tabButtons.Length; index++)
            {
                var tab = (RhythmSettingsTab)index;
                tabButtons[index].onClick.AddListener(() => game.SelectSettingsTab(tab));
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
            int[] offsetSteps = { -10, -1, 1, 10 };
            for (int index = 0; index < offsetButtons.Length; index++)
            {
                int step = offsetSteps[index];
                offsetButtons[index].onClick.AddListener(() => game.AdjustOffset(step));
            }
            calibrate.onClick.AddListener(game.CalibrateInSettings);
            reset.onClick.AddListener(game.ResetSettings);
            save.onClick.AddListener(game.SaveSettings);
            settingsBack.onClick.AddListener(game.CancelSettings);
            replayTutorial.onClick.AddListener(game.ReplaySettingsTutorial);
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
            title.Show(mode);
            Set(settingsScreen, mode == FoldingMode.Settings);
            Set(stageScreen, mode == FoldingMode.StageSelect);
            Set(tutorialScreen, mode is FoldingMode.TutorialIntro or FoldingMode.Calibration);
            Set(loadingScreen, mode == FoldingMode.Loading);
            Set(calibrationIndicators, mode == FoldingMode.Calibration);
            if (mode != FoldingMode.Playing)
                Set(liveLesson, false);
            tutorialContinue.interactable = mode == FoldingMode.TutorialIntro;
            eventSystem.sendNavigationEvents = false;
            eventSystem.SetSelectedGameObject(null);
            if (mode == FoldingMode.Settings)
            {
                settingsOpenedAt = Time.unscaledTimeAsDouble;
                AnimateSettingsPanel();
            }
        }

        internal void SetInputListening(bool listening, int binding)
        {
            listeningSlot = listening ? binding : -1;
            eventSystem.sendNavigationEvents = !listening;
            eventSystem.SetSelectedGameObject(listening ? null : keyButtons[binding].gameObject);
        }

        internal void BeginOpening() => title.BeginOpening();
        internal void BeginOpeningAt(Vector2 screenPoint) => title.BeginOpeningAt(screenPoint);
        internal void HideOpeningSet() => title.HideOpeningSet();
        internal void MoveTitleSelection(int direction) => title.MoveSelection(direction);
        internal void ActivateTitleSelection() => title.ActivateSelection();

        internal bool PresentFrontEnd(FoldingMode mode, float musicBeat, bool reduceFlash)
        {
            if (mode == FoldingMode.Settings)
                AnimateSettingsPanel();
            return title.Present(mode, musicBeat, reduceFlash);
        }

        private void AnimateSettingsPanel()
        {
            float time = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - settingsOpenedAt - 0.13) / 0.36f);
            float remaining = 1f - time;
            var rect = (RectTransform)settingsPanel.transform;
            float height = ((RectTransform)settingsScreen.transform).rect.height;
            rect.anchoredPosition = settingsPanelPosition + Vector2.up * (height * remaining * remaining * remaining);
            settingsPanel.interactable = time >= 0.9f;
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
                volumeMutes[index].SetIsOnWithoutNotify(options.Muted(index));
            }
            keyValues[0].text = RhythmWords.KeyName(options.Left);
            keyValues[1].text = RhythmWords.KeyName(options.Right);
            keyValues[2].text = RhythmWords.KeyName(options.Tape);
            for (int index = 0; index < keyPrompts.Length; index++)
                keyPrompts[index].text = words.Get(index == listeningSlot ? "settings.waitkey" : "settings.newkey");
            flashValue.text = words.Get(options.ReduceFlash ? "settings.on" : "settings.off");
            offsetValue.text = words.Get("settings.timingvalue", options.TimingOffset);
            settingsMessage.text = message;
            replayTutorial.interactable = RhythmProgress.TutorialCompleted;
            replayHint.text = replayTutorial.interactable ? "" : words.Get("settings.replaylocked");
            for (int i = 0; i < languageButtons.Length; i++)
                languageButtons[i].image.color = i == (int)options.Language ? selectedColor : unselectedColor;
        }

        internal void ShowSettingsTab(RhythmSettingsTab tab)
        {
            int selected = (int)tab;
            for (int index = 0; index < tabPages.Length; index++)
            {
                Set(tabPages[index], index == selected);
                tabButtons[index].image.color = index == selected ? selectedColor : unselectedColor;
            }
            // SPACE measures a beat on this tab and must not also submit the selected control.
            eventSystem.sendNavigationEvents = tab != RhythmSettingsTab.Timing;
            eventSystem.SetSelectedGameObject(null);
            timingResult.text = words.Get("settings.timingidle");
            PresentTiming(0f);
        }

        internal void PresentTiming(float progress)
        {
            float halfTravel = (timingLane.rect.width - timingNote.rect.width) * 0.5f;
            timingNote.anchoredPosition = new Vector2(Mathf.Lerp(-halfTravel, halfTravel, progress), timingNote.anchoredPosition.y);
        }

        internal void ShowTimingResult(double error, TimingJudgement result)
        {
            string key = result switch
            {
                TimingJudgement.Perfect => "judge.perfect",
                TimingJudgement.Early => "judge.early",
                TimingJudgement.Late => "judge.late",
                TimingJudgement.TooEarly => "judge.tooearly",
                TimingJudgement.TooLate => "judge.toolate",
                _ => "judge.miss"
            };
            timingResult.text = words.Get("settings.timingresult", words.Get(key), error);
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

        internal void ShowCalibration(int beat, int received, double currentOffset, bool countIn, bool standalone)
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
