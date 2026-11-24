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
        [SerializeField, Tooltip("배경음, 음악, 효과음, 버튼음 순서입니다.")]
        private Slider[] volumeSliders;
        [SerializeField, Tooltip("판정, 소리, 입력, 기타 순서의 탭 버튼과 화면입니다.")]
        private Button[] tabButtons;
        [SerializeField] private GameObject[] tabPages;
        [SerializeField, Tooltip("선택한 탭에 순서대로 그려지는 타원입니다.")]
        private RhythmOvalOutline[] tabRings;
        [SerializeField, Tooltip("왼쪽 접기, 오른쪽 접기, 발도장 아이콘입니다.")]
        private Graphic[] rebindIcons;
        [SerializeField, Tooltip("설정에 들어갈 때 화면 위에서 내려오는 패널입니다.")]
        private CanvasGroup settingsPanel;
        [SerializeField, Tooltip("측정한 보정값을 표시하는 눈금과 읽기 전용 포인터입니다.")]
        private RectTransform timingLane, timingNote;
        [SerializeField] private Text timingResult;
        [SerializeField, Tooltip("-1, -0.1, +0.1, +1, -0.5, +0.5 순서이며 단위는 밀리초입니다.")]
        private Button[] offsetButtons;
        [SerializeField] private Toggle[] volumeMutes;
        [SerializeField] private Text[] volumeValues;
        [SerializeField] private Button[] keyButtons, languageButtons;
        [SerializeField] private Text[] keyValues, languageValues;
        [SerializeField] private Text settingsMessage, offsetValue, flashValue, replayHint;
        [SerializeField] private Button flash, reset, settingsBack, replayTutorial;

        private const double RebindBlinkSeconds = 0.25;

        private EventSystem eventSystem;
        private RhythmWords words;
        private Vector2 settingsPanelPosition;
        private double settingsOpenedAt;
        private double tabChangedAt, listeningAt;
        private int visibleTab = -1, nextTab = -1;
        private RectTransform[] pageRects;
        private CanvasGroup[] pageGroups;
        private Vector2[] pagePositions;
        private int listeningSlot = -1;

        internal void Bind(BoxFoldingPrototype game, RhythmWords translations, EventSystem events)
        {
            words = translations;
            eventSystem = events;
            settingsPanelPosition = ((RectTransform)settingsPanel.transform).anchoredPosition;
            pageRects = new RectTransform[tabPages.Length];
            pageGroups = new CanvasGroup[tabPages.Length];
            pagePositions = new Vector2[tabPages.Length];
            for (int index = 0; index < tabPages.Length; index++)
            {
                pageRects[index] = (RectTransform)tabPages[index].transform;
                pageGroups[index] = tabPages[index].GetComponent<CanvasGroup>();
                pagePositions[index] = pageRects[index].anchoredPosition;
            }
            for (int index = 0; index < volumeSliders.Length; index++)
            {
                int volume = index;
                volumeSliders[index].wholeNumbers = true;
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

            flash.onClick.AddListener(game.ToggleFlash);
            int[] offsetSteps = { -10, -1, 1, 10, -5, 5 };
            for (int index = 0; index < offsetButtons.Length; index++)
            {
                int step = offsetSteps[index];
                offsetButtons[index].onClick.AddListener(() => game.AdjustOffset(step));
            }
            reset.onClick.AddListener(game.ResetSettings);
            settingsBack.onClick.AddListener(game.CancelSettings);
            replayTutorial.onClick.AddListener(game.ReplaySettingsTutorial);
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
            visibleTab = nextTab = -1;
            PresentPanel();
        }

        internal void SetInputListening(bool listening, int binding)
        {
            listeningSlot = listening ? binding : -1;
            listeningAt = Time.unscaledTimeAsDouble;
            eventSystem.SetSelectedGameObject(null);
        }

        internal void PresentPanel()
        {
            float time = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - settingsOpenedAt - 0.13) / 0.36f);
            float remaining = 1f - time;
            var rect = (RectTransform)settingsPanel.transform;
            float height = ((RectTransform)transform).rect.height;
            rect.anchoredPosition = settingsPanelPosition + Vector2.up * (height * remaining * remaining * remaining);
            settingsPanel.interactable = time >= 0.9f;
            PresentTabs();
            bool dim = ((int)((Time.unscaledTimeAsDouble - listeningAt) / RebindBlinkSeconds) & 1) != 0;
            for (int i = 0; i < rebindIcons.Length; i++)
            {
                Color color = rebindIcons[i].color;
                color.a = listeningSlot >= 0 && listeningSlot % 3 == i && dim ? 0.5f : 1f;
                rebindIcons[i].color = color;
            }
        }

        internal void ShowSettings(RhythmOptions options, string message)
        {
            var volumes = new[] { options.Background, options.Music, options.Effects, options.Buttons };
            for (int index = 0; index < volumes.Length; index++)
            {
                volumeSliders[index].SetValueWithoutNotify(volumes[index]);
                volumeValues[index].text = $"{volumes[index]}%";
                volumeMutes[index].SetIsOnWithoutNotify(options.Muted(index));
            }
            for (int index = 0; index < keyValues.Length; index++)
                keyValues[index].text = index == listeningSlot ? words.Get("settings.waitkey") :
                    options.KeyAt(index) == UnityEngine.InputSystem.Key.None ? "—" : RhythmWords.KeyName(options.KeyAt(index));
            flashValue.text = words.Get(options.ReduceFlash ? "settings.on" : "settings.off");
            offsetValue.text = words.Get("settings.timingvalue", options.TimingOffset);
            PresentTiming(Mathf.InverseLerp(-300f, 300f, (float)options.TimingOffset));
            settingsMessage.text = message;
            replayTutorial.interactable = RhythmProgress.TutorialCompleted;
            replayHint.text = replayTutorial.interactable ? "" : words.Get("settings.replaylocked");
            for (int i = 0; i < languageButtons.Length; i++)
                languageButtons[i].targetGraphic.color = i == (int)options.Language ? selectedColor : unselectedColor;
        }

        internal void ShowSettingsTab(RhythmSettingsTab tab)
        {
            if (visibleTab < 0) visibleTab = (int)tab;
            nextTab = (int)tab;
            tabChangedAt = Time.unscaledTimeAsDouble;
            eventSystem.sendNavigationEvents = false;
            eventSystem.SetSelectedGameObject(null);
            PresentTabs();
        }

        private void PresentTabs()
        {
            if (nextTab < 0) return;
            const float duration = 0.32f;
            float elapsed = (float)(Time.unscaledTimeAsDouble - tabChangedAt);
            bool changing = visibleTab != nextTab;
            float progress = changing ? Mathf.Clamp01(elapsed / duration) : 1f;
            bool oldInFront = progress < 0.5f;
            int front = oldInFront ? visibleTab : nextTab;
            if (reset.transform.parent != pageRects[front])
                reset.transform.SetParent(pageRects[front], false);
            for (int i = 0; i < tabPages.Length; i++)
            {
                bool active = i == front || changing && (i == visibleTab || i == nextTab);
                Set(tabPages[i], active);
                float tucked = !changing ? 0f : i == visibleTab ? Mathf.Clamp01(progress * 2f) : Mathf.Clamp01((1f - progress) * 2f);
                Vector2 slide = Vector2.down * (95f * Mathf.SmoothStep(0f, 1f, tucked));
                pageRects[i].anchoredPosition = pagePositions[i] + slide;
                Set(tabButtons[i].gameObject, progress >= 1f);
                pageGroups[i].interactable = pageGroups[i].blocksRaycasts = i == front && progress >= 1f;
                bool marked = i == nextTab;
                Set(tabRings[i].gameObject, marked);
                if (marked) tabRings[i].ShowStroke(elapsed / 0.23f);
            }
            // Page roots share the same parent; place the front sheet above the other sheet only.
            if (changing)
            {
                int behind = front == nextTab ? visibleTab : nextTab;
                int frontOrder = pageRects[front].GetSiblingIndex();
                int behindOrder = pageRects[behind].GetSiblingIndex();
                if (frontOrder < behindOrder) pageRects[front].SetSiblingIndex(behindOrder);
                if (progress >= 1f) visibleTab = nextTab;
            }
        }

        internal void PresentTiming(float progress)
        {
            float halfTravel = (timingLane.rect.width - timingNote.rect.width) * 0.5f;
            timingNote.anchoredPosition = new Vector2(Mathf.Lerp(-halfTravel, halfTravel, progress), timingNote.anchoredPosition.y);
        }

        internal void ClearTimingResult() => timingResult.text = string.Empty;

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
