using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class BoxFoldingView : MonoBehaviour
    {
        [Header("입체 작업장")]
        [SerializeField, Tooltip("상자와 컨베이어의 3D 오브젝트를 갱신하는 씬 컴포넌트입니다.")]
        private FoldingLineVisual line;

        [SerializeField, Tooltip("납품 작업표, 박자 표시등과 판정 도장을 연결합니다.")]
        private WorkOrderHud workOrder;

        [Header("점수판과 안내")]
        [SerializeField, Tooltip("현재 상자의 BPM을 표시하는 숫자 텍스트입니다.")]
        private Text tempo;

        [SerializeField, Tooltip("스테이지, 준비 박자와 현재 상자 번호를 표시합니다.")]
        private Text status;

        [SerializeField, Tooltip("실전 또는 튜토리얼에 맞는 단축키를 표시합니다.")]
        private Text controlsHint;

        [SerializeField, Tooltip("납품한 상자의 개수를 표시합니다.")]
        private Text deliveredCount;

        [SerializeField, Tooltip("반려된 상자의 개수를 표시합니다.")]
        private Text rejectedCount;

        [SerializeField, Tooltip("박자에 맞춰 흘러오는 노트를 그리는 레인입니다.")]
        private RhythmNoteLane noteLane;

        [Header("튜토리얼과 방해 연출")]
        [SerializeField, Tooltip("연습 중에만 사용하는 안내입니다.")]
        private GameObject liveLesson;
        [SerializeField] private Text liveLessonTitle;
        [SerializeField] private Button liveSkip;
        [SerializeField, Tooltip("연속 납품 안내에서 상자 개수 문구를 둘러싸는 타원입니다.")]
        private RectTransform deliveryHighlight;
        [SerializeField, Min(0f), Tooltip("글자 양옆과 타원 사이의 여백입니다. 단위는 UI 좌표입니다.")]
        private float deliveryHighlightPadding = 11f;

        [SerializeField, Tooltip("작업 준비와 상자별 판정을 표시하는 반장 말풍선입니다.")]
        private GameObject foremanBubble;
        [SerializeField, Tooltip("반장이 작업 결과를 말하는 말풍선 문구와 캐릭터입니다.")]
        private Text foremanLine;
        [SerializeField] private RawImage foremanArt;
        [SerializeField] private Texture foremanBad, foremanGreat, foremanPerfect;
        [SerializeField, Min(0f), Tooltip("상자 하나가 끝났을 때 판정 표정을 보여 주는 시간입니다. 단위는 초입니다.")]
        private float foremanReactionSeconds = 0.5f;
        private Texture foremanIdle;
        private Quaternion bubbleRotation;
        private BoxFoldingRun foremanRun;
        private int previousForemanResult;
        private string previousForemanLine;
        private double foremanSpokeAt;
        private double foremanReactedAt;

        [SerializeField, Tooltip("정전에서 작업장만 어둡게 가리는 레이어입니다. 박자 카드와 점수판은 위에 표시됩니다.")]
        private GameObject blackout;

        [Header("박자 카드와 강조 색")]
        [SerializeField, Tooltip("아래쪽 입력 카드 네 개입니다. 배열 순서가 1박부터 4박까지의 표시 순서입니다.")]
        private BeatCard[] beatCards;

        [SerializeField, Tooltip("현재 입력할 박자 카드의 강조 색입니다.")]
        private Color activeBeatColor = new Color32(255, 199, 103, 255);

        [SerializeField, Tooltip("성공 판정과 납품 결과에 쓰는 색입니다.")]
        private Color successColor = new Color32(124, 222, 186, 255);

        [SerializeField, Tooltip("실패 판정과 반려 결과에 쓰는 색입니다.")]
        private Color failureColor = new Color32(244, 141, 129, 255);

        private Image blackoutShade;
        private float blackoutOpacity;
        private RhythmWords words;
        private RhythmOptions options;
        private string stageControlsHint, tutorialControlsHint;
        private int displayedTempo = -1, displayedDelivered = -1, displayedRejected = -1;

        internal bool InitializeDisplay(Action skipTutorial)
        {
            if (line == null || tempo == null || status == null || controlsHint == null || deliveredCount == null
                || rejectedCount == null || liveLesson == null || liveLessonTitle == null || liveSkip == null
                || foremanBubble == null || foremanLine == null || foremanArt == null || blackout == null || beatCards == null
                || beatCards.Length != BoxFoldingRun.BeatsPerBox || !Array.TrueForAll(beatCards, card => card != null && card.IsBound))
            {
                Debug.LogError("Gameplay 씬의 작업장, 점수판, 튜토리얼 안내와 박자 카드 연결을 확인해 주세요.", this);
                return false;
            }

            foreach (BeatCard card in beatCards)
                card.CaptureStyle();

            bubbleRotation = foremanBubble.transform.localRotation;
            foremanIdle = foremanArt.texture;
            liveSkip.onClick.AddListener(() => skipTutorial());
            blackoutShade = blackout.GetComponent<Image>();
            if (blackoutShade != null)
                blackoutOpacity = blackoutShade.color.a;
            return GetComponent<Canvas>() != null && line.InitializeDisplay();
        }

        internal void ApplyOptions(RhythmWords language, RhythmOptions profile)
        {
            words = language;
            options = profile;
            stageControlsHint = words.Get("game.hint");
            tutorialControlsHint = words.Get("game.hint.lesson");
            workOrder?.ApplyLanguage(words);
            foreach (BeatCard card in beatCards)
                card.InvalidateLabels();
            if (blackoutShade != null)
            {
                Color shade = blackoutShade.color;
                shade.a = profile.ReduceFlash ? blackoutOpacity * 0.65f : blackoutOpacity;
                blackoutShade.color = shade;
            }
        }

        internal void Present(BoxFoldingRun run, FoldingStage stage, string stageName, double time,
            bool preview, bool tutorial, bool playing, int tutorialGoal, float resumeLead,
            int boxLimit, int tutorialDelivered, string dialogue)
        {
            const int beatsPerBox = BoxFoldingRun.BeatsPerBox;
            double inputTime = BoxFoldingRun.JudgementTime(time, options.TimingOffset);
            int beat = preview ? -1 : run.NearestBeat(inputTime);
            int box = Mathf.Clamp(beat / beatsPerBox, 0, run.TotalBoxes - 1);
            int step = run.IsActionNear(beat, inputTime) ? beat % beatsPerBox : -1;
            float travel = preview || run.UsesSongChart ? 0 : run.BoxProgress(box, inputTime);
            bool hasCue = run.TryCueAt(time, out ChartCueKind cue);
            bool disruption = playing && (run.UsesSongChart ? hasCue && cue == ChartCueKind.Stop
                : box == stage.DisruptionBox && travel >= 0.12f && travel <= 0.88f);
            bool powerOut = disruption && stage.Disruption == FoldingDisruption.Blackout;
            int countIn = beat < 0 && !preview && !run.UsesSongChart ? run.CountInNumber(inputTime) : 0;
            PresentForeman(run, time, beat, countIn, preview,
                !run.UsesSongChart && disruption && stage.Disruption == FoldingDisruption.Foreman, hasCue ? cue : null, dialogue);
            SetVisible(blackout, powerOut);

            int bpm = run.TempoAt(box);
            if (displayedTempo != bpm)
            {
                displayedTempo = bpm;
                tempo.text = $"{bpm} BPM";
            }
            controlsHint.text = tutorial ? tutorialControlsHint : stageControlsHint;
            if (displayedDelivered != run.Delivered)
            {
                displayedDelivered = run.Delivered;
                deliveredCount.text = displayedDelivered.ToString();
            }
            if (displayedRejected != run.Rejected)
            {
                displayedRejected = run.Rejected;
                rejectedCount.text = displayedRejected.ToString();
            }
            status.text = workOrder != null ? stageName : powerOut ? words.Get("game.blackout") : preview ? stageName
                : run.UsesSongChart && beat < 0 ? words.Get("chart.listen")
                : beat < 0 ? words.Get("game.countin", countIn)
                : words.Get("game.box", stageName, box + 1, run.TotalBoxes);

            line.Present(run, boxLimit, preview ? 0d : time, options.TimingOffset / 1000d);
            if (workOrder != null)
                workOrder.Present(run, box, step, time, inputTime, tutorial, tutorialGoal, tutorialDelivered, options);
            if (noteLane != null)
                noteLane.Present(run, time, inputTime, preview, resumeLead, boxLimit);
            bool pulse = !options.ReduceFlash && step >= 0 && inputTime >= run.TimeAt(beat) && inputTime - run.TimeAt(beat) < 0.11;
            for (int index = 0; index < beatCards.Length; index++)
            {
                bool active = index == step;
                beatCards[index].Present(run.BeatAt(box, index), active, active && pulse,
                    activeBeatColor, successColor, failureColor, words, options);
            }
        }

        private void PresentForeman(BoxFoldingRun run, double time, int beat, int countIn, bool preview, bool warning,
            ChartCueKind? cue, string dialogue)
        {
            SetVisible(foremanBubble, true);
            int completed = run.Delivered + run.Rejected;
            BoxResult result = completed > 0 ? run.ResultAt(completed - 1) : BoxResult.Pending;
            if (foremanRun != run)
            {
                foremanRun = run;
                previousForemanResult = 0;
                foremanReactedAt = double.NegativeInfinity;
                previousForemanLine = null;
            }
            if (completed != previousForemanResult)
            {
                previousForemanResult = completed;
                foremanReactedAt = !preview && completed > 0 ? time : double.NegativeInfinity;
            }

            string message = dialogue ?? (warning ? words.Get("game.foremanline")
                : preview ? words.Get("hud.ready")
                : cue.HasValue ? CueMessage(cue.Value)
                : run.UsesSongChart && beat < 0 ? words.Get("chart.listen")
                : beat < 0 ? words.Get("game.countin", countIn)
                : BoxVerdict(result));
            if (message != previousForemanLine)
            {
                previousForemanLine = message;
                foremanSpokeAt = time;
                foremanLine.text = message;
            }
            Texture expression = !preview && time - foremanReactedAt < foremanReactionSeconds
                ? result switch
                {
                    BoxResult.Rejected => foremanBad,
                    BoxResult.Delivered => foremanGreat,
                    BoxResult.Perfect => foremanPerfect,
                    _ => null
                } ?? foremanIdle
                : foremanIdle;
            if (foremanArt.texture != expression)
                foremanArt.texture = expression;

            float age = Mathf.Max(0f, (float)(time - foremanSpokeAt));
            bool reacting = warning || cue.HasValue || (!preview && beat >= 0 && completed > 0);
            float shake = reacting && age < 0.32f ? Mathf.Sin(age * 36f) * (1f - age / 0.32f) : 0f;
            Quaternion rotation = shake == 0f ? bubbleRotation
                : bubbleRotation * Quaternion.Euler(0f, 0f, shake * (options.ReduceFlash ? 2f : 6f));
            if (foremanBubble.transform.localRotation != rotation)
                foremanBubble.transform.localRotation = rotation;
        }

        private string CueMessage(ChartCueKind cue) => cue switch
        {
            ChartCueKind.Stop => words.Get("chart.stop"),
            ChartCueKind.Three => "3",
            ChartCueKind.Two => "2",
            ChartCueKind.One => "1",
            ChartCueKind.Go => words.Get("chart.go"),
            ChartCueKind.Slow => words.Get("chart.slow"),
            ChartCueKind.Fast => words.Get("chart.fast"),
            _ => ""
        };

        private static string BoxVerdict(BoxResult result) => result switch
        {
            BoxResult.Rejected => "Bad",
            BoxResult.Delivered => "Great",
            BoxResult.Perfect => "Perfect",
            _ => ""
        };

        internal bool HasFinishedShowing(BoxFoldingRun run, double time) =>
            line.HasDeparted(run, run.Delivered + run.Rejected - 1, time, options.TimingOffset / 1000d);

        internal void ShowLiveLesson(bool visible, int step)
        {
            SetVisible(liveLesson, visible);
            if (!visible) return;

            liveLessonTitle.text = words.Get($"lesson.{step}.title");
            if (deliveryHighlight != null)
                SetVisible(deliveryHighlight.gameObject, step == 2 && LayoutDeliveryHighlight());
        }

        private bool LayoutDeliveryHighlight()
        {
            string title = liveLessonTitle.text;
            string phrase = words.Get("lesson.streak.highlight");
            int start = title.IndexOf(phrase, StringComparison.Ordinal);
            if (phrase.Length == 0 || start < 0) return false;

            RectTransform label = liveLessonTitle.rectTransform;
            TextGenerator generator = liveLessonTitle.cachedTextGenerator;
            int end = start + phrase.Length - 1;
            if (!generator.Populate(title, liveLessonTitle.GetGenerationSettings(label.rect.size))
                || end >= generator.characters.Count) return false;

            UICharInfo first = generator.characters[start];
            UICharInfo last = generator.characters[end];
            float unitsPerPixel = 1f / liveLessonTitle.pixelsPerUnit;
            float left = first.cursorPos.x * unitsPerPixel;
            float right = (last.cursorPos.x + last.charWidth) * unitsPerPixel;
            if (right <= left) return false;

            float centerX = (left + right) * 0.5f;
            float localX = deliveryHighlight.parent.InverseTransformPoint(label.TransformPoint(Vector3.right * centerX)).x;
            Vector3 position = deliveryHighlight.localPosition;
            position.x = localX;
            deliveryHighlight.localPosition = position;
            deliveryHighlight.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, right - left + 2f * deliveryHighlightPadding);
            return true;
        }

        private static void SetVisible(GameObject element, bool visible)
        {
            if (element.activeSelf != visible)
                element.SetActive(visible);
        }

        [Serializable]
        private sealed class BeatCard
        {
            [SerializeField, Tooltip("박자가 울릴 때 잠깐 밝아지는 카드 배경입니다.")]
            private Image background;

            [SerializeField, Tooltip("현재 박자를 표시하는 카드 상단의 강조선입니다.")]
            private Image accent;

            [SerializeField, Tooltip("이 박에서 누를 키 또는 REST를 표시합니다.")]
            private Text action;

            [SerializeField, Tooltip("입력 판정과 목표 박자 대비 오차를 밀리초로 표시합니다.")]
            private Text judgement;

            private Color backgroundTint;
            private Color accentTint;
            private Color judgementTint;
            private (FoldingAction Action, bool Resolved, TimingJudgement Judgement, double OffsetMs)? displayedBeat;

            public bool IsBound => background != null && accent != null && action != null && judgement != null;

            public void CaptureStyle()
            {
                backgroundTint = background.color;
                accentTint = accent.color;
                judgementTint = judgement.color;
            }

            public void InvalidateLabels() => displayedBeat = null;

            public void Present(FoldingBeat beat, bool active, bool pulse, Color highlight, Color success,
                Color failure, RhythmWords words, RhythmOptions options)
            {
                background.color = pulse ? Color.Lerp(backgroundTint, highlight, 0.25f) : backgroundTint;
                accent.color = active ? highlight : accentTint;
                var state = (beat.Action, beat.Resolved, beat.Judgement, beat.OffsetMs);
                if (displayedBeat.HasValue && displayedBeat.Value == state)
                    return;
                displayedBeat = state;
                action.text = beat.Action switch
                {
                    FoldingAction.FoldLeft => RhythmWords.KeyName(options.Left),
                    FoldingAction.FoldRight => RhythmWords.KeyName(options.Right),
                    FoldingAction.StampPress or FoldingAction.SwipeRelease => RhythmWords.KeyName(options.Stamp),
                    _ => words.Get("beat.rest")
                };

                if (!beat.Resolved)
                {
                    judgement.text = words.Get(beat.Action switch
                    {
                        FoldingAction.FoldLeft => "beat.foldleft",
                        FoldingAction.FoldRight => "beat.foldright",
                        FoldingAction.StampPress => "beat.stamp",
                        FoldingAction.SwipeRelease => "beat.swipe",
                        _ => "beat.wait"
                    });
                    judgement.color = judgementTint;
                    return;
                }

                judgement.color = beat.Passed ? success : failure;
                judgement.text = beat.HasInput ? $"{words.Get(JudgementKey(beat.Judgement))}   {beat.OffsetMs:+0;-0;0} ms"
                    : words.Get("judge.miss");
            }

            private static string JudgementKey(TimingJudgement result) => result switch
            {
                TimingJudgement.Perfect => "judge.perfect",
                TimingJudgement.Early => "judge.early",
                TimingJudgement.Late => "judge.late",
                TimingJudgement.TooEarly => "judge.tooearly",
                TimingJudgement.TooLate => "judge.toolate",
                _ => "judge.miss"
            };
        }
    }
}
