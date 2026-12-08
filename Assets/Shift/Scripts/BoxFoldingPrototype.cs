using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal enum FoldingMode
    {
        Opening, Title, Settings, StageSelect, TutorialBriefing, Calibration, Playing, Paused, Resuming, Results, StageLoading, GameGuide,
        MusicGallery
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
        [SerializeField, Tooltip("음악 감상에서 들려주는 가사가 있는 원곡입니다. 비워 두면 이 스테이지의 곡은 목록에서 열리지 않습니다.")]
        private AudioClip vocalRecording;
        [SerializeField, Tooltip("음악 감상에 적을 원곡 이름입니다. 비워 두면 로딩 상자의 곡 이름을 사용합니다.")]
        private string vocalSongName;
        [SerializeField, Tooltip("음원 시작 기준 초 단위의 상자 입력과 안내 음성을 정의한 채보입니다.")]
        private TextAsset songChart;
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
        public AudioClip VocalRecording => vocalRecording;
        public string VocalSongName => string.IsNullOrEmpty(vocalSongName) ? songName : vocalSongName;
        public StageDifficulty Difficulty => difficulty;
        public string TipKey => tipKey;
        public FoldingDisruption Disruption => disruption;
        public int DisruptionBox => disruptionBox - 1;
        public bool IsConfigured => songChart != null || boxes != null && boxes.Length > 0;

        public BoxFoldingRun Build(JudgementSettings judgement, int rate, bool requiresRelease = false)
        {
            if (songChart != null && recording != null)
            {
                RhythmChart chart = JsonUtility.FromJson<RhythmChart>(songChart.text);
                if (chart?.boxes is { Length: > 0 })
                    return new BoxFoldingRun(chart, recording.length, judgement, rate);
            }
            return new BoxFoldingRun(boxes, judgement, openingBpm, closingBpm, rate, requiresRelease);
        }
    }

    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class BoxFoldingPrototype : MonoBehaviour
    {
        private const int TutorialGoal = 3;
        private const int CalibrationTaps = 8;
        private const float MenuFadeHalfSeconds = 0.15f;
        private const float GameGuideFadeHalfSeconds = 0.25f;
        private const float ExitFadeSeconds = 0.5f;

        [Header("스테이지")]
        [SerializeField, Tooltip("첫 항목은 튜토리얼 연습 데이터이며, 그 뒤에 스테이지 선택에 표시할 정규 스테이지를 배치합니다.")]
        private FoldingStage[] stages;
        [SerializeField, Min(0), Tooltip("스테이지 목록의 맨 뒤에서 연습곡으로 쓰는 항목 수입니다. 연습곡은 스테이지 선택에 카드로 나오지 않고 기록도 남기지 않습니다. 단위는 곡입니다.")]
        private int practiceCount;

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
        [SerializeField, Tooltip("타이틀과 스테이지 선택에서 각각 반복할 배경 음악입니다.")]
        private AudioClip menuRecording, stageSelectRecording;
        [SerializeField, Tooltip("하드 모드의 스테이지 선택 음악입니다. 비워 두면 기본 스테이지 선택 음악을 사용합니다.")]
        private AudioClip hardStageSelectRecording;
        [SerializeField, Tooltip("영수증 도장에 맞춰 시작하는 하위 등급, 클리어, 완벽 결과 음악입니다.")]
        private AudioClip resultLowMusic, resultClearMusic, resultPerfectMusic;
        [SerializeField, Tooltip("커터칼 날이 나오고 들어가는 소리, 절개, 영수증 인쇄, 잠금 해제 효과음입니다.")]
        private AudioClip cutterReadySound, cutterRetractSound, cutterCutSound, receiptPrintSound, stageUnlockSound;
        [SerializeField, Tooltip("설정 판정 탭의 메트로놈 소리입니다.")]
        private AudioClip settingsTick;
        [SerializeField, Tooltip("타이틀 등장 효과음, 타이틀 음성, 스테이지 종료 소리입니다.")]
        private AudioClip openingTitleSound, openingTitleVoice, roundEndSound;
        [SerializeField, Tooltip("결과창에 도장이 찍힐 때 등급에 맞춰 재생합니다.")]
        private AudioClip gradeAPlus, gradeA, gradeBPlus, gradeB, gradeC, gradeF, gradePerfect;
        [SerializeField, Tooltip("채보 안내 음성입니다. STOP, Three, Two, One, Go, 천천히, 빠르게 순서입니다.")]
        private AudioClip[] songCueRecordings;
        [SerializeField, Tooltip("언어별 채보 안내 음성입니다. 천천히와 빠르게를 각각 연결합니다.")]
        private AudioClip englishSlowCue, englishFastCue, japaneseSlowCue, japaneseFastCue, chineseSlowCue, chineseFastCue;
        [SerializeField, Tooltip("작업반장이 읽는 한국어 튜토리얼 대사입니다. 안내 세 줄과 마무리 네 줄 순서입니다.")]
        private AudioClip[] tutorialDialogueRecordings;
        [SerializeField, Tooltip("안내 세 줄과 마무리 네 줄 순서로 넣는 언어별 튜토리얼 음성입니다.")]
        private AudioClip[] englishTutorialDialogueRecordings, japaneseTutorialDialogueRecordings, chineseTutorialDialogueRecordings;
        [SerializeField, Tooltip("완벽·성공·입력 인식 범위를 밀리초로 설정합니다.")]
        private JudgementSettings judgement;
        [SerializeField, Tooltip("좌우 접기와 테이프 누르기·떼기를 정의합니다.")]
        private InputActionAsset foldingControls;

        [SerializeField, Tooltip("공통 이벤트 시스템, 번역표와 화면 전환을 담당합니다.")]
        private RhythmMenuView menu;

        private RhythmScenes scenes;
        private RhythmOpeningView opening;
        private RhythmTitleView title;
        private RhythmLightUnlock lightUnlock;
        private RhythmSettingsView settings;
        private RhythmGameGuide gameGuide;
        private RhythmMusicGallery musicGallery;
        private int galleryStage;
        private RhythmLessonView calibration;
        private RhythmRoundPanelView roundPanel;
        private BoxFoldingView view;
        private RhythmFactoryView factory;
        private JudgementSettings easyJudgement;
        private JudgementSettings StageJudgement => factory != null && !factory.HardMode ? easyJudgement : judgement;
        private RhythmStageBoxView entryBox, loadingBox, resultsBox;
        private bool ready;

        private InputActionMap foldingActions;
        private InputAction calibrationTap;
        private AudioSource metronome;
        private AudioSource settingsMetronome;
        private AudioSource sequenceEffects;
        private float sequenceGain;
        private AudioClip clickTrack, roundMusic, menuMusic, timingLoop, tutorialMusic;
        private RhythmLanguage chartVoiceLanguage;
        private int menuResumeSample, stageSelectResumeSample;
        private float navigationGain = 1f;
        private bool generatedRoundMusic;
        private BoxFoldingRun run;
        private RhythmOptions options, draft;
        private FoldingMode mode;
        private int selectedStage;
        private int pendingStageStamp;
        private int activeStage;
        private const int HiddenUnlockPresses = 10;
        private int hiddenUnlockPresses;
        private bool playerLeftForTutorial;
        private bool isTutorial;
        private double? tutorialExitOpenedAt;
        private int tutorialPreviousDeliveries;
        private double tutorialMusicOrigin;
        private string tutorialDialogue;
        private int rebindSlot = -1;
        private int bindingReadyFrame;
        private RhythmSettingsTab settingsTab;
        private bool settingsFromPause;
        private double settingsBeatOrigin, settingsBeatSeconds;
        [SerializeField, Tooltip("버튼음 전용 출력입니다.")]
        private AudioSource buttonEffects;
        private readonly double[] settingsTaps = new double[CalibrationTaps];
        private int settingsTapCount;
        private int nextSettingsTap;
        private double lastSettingsBeat = -1;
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
        private int TutorialDelivered => tutorialPreviousDeliveries + run.Delivered;
        private bool Cleared => run != null && (IsTutorial ? TutorialDelivered >= TutorialGoal : run.Cleared);
        private FoldingStage TutorialPractice => stages[0];
        private FoldingStage ActiveStage => IsTutorial ? TutorialPractice : stages[activeStage];
        private int PracticeCount => Mathf.Clamp(practiceCount, 0, stages.Length - 2);
        private bool IsPractice => !IsTutorial && activeStage > StageCount;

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
            easyJudgement = judgement.CreateEasy();
            calibrationTap = new InputAction("Calibration space", InputActionType.Button, "<Keyboard>/space");
            metronome = GetComponent<AudioSource>();
            metronome.playOnAwake = false;
            metronome.loop = false;
            settingsMetronome = gameObject.AddComponent<AudioSource>();
            settingsMetronome.playOnAwake = false;
            settingsMetronome.outputAudioMixerGroup = metronome.outputAudioMixerGroup;
            sequenceEffects = gameObject.AddComponent<AudioSource>();
            sequenceEffects.playOnAwake = false;
            if (paperEffects != null) sequenceEffects.outputAudioMixerGroup = paperEffects.outputAudioMixerGroup;
            musicSource.playOnAwake = false;
        }

        private IEnumerator Start()
        {
            RhythmScreen first = RhythmScenes.ScreenAtStart();
            scenes = new RhythmScenes();
            yield return scenes.Load();

            opening = scenes.Find<RhythmOpeningView>(RhythmScreen.Opening);
            title = scenes.Find<RhythmTitleView>(RhythmScreen.MainMenu);
            lightUnlock = scenes.Find<RhythmLightUnlock>(RhythmScreen.MainMenu);
            settings = scenes.Find<RhythmSettingsView>(RhythmScreen.Settings);
            gameGuide = scenes.Find<RhythmGameGuide>(RhythmScreen.GameGuide);
            musicGallery = scenes.Find<RhythmMusicGallery>(RhythmScreen.MusicGallery);
            calibration = scenes.Find<RhythmLessonView>(RhythmScreen.Calibration);
            roundPanel = scenes.Find<RhythmRoundPanelView>(RhythmScreen.Pause);
            view = scenes.Find<BoxFoldingView>(RhythmScreen.Gameplay);
            factory = scenes.Find<RhythmFactoryView>(RhythmScreen.StageSelect);
            entryBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageEntry);
            loadingBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageLoading);
            resultsBox = scenes.Find<RhythmStageBoxView>(RhythmScreen.StageResults);
            factory.BindHiddenUnlock(PressHiddenUnlock);
            if (!view.InitializeDisplay(SkipTutorial) || !factory.Initialize(StageCount, OpenTutorial))
            {
                enabled = false;
                yield break;
            }

            menu.Bind();
            factory.BindMode(ToggleStageMode);
            title.Bind(this);
            lightUnlock.Bind(this);
            opening.Bind(title, () =>
            {
                PlayPaperSound(openingTitleSound, 0.52f);
                PlayPaperSound(openingTitleVoice, 0.78f);
            });
            settings.Bind(this, Words, menu.Events);
            gameGuide.Bind(CloseGameGuide);
            musicGallery.Bind(CloseMusicGallery, track => ToggleGalleryTrack(track + 1));
            calibration.Bind(this, Words);
            roundPanel.Bind(SelectPauseAction);
            entryBox.Bind();
            loadingBox.Bind(cutterExtend: PlayCutterReady, cutterRetract: PlayCutterRetract);
            resultsBox.Bind(RetryStage, PlayCutterReady, PlayCutterRetract);
            view.ShowLiveLesson(false, 0);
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
            settingsFromPause = false;
            selectedStage = 0;
            RhythmProgress.RestoreStageProgress(StageCount);
            factory.ResetPlayer();
            int sampleRate = AudioSettings.outputSampleRate;
            if (sampleRate > 0)
            {
                menuMusic ??= menuRecording != null ? menuRecording : RhythmMusic.Menu(sampleRate);
                timingLoop ??= RhythmMusic.Segment(settingsTick, 0f, RhythmMusic.MenuBeatSeconds, padToEnd: true)
                    ?? RhythmMusic.TimingLoop(sampleRate);
            }
            WebShiftKeys.Start();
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
                case RhythmScreen.GameGuide:
                    draft = options.Copy();
                    PlayMenuMusic();
                    ShowGameGuide();
                    break;
                case RhythmScreen.MusicGallery:
                    draft = options.Copy();
                    PlayMenuMusic();
                    ShowMusicGallery();
                    break;
                case RhythmScreen.Tutorial:
                case RhythmScreen.TutorialLoading:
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
                        run = ActiveStage.Build(StageJudgement, sampleRate);
                        PrepareRoundMusic();
                        Schedule(0.12);
                        SetMode(FoldingMode.Playing);
                        if (first == RhythmScreen.Pause) Pause(AudioSettings.dspTime);
                    }
                    else OpenStages();
                    break;
