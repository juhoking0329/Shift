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

        [Header("점수판과 안내")]
        [SerializeField, Tooltip("현재 상자의 BPM을 표시하는 숫자 텍스트입니다.")]
        private Text tempo;

        [SerializeField, Tooltip("스테이지, 준비 박자와 현재 상자 번호를 표시합니다.")]
        private Text status;

        [SerializeField, Tooltip("연습 중에는 연속 납품 수, 스테이지에서는 현재 상자의 날개 구성을 표시합니다.")]
        private Text patternLabel;

        [SerializeField, Tooltip("납품한 상자의 개수를 표시합니다.")]
        private Text deliveredCount;

        [SerializeField, Tooltip("반려된 상자의 개수를 표시합니다.")]
        private Text rejectedCount;

        [SerializeField, Tooltip("직전에 끝난 상자의 납품 결과를 표시합니다.")]
        private Text lastBoxResult;

        [Header("메뉴와 방해 연출")]
        [SerializeField, Tooltip("스테이지 선택, 타이밍 보정, 일시정지와 결과에 공통으로 쓰는 패널입니다.")]
        private GameObject modePanel;

        [SerializeField, Tooltip("현재 메뉴 상태의 제목을 표시합니다.")]
        private Text modeTitle;

        [SerializeField, Tooltip("스테이지 순서, 보정값, 점수 등 상태별 내용을 표시합니다.")]
        private Text modeDetail;

        [SerializeField, Tooltip("현재 메뉴에서 사용할 수 있는 키를 표시합니다.")]
        private Text modeKeys;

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

        internal bool InitializeDisplay()
        {
            if (line == null || tempo == null || status == null || patternLabel == null || deliveredCount == null
                || rejectedCount == null || lastBoxResult == null || modePanel == null || modeTitle == null
                || modeDetail == null || modeKeys == null || foremanBubble == null || blackout == null || beatCards == null
                || beatCards.Length != BoxFoldingRun.BeatsPerBox || !Array.TrueForAll(beatCards, card => card != null && card.IsBound))
            {
                Debug.LogError("입체 작업장, 점수판, 메뉴와 박자 카드의 씬 참조를 확인해 주세요.", this);
                return false;
            }

            foreach (BeatCard card in beatCards)
                card.CaptureStyle();

            return line.InitializeDisplay();
        }

        internal void Present(BoxFoldingRun run, FoldingStage stage, double time, bool preview, bool tutorial, bool playing)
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
            deliveredCount.text = run.Delivered.ToString();
            rejectedCount.text = run.Rejected.ToString();
            patternLabel.text = tutorial ? $"Delivery streak   {run.DeliveryStreak} / 3" : PatternText(run.PatternAt(box));
            status.text = powerOut ? "Power out   /   Keep the beat" : preview ? stage.Title
                : beat < 0 ? $"Count-in   {run.CountInNumber(time)} / 4" : $"{stage.Title}   /   Box {box + 1} / {run.TotalBoxes}";

            line.Present(run, box, time, preview);
            PresentResult(run);
            bool pulse = step >= 0 && time >= run.TimeAt(beat) && time - run.TimeAt(beat) < 0.11;
            for (int index = 0; index < beatCards.Length; index++)
            {
                bool active = index == step;
                beatCards[index].Present(run.BeatAt(box, index), active, active && pulse, activeBeatColor, successColor, failureColor);
            }
        }

        internal void ShowPanel(string title, string detail, string keys)
        {
            SetVisible(modePanel, true);
            modeTitle.text = title;
            modeDetail.text = detail;
            modeKeys.text = keys;
        }

        internal void HidePanel() => SetVisible(modePanel, false);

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
                BoxResult.Perfect => "ALL PERFECT  /  DELIVERED",
                BoxResult.Delivered => "DELIVERED",
                _ => "REJECTED"
            };
            lastBoxResult.text = $"BOX {completed}   /   {outcome}";
            lastBoxResult.color = result == BoxResult.Rejected ? failureColor : successColor;
        }

        private static string PatternText(BoxPattern pattern) => pattern switch
        {
            BoxPattern.BothOpen => "Both flaps open",
            BoxPattern.LeftOpen => "Left flap open",
            BoxPattern.RightOpen => "Right flap open",
            _ => "Both flaps closed"
        };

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

            public void Present(FoldingBeat beat, bool active, bool pulse, Color highlight, Color success, Color failure)
            {
                background.color = pulse ? Color.Lerp(backgroundTint, highlight, 0.25f) : backgroundTint;
                accent.color = active ? highlight : accentTint;
                action.text = beat.Action switch
                {
                    FoldingAction.FoldLeft => "LEFT SHIFT",
                    FoldingAction.FoldRight => "RIGHT SHIFT",
                    FoldingAction.TapePress => "SPACE DOWN",
                    FoldingAction.TapeRelease => "SPACE UP",
                    _ => "REST"
                };

                if (!beat.Resolved)
                {
                    judgement.text = active && beat.Action != FoldingAction.Rest ? "On the click" : "";
                    judgement.color = judgementTint;
                    return;
                }

                judgement.color = beat.Passed ? success : failure;
                judgement.text = beat.HasInput ? $"{JudgementText(beat.Judgement)}   {beat.OffsetMs:+0;-0;0} ms" : "MISS";
            }

            private static string JudgementText(TimingJudgement result) => result switch
            {
                TimingJudgement.Perfect => "PERFECT",
                TimingJudgement.Early => "EARLY",
                TimingJudgement.Late => "LATE",
                TimingJudgement.TooEarly => "TOO EARLY",
                TimingJudgement.TooLate => "TOO LATE",
                _ => "MISS"
            };
        }
    }
}
