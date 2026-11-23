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

        [SerializeField, Tooltip("납품 작업표, 박자 레일과 판정 도장을 연결합니다.")]
        private WorkOrderHud workOrder;

        [Header("점수판과 안내")]
        [SerializeField, Tooltip("현재 상자의 BPM을 표시하는 숫자 텍스트입니다.")]
        private Text tempo;

        [SerializeField, Tooltip("스테이지, 준비 박자와 현재 상자 번호를 표시합니다.")]
        private Text status;

        [SerializeField, Tooltip("연습 중에는 연속 납품 수, 스테이지에서는 현재 상자의 날개 구성을 표시합니다.")]
        private Text patternLabel;

        [SerializeField, Tooltip("실전 또는 튜토리얼에 맞는 단축키를 표시합니다.")]
        private Text controlsHint;

        [SerializeField, Tooltip("납품한 상자의 개수를 표시합니다.")]
        private Text deliveredCount;

        [SerializeField, Tooltip("반려된 상자의 개수를 표시합니다.")]
        private Text rejectedCount;

        [SerializeField, Tooltip("직전에 끝난 상자의 납품 결과를 표시합니다.")]
        private Text lastBoxResult;

        [Header("튜토리얼과 방해 연출")]
        [SerializeField, Tooltip("연습 중에만 사용하는 안내입니다.")]
        private GameObject liveLesson;
        [SerializeField] private Text liveLessonTitle;
        [SerializeField] private Button liveSkip;
        [SerializeField, Tooltip("연속 납품 안내에서 상자 개수 문구를 둘러싸는 타원입니다.")]
        private RectTransform deliveryHighlight;
        [SerializeField, Min(0f), Tooltip("글자 양옆과 타원 사이의 여백입니다. 단위는 UI 좌표입니다.")]
        private float deliveryHighlightPadding = 11f;

        [SerializeField, Tooltip("상자 진행 중 화면 일부를 가리는 작업반장 말풍선입니다.")]
        private GameObject foremanBubble;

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

        internal bool InitializeDisplay(Action skipTutorial)
        {
            if (line == null || tempo == null || status == null || patternLabel == null || controlsHint == null || deliveredCount == null
                || rejectedCount == null || lastBoxResult == null || liveLesson == null || liveLessonTitle == null || liveSkip == null
                || foremanBubble == null || blackout == null || beatCards == null
                || beatCards.Length != BoxFoldingRun.BeatsPerBox || !Array.TrueForAll(beatCards, card => card != null && card.IsBound))
            {
                Debug.LogError("Gameplay 씬의 작업장, 점수판, 튜토리얼 안내와 박자 카드 연결을 확인해 주세요.", this);
                return false;
            }

            foreach (BeatCard card in beatCards)
                card.CaptureStyle();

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
            if (blackoutShade != null)
            {
                Color shade = blackoutShade.color;
                shade.a = profile.ReduceFlash ? blackoutOpacity * 0.65f : blackoutOpacity;
                blackoutShade.color = shade;
            }
        }

        internal void Present(BoxFoldingRun run, FoldingStage stage, string stageName, double time,
            bool preview, bool tutorial, bool playing, int tutorialGoal)
        {
            const int beatsPerBox = BoxFoldingRun.BeatsPerBox;
            int beat = preview ? -1 : run.NearestBeat(time);
            int box = Mathf.Clamp(beat / beatsPerBox, 0, run.TotalBoxes - 1);
            int step = beat < 0 || beat >= run.TotalBeats ? -1 : beat % beatsPerBox;
            float travel = preview ? 0 : run.BoxProgress(box, time);
            bool disruption = playing && box == stage.DisruptionBox && travel >= 0.12f && travel <= 0.88f;
            bool powerOut = disruption && stage.Disruption == FoldingDisruption.Blackout;
            SetVisible(foremanBubble, disruption && stage.Disruption == FoldingDisruption.Foreman);
            SetVisible(blackout, powerOut);

            tempo.text = $"{run.TempoAt(box)} BPM";
            controlsHint.text = words.Get(tutorial ? "game.hint.lesson" : "game.hint");
            deliveredCount.text = run.Delivered.ToString();
            rejectedCount.text = run.Rejected.ToString();
            patternLabel.text = tutorial ? words.Get("lesson.streak", run.DeliveryStreak, tutorialGoal) : PatternText(run.PatternAt(box));
            status.text = powerOut ? words.Get("game.blackout") : preview ? stageName
                : beat < 0 ? words.Get("game.countin", run.CountInNumber(time))
                : words.Get("game.box", stageName, box + 1, run.TotalBoxes);

            int visibleBoxes = tutorial && run.DeliveryStreak >= tutorialGoal ? run.Delivered + run.Rejected : run.TotalBoxes;
            line.Present(run, visibleBoxes, preview ? 0d : time, options.TimingOffset / 1000d);
            if (workOrder == null)
                PresentResult(run);
            else
            {
                status.text = stageName;
                if (!tutorial)
                    patternLabel.text = powerOut ? words.Get("game.blackout") : $"{box + 1:00} / {run.TotalBoxes:00}   ·   {patternLabel.text}";
                workOrder.Present(run, box, beat, time, preview, tutorial, tutorialGoal, words, options);
            }
            bool pulse = !options.ReduceFlash && step >= 0 && time >= run.TimeAt(beat) && time - run.TimeAt(beat) < 0.11;
            for (int index = 0; index < beatCards.Length; index++)
            {
                bool active = index == step;
                beatCards[index].Present(run.BeatAt(box, index), active, active && pulse,
                    activeBeatColor, successColor, failureColor, words, options);
            }
        }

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

        private void PresentResult(BoxFoldingRun run)
        {
            int completed = run.Delivered + run.Rejected;
            if (completed == 0)
            {
                lastBoxResult.text = "";
                return;
            }

            BoxResult result = run.ResultAt(completed - 1);
            string outcome = result switch
            {
                BoxResult.Perfect => "box.perfect",
                BoxResult.Delivered => "box.delivered",
                _ => "box.rejected"
            };
            lastBoxResult.text = words.Get("box.result", completed, words.Get(outcome));
            lastBoxResult.color = result == BoxResult.Rejected ? failureColor : successColor;
        }

        private string PatternText(BoxPattern pattern) => words.Get(pattern switch
        {
            BoxPattern.BothOpen => "pattern.both",
            BoxPattern.LeftOpen => "pattern.left",
            BoxPattern.RightOpen => "pattern.right",
            _ => "pattern.closed"
        });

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

            public bool IsBound => background != null && accent != null && action != null && judgement != null;

            public void CaptureStyle()
            {
                backgroundTint = background.color;
                accentTint = accent.color;
                judgementTint = judgement.color;
            }

            public void Present(FoldingBeat beat, bool active, bool pulse, Color highlight, Color success,
                Color failure, RhythmWords words, RhythmOptions options)
            {
                background.color = pulse ? Color.Lerp(backgroundTint, highlight, 0.25f) : backgroundTint;
                accent.color = active ? highlight : accentTint;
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