#if UNITY_EDITOR
                case RhythmScreen.StageResults:
                    if (sampleRate > 0)
                    {
                        activeStage = 1;
                        run = ActiveStage.Build(StageJudgement, sampleRate);
                        PreviewStageResults();
                    }
                    else OpenStages();
                    break;
#endif
                default:
                    SetMode(FoldingMode.Opening);
                    break;
            }
        }

        private void OnDisable()
        {
            if (!ready)
                return;

            CancelTransition();
            returningToStages = false;
            tutorialExitOpenedAt = null;
            rebindSlot = -1;
            if (menu != null) menu.HideTransientUi();
            if (factory != null) factory.ResetPlayer();
            foldingActions.actionTriggered -= HandleFoldingInput;
            foldingActions.Disable();
            WebShiftKeys.Stop();
            calibrationTap.performed -= HandleCalibrationInput;
            calibrationTap.Disable();
            if (metronome != null && musicSource != null) StopAudio();
        }

        private void OnDestroy()
        {
            if (easyJudgement != null) Destroy(easyJudgement);
            foldingActions?.Dispose();
            calibrationTap?.Dispose();
            if (menuMusic != null && menuMusic != menuRecording) Destroy(menuMusic);
            if (tutorialMusic != null) Destroy(tutorialMusic);
            if (timingLoop != null) Destroy(timingLoop);
        }

        private void Update()
        {
            if (!ready)
                return;

            while (WebShiftKeys.TryRead(out Key shift, out bool pressed, out double inputTime))
                HandleBrowserShift(shift, pressed, inputTime);
            if (returningToStages)
                return;

            // 음악 감상에서 곡을 듣는 동안에만 다른 창으로 가도 재생이 이어집니다.
            bool listening = mode == FoldingMode.MusicGallery && galleryStage > 0;
            if (Application.runInBackground != listening)
                Application.runInBackground = listening;

            double now = AudioSettings.dspTime;
            Keyboard keyboard = Keyboard.current;
            if (menu.IsConfirmationOpen)
            {
                if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame))
                    menu.CancelConfirmation();
                else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                    || (mode is FoldingMode.Paused or FoldingMode.Results) && keyboard.spaceKey.wasPressedThisFrame))
                    menu.Confirm();
                return;
            }
