using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal enum FoldingMode
    {
        Opening, Title, Settings, StageSelect, TutorialIntro, Loading, Calibration, Playing, Paused, Resuming, Results, StageLoading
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
        [SerializeField, Tooltip("로딩 상자에 적을 곡 이름입니다. 비워 두면 현지화된 스테이지 이름을 사용합니다.")]
        private string songName;
        [SerializeField, Tooltip("첫 작업 박자부터 재생할 스테이지 반주입니다. 비워 두면 게임이 박자에 맞춰 반주를 만듭니다.")]
        private AudioClip recording;
        [SerializeField, Tooltip("로딩 상자에 색상과 함께 표시하는 난이도입니다.")]
        private StageDifficulty difficulty;
        [SerializeField, Tooltip("번역표에 등록한 팁 키입니다. 비워 두면 스테이지 기믹에 맞춰 안내합니다.")]
        private string tipKey;
        [SerializeField, Min(1), Tooltip("준비 박자와 첫 상자의 분당 박자 수입니다.")]
        private int openingBpm = 100;
        [SerializeField, Min(1), Tooltip("마지막 상자의 분당 박자 수입니다. 상자 단위로 시작 BPM에서 마지막 BPM까지 변합니다.")]
        private int closingBpm = 100;
        [SerializeField, Tooltip("위에서부터 순서대로 등장할 상자입니다.")]
        private BoxPattern[] boxes;
        [SerializeField, Tooltip("이 스테이지에서 일어나는 방해 연출입니다.")]
        private FoldingDisruption disruption;
        [SerializeField, Min(1), Tooltip("방해 연출을 시작할 상자 번호입니다.")]
        private int disruptionBox = 3;

        public string Title => title;
        public string SongName => songName;
        public AudioClip Recording => recording;
        public StageDifficulty Difficulty => difficulty;
        public string TipKey => tipKey;
        public FoldingDisruption Disruption => disruption;
        public int DisruptionBox => disruptionBox - 1;
        public bool IsConfigured => boxes != null && boxes.Length > 0;

        public BoxFoldingRun Build(JudgementSettings judgement, int rate, int? boxLimit = null)
            => new BoxFoldingRun(boxLimit.HasValue ? boxes[..Math.Min(boxLimit.Value, boxes.Length)] : boxes,
                judgement, openingBpm, closingBpm, rate);
    }

    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class BoxFoldingPrototype : MonoBehaviour
    {
        private const int TutorialGoal = 3;
        private const int CalibrationTaps = 8;
        private const float MenuFadeHalfSeconds = 0.15f;
        private const float ExitFadeSeconds = 0.5f;

        [Header("스테이지")]
        [SerializeField, Tooltip("첫 항목은 튜토리얼 연습 데이터이며, 그 뒤에 스테이지 선택에 표시할 정규 스테이지를 배치합니다.")]
        private FoldingStage[] stages;

        [Header("소리와 판정")]
        [SerializeField, Range(0f, 1f), Tooltip("메트로놈의 기본 소리 크기입니다.")]
        private float clickVolume = 0.55f;
        [SerializeField, Tooltip("메트로놈과 별도로 배경 음악을 재생합니다.")]
        private AudioSource musicSource;
        [SerializeField, Tooltip("접기, 발도장, 발송과 결과 효과음을 재생하는 전용 출력입니다.")]
        private AudioSource paperEffects;
        [SerializeField, Tooltip("왼쪽 접기, 오른쪽 접기, 발도장과 발송 효과음입니다.")]
        private AudioClip foldLeftSound, foldRightSound, stampSound, sendSound;
        [SerializeField, Tooltip("납품, 반려와 종이 버튼 선택 효과음입니다.")]
        private AudioClip acceptedSound, rejectedSound, selectSound;
        [SerializeField, Tooltip("메뉴에서 4초부터 47초까지 반복할 반주입니다.")]
        private AudioClip menuRecording;
        [SerializeField, Tooltip("설정 판정 탭의 메트로놈 소리입니다.")]
        private AudioClip settingsTick;
        [SerializeField, Tooltip("타이틀 등장 효과음, 타이틀 음성, 스테이지 종료 소리입니다.")]
        private AudioClip openingTitleSound, openingTitleVoice, roundEndSound;
        [SerializeField, Tooltip("결과창에 도장이 찍힐 때 등급에 맞춰 재생합니다.")]
        private AudioClip gradeAPlus, gradeA, gradeBPlus, gradeB, gradeC;
        [SerializeField, Tooltip("완벽·성공·입력 인식 범위를 밀리초로 설정합니다.")]
        private JudgementSettings judgement;
        [SerializeField, Tooltip("좌우 접기와 테이프 누르기·떼기를 정의합니다.")]
        private InputActionAsset foldingControls;

        [SerializeField, Tooltip("공통 이벤트 시스템, 번역표와 화면 전환을 담당합니다.")]
        private RhythmMenuView menu;

        private RhythmScenes scenes;
        private RhythmOpeningView opening;
        private RhythmTitleView title;
        private RhythmSettingsView settings;
        private RhythmLessonView tutorial, calibration;
        private RhythmTutorialLoadingView tutorialLoading;
        private RhythmRoundPanelView roundPanel;
        private BoxFoldingView view;
        private RhythmFactoryView factory;
        private RhythmStageBoxView entryBox, loadingBox, resultsBox;
        private bool ready;

        private InputActionMap foldingActions;
        private InputAction calibrationTap;
        private AudioSource metronome;
        private AudioClip clickTrack, roundMusic, menuMusic, previewClick, timingLoop;
        private bool generatedRoundMusic;
        private BoxFoldingRun run;
        private RhythmOptions options, draft;
        private FoldingMode mode, calibrationReturn;
        private int selectedStage;
        private int pendingStageStamp;
        private int activeStage;
        private bool isTutorial;
        private double? tutorialExitOpenedAt;
        private int lesson;
        private int rebindSlot = -1;
        private int bindingReadyFrame;
        private RhythmSettingsTab settingsTab;
        private double settingsBeatOrigin, settingsBeatSeconds;
        [SerializeField, Tooltip("버튼음 전용 출력입니다.")]
        private AudioSource buttonEffects;
        private readonly double[] settingsTaps = new double[CalibrationTaps];
        private int settingsTapCount, nextSettingsTap;
        private double lastSettingsBeat = -1;
        private bool replayFromSettings;
        private double origin, previousTime, frozenTime, resumeAt;
        private bool audioPaused, musicWaitingForFirstBeat;
        private Coroutine transition;
        private bool returningToStages;
        private string settingsNotice;
        private double settingsNoticeUntil;
        private readonly double?[] calibrationOffsets = new double?[CalibrationTaps];
        private int calibrationCount;

        private RhythmWords Words => menu.Words;
        private bool IsTutorial => isTutorial;
        private bool FoldingLesson => IsTutorial && lesson == 1;
        private bool Cleared => run != null && (IsTutorial ? run.DeliveryStreak >= (FoldingLesson ? 1 : TutorialGoal) : run.Cleared);
        private FoldingStage TutorialPractice => stages[0];
        private FoldingStage ActiveStage => IsTutorial ? TutorialPractice : stages[activeStage];

        private void Awake()
        {
            InputActionMap map = foldingControls != null ? foldingControls.FindActionMap("Folding") : null;
            string missing = judgement == null ? "Judgement"
                : map == null ? "Folding Controls / Folding"
                : menu == null ? "Menu"
                : musicSource == null ? "Music Source"
                : stages == null || stages.Length < 2 ? "Stages" : null;
            if (missing == null)
            {
                int invalidStage = Array.FindIndex(stages, stage => stage == null || !stage.IsConfigured);
                if (invalidStage >= 0)
                    missing = $"Stages → Element {invalidStage} → Boxes";
            }
            if (missing != null)
            {
                Debug.LogError($"Opening 씬의 Box Folding Prototype에서 {missing} 연결을 확인해 주세요.", this);
                enabled = false;
                return;
            }

            foldingActions = map.Clone();
            calibrationTap = new InputAction("Calibration space", InputActionType.Button, "<Keyboard>/space");
            metronome = GetComponent<AudioSource>();
            metronome.playOnAwake = false;
            metronome.loop = false;
            musicSource.playOnAwake = false;
        }

        private IEnumerator Start()
        {
            RhythmScreen first = RhythmScenes.ScreenAtStart();
            scenes = new RhythmScenes();
            yield return scenes.Load();

            opening = scenes.Find<RhythmOpeningView>(RhythmScreen.Opening);
            title = scenes.Find<RhythmTitleView>(RhythmScreen.MainMenu);
            settings = scenes.Find<RhythmSettingsView>(RhythmScreen.Settings);
            tutorial = scenes.Find<RhythmLessonView>(RhythmScreen.Tutorial);
            calibration = scenes.Find<RhythmLessonView>(RhythmScreen.Calibration);
            tutorialLoading = scenes.Find<RhythmTutorialLoadingView>(RhythmScreen.TutorialLoading);
            roundPanel = scenes.Find<RhythmRoundPanelView>(RhythmScreen.Pause);
            view = scenes.Find<BoxFoldingView>(RhythmScreen.Gameplay);
            factory = scenes.Find<RhythmFactoryView>(RhythmScreen.StageSelect);
            entryBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageEntry);
            loadingBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageLoading);
            resultsBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageResults);
            if (!view.InitializeDisplay(SkipTutorial) || !factory.Initialize(StageCount, OpenTutorial))
            {
                enabled = false;
                yield break;
            }

            menu.Bind(ConfirmTutorialExit, CancelTutorialExit);
            title.Bind(this);
            opening.Bind(title, () =>
            {
                PlayPaperSound(openingTitleSound, 0.52f);
                PlayPaperSound(openingTitleVoice, 0.78f);
            });
            settings.Bind(this, Words, menu.Events);
            tutorial.Bind(this, Words, false);
            calibration.Bind(this, Words, true);
            tutorialLoading.Bind();
            entryBox.Bind();
            loadingBox.Bind();
            resultsBox.Bind(RetryStage);
            ready = true;
            if (isActiveAndEnabled)
                StartSession(first);
        }

        private void OnEnable()
        {
            if (ready)
                StartSession(RhythmScreen.Opening);
        }

        private void StartSession(RhythmScreen first)
        {
            options = RhythmOptions.Load();
            selectedStage = 0;
            RhythmProgress.RestoreLegacyUnlocks(StageCount);
            factory.ResetPlayer();
            int sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate > 0)
            {
                menuMusic ??= RhythmMusic.Segment(menuRecording, 4f, 47f) ?? RhythmMusic.Menu(sampleRate);
                previewClick ??= RhythmMusic.PreviewClick(sampleRate);
                timingLoop ??= RhythmMusic.Segment(settingsTick, 0f, RhythmMusic.MenuBeatSeconds, padToEnd: true)
                    ?? RhythmMusic.TimingLoop(sampleRate);
            }
            foldingActions.actionTriggered += HandleFoldingInput;
            calibrationTap.performed += HandleCalibrationInput;
            calibrationTap.Enable();
            ApplyOptions();
            OpenInitialScreen(first, sampleRate);
        }

        private void OpenInitialScreen(RhythmScreen first, int sampleRate)
        {
            isTutorial = false;
            switch (first)
            {
                case RhythmScreen.MainMenu:
                    OpenTitle();
                    break;
                case RhythmScreen.Settings:
                case RhythmScreen.Calibration:
                    ShowSettings();
                    if (first == RhythmScreen.Calibration) CalibrateInSettings();
                    break;
                case RhythmScreen.StageSelect:
                    transition = StartCoroutine(EnterFactory());
                    break;
                case RhythmScreen.Tutorial:
                    ShowTutorial();
                    break;
                case RhythmScreen.TutorialLoading:
                    ShowTutorial();
                    lesson = 1;
                    ShowLesson();
                    QueueTutorialRound();
                    break;
                case RhythmScreen.StageEntry:
                    OpenStages();
                    QueueRound(1);
                    break;
                case RhythmScreen.StageLoading:
                    QueueRound(1, skipSeal: true);
                    break;
                case RhythmScreen.Gameplay:
                case RhythmScreen.Pause:
                    if (sampleRate > 0)
                    {
                        activeStage = 1;
                        run = ActiveStage.Build(judgement, sampleRate);
                        clickTrack = RhythmMusic.Track(run, true);
                        PrepareRoundMusic();
                        Schedule(0.12);
                        SetMode(FoldingMode.Playing);
                        if (first == RhythmScreen.Pause) Pause(AudioSettings.dspTime);
                    }
                    else OpenStages();
                    break;
                case RhythmScreen.StageResults:
                    activeStage = 1;
                    SetMode(FoldingMode.Results);
                    break;
                default:
                    SetMode(FoldingMode.Opening);
                    break;
            }
        }

        private void OnDisable()
        {
            if (!ready)
                return;

            if (transition != null)
                StopCoroutine(transition);
            transition = null;
            returningToStages = false;
            tutorialExitOpenedAt = null;
            menu.ShowTutorialExit(false);
            rebindSlot = -1;
            if (menu != null) menu.SetCurtain(0, options.ReduceFlash);
            if (factory != null) factory.ResetPlayer();
            foldingActions.actionTriggered -= HandleFoldingInput;
            foldingActions.Disable();
            calibrationTap.performed -= HandleCalibrationInput;
            calibrationTap.Disable();
            if (metronome != null && musicSource != null) StopAudio();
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
            if (!ready || returningToStages)
                return;

            double now = AudioSettings.dspTime;
            Keyboard keyboard = Keyboard.current;
            if (!IsTutorial && keyboard != null && keyboard.rKey.wasPressedThisFrame
                && mode is (FoldingMode.StageLoading or FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming))
            {
                PreviewStageResults();
                return;
            }
            if (tutorialExitOpenedAt.HasValue)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    CancelTutorialExit();
                else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    ConfirmTutorialExit();
                return;
            }
            if ((mode == FoldingMode.StageLoading || (mode == FoldingMode.Results && !IsTutorial))
                && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                ReturnToStages();
                return;
            }
            else if (mode == FoldingMode.StageLoading)
            {
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                    loadingBox.RequestStart();
            }
            else if (transition == null)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 point = mouse.position.ReadValue();
                    if (mode == FoldingMode.Opening) opening.BeginOpeningAt(point);
                    else if (mode == FoldingMode.StageSelect && factory.TryPick(point, out int stage))
                        SelectStage(stage);
                }
                if (transition == null)
                    HandleKeys(keyboard, now);
            }
            if (tutorialExitOpenedAt.HasValue)
                return;
            if (mode == FoldingMode.Resuming && now >= resumeAt)
                Resume(now);

            if (transition == null && mode == FoldingMode.Playing)
            {
                int completedBefore = run.Delivered + run.Rejected;
                run.Advance(previousTime - options.TimingOffset / 1000d);
                int completed = run.Delivered + run.Rejected;
                if (completed > completedBefore)
                {
                    if (run.ResultAt(completed - 1) == BoxResult.Rejected)
                        PlayPaperSound(rejectedSound, 0.58f);
                    else if (run.DeliveryStreak == 1 || run.DeliveryStreak % 4 == 0)
                        PlayPaperSound(acceptedSound, 0.64f);
                }
                previousTime = now - origin;
                bool allBoxesFinished = previousTime >= run.EndTime && run.Delivered + run.Rejected == run.TotalBoxes;
                if ((allBoxesFinished || IsTutorial && Cleared) && view.HasFinishedShowing(run, previousTime))
                    FinishRound();
            }
            if (transition == null && mode == FoldingMode.Calibration && now - origin >= run.EndTime)
                EndCalibration(false);

            Present(now);
        }

        private void HandleKeys(Keyboard keyboard, double now)
        {
            if (keyboard == null)
                return;

            if (mode == FoldingMode.Settings && keyboard.tabKey.wasPressedThisFrame)
            {
                SelectSettingsTab((RhythmSettingsTab)(((int)settingsTab + 1) % 4));
                return;
            }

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
                    if (space) opening.BeginOpening();
                    break;
                case FoldingMode.Title:
                    if (keyboard.downArrowKey.wasPressedThisFrame) title.MoveSelection(1);
                    else if (keyboard.upArrowKey.wasPressedThisFrame) title.MoveSelection(-1);
                    else if (move != 0) title.MoveSelection(move);
                    else if (confirm) title.ActivateSelection();
                    break;
                case FoldingMode.Settings:
                    if (escape) CancelSettings();
                    break;
                case FoldingMode.StageSelect:
                    if (escape || back) transition = StartCoroutine(LeaveFactory());
                    else if (move != 0) MoveStageFocus(move);
                    else if (keyboard.cKey.wasPressedThisFrame) UnlockStagesForTesting();
                    else if (keyboard.iKey.wasPressedThisFrame) ResetStageDataForTesting();
                    else if (keyboard.pKey.wasPressedThisFrame) PerfectStagesForTesting();
                    else if (keyboard.tKey.wasPressedThisFrame) OpenTutorial();
                    else if (space && IsStageUnlocked(selectedStage)) QueueRound(selectedStage);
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
                    else if (enter)
                    {
                        if (IsTutorial) QueueTutorialRound(retry: true);
                        else QueueRound(activeStage);
                    }
                    break;
                case FoldingMode.Paused:
                    if (back) ReturnToStages();
                    else if (escape || confirm)
                    {
                        resumeAt = now + 3;
                        SetMode(FoldingMode.Resuming);
                    }
                    break;
                case FoldingMode.Resuming:
                    if (back) ReturnToStages();
                    else if (escape) SetMode(FoldingMode.Paused);
                    break;
                case FoldingMode.Results:
                    if (escape || back)
                    {
                        if (IsTutorial) LeaveTutorial();
                        else ReturnToStages();
                    }
                    else if (!IsTutorial && Cleared && keyboard.nKey.wasPressedThisFrame)
                    {
                        int next = activeStage + 1;
                        if (next <= StageCount)
                            transition = StartCoroutine(EnterFactory(next, useArm: false, stampStage: pendingStageStamp));
                    }
                    else if (confirm)
                    {
                        if (!IsTutorial) QueueRound(activeStage);
                        else if (FoldingLesson && Cleared) QueueTutorialRound(nextLesson: true);
                        else QueueTutorialRound(retry: true);
                    }
                    break;
            }
        }

        private int StageCount => stages.Length - 1;
        private string StageTitle(int stage) => Words.GetOrDefault($"stage.name.{stage}", stages[stage].Title);
        private bool IsStageUnlocked(int stage) => stage >= 1 && stage <= StageCount
            && RhythmProgress.IsStageUnlocked(stage);

        internal void OpenTitle()
        {
            if (transition != null) return;
            ShowTitle();
        }

        private void ShowTitle()
        {
            if (mode == FoldingMode.Settings) StopMetronome();
            else if (mode != FoldingMode.Opening) StopAudio();
            SetMode(FoldingMode.Title);
            PlayMenuMusic();
        }

        internal void ExitGame()
        {
            if (mode != FoldingMode.Title || transition != null) return;
            transition = StartCoroutine(QuitAfterBlack());
        }

        private IEnumerator QuitAfterBlack()
        {
            yield return AnimateCoverage(0f, 1f, ExitFadeSeconds, menu.SetBlackFade);
            yield return null;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        internal void StartFromTitle()
        {
            if (mode != FoldingMode.Title || transition != null) return;
            PlayButtonSound();
            transition = StartCoroutine(EnterFactory());
        }

        internal void OpenStages()
        {
            if (transition != null) return;
            ShowStages();
        }

        private void ReturnToStages()
        {
            if (transition != null) StopCoroutine(transition);
            bool useArm = mode is not (FoldingMode.StageLoading or FoldingMode.Results);
            int stampStage = mode == FoldingMode.Results && !IsTutorial ? pendingStageStamp : 0;
            returningToStages = true;
            transition = StartCoroutine(EnterFactory(useArm: useArm, stampStage: stampStage));
        }

        private IEnumerator EnterFactory(int nextStage = 0, bool useArm = true, int stampStage = 0)
        {
            yield return FadeToScreen(() =>
            {
                ShowStages(stampStage);
                if (stampStage > 0) pendingStageStamp = 0;
                if (useArm) factory.PreparePlayerArrival();
                returningToStages = false;
            }, afterFade: stampStage > 0 ? factory.StampClear(stampStage, () => PlayPaperSound(stampSound, 0.82f))
                : useArm ? factory.TransferPlayer(arriving: true) : null);
            if (nextStage > 0)
                SelectStage(nextStage, enterOnArrival: true);
        }

        private void ShowStages(int stampStage = 0)
        {
            if (musicSource.clip != menuMusic || menuMusic == null)
                StopAudio();
            isTutorial = false;
            replayFromSettings = false;
            SetMode(FoldingMode.StageSelect);
            factory.ShowProgress(IsStageUnlocked, stampStage);
            PlayMenuMusic();
        }

        private void MoveStageFocus(int direction)
        {
            if (selectedStage == 0)
            {
                SelectStage(1);
                return;
            }

            for (int stage = selectedStage + direction; stage >= 1 && stage <= StageCount; stage += direction)
            {
                if (!IsStageUnlocked(stage)) continue;
                SelectStage(stage);
                return;
            }
        }

        private void UnlockStagesForTesting()
        {
            if (IsStageUnlocked(StageCount)) return;

            RhythmProgress.UnlockThrough(StageCount);
            transition = StartCoroutine(RevealAllStages());
        }

        private IEnumerator RevealAllStages()
        {
            yield return factory.RevealLockedStages();
            transition = null;
        }

        private void PerfectStagesForTesting()
        {
            transition = StartCoroutine(StampPerfectStages());
        }

        private IEnumerator StampPerfectStages()
        {
            yield return factory.StampPerfectStages(() => PlayPaperSound(stampSound, 0.82f));
            transition = null;
        }

        private void ResetStageDataForTesting()
        {
            RhythmProgress.ClearStageRecords(StageCount);
            pendingStageStamp = 0;
            selectedStage = 0;
            factory.ResetPlayer();
            factory.ShowProgress(IsStageUnlocked);
        }

        private void SelectStage(int stage, bool enterOnArrival = false)
        {
            if (mode != FoldingMode.StageSelect || transition != null || !IsStageUnlocked(stage)) return;
            if (stage == selectedStage && !enterOnArrival) return;
            selectedStage = stage;
            transition = StartCoroutine(WalkToStage(stage, enterOnArrival));
        }

        private IEnumerator WalkToStage(int stage, bool enterOnArrival)
        {
            yield return factory.WalkToStage(stage);
            transition = null;
            if (enterOnArrival) QueueRound(stage);
        }

        private IEnumerator LeaveFactory()
        {
            yield return factory.TransferPlayer(arriving: false);
            yield return FadeToScreen(() =>
            {
                ShowTitle();
                factory.ResetPlayer();
                selectedStage = 0;
            });
        }

        internal void OpenTutorial()
        {
            if (mode != FoldingMode.StageSelect || transition != null) return;
            transition = StartCoroutine(LeaveFactoryForTutorial());
        }

        private IEnumerator LeaveFactoryForTutorial()
        {
            yield return factory.TransferPlayer(arriving: false);
            yield return FadeToScreen(() => ShowTutorial());
        }

        private void ShowTutorial(bool fromSettings = false)
        {
            replayFromSettings = fromSettings;
            isTutorial = true;
            lesson = 0;
            SetMode(FoldingMode.TutorialIntro);
            ShowLesson();
            PlayMenuMusic();
        }

        internal void ContinueTutorial()
        {
            if (mode != FoldingMode.TutorialIntro || transition != null) return;
            if (lesson == 0)
                transition = StartCoroutine(FadeToScreen(() => StartCalibration(FoldingMode.TutorialIntro)));
            else QueueTutorialRound();
        }

        internal void SkipTutorial()
        {
            if (transition != null || tutorialExitOpenedAt.HasValue) return;
            if (mode == FoldingMode.Calibration && calibrationReturn == FoldingMode.Settings)
            {
                EndCalibration(true);
                return;
            }
            if (!IsTutorial || mode is not (FoldingMode.TutorialIntro or FoldingMode.Calibration or FoldingMode.Playing)) return;
            tutorialExitOpenedAt = AudioSettings.dspTime;
            if (mode is FoldingMode.Calibration or FoldingMode.Playing)
            {
                audioPaused = tutorialExitOpenedAt.Value >= origin;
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
            }
            menu.ShowTutorialExit(true, replayFromSettings);
        }

        private void CancelTutorialExit()
        {
            if (!tutorialExitOpenedAt.HasValue) return;
            if (mode is FoldingMode.Calibration or FoldingMode.Playing)
            {
                double pausedAt = tutorialExitOpenedAt.Value;
                if (audioPaused)
                {
                    origin += AudioSettings.dspTime - pausedAt;
                    metronome.UnPause();
                    musicSource.UnPause();
                }
                else Schedule(origin - pausedAt);
            }
            tutorialExitOpenedAt = null;
            menu.ShowTutorialExit(false);
        }

        private void ConfirmTutorialExit()
        {
            if (!tutorialExitOpenedAt.HasValue) return;
            if (mode == FoldingMode.Playing)
                frozenTime = tutorialExitOpenedAt.Value - origin;
            tutorialExitOpenedAt = null;
            menu.ShowTutorialExit(false);
            StopAudio();
            LeaveTutorial();
        }

        private void ShowLesson()
        {
            string detail = lesson == 1
                ? Words.Get("lesson.fold.body", RhythmWords.KeyName(options.Left), RhythmWords.KeyName(options.Right), RhythmWords.KeyName(options.Stamp))
                : Words.Get($"lesson.{lesson}.body");
            tutorial.ShowLesson(lesson, Words.Get($"lesson.{lesson}.title"), detail, Words.Get(lesson == 0 ? "cal.start" : "lesson.practice"));
        }

        internal void OpenSettings()
        {
            if (mode != FoldingMode.Title || transition != null) return;
            transition = StartCoroutine(FadeToScreen(ShowSettings));
        }

        private void ShowSettings()
        {
            draft = options.Copy();
            SetSettingsNotice(null);
            settingsTab = RhythmSettingsTab.Timing;
            SetMode(FoldingMode.Settings);
            ShowSettingsTab();
            PlayButtonSound();
        }

        internal void SelectSettingsTab(RhythmSettingsTab tab)
        {
            if (mode != FoldingMode.Settings || tab == settingsTab || settings.IsChangingTabs) return;
            if (rebindSlot >= 0) EndRebind(null);
            settingsTab = tab;
            SetSettingsNotice(null);
            ShowSettingsTab();
            PlayButtonSound();
        }

        private void ShowSettingsTab()
        {
            settings.ShowSettingsTab(settingsTab);
            if (settingsTab == RhythmSettingsTab.Timing)
            {
                StopMetronome();
                ResetSettingsTaps();
            }
            else if (settingsBeatSeconds > 0)
                StopMetronome();
            PlayMenuMusic();
            ApplyVolume(draft);
            RefreshSettings();
            if (settingsTab != RhythmSettingsTab.Timing) return;

            if (timingLoop == null)
            {
                SetSettingsNotice("audio.unavailable");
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
            if (mode != FoldingMode.Settings || transition != null || !RhythmProgress.TutorialCompleted) return;
            transition = StartCoroutine(FadeToScreen(() =>
            {
                StopAudio();
                ApplyOptions();
                ShowTutorial(fromSettings: true);
            }));
        }

        private void LeaveTutorial() =>
            transition = StartCoroutine(replayFromSettings ? FadeToScreen(ReturnFromSettingsTutorial) : EnterFactory());

        private void ReturnFromSettingsTutorial()
        {
            isTutorial = false;
            replayFromSettings = false;
            settingsTab = RhythmSettingsTab.Other;
            ApplyLanguage(draft.Language);
            SetMode(FoldingMode.Settings);
            ShowSettingsTab();
        }

        internal void ChangeVolume(int channel, int value)
        {
            if (mode != FoldingMode.Settings) return;
            switch (channel)
            {
                case 0: draft.Background = value; break;
                case 1: draft.Music = value; break;
                case 2:
                    draft.Effects = value;
                    if (previewClick != null && !metronome.isPlaying)
                        metronome.PlayOneShot(previewClick, 1f);
                    break;
                case 3:
                    draft.Buttons = value;
                    break;
            }
            PersistSettings();
            RefreshSettings();
            if (channel == 3 && buttonEffects != null && !buttonEffects.isPlaying)
                PlayButtonSound();
        }

        internal void SetMuted(int channel, bool value)
        {
            if (mode != FoldingMode.Settings || channel < 0 || channel > 3) return;
            draft.SetMuted(channel, value);
            PersistSettings();
            RefreshSettings();
        }

        internal void ChooseLanguage(RhythmLanguage language)
        {
            if (mode != FoldingMode.Settings) return;
            if (draft.Language == language) return;
            draft.Language = language;
            PersistSettings(applyBindingsAndLanguage: true);
            RefreshSettings();
        }

        internal void BeginRebind(int slot)
        {
            if (mode != FoldingMode.Settings || rebindSlot >= 0) return;
            rebindSlot = slot;
            bindingReadyFrame = Time.frameCount + 1;
            SetSettingsNotice("settings.presskey");
            settings.SetInputListening(true, slot);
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
                        SetSettingsNotice("settings.invalidkey");
                        RefreshSettings();
                        return;
                    }
                    PersistSettings(applyBindingsAndLanguage: true);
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
                settings.SetInputListening(false, rebindSlot);
            rebindSlot = -1;
            SetSettingsNotice(notice);
            RefreshSettings();
        }

        internal void ToggleFlash()
        {
            if (mode != FoldingMode.Settings) return;
            draft.ReduceFlash = !draft.ReduceFlash;
            PersistSettings();
            RefreshSettings();
        }

        internal void AdjustOffset(int step)
        {
            if (mode != FoldingMode.Settings) return;
            draft.AdjustTiming(step);
            PersistSettings();
            ClearTimingSamples();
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
            if (mode != FoldingMode.Settings) return;
            draft.ResetTab(settingsTab);
            if (settingsTab == RhythmSettingsTab.Timing)
                ClearTimingSamples();
            PersistSettings(applyBindingsAndLanguage: settingsTab is RhythmSettingsTab.Input or RhythmSettingsTab.Other);
            EndRebind("settings.resetdone");
        }

        private void PersistSettings(bool applyBindingsAndLanguage = false)
        {
            options = draft.Copy();
            options.Save();
            if (applyBindingsAndLanguage) ApplyOptions();
        }

        internal void CancelSettings()
        {
            if (mode != FoldingMode.Settings || transition != null) return;
            if (rebindSlot >= 0) EndRebind(null);
            transition = StartCoroutine(FadeToScreen(() =>
            {
                ApplyLanguage(options.Language);
                ShowTitle();
                ApplyVolume(options);
            }));
        }

        private void ApplyOptions()
        {
            Font font = ApplyLanguage(options.Language);
            view.ApplyOptions(Words, options);
            factory.ApplyLanguage(Words, font);
            foldingActions.Disable();
            Bind(nameof(FoldingAction.FoldLeft), options.Left, options.AlternateLeft);
            Bind(nameof(FoldingAction.FoldRight), options.Right, options.AlternateRight);
            Bind(nameof(FoldingAction.StampPress), options.Stamp, options.AlternateStamp);
            Bind(nameof(FoldingAction.SwipeRelease), options.Stamp, options.AlternateStamp);
            foldingActions.Enable();
            ApplyVolume(options);
        }

        private Font ApplyLanguage(RhythmLanguage language)
        {
            Font font = menu.ApplyLanguage(language, scenes);
            settings.ApplyLanguage(menu);
            return font;
        }

        private void Bind(string action, Key primary, Key alternate)
        {
            InputAction binding = foldingActions.FindAction(action, true);
            binding.ApplyBindingOverride(0, KeyPath(primary));
            binding.ApplyBindingOverride(1, KeyPath(alternate));
        }

        private static string KeyPath(Key key) => key == Key.None ? "" :
            "<Keyboard>/" + (Keyboard.current == null ? key.ToString() : Keyboard.current[key].name);

        private void SetSettingsNotice(string notice)
        {
            settingsNotice = notice;
            settingsNoticeUntil = Time.unscaledTimeAsDouble + 2d;
        }

        private void RefreshSettings()
        {
            ApplyVolume(draft);
            settings.ShowSettings(draft, settingsNotice == null ? "" : Words.Get(settingsNotice));
        }

        private void StartCalibration(FoldingMode destination)
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                if (destination == FoldingMode.Settings)
                {
                    SetSettingsNotice("audio.unavailable");
                    RefreshSettings();
                }
                else tutorial.ShowLesson(0, Words.Get("cal.title"), Words.Get("audio.unavailable"), Words.Get("cal.start"));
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
            calibration.BeginCalibration(destination == FoldingMode.Settings);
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
                if (measured)
                {
                    draft.TimingOffset = offset;
                    PersistSettings();
                }
                SetSettingsNotice(cancelled ? null : measured ? "cal.saved" : "cal.needtaps");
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
                transition = StartCoroutine(FadeToScreen(() =>
                {
                    lesson = 1;
                    SetMode(FoldingMode.TutorialIntro);
                    ShowLesson();
                    PlayMenuMusic();
                }));
            }
        }

        private bool QueueRound(int stage, bool skipSeal = false)
        {
            if (transition != null) return false;
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                Debug.LogError(Words.Get("audio.unavailable"), this);
                return false;
            }
            if (mode == FoldingMode.Playing)
                frozenTime = previousTime;
            transition = StartCoroutine(LoadStageRound(stage, rate, skipSeal || mode == FoldingMode.Results));
            return true;
        }

        private bool QueueTutorialRound(bool nextLesson = false, bool retry = false)
        {
            if (transition != null) return false;
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                Debug.LogError(Words.Get("audio.unavailable"), this);
                return false;
            }
            if (mode == FoldingMode.Playing)
                frozenTime = previousTime;
            transition = StartCoroutine(retry ? RetryTutorialRound(rate) : LoadTutorialRound(rate, nextLesson));
            return true;
        }

        private void RetryStage()
        {
            if (mode == FoldingMode.Results && !IsTutorial)
                QueueRound(activeStage);
        }

        private IEnumerator LoadStageRound(int stage, int rate, bool alreadySealed)
        {
            StopAudio();
            if (!alreadySealed)
                yield return SealStageBox();
            activeStage = stage;
            run = ActiveStage.Build(judgement, rate);
            PrepareStageBox(loadingBox, stage);
            SetMode(FoldingMode.StageLoading);
            yield return loadingBox.WriteInformation();

            yield return loadingBox.WaitForStart();
            yield return null;
            clickTrack = RhythmMusic.Track(run, true);
            yield return null;
            PrepareRoundMusic();
            yield return loadingBox.CutTape();

            frozenTime = -0.1;
            SetMode(FoldingMode.Playing, cover: RhythmScreen.StageLoading);
            yield return loadingBox.Open();
            scenes.ShowOverlay(RhythmScreen.StageLoading, false);
            ApplyVolume(options);
            Schedule(0.12);
            transition = null;
        }

        private IEnumerator SealStageBox(bool applyTape = true)
        {
            entryBox.ResetCover(false);
            scenes.ShowOverlay(RhythmScreen.StageEntry, true);
            yield return entryBox.Seal(applyTape);
        }

        private void PrepareStageBox(RhythmStageBoxView box, int stage)
        {
            FoldingStage data = stages[stage];
            string song = string.IsNullOrWhiteSpace(data.SongName) ? StageTitle(stage) : data.SongName;
            string tip = data.Disruption switch
            {
                FoldingDisruption.Foreman => Words.Get("box.tip.foreman"),
                FoldingDisruption.Blackout => Words.Get("box.tip.blackout"),
                _ => Words.Get("box.tip.stamp", RhythmWords.KeyName(options.Stamp))
            };
            if (!string.IsNullOrWhiteSpace(data.TipKey))
                tip = Words.GetOrDefault(data.TipKey, tip);
            box.Prepare(Words, stage, song, data.Difficulty, factory.PlayerName(Words), tip);
        }

        private IEnumerator LoadTutorialRound(int rate, bool nextLesson)
        {
            StopAudio();
            yield return SealStageBox();

            if (nextLesson)
                lesson = 2;
            tutorialLoading.Prepare(Words.Get("tutorial.name"));
            SetMode(FoldingMode.Loading);
            PrepareTutorialRun(rate);
            yield return tutorialLoading.CutTape();

            frozenTime = -0.1;
            SetMode(FoldingMode.Playing, RhythmScreen.TutorialLoading);
            yield return tutorialLoading.Open();
            scenes.ShowOverlay(RhythmScreen.TutorialLoading, false);
            ApplyVolume(options);
            Schedule(0.12);
            transition = null;
        }

        private IEnumerator RetryTutorialRound(int rate)
        {
            StopAudio();
            yield return FadeToScreen(() =>
            {
                PrepareTutorialRun(rate);
                SetMode(FoldingMode.Playing);
                ApplyVolume(options);
                Schedule(MenuFadeHalfSeconds + 0.12);
            });
        }

        private void PrepareTutorialRun(int rate)
        {
            run = TutorialPractice.Build(judgement, rate, TutorialGoal);
            clickTrack = RhythmMusic.Track(run, true);
            PrepareRoundMusic();
        }

        private IEnumerator FadeToScreen(Action show, IEnumerator afterFade = null)
        {
            yield return AnimateCoverage(0f, 1f, MenuFadeHalfSeconds, menu.SetBlackFade);
            show();
            yield return AnimateCoverage(1f, 0f, MenuFadeHalfSeconds, menu.SetBlackFade);
            menu.SetCurtain(0f, options.ReduceFlash);
            if (afterFade != null)
                yield return afterFade;
            transition = null;
        }

        private static IEnumerator AnimateCoverage(float from, float to, float seconds, Action<float> present)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                present(Mathf.Lerp(from, to, elapsed / seconds));
                yield return null;
            }
            present(to);
        }

        private void PrepareRoundMusic()
        {
            AudioClip recording = IsTutorial ? null : ActiveStage.Recording;
            generatedRoundMusic = recording == null;
            roundMusic = recording != null ? recording : RhythmMusic.Track(run, false);
        }

        private void Schedule(double lead)
        {
            origin = AudioSettings.dspTime + lead;
            previousTime = frozenTime = 0;
            metronome.clip = clickTrack;
            metronome.PlayScheduled(origin);
            if (roundMusic == null) return;
            musicSource.loop = !generatedRoundMusic;
            musicSource.clip = roundMusic;
            ApplyVolume(options);
            musicSource.PlayScheduled(generatedRoundMusic ? origin : origin + run.TimeAt(0));
        }

        private void Pause(double now)
        {
            frozenTime = Math.Max(0, now - origin);
            audioPaused = now >= origin;
            musicWaitingForFirstBeat = audioPaused && roundMusic != null && !generatedRoundMusic
                && frozenTime < run.TimeAt(0);
            if (audioPaused)
            {
                metronome.Pause();
                if (musicWaitingForFirstBeat) musicSource.Stop();
                else musicSource.Pause();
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
                origin = now - frozenTime;
                if (musicWaitingForFirstBeat) musicSource.PlayScheduled(origin + run.TimeAt(0));
                else musicSource.UnPause();
            }
            else Schedule(0.2);
            previousTime = frozenTime;
            SetMode(FoldingMode.Playing);
        }

        private void FinishRound()
        {
            frozenTime = previousTime;
            StopAudio();
            if (!IsTutorial) PlayPaperSound(roundEndSound, 0.65f);
            if (IsTutorial)
            {
                if (!FoldingLesson && Cleared) RhythmProgress.FinishTutorial(true);
                transition = StartCoroutine(FadeToScreen(() => SetMode(FoldingMode.Results)));
                return;
            }

            if (RhythmProgress.Record(activeStage, StageCount, run))
                pendingStageStamp = activeStage;
            transition = StartCoroutine(PresentStageResults());
        }

        private void PreviewStageResults()
        {
            if (transition != null) StopCoroutine(transition);
            transition = null;
            StopAudio();
            menu.SetCurtain(0f, options.ReduceFlash);
            transition = StartCoroutine(PresentStageResults(skipSeal: true));
        }

        private IEnumerator PresentStageResults(bool skipSeal = false)
        {
            if (!skipSeal) yield return SealStageBox();
            PrepareStageBox(resultsBox, activeStage);
            SetMode(FoldingMode.Results);
            yield return resultsBox.WriteInformation();
            yield return resultsBox.ShowReceipt(Words, run, () =>
            {
                PlayPaperSound(stampSound, 0.82f);
                AudioClip gradeSound = RhythmProgress.GradeFor(run) switch
                {
                    "A+" => gradeAPlus,
                    "A" => gradeA,
                    "B+" => gradeBPlus,
                    "B" => gradeB,
                    _ => gradeC
                };
                PlayPaperSound(gradeSound != null ? gradeSound : run.Cleared ? acceptedSound : rejectedSound, 0.62f);
            });
            transition = null;
        }

        private void HandleFoldingInput(InputAction.CallbackContext context)
        {
            if (mode != FoldingMode.Playing || transition != null || tutorialExitOpenedAt.HasValue || !context.performed) return;
            if (!Enum.TryParse(context.action.name, out FoldingAction action)
                || !run.RecordInput(action, SongTime(context.time), options.TimingOffset)) return;

            AudioClip clip = action switch
            {
                FoldingAction.FoldLeft => foldLeftSound,
                FoldingAction.FoldRight => foldRightSound,
                FoldingAction.StampPress => stampSound,
                FoldingAction.SwipeRelease => sendSound,
                _ => null
            };
            PlayPaperSound(clip, 0.92f);
        }

        private void HandleCalibrationInput(InputAction.CallbackContext context)
        {
            if (transition != null) return;
            if (mode == FoldingMode.Settings && settingsTab == RhythmSettingsTab.Timing && settingsBeatSeconds > 0)
            {
                double tap = AudioSettings.dspTime + context.time - Time.realtimeSinceStartupAsDouble - settingsBeatOrigin;
                SampleSettingsTiming(tap);
                return;
            }
            if (mode != FoldingMode.Calibration || tutorialExitOpenedAt.HasValue) return;
            double time = SongTime(context.time);
            int beat = run.NearestBeat(time);
            if (beat < 0 || beat >= CalibrationTaps || calibrationOffsets[beat].HasValue) return;
            calibrationOffsets[beat] = (time - run.TimeAt(beat)) * 1000;
            calibrationCount++;
        }

        private double SongTime(double inputTime) => AudioSettings.dspTime + inputTime - Time.realtimeSinceStartupAsDouble - origin;

        private void ResetSettingsTaps()
        {
            lastSettingsBeat = -1;
            ClearTimingSamples();
        }

        private void ClearTimingSamples()
        {
            settingsTapCount = nextSettingsTap = 0;
            settings.ClearTimingResult();
        }

        private void SampleSettingsTiming(double tap)
        {
            if (tap < 0) return;
            double beat = Math.Round(tap / settingsBeatSeconds);
            double offset = (tap - beat * settingsBeatSeconds) * 1000;
            if (beat < 0 || beat <= lastSettingsBeat || Math.Abs(offset) > 300) return;
            lastSettingsBeat = beat;
            settingsTaps[nextSettingsTap] = offset;
            nextSettingsTap = (nextSettingsTap + 1) % settingsTaps.Length;
            settingsTapCount = Math.Min(settingsTapCount + 1, settingsTaps.Length);
            double[] ordered = settingsTaps[..settingsTapCount];
            Array.Sort(ordered);
            double previousOffset = draft.TimingOffset;
            draft.TimingOffset = (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) * 0.5;
            RefreshSettings();
            if (draft.TimingOffset != previousOffset) PersistSettings();
            double error = Math.Round(offset - draft.TimingOffset, 1);
            settings.ShowTimingResult(error, judgement.Evaluate(error));
        }

        private void Present(double now)
        {
            if (mode == FoldingMode.StageSelect)
            {
                factory.Present();
                return;
            }
            if (mode == FoldingMode.Opening && opening.Present())
            {
                ShowTitle();
            }
            if (mode is FoldingMode.Title or FoldingMode.Settings)
                title.Present(mode);
            if (mode == FoldingMode.Settings)
            {
                if (settingsNotice != null && Time.unscaledTimeAsDouble >= settingsNoticeUntil)
                {
                    SetSettingsNotice(null);
                    RefreshSettings();
                }
                settings.PresentPanel();
            }
            if (mode == FoldingMode.Calibration)
            {
                double time = now - origin;
                int beat = run.NearestBeat(time);
                if (beat < 0) beat = run.CountInNumber(time) - BoxFoldingRun.BeatsPerBox - 1;
                else if (time < run.TimeAt(beat)) beat--;
                calibration.ShowCalibration((beat + BoxFoldingRun.BeatsPerBox) % BoxFoldingRun.BeatsPerBox,
                    time - run.TimeAt(beat),
                    calibrationCount, calibrationReturn == FoldingMode.Settings ? draft.TimingOffset : options.TimingOffset,
                    beat < 0, calibrationReturn == FoldingMode.Settings);
            }
            if (mode is not (FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming or FoldingMode.Results)) return;
            if (mode == FoldingMode.Results && !IsTutorial) return;

            double playhead = mode == FoldingMode.Playing && transition == null ? now - origin : frozenTime;
            view.Present(run, ActiveStage, IsTutorial ? Words.Get("tutorial.name") : StageTitle(activeStage), playhead, false, IsTutorial, mode == FoldingMode.Playing,
                FoldingLesson ? 1 : TutorialGoal);
            switch (mode)
            {
                case FoldingMode.Paused:
                    roundPanel.Present(mode, Words.Get("pause.title"), null, Words.Get("pause.keys"));
                    break;
                case FoldingMode.Resuming:
                    roundPanel.Present(mode, Words.Get("resume.title", Math.Max(1, Math.Ceiling(resumeAt - now))), null, Words.Get("resume.keys"));
                    break;
                case FoldingMode.Results:
                    string detail = Words.Get("lesson.streak", run.DeliveryStreak, FoldingLesson ? 1 : TutorialGoal);
                    if (FoldingLesson && Cleared)
                    {
                        roundPanel.Present(mode, Words.Get("lesson.fold.complete"), detail,
                            Words.Get(replayFromSettings ? "lesson.fold.next.settings" : "lesson.fold.next.stages"));
                    }
                    else
                    {
                        roundPanel.Present(mode, Words.Get(Cleared ? "lesson.complete" : "result.fail"), detail,
                            Words.Get(replayFromSettings ? "result.settingskeys" : "result.keys"));
                    }
                    break;
            }
        }

        private void SetMode(FoldingMode value, RhythmScreen? cover = null)
        {
            mode = value;
            RhythmScreen front = value switch
            {
                FoldingMode.Opening => RhythmScreen.Opening,
                FoldingMode.Title => RhythmScreen.MainMenu,
                FoldingMode.Settings => RhythmScreen.Settings,
                FoldingMode.StageSelect => RhythmScreen.StageSelect,
                FoldingMode.TutorialIntro => RhythmScreen.Tutorial,
                FoldingMode.Calibration => RhythmScreen.Calibration,
                FoldingMode.Loading => RhythmScreen.TutorialLoading,
                FoldingMode.StageLoading => RhythmScreen.StageLoading,
                FoldingMode.Paused or FoldingMode.Resuming => RhythmScreen.Pause,
                FoldingMode.Results => IsTutorial ? RhythmScreen.Pause : RhythmScreen.StageResults,
                _ => RhythmScreen.Gameplay
            };
            RhythmScreen? backdrop = front switch
            {
                RhythmScreen.Settings => RhythmScreen.MainMenu,
                RhythmScreen.Pause => RhythmScreen.Gameplay,
                _ => null
            };
            RhythmScreen? overlay = value switch
            {
                FoldingMode.Opening => RhythmScreen.MainMenu,
                FoldingMode.Title or FoldingMode.Settings => RhythmScreen.Opening,
                _ => cover
            };
            scenes.Show(front, backdrop, overlay);
            opening.Show(value);
            title.Show(value);
            menu.ResetNavigation();
            if (value == FoldingMode.Settings) settings.BeginPresentation();
            view.ShowLiveLesson(value == FoldingMode.Playing && IsTutorial, lesson);
        }

        private void PlayMenuMusic()
        {
            if (menuMusic == null || (musicSource.clip == menuMusic && musicSource.isPlaying)) return;
            musicSource.clip = menuMusic;
            musicSource.loop = true;
            ApplyVolume(options);
            musicSource.Play();
        }

        private void PlayPaperSound(AudioClip sound, float gain)
        {
            if (paperEffects != null && sound != null)
                paperEffects.PlayOneShot(sound, gain);
        }

        private void PlayButtonSound()
        {
            if (buttonEffects != null && selectSound != null && buttonEffects.volume > 0f)
                buttonEffects.PlayOneShot(selectSound, 0.66f);
        }

        private void ApplyVolume(RhythmOptions source)
        {
            metronome.volume = source.Muted(2) ? 0f : source.Effects / 100f * clickVolume;
            bool timingPreview = mode == FoldingMode.Settings && settingsTab == RhythmSettingsTab.Timing;
            bool background = musicSource.clip == menuMusic;
            musicSource.volume = timingPreview || source.Muted(background ? 0 : 1)
                ? 0f : (background ? source.Background : source.Music) / 100f;
            if (paperEffects != null)
                paperEffects.volume = timingPreview || source.Muted(2) ? 0f : source.Effects / 100f;
            if (buttonEffects != null)
                buttonEffects.volume = timingPreview || source.Muted(3) ? 0f : source.Buttons / 100f;
        }

        private void StopAudio()
        {
            if (buttonEffects != null)
                buttonEffects.Stop();
            if (paperEffects != null)
                paperEffects.Stop();
            StopMetronome();
            musicSource.Stop();
            musicSource.clip = null;
            if (clickTrack != null) Destroy(clickTrack);
            if (generatedRoundMusic && roundMusic != null) Destroy(roundMusic);
            generatedRoundMusic = false;
            clickTrack = roundMusic = null;
        }

        private void StopMetronome()
        {
            metronome.Stop();
            metronome.loop = false;
            metronome.clip = null;
            settingsBeatSeconds = 0;
        }
    }
}
