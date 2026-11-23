using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    internal enum RhythmSettingsTab { Timing, Audio, Input, Other }

    [DisallowMultipleComponent]
    public sealed class RhythmSettingsView : MonoBehaviour
    {
        [SerializeField, Tooltip("설정에서 선택된 탭과 언어 버튼의 색입니다.")]
        private Color selectedColor = new Color32(240, 200, 125, 255);
        [SerializeField, Tooltip("설정에서 선택되지 않은 탭과 버튼의 색입니다.")]
        private Color unselectedColor = new Color32(250, 240, 215, 255);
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
        [SerializeField, Tooltip("왼손, 오른손, 가운데 입력 순서의 선택 버튼과 키 편집 카드입니다.")]
        private Button[] keyTabs;
        [SerializeField] private GameObject[] keyPages;
        [SerializeField] private Text[] keyValues, keyPrompts, languageValues;
        [SerializeField] private Text settingsMessage, offsetValue, flashValue, replayHint;
        [SerializeField] private Button preset, flash, calibrate, reset, save, settingsBack, replayTutorial;

        private EventSystem eventSystem;
        private RhythmWords words;
        private Vector2 settingsPanelPosition;
        private double settingsOpenedAt;
        private int listeningSlot = -1;

        internal void Bind(BoxFoldingPrototype game, RhythmWords translations, EventSystem events)
        {
            words = translations;
            eventSystem = events;
            settingsPanelPosition = ((RectTransform)settingsPanel.transform).anchoredPosition;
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
                keyTabs[index].onClick.AddListener(() =>
                {
                    if (listeningSlot < 0)
                        SelectHand(input);
                });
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
            SelectHand(0);
        }

        internal void ApplyLanguage(RhythmMenuView menu)
        {
            for (int index = 0; index < languageValues.Length; index++)
            {
                languageValues[index].text = RhythmWords.NativeName(index);
                Font nativeFont = menu.LanguageFont((RhythmLanguage)index);
                if (nativeFont != null)
                    languageValues[index].font = nativeFont;
            }
        }

        internal void BeginPresentation()
        {
            settingsOpenedAt = Time.unscaledTimeAsDouble;
            PresentPanel();
        }

        internal void SetInputListening(bool listening, int binding)
        {
            listeningSlot = listening ? binding : -1;
            eventSystem.sendNavigationEvents = !listening;
            eventSystem.SetSelectedGameObject(listening ? null : keyButtons[binding].gameObject);
        }

        internal void PresentPanel()
        {
            float time = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - settingsOpenedAt - 0.13) / 0.36f);
            float remaining = 1f - time;
            var rect = (RectTransform)settingsPanel.transform;
            float height = ((RectTransform)transform).rect.height;
            rect.anchoredPosition = settingsPanelPosition + Vector2.up * (height * remaining * remaining * remaining);
            settingsPanel.interactable = time >= 0.9f;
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
            keyValues[2].text = RhythmWords.KeyName(options.Stamp);
            for (int index = 0; index < keyPrompts.Length; index++)
                keyPrompts[index].text = words.Get(index == listeningSlot ? "settings.waitkey" : "settings.newkey");
            flashValue.text = words.Get(options.ReduceFlash ? "settings.on" : "settings.off");
            offsetValue.text = words.Get("settings.timingvalue", options.TimingOffset);
            settingsMessage.text = message;
            replayTutorial.interactable = RhythmProgress.TutorialCompleted;
            replayHint.text = replayTutorial.interactable ? "" : words.Get("settings.replaylocked");
            for (int i = 0; i < languageButtons.Length; i++)
                languageButtons[i].targetGraphic.color = i == (int)options.Language ? selectedColor : unselectedColor;
        }

        internal void ShowSettingsTab(RhythmSettingsTab tab)
        {
            int selected = (int)tab;
            for (int index = 0; index < tabPages.Length; index++)
            {
                Set(tabPages[index], index == selected);
                tabButtons[index].targetGraphic.color = index == selected ? selectedColor : unselectedColor;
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

        private void SelectHand(int hand)
        {
            for (int index = 0; index < keyPages.Length; index++)
            {
                Set(keyPages[index], index == hand);
                keyTabs[index].targetGraphic.color = index == hand ? selectedColor : unselectedColor;
            }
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

        private static void Set(GameObject target, bool visible)
        {
            if (target.activeSelf != visible)
                target.SetActive(visible);
        }

    }
}