#if UNITY_EDITOR
            if (!IsTutorial && keyboard != null && keyboard.rKey.wasPressedThisFrame
                && mode is (FoldingMode.StageLoading or FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming))
            {
                PreviewStageResults();
                return;
            }
#endif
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
            if (transition == null && mode == FoldingMode.MusicGallery && galleryStage > 0 && !musicSource.isPlaying)
                StopGalleryTrack();
            if (mode == FoldingMode.Resuming && now >= resumeAt)
                Resume(now);

            if (transition == null && mode == FoldingMode.Playing)
            {
                int completedBefore = run.Delivered + run.Rejected;
                run.Advance(BoxFoldingRun.JudgementTime(previousTime, options.TimingOffset),
                    IsTutorial ? TutorialGoal - tutorialPreviousDeliveries : int.MaxValue);
                int completed = run.Delivered + run.Rejected;
                if (completed > completedBefore)
                {
                    if (run.ResultAt(completed - 1) == BoxResult.Rejected)
                        PlayPaperSound(rejectedSound, 0.58f);
                    else if (run.DeliveryStreak == 1 || run.DeliveryStreak % 4 == 0)
                        PlayPaperSound(acceptedSound, 0.64f);
                }
                previousTime = now - origin;
                bool allBoxesFinished = previousTime >= run.EndTime && completed == run.TotalBoxes;
                if ((IsTutorial && Cleared || allBoxesFinished) && view.HasFinishedShowing(run, previousTime))
                {
                    if (IsTutorial && !Cleared) StartNextTutorialPractice();
                    else FinishRound();
                }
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
                    if (keyboard.downArrowKey.wasPressedThisFrame) title.MoveSelection(0, -1);
                    else if (keyboard.upArrowKey.wasPressedThisFrame) title.MoveSelection(0, 1);
                    else if (move != 0) title.MoveSelection(move, 0);
                    else if (confirm) title.ActivateSelection();
                    break;
                case FoldingMode.Settings:
                    if (escape) CancelSettings();
                    break;
                case FoldingMode.GameGuide:
                    if (escape || back) CloseGameGuide();
                    break;
                case FoldingMode.MusicGallery:
                    if (escape || back) CloseMusicGallery();
                    break;
                case FoldingMode.StageSelect:
                    if (escape || back) transition = StartCoroutine(LeaveFactory());
                    else if (move != 0) MoveStageFocus(move);
#if UNITY_EDITOR
                    else if (keyboard.cKey.wasPressedThisFrame) UnlockStagesForTesting();
                    else if (keyboard.iKey.wasPressedThisFrame) ResetStageDataForTesting();
                    else if (keyboard.pKey.wasPressedThisFrame) PerfectStagesForTesting();
#endif
                    else if (keyboard.tKey.wasPressedThisFrame) OpenTutorial();
                    else if (space && IsStageUnlocked(selectedStage)) QueueRound(selectedStage);
                    break;
                case FoldingMode.Calibration:
                    if (escape || back) SkipTutorial();
                    break;
                case FoldingMode.Playing:
                    if (escape && IsTutorial) SkipTutorial();
                    else if (escape) Pause(now);
                    else if (enter)
                    {
                        if (IsTutorial) QueueTutorialRound();
                        else QueueRound(activeStage);
                    }
                    break;
                case FoldingMode.Paused:
                    if (back) SelectPauseAction(PauseAction.Stages);
                    else if (escape) SelectPauseAction(PauseAction.Resume);
                    else if (keyboard.downArrowKey.wasPressedThisFrame) roundPanel.MoveSelection(0, 1);
                    else if (keyboard.upArrowKey.wasPressedThisFrame) roundPanel.MoveSelection(0, -1);
                    else if (move != 0) roundPanel.MoveSelection(move, 0);
                    else if (confirm) roundPanel.ConfirmSelection();
                    break;
                case FoldingMode.Resuming:
                    if (back)
                    {
                        SetMode(FoldingMode.Paused);
                        SelectPauseAction(PauseAction.Stages);
                    }
                    else if (escape) SetMode(FoldingMode.Paused);
                    break;
                case FoldingMode.Results:
                    if (escape || back) ReturnToStages();
                    else if (Cleared && keyboard.nKey.wasPressedThisFrame)
                    {
                        int next = activeStage + 1;
                        if (next <= StageCount)
                            transition = StartCoroutine(EnterFactory(next, useArm: false));
                    }
                    else if (confirm) RetryStage();
                    break;
            }
        }

        private int StageCount => stages.Length - 1 - PracticeCount;

        internal bool CanUnlockFromLight => ready && isActiveAndEnabled
            && mode == FoldingMode.Title && transition == null;

        internal bool UnlockFromLight(out bool reduceFlash)
        {
            reduceFlash = true;
            if (!CanUnlockFromLight) return false;
            reduceFlash = options.ReduceFlash;
            RhythmProgress.UnlockEverything(StageCount);
            return true;
        }

        private string StageTitle(int stage) => stage > StageCount
            ? Words.GetOrDefault($"practice.name.{stage - StageCount}", stages[stage].Title)
            : Words.GetOrDefault($"stage.name.{stage}", stages[stage].Title);
        private bool IsStageUnlocked(int stage) => stage >= 1 && stage <= StageCount
            && factory.Progress.IsStageUnlocked(stage);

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
            CancelTransition();
            // 튜토리얼에서 이어진 연습곡은 작업자가 공장을 떠난 상태라 어느 화면에서 돌아와도 기계팔로 다시 데려옵니다.
            bool useArm = playerLeftForTutorial || mode is not (FoldingMode.StageLoading or FoldingMode.Results);
            returningToStages = true;
            transition = StartCoroutine(EnterFactory(useArm: useArm));
        }

        private void CancelTransition()
        {
            if (transition == null) return;
            StopCoroutine(transition);
            transition = null;
            loadingBox.CancelLanding();
            resultsBox.CancelLanding();
            if (navigationGain != 1f) SetNavigationFade(0f);
        }

        private IEnumerator EnterFactory(int nextStage = 0, bool useArm = true)
        {
            int unlockStage = factory.Progress.PendingUnlock(StageCount);
            int stampStage = unlockStage > 0 ? unlockStage - 1 : pendingStageStamp;
            yield return FadeToScreen(() =>
            {
                ShowStages(stampStage);
                if (useArm) factory.PreparePlayerArrival();
                returningToStages = false;
            }, PresentFactoryArrival(useArm, stampStage, unlockStage));
            if (nextStage > 0)
                SelectStage(nextStage, enterOnArrival: true);
        }

        private IEnumerator PresentFactoryArrival(bool useArm, int stampStage, int unlockStage)
        {
            if (useArm)
                yield return factory.TransferPlayer(arriving: true);
            if (stampStage > 0)
            {
                yield return factory.StampClear(stampStage, () => PlayPaperSound(stampSound, 0.82f));
                if (pendingStageStamp == stampStage)
                    pendingStageStamp = 0;
            }
            if (unlockStage > 0)
            {
                factory.Progress.UnlockThrough(unlockStage);
                yield return factory.RevealStage(unlockStage, PlayStageUnlock);
            }
        }

        private void ShowStages(int stampStage = 0)
        {
            StopAudio(keepNavigationMusic: true);
            isTutorial = false;
            playerLeftForTutorial = false;
            hiddenUnlockPresses = 0;
            SetMode(FoldingMode.StageSelect);
            factory.ShowProgress(IsStageUnlocked, stampStage);
            PlayStageSelectMusic();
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

#if UNITY_EDITOR
        private void UnlockStagesForTesting()
        {
            if (IsStageUnlocked(StageCount)) return;

            factory.Progress.UnlockThrough(StageCount);
            RhythmProgress.UnlockHiddenStage(StageCount);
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
            factory.Progress.ClearStageRecords(StageCount);
            pendingStageStamp = 0;
            selectedStage = 0;
            factory.ResetPlayer();
            factory.ShowProgress(IsStageUnlocked);
        }
#endif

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

        private void PressHiddenUnlock()
        {
            if (mode != FoldingMode.StageSelect || transition != null || IsStageUnlocked(StageCount)) return;
            PlayButtonSound();
            if (++hiddenUnlockPresses < HiddenUnlockPresses) return;
            hiddenUnlockPresses = 0;
            transition = StartCoroutine(RevealHiddenStages());
        }

        private IEnumerator RevealHiddenStages()
        {
            for (int stage = RhythmProgress.FirstHiddenStage; stage <= StageCount; stage++)
            {
                if (IsStageUnlocked(stage)) continue;
                RhythmProgress.UnlockHiddenStage(stage);
                yield return factory.RevealStage(stage, PlayStageUnlock);
            }
            factory.ShowProgress(IsStageUnlocked);
            transition = null;
        }

        internal void OpenTutorial()
        {
            if (mode != FoldingMode.StageSelect || transition != null) return;
            transition = StartCoroutine(LeaveFactoryForTutorial());
        }

        private IEnumerator LeaveFactoryForTutorial()
        {
            yield return factory.TransferPlayer(arriving: false);
            yield return PlayTutorial();
        }

        private IEnumerator PlayTutorial()
        {
            yield return FadeToScreen(() =>
            {
                StopAudio();
                isTutorial = true;
                tutorialPreviousDeliveries = 0;
                tutorialDialogue = string.Empty;
                run = TutorialPractice.Build(judgement, AudioSettings.outputSampleRate, requiresRelease: true);
                tutorialMusic ??= RhythmMusic.TutorialLoop(run);
                SetMode(FoldingMode.TutorialBriefing);
                musicSource.clip = tutorialMusic;
                musicSource.loop = true;
                ApplyVolume(options);
                tutorialMusicOrigin = AudioSettings.dspTime + .08d;
                musicSource.PlayScheduled(tutorialMusicOrigin);
            }, IntroduceTutorial());
        }

        internal void SkipTutorial()
        {
            if (transition != null || tutorialExitOpenedAt.HasValue) return;
            if (mode == FoldingMode.Calibration)
            {
                EndCalibration(true);
                return;
            }
            if (!IsTutorial || mode != FoldingMode.Playing) return;
            tutorialExitOpenedAt = AudioSettings.dspTime;
            audioPaused = tutorialExitOpenedAt.Value >= origin;
            if (audioPaused) metronome.Pause();
            else metronome.Stop();
            musicSource.Pause();
            StopEffects();
            menu.ShowConfirmation("lesson.exit.question",
                ConfirmTutorialExit, CancelTutorialExit, "lesson.exit.yes", "lesson.exit.no");
        }

        private void CancelTutorialExit()
        {
            if (!tutorialExitOpenedAt.HasValue) return;
            double delay = AudioSettings.dspTime - tutorialExitOpenedAt.Value;
            tutorialMusicOrigin += delay;
            musicSource.UnPause();
            if (audioPaused)
            {
                origin += delay;
                metronome.UnPause();
            }
            else ScheduleTutorialPractice();
            tutorialExitOpenedAt = null;
        }

        private void ConfirmTutorialExit()
        {
            if (!tutorialExitOpenedAt.HasValue) return;
            if (mode == FoldingMode.Playing)
                frozenTime = tutorialExitOpenedAt.Value - origin;
            tutorialExitOpenedAt = null;
            StopAudio();
            LeaveTutorial();
        }

        internal void OpenSettings()
        {
            if (mode != FoldingMode.Title || transition != null) return;
            transition = StartCoroutine(FadeToScreen(ShowSettings));
        }

        private void SelectPauseAction(PauseAction action)
        {
            if (mode != FoldingMode.Paused || transition != null || returningToStages || menu.IsConfirmationOpen) return;
            roundPanel.Select(action);
            PlayButtonSound();
            if (action == PauseAction.Resume)
            {
                resumeAt = AudioSettings.dspTime + 3;
                SetMode(FoldingMode.Resuming);
                return;
            }

            if (action == PauseAction.Settings)
            {
                ApplyPauseAction(action);
                return;
            }

            string question = action switch
            {
                PauseAction.Restart => "pause.confirm.restart",
                PauseAction.Stages => "pause.confirm.stages",
                PauseAction.Title => "pause.confirm.title",
                _ => null
            };
            if (question != null)
            {
                roundPanel.HidePauseMenu();
                menu.ShowConfirmation(question, () =>
                {
                    PlayButtonSound();
                    ApplyPauseAction(action);
                });
            }
        }

        private void ApplyPauseAction(PauseAction action)
        {
            switch (action)
            {
                case PauseAction.Settings:
                    settingsFromPause = true;
                    ShowSettings();
                    break;
                case PauseAction.Restart:
                    if (IsTutorial) QueueTutorialRound();
                    else QueueRound(activeStage);
                    break;
                case PauseAction.Stages:
                    ReturnToStages();
                    break;
                case PauseAction.Title:
                    transition = StartCoroutine(FadeToScreen(ShowTitle));
                    break;
            }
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
                StopSettingsMetronome();
                ResetSettingsTaps();
            }
            else if (settingsBeatSeconds > 0)
                StopSettingsMetronome();
            if (!settingsFromPause) PlayMenuMusic();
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
            settingsMetronome.loop = true;
            settingsMetronome.clip = timingLoop;
            settingsMetronome.PlayScheduled(settingsBeatOrigin);
        }

        internal void OpenGameGuide()
        {
            if (mode != FoldingMode.Settings || settingsTab != RhythmSettingsTab.Other || transition != null) return;
            PlayButtonSound();
            transition = StartCoroutine(FadeToScreen(ShowGameGuide, halfSeconds: GameGuideFadeHalfSeconds));
        }

        private void ShowGameGuide()
        {
            SetMode(FoldingMode.GameGuide);
            gameGuide.Open(Words, draft);
        }

        private void CloseGameGuide()
        {
            if (mode != FoldingMode.GameGuide || transition != null) return;
            gameGuide.StopEntrySlide();
            PlayButtonSound();
            transition = StartCoroutine(FadeToScreen(() =>
            {
                settingsTab = RhythmSettingsTab.Other;
                SetMode(FoldingMode.Settings);
                ShowSettingsTab();
            }, halfSeconds: GameGuideFadeHalfSeconds));
        }

        internal void OpenMusicGallery()
        {
            if (mode != FoldingMode.Settings || settingsTab != RhythmSettingsTab.Other || settingsFromPause
                || transition != null) return;
            PlayButtonSound();
            transition = StartCoroutine(FadeToScreen(ShowMusicGallery, halfSeconds: GameGuideFadeHalfSeconds));
        }

        private void ShowMusicGallery()
        {
            SetMode(FoldingMode.MusicGallery);
            galleryStage = 0;
            var titles = new string[StageCount];
            var unlocked = new bool[StageCount];
            for (int stage = 1; stage <= StageCount; stage++)
            {
                titles[stage - 1] = GalleryTitle(stage);
                unlocked[stage - 1] = IsGalleryTrackUnlocked(stage);
            }
            musicGallery.Open(Words, titles, unlocked);
        }

        private string GalleryTitle(int stage)
        {
            string song = stages[stage].VocalSongName;
            return Words.GetOrDefault($"gallery.track.{stage}", string.IsNullOrEmpty(song) ? StageTitle(stage) : song);
        }

        private bool IsGalleryTrackUnlocked(int stage) => stages[stage].VocalRecording != null
            && (RhythmProgress.ForMode(false).Cleared(stage) || RhythmProgress.ForMode(true).Cleared(stage));

        private void ToggleGalleryTrack(int stage)
        {
            if (mode != FoldingMode.MusicGallery || transition != null || stage < 1 || stage > StageCount
                || !IsGalleryTrackUnlocked(stage)) return;
            PlayButtonSound();
            if (galleryStage == stage)
            {
                StopGalleryTrack();
                return;
            }
            galleryStage = stage;
            PlayMusic(stages[stage].VocalRecording, loop: false);
            musicGallery.ShowPlaying(stage - 1);
        }

        private void StopGalleryTrack()
        {
            galleryStage = 0;
            PlayMenuMusic();
            musicGallery.ShowPlaying(-1);
        }

        private void CloseMusicGallery()
        {
            if (mode != FoldingMode.MusicGallery || transition != null) return;
            musicGallery.StopEntrySlide();
            PlayButtonSound();
            transition = StartCoroutine(FadeToScreen(() =>
            {
                galleryStage = 0;
                settingsTab = RhythmSettingsTab.Other;
                SetMode(FoldingMode.Settings);
                ShowSettingsTab();
            }, halfSeconds: GameGuideFadeHalfSeconds));
        }

        private void LeaveTutorial() => transition = StartCoroutine(EnterFactory());

        internal void ChangeVolume(int channel, int value)
        {
            if (mode != FoldingMode.Settings) return;
            switch (channel)
            {
                case 0: draft.Master = value; break;
                case 1: draft.Background = value; break;
                case 2: draft.Music = value; break;
                case 3: draft.Effects = value; break;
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
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                EndRebind(null);
                return;
            }

            foreach (var key in keyboard.allKeys)
            {
                if (!key.wasPressedThisFrame || WebShiftKeys.UsesBrowserEvents(key.keyCode)) continue;
                ApplyRebind(key.keyCode);
                break;
            }
        }

        private bool ApplyRebind(Key pressed)
        {
            if (!draft.TryBind(rebindSlot, pressed))
            {
                SetSettingsNotice("settings.invalidkey");
                RefreshSettings();
                return false;
            }
            PersistSettings(applyBindingsAndLanguage: true);
            EndRebind("settings.keyset");
            return true;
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
            if (mode != FoldingMode.Settings || settingsFromPause) return;
            if (rebindSlot >= 0) EndRebind(null);
            StartCalibration();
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
            else view.ApplyOptions(Words, options);
        }

        internal void CancelSettings()
        {
            if (mode != FoldingMode.Settings || transition != null) return;
            if (rebindSlot >= 0) EndRebind(null);
            if (settingsFromPause)
            {
                settingsFromPause = false;
                StopSettingsMetronome();
                SetMode(FoldingMode.Paused);
                ApplyVolume(options);
                return;
            }
            transition = StartCoroutine(FadeToScreen(() =>
            {
                ApplyLanguage(options.Language);
                ShowTitle();
                ApplyVolume(options);
            }));
        }

        private void ApplyOptions()
        {
            ApplyLanguage(options.Language);
            view.ApplyOptions(Words, options);
            foldingActions.Disable();
            Bind(nameof(FoldingAction.FoldLeft), options.Left, options.AlternateLeft);
            Bind(nameof(FoldingAction.FoldRight), options.Right, options.AlternateRight);
            Bind(nameof(FoldingAction.StampPress), options.Stamp, options.AlternateStamp);
            Bind(nameof(FoldingAction.SwipeRelease), options.Stamp, options.AlternateStamp);
            foldingActions.Enable();
            ApplyVolume(options);
        }

        private void ApplyLanguage(RhythmLanguage language)
        {
            Font font = menu.ApplyLanguage(language, scenes);
            settings.ApplyLanguage(menu);
            roundPanel.ApplyLanguage(language);
            factory.ApplyLanguage(Words, font);
        }

        private void Bind(string action, Key primary, Key alternate)
        {
            InputAction binding = foldingActions.FindAction(action, true);
            binding.ApplyBindingOverride(0, KeyPath(primary));
            binding.ApplyBindingOverride(1, KeyPath(alternate));
        }

        private static string KeyPath(Key key) => key == Key.None || WebShiftKeys.UsesBrowserEvents(key) ? "" :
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

        private void StartCalibration()
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                SetSettingsNotice("audio.unavailable");
                RefreshSettings();
                return;
            }

            StopAudio(keepNavigationMusic: true);
            Array.Clear(calibrationOffsets, 0, calibrationOffsets.Length);
            calibrationCount = 0;
            run = new BoxFoldingRun(new BoxPattern[2], judgement, 100, 100, rate);
            clickTrack = RhythmMusic.Track(run, true);
            calibration.BeginCalibration(standalone: true);
            SetMode(FoldingMode.Calibration);
            ApplyVolume(draft);
            Schedule(0.2);
        }

        private void EndCalibration(bool cancelled)
        {
            StopAudio(keepNavigationMusic: true);
            bool measured = !cancelled && calibrationCount >= 4;
            double offset = 0;
            if (measured)
            {
                var samples = Array.FindAll(calibrationOffsets, value => value.HasValue);
                Array.Sort(samples);
                offset = (samples[(samples.Length - 1) / 2].Value + samples[samples.Length / 2].Value) / 2;
            }
            if (measured)
            {
                draft.TimingOffset = offset;
                PersistSettings();
            }
            SetSettingsNotice(cancelled ? null : measured ? "cal.saved" : "cal.needtaps");
            SetMode(FoldingMode.Settings);
            ShowSettingsTab();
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

        private bool QueueTutorialRound()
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
            transition = StartCoroutine(PlayTutorial());
            return true;
        }

        private void RetryStage()
        {
            if (mode != FoldingMode.Results || IsTutorial || transition != null || menu.IsConfirmationOpen)
                return;
            menu.ShowConfirmation("result.confirm.retry", ConfirmRetryStage);
        }

        private void ConfirmRetryStage()
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                Debug.LogError(Words.Get("audio.unavailable"), this);
                return;
            }
            transition = StartCoroutine(RetryFromResults(rate));
        }

        private IEnumerator RetryFromResults(int rate)
        {
            yield return resultsBox.PlayResultRetry(PlayCutterCut);
            sequenceEffects.Stop();
            yield return LoadStageRound(activeStage, rate, alreadySealed: true, tapeAlreadyCut: true);
        }

        private IEnumerator LoadStageRound(int stage, int rate, bool alreadySealed, bool tapeAlreadyCut = false)
        {
            StopAudio(keepNavigationMusic: true);
            if (!tapeAlreadyCut) PlayStageSelectMusic();
            if (!alreadySealed)
                yield return SealStageBox();
            activeStage = stage;
            run = ActiveStage.Build(StageJudgement, rate);
            PrepareStageBox(loadingBox, stage);
            SetMode(FoldingMode.StageLoading);
            if (tapeAlreadyCut)
            {
                loadingBox.ShowAlreadyCut();
            }
            else
            {
                yield return loadingBox.WriteInformation();
                yield return loadingBox.WaitForStart();
            }
            yield return null;
            PrepareRoundMusic();
            if (!tapeAlreadyCut)
            {
                yield return loadingBox.CutTape(cutStarted: PlayCutterCut,
                    cutProgress: SetNavigationFade);
                StopMusic();
                SetNavigationFade(0f);
            }
            sequenceEffects.Stop();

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
            bool practice = stage > StageCount;
            box.Prepare(Words, stage, song, data.Difficulty, factory.PlayerName(Words), tip,
                practice ? null : factory.Progress.LastGrade(stage),
                practice ? Words.Get("practice.label", stage - StageCount) : null);
        }

        private IEnumerator IntroduceTutorial()
        {
            yield return new WaitForSecondsRealtime(0.65f);
            yield return ReadTutorialDialogue("intro", 0, 3);
            tutorialDialogue = null;
            clickTrack = RhythmMusic.Track(run, true);
            ScheduleTutorialPractice();
            SetMode(FoldingMode.Playing);
        }

        private IEnumerator ReadTutorialDialogue(string group, int firstRecording, int count)
        {
            AudioClip[] recordings = Words.Language switch
            {
                RhythmLanguage.English => englishTutorialDialogueRecordings,
                RhythmLanguage.Japanese => japaneseTutorialDialogueRecordings,
                RhythmLanguage.Chinese => chineseTutorialDialogueRecordings,
                _ => tutorialDialogueRecordings
            };
            for (int line = 1; line <= count; line++)
            {
                tutorialDialogue = Words.Get($"tutorial.bird.{group}.{line}");
                int index = firstRecording + line - 1;
                AudioClip voice = recordings != null && index < recordings.Length ? recordings[index] : null;
                PlayPaperSound(voice, .92f);
                yield return new WaitForSecondsRealtime(voice == null ? 1.8f : Mathf.Max(1.8f, voice.length + .16f));
            }
        }

        private void StartNextTutorialPractice()
        {
            tutorialPreviousDeliveries = TutorialDelivered;
            run = TutorialPractice.Build(judgement, run.SampleRate, requiresRelease: true);
            ScheduleTutorialPractice();
        }

        private void ScheduleTutorialPractice()
        {
            double bar = run.TimeAt(0);
            double now = AudioSettings.dspTime;
            origin = tutorialMusicOrigin + Math.Ceiling((now + .08d - tutorialMusicOrigin) / bar) * bar;
            previousTime = frozenTime = now - origin;
            metronome.clip = clickTrack;
            metronome.PlayScheduled(origin);
        }

        private IEnumerator FinishTutorial()
        {
            StopMetronome();
            SetMode(FoldingMode.TutorialBriefing);
            RhythmProgress.FinishTutorial(true);
            yield return ReadTutorialDialogue("outro", 3, 4);
            int rate = AudioSettings.outputSampleRate;
            if (PracticeCount == 0 || rate <= 0)
            {
                LeaveTutorial();
                yield break;
            }
            // 튜토리얼 마무리 대사에 이어 연습곡을 한 번 플레이합니다. 연습곡은 기록을 남기지 않습니다.
            isTutorial = false;
            playerLeftForTutorial = true;
            tutorialDialogue = null;
            yield return LoadStageRound(StageCount + 1, rate, alreadySealed: false);
        }

        private void ToggleStageMode()
        {
            if (mode != FoldingMode.StageSelect || transition != null) return;
            PlayButtonSound();
            bool hard = !factory.HardMode;
            int unlockStage = RhythmProgress.ForMode(hard).PendingUnlock(StageCount);
            int stampStage = unlockStage > 0 ? unlockStage - 1 : 0;
            transition = StartCoroutine(FadeToScreen(() =>
            {
                factory.SetHardMode(hard);
                pendingStageStamp = 0;
                if (selectedStage > 0 && !IsStageUnlocked(selectedStage))
                {
                    selectedStage = 0;
                    factory.ResetPlayer();
                }
                factory.ShowProgress(IsStageUnlocked, stampStage);
                StopMusic();
                stageSelectResumeSample = 0;
                PlayStageSelectMusic();
            }, PresentFactoryArrival(false, stampStage, unlockStage), halfSeconds: .5f, fadeMusic: true));
        }

        private IEnumerator FadeToScreen(Action show, IEnumerator afterFade = null, float halfSeconds = MenuFadeHalfSeconds,
            bool fadeMusic = false)
        {
            void Present(float coverage)
            {
                menu.SetBlackFade(coverage);
                if (fadeMusic) SetNavigationFade(coverage);
            }
            yield return AnimateCoverage(0f, 1f, halfSeconds, Present);
            show();
            yield return AnimateCoverage(1f, 0f, halfSeconds, Present);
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
            clickTrack = run.UsesSongChart ? BuildChartVoiceTrack() : RhythmMusic.Track(run, true);
            roundMusic = recording != null ? recording : RhythmMusic.Track(run, false);
        }

        private AudioClip BuildChartVoiceTrack()
        {
            chartVoiceLanguage = options.Language;
            var (slow, fast) = chartVoiceLanguage switch
            {
                RhythmLanguage.English => (englishSlowCue, englishFastCue),
                RhythmLanguage.Japanese => (japaneseSlowCue, japaneseFastCue),
                RhythmLanguage.Chinese => (chineseSlowCue, chineseFastCue),
                _ => ((AudioClip)null, (AudioClip)null)
            };
            return RhythmMusic.ChartVoiceTrack(run, songCueRecordings, slow, fast);
        }

        private double MusicStartDelay => generatedRoundMusic || run.UsesSongChart ? 0d : run.TimeAt(0);

        private void Schedule(double lead)
        {
            origin = AudioSettings.dspTime + lead;
            previousTime = frozenTime = 0;
            metronome.clip = clickTrack;
            if (clickTrack != null) metronome.PlayScheduled(origin);
            if (roundMusic == null) return;
            StopMusic();
            musicSource.loop = !generatedRoundMusic && !run.UsesSongChart;
            musicSource.clip = roundMusic;
            ApplyVolume(options);
            musicSource.PlayScheduled(origin + MusicStartDelay);
        }

        private void Pause(double now)
        {
            StopEffects();
            StopSettingsMetronome();
            roundPanel.Select(PauseAction.Resume);
            frozenTime = Math.Max(0, now - origin);
            audioPaused = now >= origin;
            musicWaitingForFirstBeat = audioPaused && roundMusic != null && frozenTime < MusicStartDelay;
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
            bool replaceChartVoice = run.UsesSongChart && chartVoiceLanguage != options.Language;
            if (replaceChartVoice)
            {
                metronome.Stop();
                metronome.clip = null;
                if (clickTrack != null) Destroy(clickTrack);
                clickTrack = BuildChartVoiceTrack();
            }

            if (audioPaused)
            {
                if (replaceChartVoice)
                {
                    int sample = run.SampleForTime(frozenTime);
                    if (clickTrack != null && sample < clickTrack.samples)
                    {
                        metronome.clip = clickTrack;
                        metronome.timeSamples = sample;
                        metronome.Play();
                    }
                }
                else metronome.UnPause();
                origin = now - frozenTime;
                if (musicWaitingForFirstBeat) musicSource.PlayScheduled(origin + MusicStartDelay);
                else musicSource.UnPause();
            }
            else Schedule(0.2);
            previousTime = frozenTime;
            SetMode(FoldingMode.Playing);
        }

        private void FinishRound()
        {
            frozenTime = previousTime;
            if (IsTutorial)
            {
                transition = StartCoroutine(FinishTutorial());
                return;
            }

            StopAudio();
            PlayPaperSound(roundEndSound, 0.65f);
            if (!IsPractice && factory.Progress.Record(activeStage, StageCount, run))
                pendingStageStamp = activeStage;
            transition = StartCoroutine(PresentStageResults());
        }

