using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shift
{
    internal enum FoldingMode
    {
        StageSelect,
        Calibration,
        Playing,
        Paused,
        Resuming,
        Results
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
        [SerializeField, Tooltip("스테이지 선택 화면에 표시할 이름입니다.")]
        private string title;

        [SerializeField, Min(1), Tooltip("준비 박자와 첫 상자의 분당 박자 수입니다.")]
        private int openingBpm = 100;

        [SerializeField, Min(1), Tooltip("마지막 상자의 분당 박자 수입니다. 시작 BPM과 다르면 상자가 바뀔 때마다 조금씩 변합니다.")]
        private int closingBpm = 100;

        [SerializeField, Tooltip("등장 순서대로 상자 종류를 넣습니다. 첫 번째 스테이지는 튜토리얼입니다.")]
        private BoxPattern[] boxes;

        [SerializeField, Tooltip("이 스테이지에서 한 번 일어나는 방해 연출입니다.")]
        private FoldingDisruption disruption;

        [SerializeField, Min(1), Tooltip("방해 연출을 시작할 상자 번호입니다. 첫 번째 상자는 1입니다.")]
        private int disruptionBox = 3;

        public string Title => title;
        public FoldingDisruption Disruption => disruption;
        public int DisruptionBox => disruptionBox - 1;
        public bool IsConfigured => boxes != null && boxes.Length > 0;

        public BoxFoldingRun Build(JudgementSettings judgement, int sampleRate)
            => new BoxFoldingRun(boxes, judgement, openingBpm, closingBpm, sampleRate);
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class BoxFoldingPrototype : MonoBehaviour
    {
        private const string TimingOffsetKey = "Shift.Prototype.TimingOffsetMs";
        private const string TutorialKey = "Shift.Prototype.TutorialComplete";
        private const int TutorialGoal = 3;
        private const int CalibrationTaps = 8;

        [Header("스테이지")]
        [SerializeField, Tooltip("0번은 연속 3회 납품을 연습하는 튜토리얼입니다. 나머지는 선택 화면에 순서대로 나옵니다.")]
        private FoldingStage[] stages;

        [SerializeField, Range(0f, 1f), Tooltip("메트로놈 소리 크기입니다. 0은 무음, 1은 최대 볼륨입니다.")]
        private float clickVolume = 0.55f;

        [Header("판정, 입력과 화면 연결")]
        [SerializeField, Tooltip("완벽·성공·입력 인식 범위를 밀리초로 설정하는 에셋입니다.")]
        private JudgementSettings judgement;

        [SerializeField, Tooltip("왼쪽 Shift, 오른쪽 Shift, Space 누르기와 떼기를 정의하는 입력 액션입니다.")]
        private InputActionAsset foldingControls;

        [SerializeField, Tooltip("점수판, 박자 카드, 메뉴와 방해 연출을 갱신하는 화면 컴포넌트입니다.")]
        private BoxFoldingView view;

        private InputActionMap foldingActions;
        private AudioSource metronome;
        private AudioClip clickTrack;
        private BoxFoldingRun run;
        private FoldingMode mode;
        private int selectedStage;
        private int timingOffsetMs;
        private double audioOrigin;
        private double previousTime;
        private double frozenTime;
        private double resumeAt;
        private bool audioPaused;
        private string calibrationMessage = "";
        private readonly double?[] calibrationOffsets = new double?[CalibrationTaps];

        private FoldingStage Stage => stages[selectedStage];
        private bool IsTutorial => selectedStage == 0;
        private bool Cleared => IsTutorial ? run.DeliveryStreak >= TutorialGoal : run.Cleared;

        private void Awake()
        {
            InputActionMap map = foldingControls != null ? foldingControls.FindActionMap("Folding") : null;
            if (judgement == null || map == null || view == null || stages == null || stages.Length == 0
                || !Array.TrueForAll(stages, stage => stage != null && stage.IsConfigured))
            {
                Debug.LogError("판정 설정, 입력 맵, 화면과 각 스테이지의 상자 배열을 확인해 주세요.", this);
                enabled = false;
                return;
            }

            if (!view.InitializeDisplay())
            {
                enabled = false;
                return;
            }

            foldingActions = map.Clone();
            metronome = GetComponent<AudioSource>();
            metronome.playOnAwake = false;
            metronome.loop = false;
        }

        private void OnEnable()
        {
            if (foldingActions == null)
                return;

            timingOffsetMs = PlayerPrefs.GetInt(TimingOffsetKey, 0);
            selectedStage = PlayerPrefs.GetInt(TutorialKey, 0) != 0 && stages.Length > 1 ? 1 : 0;
            SelectStage(selectedStage);
            foldingActions.actionTriggered += HandleFoldingInput;
            foldingActions.Enable();
        }

        private void OnDisable()
        {
            if (foldingActions == null)
                return;

            foldingActions.actionTriggered -= HandleFoldingInput;
            foldingActions.Disable();
            StopMetronome();
        }

        private void OnDestroy() => foldingActions?.Dispose();

        private void Update()
        {
            double now = AudioSettings.dspTime;
            HandleMenuKeys(Keyboard.current, now);

            if (mode == FoldingMode.Resuming && now >= resumeAt)
                Resume(now);

            if (mode == FoldingMode.Playing)
            {
                // Leave one input update for events queued late in the previous frame.
                run.Advance(previousTime - timingOffsetMs / 1000d);
                previousTime = now - audioOrigin;
                if ((IsTutorial && Cleared)
                    || (previousTime >= run.EndTime && run.Delivered + run.Rejected == run.TotalBoxes))
                    FinishRound();
            }
            else if (mode == FoldingMode.Calibration && now - audioOrigin >= run.EndTime)
            {
                FinishCalibration();
            }

            Present(now);
        }

        private void HandleMenuKeys(Keyboard keyboard, double now)
        {
            if (keyboard == null)
                return;

            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            bool escape = keyboard.escapeKey.wasPressedThisFrame;
            bool back = keyboard.backspaceKey.wasPressedThisFrame;
            switch (mode)
            {
                case FoldingMode.StageSelect:
                    if (keyboard.leftArrowKey.wasPressedThisFrame)
                        SelectStage(selectedStage - 1);
                    else if (keyboard.rightArrowKey.wasPressedThisFrame)
                        SelectStage(selectedStage + 1);
                    else if (keyboard.cKey.wasPressedThisFrame)
                        StartCalibration();
                    else if (keyboard.deleteKey.wasPressedThisFrame)
                        SaveTimingOffset(0, "Timing offset reset.");
                    else if (enter)
                        StartRound();
                    break;
                case FoldingMode.Playing:
                    if (escape)
                        Pause(now);
                    else if (enter)
                        StartRound();
                    break;
                case FoldingMode.Paused:
                    if (back)
                        SelectStage(selectedStage);
                    else if (escape || enter)
                    {
                        resumeAt = now + 3;
                        mode = FoldingMode.Resuming;
                    }
                    break;
                case FoldingMode.Resuming:
                    if (back)
                        SelectStage(selectedStage);
                    else if (escape)
                        mode = FoldingMode.Paused;
                    break;
                case FoldingMode.Results:
                    if (back || escape)
                        SelectStage(selectedStage);
                    else if (Cleared && selectedStage + 1 < stages.Length && keyboard.nKey.wasPressedThisFrame)
                    {
                        SelectStage(selectedStage + 1);
                        StartRound();
                    }
                    else if (enter)
                        StartRound();
                    break;
                case FoldingMode.Calibration:
                    if (back || escape)
                        SelectStage(selectedStage);
                    break;
            }
        }

        private void SelectStage(int index)
        {
            StopMetronome();
            selectedStage = (index + stages.Length) % stages.Length;
            run = Stage.Build(judgement, 48000);
            mode = FoldingMode.StageSelect;
        }

        private void StartRound()
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                calibrationMessage = "Enable Unity audio and try again.";
                return;
            }

            run = Stage.Build(judgement, rate);
            StartMetronome(FoldingMode.Playing);
        }

        private void StartCalibration()
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0)
            {
                calibrationMessage = "Enable Unity audio and try again.";
                return;
            }

            Array.Clear(calibrationOffsets, 0, calibrationOffsets.Length);
            run = new BoxFoldingRun(new BoxPattern[CalibrationTaps / BoxFoldingRun.BeatsPerBox],
                judgement, 100, 100, rate);
            StartMetronome(FoldingMode.Calibration);
        }

        private void StartMetronome(FoldingMode nextMode)
        {
            StopMetronome();
            clickTrack = MakeClickTrack(run);
            metronome.clip = clickTrack;
            metronome.volume = clickVolume;
            audioOrigin = AudioSettings.dspTime + 0.2;
            previousTime = frozenTime = 0;
            metronome.PlayScheduled(audioOrigin);
            mode = nextMode;
        }

        private void Pause(double now)
        {
            frozenTime = Math.Max(0, now - audioOrigin);
            audioPaused = now >= audioOrigin;
            if (audioPaused)
                metronome.Pause();
            else
                metronome.Stop();

            mode = FoldingMode.Paused;
        }

        private void Resume(double now)
        {
            if (audioPaused)
            {
                metronome.UnPause();
                audioOrigin = now - frozenTime;
            }
            else
            {
                audioOrigin = now + 0.2;
                metronome.PlayScheduled(audioOrigin);
            }
            previousTime = frozenTime;
            mode = FoldingMode.Playing;
        }

        private void FinishRound()
        {
            frozenTime = previousTime;
            StopMetronome();
            mode = FoldingMode.Results;
            if (IsTutorial && Cleared)
            {
                PlayerPrefs.SetInt(TutorialKey, 1);
                PlayerPrefs.Save();
            }
            else if (!IsTutorial && run.PerfectRun)
            {
                PlayerPrefs.SetInt(StampKey(), 1);
                PlayerPrefs.Save();
            }
        }

        private void FinishCalibration()
        {
            var offsets = Array.FindAll(calibrationOffsets, offset => offset.HasValue);
            if (offsets.Length >= CalibrationTaps / 2)
            {
                Array.Sort(offsets);
                double median = (offsets[(offsets.Length - 1) / 2].Value + offsets[offsets.Length / 2].Value) / 2;
                SaveTimingOffset((int)Math.Round(median), "Timing calibration saved.");
            }
            else
            {
                calibrationMessage = "Tap at least 4 clicks to save an offset.";
            }

            SelectStage(selectedStage);
        }

        private void SaveTimingOffset(int offset, string message)
        {
            timingOffsetMs = offset;
            calibrationMessage = message;
            PlayerPrefs.SetInt(TimingOffsetKey, offset);
            PlayerPrefs.Save();
        }

        private void HandleFoldingInput(InputAction.CallbackContext context)
        {
            if (!context.performed || (mode != FoldingMode.Playing && mode != FoldingMode.Calibration))
                return;

            double eventTime = AudioSettings.dspTime + (context.time - Time.realtimeSinceStartupAsDouble) - audioOrigin;
            if (!Enum.TryParse(context.action.name, out FoldingAction action))
                return;

            if (mode == FoldingMode.Playing)
            {
                run.RecordInput(action, eventTime, timingOffsetMs);
                return;
            }

            int beat = run.NearestBeat(eventTime);
            if (action == FoldingAction.TapePress && beat >= 0 && beat < calibrationOffsets.Length)
                calibrationOffsets[beat] ??= (eventTime - run.TimeAt(beat)) * 1000;
        }

        private void Present(double now)
        {
            double time = mode is FoldingMode.Playing or FoldingMode.Calibration ? now - audioOrigin : frozenTime;
            bool preview = mode is FoldingMode.StageSelect or FoldingMode.Calibration;
            view.Present(run, Stage, time, preview, IsTutorial, mode == FoldingMode.Playing);
            switch (mode)
            {
                case FoldingMode.StageSelect:
                    string stamp = !IsTutorial && PlayerPrefs.GetInt(StampKey(), 0) != 0 ? "   |   PERFECT STAMP" : "";
                    view.ShowPanel(Stage.Title + stamp,
                        $"{selectedStage + 1} / {stages.Length}    |    Offset {timingOffsetMs:+0;-0;0} ms\n{calibrationMessage}",
                        "Left / Right   Choose     Enter   Start\nC   Calibrate timing     Delete   Reset offset");
                    break;
                case FoldingMode.Calibration:
                    int tapped = Array.FindAll(calibrationOffsets, offset => offset.HasValue).Length;
                    int beat = run.NearestBeat(time);
                    string cue = beat < 0 ? $"Count-in {run.CountInNumber(time)} / 4" : $"Click {Math.Min(beat + 1, CalibrationTaps)} / {CalibrationTaps}";
                    view.ShowPanel("Timing calibration", $"{cue}    |    {tapped} taps received",
                        "Tap Space on each click after the count-in.\nBackspace   Cancel");
                    break;
                case FoldingMode.Paused:
                    view.ShowPanel("Paused", "The line and the beat are paused.", "Enter / Esc   Resume     Backspace   Stage select");
                    break;
                case FoldingMode.Resuming:
                    view.ShowPanel($"Resuming in {Math.Max(1, Math.Ceiling(resumeAt - now)):0}",
                        "Get ready for the next beat.", "Esc   Pause");
                    break;
                case FoldingMode.Results:
                    string detail = IsTutorial
                        ? $"Delivery streak {run.DeliveryStreak} / {TutorialGoal}"
                        : $"{run.Delivered} / {run.TotalBoxes} delivered   |   {run.DeliveryPercent:0.#}%\n{ResultMessage()}";
                    string next = Cleared && selectedStage + 1 < stages.Length ? "     N   Next stage" : "";
                    view.ShowPanel(Cleared ? "Stage cleared" : "Try again", detail, $"Enter   Retry{next}\nBackspace   Stage select");
                    break;
                default:
                    view.HidePanel();
                    break;
            }
        }

        private string ResultMessage()
        {
            if (run.PerfectRun) return "Perfect stamp awarded.";
            if (run.Delivered == run.TotalBoxes) return "You've got this down!";
            if ((long)run.Delivered * 10 >= (long)run.TotalBoxes * 9) return "Nice work!";
            return run.Cleared ? "Good enough." : "The foreman rejected this shift.";
        }

        private string StampKey() => $"Shift.Prototype.Perfect.{selectedStage}";

        private static AudioClip MakeClickTrack(BoxFoldingRun chart)
        {
            float[] samples = new float[chart.EndSample];
            for (int beat = -BoxFoldingRun.BeatsPerBox; beat < chart.TotalBeats; beat++)
            {
                int start = chart.SampleAt(beat);
                int length = Mathf.Min(chart.SampleAt(beat + 1) - start, Mathf.RoundToInt(chart.SampleRate * 0.055f));
                float frequency = beat % BoxFoldingRun.BeatsPerBox == 0 ? 1175f : 784f;
                for (int sample = 0; sample < length; sample++)
                {
                    float time = (float)sample / chart.SampleRate;
                    float envelope = Mathf.Min(1f, time * 1000f) * Mathf.Exp(-85f * time);
                    samples[start + sample] = 0.65f * envelope * Mathf.Sin(2f * Mathf.PI * frequency * time);
                }
            }

            var clip = AudioClip.Create("Folding metronome", samples.Length, 1, chart.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void StopMetronome()
        {
            metronome.Stop();
            metronome.clip = null;
            if (clickTrack == null)
                return;

            Destroy(clickTrack);
            clickTrack = null;
        }
    }
}
