using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal enum FoldingMode
    {
        Opening, Standby, Title, Settings, StageSelect, TutorialIntro, Loading, Calibration, Playing, Paused, Resuming, Results
    }

    internal enum FoldingDisruption
    {
        [InspectorName("없음")] None,
        [InspectorName("작업반장 말풍선")] Foreman,
        [InspectorName("정전")] Blackout
    }

    [Serializable]
    internal sealed class FoldingStage
    {
        [SerializeField, Tooltip("번역표에 이름이 없을 때 표시할 스테이지 이름입니다.")]
        private string title;
        [SerializeField, Min(1), Tooltip("준비 박자와 첫 상자의 분당 박자 수입니다.")]
        private int openingBpm = 100;
        [SerializeField, Min(1), Tooltip("마지막 상자의 분당 박자 수입니다. 상자 단위로 시작 BPM에서 마지막 BPM까지 변합니다.")]
        private int closingBpm = 100;
        [SerializeField, Tooltip("위에서부터 순서대로 등장할 상자입니다. 0번 스테이지는 튜토리얼입니다.")]
        private BoxPattern[] boxes;
        [SerializeField, Tooltip("이 스테이지에서 일어나는 방해 연출입니다.")]
        private FoldingDisruption disruption;
        [SerializeField, Min(1), Tooltip("방해 연출을 시작할 상자 번호입니다.")]
        private int disruptionBox = 3;

        public string Title => title;
        public int OpeningBpm => openingBpm;
        public FoldingDisruption Disruption => disruption;
        public int DisruptionBox => disruptionBox - 1;
        public bool IsConfigured => boxes != null && boxes.Length > 0;

        public BoxFoldingRun Build(JudgementSettings judgement, int rate, bool oneBox = false)
            => new BoxFoldingRun(oneBox ? new[] { boxes[0] } : boxes, judgement, openingBpm, closingBpm, rate);
    }

    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class BoxFoldingPrototype : MonoBehaviour
    {
        private const int TutorialGoal = 3;
        private const int CalibrationTaps = 8;
        private const float CurtainSeconds = 0.2f;

        [Header("스테이지")]
        [SerializeField, Tooltip("0번은 튜토리얼, 1~5번은 챕터의 근무입니다.")]
        private FoldingStage[] stages;
        [SerializeField, Tooltip("스테이지 잠금을 풀어 시험 플레이합니다.")]
        private bool unlockAllStagesForTesting;

        [Header("소리와 판정")]
        [SerializeField, Range(0f, 1f), Tooltip("메트로놈의 기본 소리 크기입니다.")]
        private float clickVolume = 0.55f;
        [SerializeField, Tooltip("메트로놈과 별도로 배경 음악을 재생합니다.")]
        private AudioSource musicSource;
        [SerializeField, Tooltip("완벽·성공·입력 인식 범위를 밀리초로 설정합니다.")]
        private JudgementSettings judgement;
        [SerializeField, Tooltip("좌우 접기와 테이프 누르기·떼기를 정의합니다.")]
        private InputActionAsset foldingControls;

        [Header("화면 연결")]
        [SerializeField, Tooltip("플레이 중 입체 작업장과 박자 카드를 갱신합니다.")]
        private BoxFoldingView view;
        [SerializeField, Tooltip("타이틀, 설정, 스테이지 선택과 튜토리얼 화면입니다.")]
        private RhythmMenuView menu;

        private InputActionMap foldingActions;
        private InputAction calibrationTap;
        private AudioSource metronome;
        private AudioClip clickTrack, roundMusic, menuMusic, previewClick, timingLoop;
        private BoxFoldingRun run;
        private RhythmOptions options, draft;
        private FoldingMode mode, calibrationReturn;
        private int selectedStage = 1;
        private int activeStage;
        private int tutorialStage;
        private int lesson;
        private int rebindSlot = -1;
        private int bindingReadyFrame;
        private RhythmSettingsTab settingsTab;
        private double settingsBeatOrigin, settingsBeatSeconds;
        private bool replayFromSettings;
        private double origin, previousTime, frozenTime, resumeAt;
        private bool audioPaused;
        private Coroutine transition;
        private string settingsNotice;
        private readonly double?[] calibrationOffsets = new double?[CalibrationTaps];
        private int calibrationCount;

        private RhythmWords Words => menu.Words;
        private bool IsTutorial => activeStage == 0;
        private bool FoldingLesson => IsTutorial && lesson == 1;
        private bool Cleared => IsTutorial ? run.DeliveryStreak >= (FoldingLesson ? 1 : TutorialGoal) : run.Cleared;
        private FoldingStage ActiveStage => stages[activeStage];

        private void Awake()
        {
            InputActionMap map = foldingControls != null ? foldingControls.FindActionMap("Folding") : null;
            if (judgement == null || map == null || view == null || menu == null || musicSource == null
                || stages == null || stages.Length < 2 || stages.Length > menu.StageCapacity + 1
                || !Array.TrueForAll(stages, stage => stage != null && stage.IsConfigured) || !view.InitializeDisplay())
            {
                Debug.LogError("판정, 입력, 음원 출력, 씬 화면과 스테이지 배열을 확인해 주세요.", this);
                enabled = false;
                return;
            }

            foldingActions = map.Clone();
            calibrationTap = new InputAction("Calibration space", InputActionType.Button, "<Keyboard>/space");
            metronome = GetComponent<AudioSource>();
            metronome.playOnAwake = false;
            metronome.loop = false;
            musicSource.playOnAwake = false;
            menu.Bind(this);
        }

        private void OnEnable()
        {
            if (foldingActions == null)
                return;

            options = RhythmOptions.Load();
            int sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate > 0)
            {
                menuMusic ??= RhythmMusic.Menu(sampleRate);
                previewClick ??= RhythmMusic.PreviewClick(sampleRate);
                timingLoop ??= RhythmMusic.TimingLoop(sampleRate);
            }
            foldingActions.actionTriggered += HandleFoldingInput;
            calibrationTap.performed += HandleCalibrationInput;
            calibrationTap.Enable();
            ApplyOptions();
            SetMode(FoldingMode.Opening);
            PlayMenuMusic();
        }

        private void OnDisable()
        {
            if (foldingActions == null)
                return;

            if (transition != null)
                StopCoroutine(transition);
            transition = null;
            rebindSlot = -1;
            menu.SetCurtain(0, options.ReduceFlash);
            menu.HideOpeningSet();
            foldingActions.actionTriggered -= HandleFoldingInput;
            foldingActions.Disable();
            calibrationTap.performed -= HandleCalibrationInput;
            calibrationTap.Disable();
            StopAudio();
        }

        private void OnDestroy()
        {
            foldingActions?.Dispose();
            calibrationTap?.Dispose();
            if (menuMusic != null) Destroy(menuMusic);
            if (previewClick != null) Destroy(previewClick);
            if (timingLoop != null) Destroy(timingLoop);
        }

        private void Update()
        {
            double now = AudioSettings.dspTime;
            if (transition == null)
            {
                Mouse mouse = Mouse.current;
                if (mode == FoldingMode.Opening && mouse != null && mouse.leftButton.wasPressedThisFrame)
                    menu.BeginOpeningAt(mouse.position.ReadValue());
                HandleKeys(Keyboard.current, now);
            }
            if (mode == FoldingMode.Resuming && now >= resumeAt)
                Resume(now);

            if (transition == null && mode == FoldingMode.Playing)
            {
                run.Advance(previousTime - options.TimingOffset / 1000d);
                previousTime = now - origin;
                if ((IsTutorial && Cleared)
                    || (previousTime >= run.EndTime && run.Delivered + run.Rejected == run.TotalBoxes))
                    FinishRound();
            }
            if (mode == FoldingMode.Calibration && now - origin >= run.EndTime)
                EndCalibration(false);

            Present(now);
        }

        private void HandleKeys(Keyboard keyboard, double now)
        {
            if (keyboard == null)
                return;

            if (rebindSlot >= 0)
            {
                if (Time.frameCount >= bindingReadyFrame)
                    ReadBinding(keyboard);
                return;
            }

            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            bool space = keyboard.spaceKey.wasPressedThisFrame;
            bool confirm = enter || space;
            bool escape = keyboard.escapeKey.wasPressedThisFrame;
            bool back = keyboard.backspaceKey.wasPressedThisFrame;
            int move = keyboard.rightArrowKey.wasPressedThisFrame ? 1 : keyboard.leftArrowKey.wasPressedThisFrame ? -1 : 0;

            switch (mode)
            {
                case FoldingMode.Opening:
                    if (space) menu.BeginOpening();
                    break;
                case FoldingMode.Standby:
                    if (space) OpenTitle();
                    break;
                case FoldingMode.Title:
                    if (escape) SetMode(FoldingMode.Standby);
                    else if (move != 0) menu.MoveTitleSelection(move);
                    else if (confirm) menu.ActivateTitleSelection();
                    break;
                case FoldingMode.Settings:
                    if (escape) CancelSettings();
                    else if (keyboard.tabKey.wasPressedThisFrame) SelectSettingsTab((RhythmSettingsTab)(((int)settingsTab + 1) % 4));
                    break;
                case FoldingMode.StageSelect:
                    if (escape || back) OpenTitle();
                    else if (move != 0) SelectStageCard((selectedStage - 1 + move + StageCount) % StageCount + 1);
                    else if (keyboard.tKey.wasPressedThisFrame) OpenTutorial();
                    else if (confirm) StartSelectedStage();
                    break;
                case FoldingMode.TutorialIntro:
                    if (escape) SkipTutorial();
                    else if (confirm) ContinueTutorial();
                    break;
                case FoldingMode.Calibration:
                    if (escape || back) SkipTutorial();
                    break;
                case FoldingMode.Playing:
                    if (escape && IsTutorial) SkipTutorial();
                    else if (escape) Pause(now);
                    else if (enter) QueueRound(activeStage);
                    break;
                case FoldingMode.Paused:
                    if (back) OpenStages();
                    else if (escape || confirm)
                    {
                        resumeAt = now + 3;
                        SetMode(FoldingMode.Resuming);
                    }
                    break;
                case FoldingMode.Resuming:
                    if (back) OpenStages();
                    else if (escape) SetMode(FoldingMode.Paused);
                    break;
                case FoldingMode.Results:
                    if (escape || back)
                    {
                        if (replayFromSettings) ReturnFromSettingsTutorial();
                        else OpenStages();
                    }
                    else if (!replayFromSettings && Cleared && keyboard.nKey.wasPressedThisFrame)
                    {
                        int next = IsTutorial ? tutorialStage : activeStage + 1;
                        if (next <= StageCount)
                        {
                            selectedStage = next;
                            QueueRound(next);
                        }
                    }
                    else if (confirm) QueueRound(activeStage);
                    break;
            }
        }

        private int StageCount => stages.Length - 1;
        internal string StageTitle(int stage) => Words.GetOrDefault($"stage.name.{stage}", stages[stage].Title);
        internal int StageTempo(int stage) => stages[stage].OpeningBpm;
        internal bool IsStageUnlocked(int stage) => stage >= 1 && stage <= StageCount
            && (unlockAllStagesForTesting || stage == 1 || RhythmProgress.Cleared(stage) || RhythmProgress.Cleared(stage - 1));

        internal void OpenTitle()
        {
            if (transition != null) return;
            StopAudio();
            SetMode(FoldingMode.Title);
            PlayMenuMusic();
        }

        internal void ExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        internal void OpenStages()
        {
            if (transition != null) return;
            StopAudio();
            SetMode(FoldingMode.StageSelect);
            menu.ShowStages(this, selectedStage, StageCount);
            PlayMenuMusic();
        }

        internal void SelectStageCard(int stage)
        {
            if (mode != FoldingMode.StageSelect || transition != null || stage < 1 || stage > StageCount) return;
            selectedStage = stage;
            menu.ShowStages(this, selectedStage, StageCount);
        }

        internal void StartSelectedStage()
        {
            if (!IsStageUnlocked(selectedStage) || transition != null) return;
            if (RhythmProgress.TutorialSeen) QueueRound(selectedStage);
            else OpenTutorial();
        }

        internal void OpenTutorial()
        {
            if (transition != null) return;
            replayFromSettings = false;
            tutorialStage = IsStageUnlocked(selectedStage) ? selectedStage : 1;
            lesson = 0;
            SetMode(FoldingMode.TutorialIntro);
            ShowLesson();
        }

        internal void ContinueTutorial()
        {
            if (mode != FoldingMode.TutorialIntro || transition != null) return;
            if (lesson == 0) StartCalibration(FoldingMode.TutorialIntro);
            else QueueRound(0);
        }

        internal void SkipTutorial()
        {
            if (mode == FoldingMode.Calibration && calibrationReturn == FoldingMode.Settings)
            {
                EndCalibration(true);
                return;
            }
            if (transition != null) return;

            if (replayFromSettings)
            {
                ReturnFromSettingsTutorial();
                return;
            }
            RhythmProgress.FinishTutorial(false);
            selectedStage = tutorialStage;
            QueueRound(selectedStage);
        }

        private void ShowLesson()
        {
            string detail = lesson == 1
                ? Words.Get("lesson.fold.body", RhythmWords.KeyName(options.Left), RhythmWords.KeyName(options.Right), RhythmWords.KeyName(options.Tape))
                : Words.Get($"lesson.{lesson}.body");
            menu.ShowLesson(lesson, Words.Get($"lesson.{lesson}.title"), detail, Words.Get(lesson == 0 ? "cal.start" : "lesson.practice"));
        }

        internal void OpenSettings()
        {
            if (mode != FoldingMode.Title || transition != null) return;
            draft = options.Copy();
            settingsNotice = null;
            settingsTab = RhythmSettingsTab.Timing;
            SetMode(FoldingMode.Settings);
            ShowSettingsTab();
        }

        internal void SelectSettingsTab(RhythmSettingsTab tab)
        {
            if (mode != FoldingMode.Settings || tab == settingsTab) return;
            if (rebindSlot >= 0) EndRebind(null);
            settingsTab = tab;
            settingsNotice = null;
            ShowSettingsTab();
        }

        private void ShowSettingsTab()
        {
            menu.ShowSettingsTab(settingsTab);
            StopAudio();
            RefreshSettings();
            if (settingsTab != RhythmSettingsTab.Timing)
            {
                PlayMenuMusic();
                return;
            }
            if (timingLoop == null)
            {
                settingsNotice = "audio.unavailable";
                RefreshSettings();
                return;
            }

            settingsBeatOrigin = AudioSettings.dspTime + 0.12;
            settingsBeatSeconds = timingLoop.samples / (double)timingLoop.frequency;
            metronome.loop = true;
            metronome.clip = timingLoop;
            metronome.PlayScheduled(settingsBeatOrigin);
        }

        internal void ReplaySettingsTutorial()
        {
            if (mode != FoldingMode.Settings || !RhythmProgress.TutorialCompleted) return;
            ApplyOptions();
            OpenTutorial();
            replayFromSettings = true;
        }

        private void ReturnFromSettingsTutorial()
        {
            replayFromSettings = false;
            menu.ApplyLanguage(draft.Language);
            SetMode(FoldingMode.Settings);
            ShowSettingsTab();
        }

        internal void ChangeVolume(int channel, int value)
        {
            if (mode != FoldingMode.Settings) return;
            switch (channel)
            {
                case 0: draft.Master = value; break;
                case 1: draft.Music = value; break;
                case 2:
                    draft.Effects = value;
                    if (previewClick != null && !metronome.isPlaying)
                        metronome.PlayOneShot(previewClick, 1f);
                    break;
            }
            RefreshSettings();
        }

        internal void SetMuted(int channel, bool value)
        {
            if (mode != FoldingMode.Settings || channel < 0 || channel > 2) return;
            draft.SetMuted(channel, value);
            RefreshSettings();
        }

        internal void ChooseLanguage(RhythmLanguage language)
        {
            if (mode != FoldingMode.Settings) return;
            draft.Language = language;
            menu.ApplyLanguage(language);
            RefreshSettings();
        }

        internal void BeginRebind(int slot)
        {
            if (mode != FoldingMode.Settings || rebindSlot >= 0) return;
            rebindSlot = slot;
            bindingReadyFrame = Time.frameCount + 1;
            settingsNotice = "settings.presskey";
            menu.SetInputListening(true, slot);
            RefreshSettings();
        }

        private void ReadBinding(Keyboard keyboard)
        {
            if (!keyboard.escapeKey.wasPressedThisFrame)
            {
                foreach (var key in keyboard.allKeys)
                {
                    if (!key.wasPressedThisFrame) continue;
                    if (!draft.TryBind(rebindSlot, key.keyCode))
                    {
                        settingsNotice = "settings.invalidkey";
                        RefreshSettings();
                        return;
                    }
                    EndRebind("settings.keyset");
                    return;
                }
                return;
            }
            EndRebind(null);
        }

        private void EndRebind(string notice)
        {
            if (rebindSlot >= 0)
                menu.SetInputListening(false, rebindSlot);
            rebindSlot = -1;
            settingsNotice = notice;
            RefreshSettings();
        }

        internal void ToggleFoldingPreset()
        {
            draft.SetFoldingPreset(draft.Left != Key.F || draft.Right != Key.J);
            RefreshSettings();
        }

        internal void ToggleFlash()
        {
            draft.ReduceFlash = !draft.ReduceFlash;
            RefreshSettings();
        }

        internal void AdjustOffset(int step)
        {
            draft.AdjustTiming(step);
            RefreshSettings();
        }

        internal void CalibrateInSettings()
        {
            if (mode != FoldingMode.Settings) return;
            if (rebindSlot >= 0) EndRebind(null);
            StartCalibration(FoldingMode.Settings);
        }

        internal void ResetSettings()
        {
            draft = new RhythmOptions { Language = draft.Language };
            EndRebind("settings.resetdone");
        }

        internal void SaveSettings()
        {
            if (rebindSlot >= 0) EndRebind(null);
            options = draft;
            options.Save();
            ApplyOptions();
            OpenTitle();
        }

        internal void CancelSettings()
        {
            if (rebindSlot >= 0) EndRebind(null);
            menu.ApplyLanguage(options.Language);
            ApplyVolume(options);
            OpenTitle();
        }

        private void ApplyOptions()
        {
            Font font = menu.ApplyLanguage(options.Language);
            view.ApplyLanguage(Words, options, font);
            foldingActions.Disable();
            Bind("FoldLeft", options.Left);
            Bind("FoldRight", options.Right);
            Bind("TapePress", options.Tape);
            Bind("TapeRelease", options.Tape);
            foldingActions.Enable();
            ApplyVolume(options);
        }

        private void Bind(string action, Key key)
        {
            string name = Keyboard.current == null ? key.ToString() : Keyboard.current[key].name;
            foldingActions.FindAction(action, true).ApplyBindingOverride(0, "<Keyboard>/" + name);
        }

        private void RefreshSettings()
        {
            ApplyVolume(draft);
            menu.ShowSettings(draft, settingsNotice == null ? "" : Words.Get(settingsNotice));
        }

        private void StartCalibration(FoldingMode destination)
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                if (destination == FoldingMode.Settings)
                {
                    settingsNotice = "audio.unavailable";
                    RefreshSettings();
                }
                else menu.ShowLesson(0, Words.Get("cal.title"), Words.Get("audio.unavailable"), Words.Get("cal.start"));
                return;
            }

            StopAudio();
            calibrationReturn = destination;
            Array.Clear(calibrationOffsets, 0, calibrationOffsets.Length);
            calibrationCount = 0;
            run = new BoxFoldingRun(new BoxPattern[2], judgement, 100, 100, rate);
            clickTrack = RhythmMusic.Track(run, true);
            ApplyVolume(destination == FoldingMode.Settings ? draft : options);
            Schedule(0.2);
            SetMode(FoldingMode.Calibration);
        }

        private void EndCalibration(bool cancelled)
        {
            StopAudio();
            bool measured = !cancelled && calibrationCount >= 4;
            int offset = 0;
            if (measured)
            {
                var samples = Array.FindAll(calibrationOffsets, value => value.HasValue);
                Array.Sort(samples);
                offset = (int)Math.Round((samples[(samples.Length - 1) / 2].Value + samples[samples.Length / 2].Value) / 2);
            }
            if (calibrationReturn == FoldingMode.Settings)
            {
                if (measured) draft.TimingOffset = offset;
                settingsNotice = cancelled ? null : measured ? "cal.saved" : "cal.needtaps";
                SetMode(FoldingMode.Settings);
                ShowSettingsTab();
            }
            else
            {
                if (measured && !replayFromSettings)
                {
                    options.TimingOffset = offset;
                    options.Save();
                }
                lesson = 1;
                SetMode(FoldingMode.TutorialIntro);
                ShowLesson();
                PlayMenuMusic();
            }
        }

        private void QueueRound(int stage)
        {
            if (transition != null) return;
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                Debug.LogError(Words.Get("audio.unavailable"), this);
                return;
            }
            transition = StartCoroutine(LoadRound(stage, rate));
        }

        private IEnumerator LoadRound(int stage, int rate)
        {
            StopAudio();
            yield return Sweep(0, 1);
            SetMode(FoldingMode.Loading);
            menu.ShowLoading(StageTitle(stage), 0f);
            yield return Sweep(1, 0);

            activeStage = stage;
            run = ActiveStage.Build(judgement, rate, FoldingLesson);
            menu.ShowLoading(StageTitle(stage), 0.35f);
            yield return null;
            clickTrack = RhythmMusic.Track(run, true);
            menu.ShowLoading(StageTitle(stage), 0.68f);
            yield return null;
            roundMusic = RhythmMusic.Track(run, false);
            menu.ShowLoading(StageTitle(stage), 1f);
            yield return new WaitForSecondsRealtime(0.25f);

            yield return Sweep(0, 1);
            ApplyVolume(options);
            Schedule(CurtainSeconds + 0.05);
            SetMode(FoldingMode.Playing);
            yield return Sweep(1, 0);
            transition = null;
        }

        private IEnumerator Sweep(float from, float to)
        {
            float elapsed = 0;
            while (elapsed < CurtainSeconds)
            {
                menu.SetCurtain(Mathf.Lerp(from, to, elapsed / CurtainSeconds), options.ReduceFlash);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            menu.SetCurtain(to, options.ReduceFlash);
        }

        private void Schedule(double lead)
        {
            origin = AudioSettings.dspTime + lead;
            previousTime = frozenTime = 0;
            metronome.clip = clickTrack;
            metronome.PlayScheduled(origin);
            if (roundMusic == null) return;
            musicSource.loop = false;
            musicSource.clip = roundMusic;
            musicSource.PlayScheduled(origin);
        }

        private void Pause(double now)
        {
            frozenTime = Math.Max(0, now - origin);
            audioPaused = now >= origin;
            if (audioPaused)
            {
                metronome.Pause();
                musicSource.Pause();
            }
            else
            {
                metronome.Stop();
                musicSource.Stop();
            }
            SetMode(FoldingMode.Paused);
        }

        private void Resume(double now)
        {
            if (audioPaused)
            {
                metronome.UnPause();
                musicSource.UnPause();
                origin = now - frozenTime;
            }
            else Schedule(0.2);
            previousTime = frozenTime;
            SetMode(FoldingMode.Playing);
        }

        private void FinishRound()
        {
            frozenTime = previousTime;
            StopAudio();
            if (FoldingLesson && Cleared)
            {
                lesson = 2;
                SetMode(FoldingMode.TutorialIntro);
                ShowLesson();
                PlayMenuMusic();
                return;
            }
            if (IsTutorial && Cleared) RhythmProgress.FinishTutorial(true);
            if (!IsTutorial) RhythmProgress.Record(activeStage, run);
            SetMode(FoldingMode.Results);
        }

        private void HandleFoldingInput(InputAction.CallbackContext context)
        {
            if (mode != FoldingMode.Playing || transition != null || !context.performed) return;
            if (Enum.TryParse(context.action.name, out FoldingAction action))
                run.RecordInput(action, SongTime(context.time), options.TimingOffset);
        }

        private void HandleCalibrationInput(InputAction.CallbackContext context)
        {
            if (mode == FoldingMode.Settings && settingsTab == RhythmSettingsTab.Timing && settingsBeatSeconds > 0)
            {
                double tap = AudioSettings.dspTime + context.time - Time.realtimeSinceStartupAsDouble - settingsBeatOrigin;
                double corrected = tap - draft.TimingOffset / 1000.0;
                double beatTime = Math.Max(0, Math.Round(corrected / settingsBeatSeconds)) * settingsBeatSeconds;
                double error = Math.Round((corrected - beatTime) * 1000, 1);
                if (tap >= 0)
                    menu.ShowTimingResult(error, judgement.Evaluate(error));
                return;
            }
            if (mode != FoldingMode.Calibration) return;
            double time = SongTime(context.time);
            int beat = run.NearestBeat(time);
            if (beat < 0 || beat >= CalibrationTaps || calibrationOffsets[beat].HasValue) return;
            calibrationOffsets[beat] = (time - run.TimeAt(beat)) * 1000;
            calibrationCount++;
        }

        private double SongTime(double inputTime) => AudioSettings.dspTime + inputTime - Time.realtimeSinceStartupAsDouble - origin;

        private void Present(double now)
        {
            if (mode is FoldingMode.Opening or FoldingMode.Standby or FoldingMode.Title or FoldingMode.Settings)
            {
                float beat = menuMusic != null && musicSource.clip == menuMusic
                    ? Mathf.Repeat(musicSource.timeSamples / (menuMusic.frequency * RhythmMusic.MenuBeatSeconds), 1f) : 0f;
                if (menu.PresentFrontEnd(mode, beat, options.ReduceFlash))
                    SetMode(FoldingMode.Standby);
            }
            if (mode == FoldingMode.Settings && settingsTab == RhythmSettingsTab.Timing && settingsBeatSeconds > 0)
            {
                double phase = (now - settingsBeatOrigin + draft.TimingOffset / 1000.0) / settingsBeatSeconds;
                menu.PresentTiming(Mathf.Repeat((float)(phase % 1.0) + 0.5f, 1f));
            }
            if (mode == FoldingMode.Calibration)
            {
                double time = now - origin;
                int beat = run.NearestBeat(time);
                menu.ShowCalibration(beat < 0 ? run.CountInNumber(time) - 1 : beat % 4,
                    calibrationCount, calibrationReturn == FoldingMode.Settings ? draft.TimingOffset : options.TimingOffset,
                    beat < 0, calibrationReturn == FoldingMode.Settings);
            }
            if (mode is not (FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming or FoldingMode.Results)) return;

            double playhead = mode == FoldingMode.Playing ? now - origin : frozenTime;
            view.Present(run, ActiveStage, StageTitle(activeStage), playhead, false, IsTutorial, mode == FoldingMode.Playing,
                FoldingLesson ? 1 : TutorialGoal);
            switch (mode)
            {
                case FoldingMode.Paused:
                    view.ShowPanel(Words.Get("pause.title"), Words.Get("pause.body"), Words.Get("pause.keys"));
                    break;
                case FoldingMode.Resuming:
                    view.ShowPanel(Words.Get("resume.title", Math.Max(1, Math.Ceiling(resumeAt - now))), "", Words.Get("resume.keys"));
                    break;
                case FoldingMode.Results:
                    string detail = IsTutorial ? Words.Get("lesson.streak", run.DeliveryStreak, FoldingLesson ? 1 : TutorialGoal)
                        : Words.Get("result.detail", run.Delivered, run.TotalBoxes, run.DeliveryPercent, ResultMessage());
                    bool next = Cleared && (IsTutorial || activeStage < StageCount);
                    view.ShowPanel(Words.Get(Cleared ? "result.pass" : "result.fail"), detail,
                        Words.Get(replayFromSettings ? "result.settingskeys" : next ? "result.nextkeys" : "result.keys"));
                    break;
                default:
                    view.HidePanel();
                    break;
            }
        }

        private string ResultMessage()
        {
            if (run.PerfectRun) return Words.Get("result.perfect");
            if (run.Delivered == run.TotalBoxes) return Words.Get("result.full");
            if ((long)run.Delivered * 10 >= (long)run.TotalBoxes * 9) return Words.Get("result.good");
            return Words.Get(run.Cleared ? "result.ok" : "result.reject");
        }

        private void SetMode(FoldingMode value)
        {
            mode = value;
            view.SetVisible(value is FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming or FoldingMode.Results);
            menu.Show(value);
            menu.ShowLiveLesson(value == FoldingMode.Playing && IsTutorial, lesson);
        }

        private void PlayMenuMusic()
        {
            if (menuMusic == null || musicSource.clip == menuMusic) return;
            musicSource.clip = menuMusic;
            musicSource.loop = true;
            musicSource.Play();
        }

        private void ApplyVolume(RhythmOptions source)
        {
            float master = source.Muted(0) ? 0f : source.Master / 100f;
            metronome.volume = source.Muted(2) ? 0f : master * source.Effects / 100f * clickVolume;
            musicSource.volume = source.Muted(1) ? 0f : master * source.Music / 100f;
        }

        private void StopAudio()
        {
            metronome.Stop();
            metronome.loop = false;
            musicSource.Stop();
            metronome.clip = null;
            musicSource.clip = null;
            if (clickTrack != null) Destroy(clickTrack);
            if (roundMusic != null) Destroy(roundMusic);
            clickTrack = roundMusic = null;
            settingsBeatSeconds = 0;
        }
    }
}