#if UNITY_EDITOR
        private void PreviewStageResults()
        {
            CancelTransition();
            StopAudio();
            menu.SetCurtain(0f, options.ReduceFlash);
            transition = StartCoroutine(PresentStageResults());
        }
#endif

        private IEnumerator PresentStageResults()
        {
            PrepareStageBox(resultsBox, activeStage);
            resultsBox.ResetCover(false);
            SetMode(FoldingMode.Results);
            yield return resultsBox.Seal();
            yield return resultsBox.WriteInformation();
            string earned = RhythmProgress.GradeFor(run);
            yield return resultsBox.ShowReceipt(Words, run, () =>
            {
                PlayPaperSound(stampSound, 0.82f);
                AudioClip gradeSound = earned switch
                {
                    "Perfect" => gradePerfect,
                    "S" => acceptedSound,
                    "A+" => gradeAPlus,
                    "A" => gradeA,
                    "B+" => gradeBPlus,
                    "B" => gradeB,
                    "F" => gradeF,
                    _ => gradeC
                };
                PlayPaperSound(gradeSound != null ? gradeSound : run.Cleared ? acceptedSound : rejectedSound, 0.62f);
                PlayMusic(earned switch
                {
                    "Perfect" => resultPerfectMusic,
                    "F" or "C" => resultLowMusic,
                    _ => resultClearMusic
                }, loop: false);
            }, PlayReceiptPrint, sequenceEffects.Stop);
            transition = null;
        }

        private void HandleFoldingInput(InputAction.CallbackContext context)
        {
            if (!context.performed || !Enum.TryParse(context.action.name, out FoldingAction action)) return;
            RecordFoldingInput(action, context.time);
        }

        private void HandleBrowserShift(Key key, bool pressed, double inputTime)
        {
            if (WebShiftKeys.Diagnostics)
                WebShiftKeys.Trace(key == Key.None ? "Unity: focus reset" :
                    $"Unity: {key} {(pressed ? "down" : "up")} / {mode}");

            if (key == Key.None)
            {
                if (WebShiftKeys.UsesBrowserEvents(options.Stamp) || WebShiftKeys.UsesBrowserEvents(options.AlternateStamp))
                    run?.ReleaseStamp(mode == FoldingMode.Playing ? SongTime(inputTime) : frozenTime);
                return;
            }
            if (returningToStages || menu.IsConfirmationOpen) return;

            if (mode == FoldingMode.Settings && rebindSlot >= 0)
            {
                if (pressed && transition == null && Time.frameCount >= bindingReadyFrame)
                {
                    bool applied = ApplyRebind(key);
                    if (WebShiftKeys.Diagnostics)
                        WebShiftKeys.Trace(applied ? "Rebind: saved" : "Rebind: rejected (duplicate or unavailable key)");
                }
                return;
            }

            FoldingAction action = FoldingAction.Rest;
            if (key == options.Stamp || key == options.AlternateStamp)
                action = pressed ? FoldingAction.StampPress : FoldingAction.SwipeRelease;
            else if (pressed && (key == options.Left || key == options.AlternateLeft))
                action = FoldingAction.FoldLeft;
            else if (pressed && (key == options.Right || key == options.AlternateRight))
                action = FoldingAction.FoldRight;

            if (action == FoldingAction.Rest)
            {
                if (pressed && WebShiftKeys.Diagnostics)
                    WebShiftKeys.Trace($"Bindings: no action for {key}. Right fold: {options.Right} / {options.AlternateRight}");
                return;
            }

            bool recorded = RecordFoldingInput(action, inputTime);
            if (WebShiftKeys.Diagnostics)
                WebShiftKeys.Trace(recorded ? $"Play: {action} recorded" : $"Play: {action} ignored (game state or beat)");
        }

        private bool RecordFoldingInput(FoldingAction action, double inputTime)
        {
            if (mode != FoldingMode.Playing || transition != null || tutorialExitOpenedAt.HasValue || IsTutorial && Cleared)
            {
                if (action == FoldingAction.SwipeRelease) run?.ReleaseStamp(frozenTime);
                return false;
            }
            double songTime = SongTime(inputTime);
            if (!run.RecordInput(action, songTime, options.TimingOffset)) return false;

            AudioClip clip = action switch
            {
                FoldingAction.FoldLeft => foldLeftSound,
                FoldingAction.FoldRight => foldRightSound,
                FoldingAction.StampPress => stampSound,
                FoldingAction.SwipeRelease => sendSound,
                _ => null
            };
            PlayPaperSound(clip, 0.92f);
            return true;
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
            double error = Math.Round(offset - draft.TimingOffset, 6);
            settings.ShowTimingResult(error, StageJudgement.Evaluate(error));
        }

        private void Present(double now)
        {
            if (mode == FoldingMode.StageSelect)
            {
                factory.ShowProvisionalNotice(selectedStage >= RhythmProgress.FirstHiddenStage);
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
                    calibrationCount, draft.TimingOffset, beat < 0, standalone: true);
            }
            if (mode is not (FoldingMode.Playing or FoldingMode.Paused or FoldingMode.Resuming or FoldingMode.TutorialBriefing)) return;

            double playhead = mode == FoldingMode.Playing && transition == null ? now - origin : frozenTime;
            float resumeLead = mode == FoldingMode.Resuming ? Mathf.Clamp01((float)((resumeAt - now) / 3d)) : 0f;
            int visibleBoxes = mode == FoldingMode.TutorialBriefing ? 0 :
                IsTutorial && Cleared ? run.Delivered + run.Rejected : run.TotalBoxes;
            view.Present(run, ActiveStage, IsTutorial ? Words.Get("tutorial.name") : StageTitle(activeStage), playhead, false, IsTutorial, mode == FoldingMode.Playing,
                TutorialGoal, resumeLead, visibleBoxes, IsTutorial ? TutorialDelivered : 0, IsTutorial ? tutorialDialogue : null);
            switch (mode)
            {
                case FoldingMode.Paused:
                    if (!menu.IsConfirmationOpen) roundPanel.PresentPause();
                    break;
                case FoldingMode.Resuming:
                    roundPanel.PresentCountdown(Math.Clamp((int)Math.Ceiling(resumeAt - now), 1, 3));
                    break;
            }
        }

        private void SetMode(FoldingMode value, RhythmScreen? cover = null)
        {
            bool returningFromGuide = mode is FoldingMode.GameGuide or FoldingMode.MusicGallery;
            mode = value;
            RhythmScreen front = value switch
            {
                FoldingMode.Opening => RhythmScreen.Opening,
                FoldingMode.Title => RhythmScreen.MainMenu,
                FoldingMode.Settings => RhythmScreen.Settings,
                FoldingMode.GameGuide => RhythmScreen.GameGuide,
                FoldingMode.MusicGallery => RhythmScreen.MusicGallery,
                FoldingMode.StageSelect => RhythmScreen.StageSelect,
                FoldingMode.Calibration => RhythmScreen.Calibration,
                FoldingMode.StageLoading => RhythmScreen.StageLoading,
                FoldingMode.Paused or FoldingMode.Resuming => RhythmScreen.Pause,
                FoldingMode.Results => RhythmScreen.StageResults,
                _ => RhythmScreen.Gameplay
            };
            RhythmScreen? backdrop = front switch
            {
                RhythmScreen.Settings when settingsFromPause => RhythmScreen.Gameplay,
                RhythmScreen.Settings => RhythmScreen.MainMenu,
                RhythmScreen.Pause => RhythmScreen.Gameplay,
                _ => null
            };
            RhythmScreen? overlay = value switch
            {
                FoldingMode.Opening => RhythmScreen.MainMenu,
                FoldingMode.Settings when settingsFromPause => null,
                FoldingMode.Title or FoldingMode.Settings => RhythmScreen.Opening,
                _ => cover
            };
            scenes.Show(front, backdrop, overlay);
            opening.Show(value);
            title.Show(value);
            if (value != FoldingMode.Title) lightUnlock.ResetClicks();
            menu.ResetNavigation();
            if (value == FoldingMode.Settings) settings.BeginPresentation(settingsFromPause, returningFromGuide);
        }

        private void PlayMenuMusic() => PlayMusic(menuMusic, loop: true, menuResumeSample);

        private void PlayStageSelectMusic()
        {
            var music = factory.HardMode && hardStageSelectRecording != null ? hardStageSelectRecording : stageSelectRecording;
            PlayMusic(music, loop: true, stageSelectResumeSample);
        }

        private void PlayMusic(AudioClip clip, bool loop, int resumeSample = 0)
        {
            if (clip == null || (musicSource.clip == clip && musicSource.isPlaying)) return;
            StopMusic();
            musicSource.clip = clip;
            musicSource.loop = loop;
            ApplyVolume(options);
            if (resumeSample > 0) musicSource.timeSamples = resumeSample % clip.samples;
            musicSource.Play();
        }

        private void PlayCutterReady() => PlaySequenceSound(cutterReadySound, .74f);
        private void PlayCutterRetract() => PlaySequenceSound(cutterRetractSound, .74f);
        private void PlayCutterCut() => PlaySequenceSound(cutterCutSound, .78f);
        private void PlayReceiptPrint() => PlaySequenceSound(receiptPrintSound, .8f);
        private void PlayStageUnlock() => PlayPaperSound(stageUnlockSound, .85f);

        private void PlaySequenceSound(AudioClip sound, float gain)
        {
            sequenceEffects.Stop();
            if (sound == null || paperEffects == null || paperEffects.volume <= 0f) return;
            sequenceEffects.clip = sound;
            sequenceGain = gain;
            sequenceEffects.volume = paperEffects.volume * sequenceGain;
            sequenceEffects.Play();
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
            float effectsGain = source.MixVolume(3, source.Effects);
            metronome.volume = effectsGain * clickVolume;
            settingsMetronome.volume = Mathf.Clamp01(metronome.volume * 1.5f);
            bool timingPreview = mode == FoldingMode.Calibration || mode == FoldingMode.Settings && settingsTab == RhythmSettingsTab.Timing;
            ApplyMusicVolume(source, timingPreview);
            if (paperEffects != null)
                paperEffects.volume = timingPreview ? 0f : effectsGain;
            if (buttonEffects != null)
                buttonEffects.volume = timingPreview ? 0f : effectsGain;
            if (sequenceEffects != null)
                sequenceEffects.volume = timingPreview ? 0f : effectsGain * sequenceGain;
        }

        private void SetNavigationFade(float progress)
        {
            navigationGain = Mathf.SmoothStep(1f, 0f, progress);
            ApplyMusicVolume(options, false);
        }

        private void ApplyMusicVolume(RhythmOptions source, bool timingPreview)
        {
            bool background = IsNavigationMusic;
            float gain = background ? navigationGain * (timingPreview ? .15f : 1f) : 1f;
            musicSource.volume = source.MixVolume(background ? 1 : 2, background ? source.Background : source.Music) * gain;
        }

        private bool IsNavigationMusic => musicSource.clip != null &&
            (musicSource.clip == menuMusic || musicSource.clip == stageSelectRecording || musicSource.clip == hardStageSelectRecording);

        private void StopMusic()
        {
            if (musicSource.isPlaying && IsNavigationMusic)
            {
                if (musicSource.clip == menuMusic) menuResumeSample = musicSource.timeSamples;
                else stageSelectResumeSample = musicSource.timeSamples;
            }
            musicSource.Stop();
            musicSource.clip = null;
        }

        private void StopAudio(bool keepNavigationMusic = false)
        {
            StopEffects();
            StopMetronome();
            if (!keepNavigationMusic || !IsNavigationMusic) StopMusic();
            if (clickTrack != null) Destroy(clickTrack);
            if (generatedRoundMusic && roundMusic != null) Destroy(roundMusic);
            generatedRoundMusic = false;
            clickTrack = roundMusic = null;
        }

        private void StopEffects()
        {
            buttonEffects?.Stop();
            paperEffects?.Stop();
            sequenceEffects.Stop();
        }

        private void StopMetronome()
        {
            metronome.Stop();
            metronome.loop = false;
            metronome.clip = null;
            StopSettingsMetronome();
        }

        private void StopSettingsMetronome()
        {
            settingsMetronome.Stop();
            settingsMetronome.loop = false;
            settingsMetronome.clip = null;
            settingsBeatSeconds = 0;
        }
    }
}
