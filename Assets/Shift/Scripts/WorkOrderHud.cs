using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class WorkOrderHud : MonoBehaviour
    {
        [Serializable]
        private sealed class Ticket
        {
            [SerializeField, Tooltip("박자에 맞춰 들리는 카드 전체입니다.")]
            private RectTransform sheet;
            [SerializeField, Tooltip("작업 종류에 따라 바뀌는 표지와 그림입니다.")]
            private RawImage spine, symbol;
            [SerializeField, Tooltip("입력 결과와 현재 박을 나타내는 종이 도장입니다.")]
            private RawImage seal;
            [SerializeField, Tooltip("현재 입력을 기다리는 카드의 가장자리입니다.")]
            private Graphic underline;
            private Vector2 restPosition;
            private bool initialized;

            internal void Draw(WorkOrderHud hud, FoldingBeat beat, bool active, double distance,
                double beatSeconds, double time, bool reduceFlash)
            {
                if (!initialized)
                {
                    restPosition = sheet.anchoredPosition;
                    initialized = true;
                }
                int kind = (int)beat.Action;
                spine.color = hud.actionColors[kind];
                symbol.texture = hud.actionSymbols[kind];
                bool hit = beat.HasInput;
                float approach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(1.0 - Math.Abs(distance))));
                float rebound = hit ? Mathf.Clamp01(1f - (float)((time - beat.InputTime) / (beatSeconds * .38))) : 0f;
                float lift = approach * (reduceFlash ? 3f : 6f);
                sheet.anchoredPosition = restPosition + Vector2.up * (lift - rebound * 2.2f);
                float scale = 1f + rebound * (reduceFlash ? .018f : .045f);
                sheet.localScale = new Vector3(scale, scale, 1f);
                underline.color = active ? hud.liveInk : Color.clear;
                bool showSeal = beat.Resolved || (active && beat.Action != FoldingAction.Rest);
                seal.enabled = showSeal;
                if (showSeal)
                {
                    bool success = beat.Resolved && beat.Passed;
                    seal.texture = success ? hud.doneSeal : hud.activeSeal;
                    seal.color = beat.Resolved && !success ? hud.rejectTint : Color.white;
                    float press = 1f + .22f * rebound;
                    seal.rectTransform.localScale = new Vector3(press, press, 1f);
                }
            }
        }

        [Header("작업표")]
        [SerializeField, Tooltip("순서대로 쉬기, 왼쪽, 오른쪽, 발도장, 발송 그림입니다.")]
        private Texture[] actionSymbols;
        [SerializeField, Tooltip("동작별 재단 색지의 잉크색입니다.")]
        private Color[] actionColors;
        [SerializeField, Tooltip("타이밍이 온 박자에 표시할 주홍색입니다.")]
        private Color liveInk;
        [SerializeField, Tooltip("반려 도장에 더할 색입니다.")]
        private Color rejectTint;
        [SerializeField, Tooltip("납품 도장과 현재 박 표시입니다.")]
        private Texture doneSeal, activeSeal;
        [SerializeField, Tooltip("왼쪽부터 1~4박 작업표입니다.")]
        private Ticket[] tickets;
        [SerializeField, Tooltip("네 박의 기준선과 그 위를 지나는 소포입니다.")]
        private RectTransform timingRail, shuttle;

        [Header("납품 집계")]
        [SerializeField, Tooltip("작업 지시서와 할당량 인쇄 문구입니다.")]
        private Text workLabel, quotaLabel, quotaValue;
        [SerializeField, Tooltip("납품 막대 안쪽과 목표 수량의 기준선입니다.")]
        private RectTransform fill, goalNotch;
        [SerializeField, Tooltip("준비 카운트와 상자별 납품 결과가 찍히는 전표입니다.")]
        private RectTransform resultSlip;
        [SerializeField, Tooltip("전표 위의 큰 수와 판정, 연속 납품 문구입니다.")]
        private Text stampNumber, stampTitle, stampDetail;
        [SerializeField, Tooltip("한글·영어 제목에 찍을 프로젝트 활자와 적용 대상입니다.")]
        private Font displayFace;
        [SerializeField] private Text[] displayLabels;
        private BoxFoldingRun currentRun;
        private int previousCompleted, previousQuota = -1;
        private double resultAt;
        private Vector2 slipRest;
        private bool initialized;

        internal void Present(BoxFoldingRun run, int box, int nearest, double time, bool preview,
            bool tutorial, int tutorialGoal, RhythmWords words, RhythmOptions options)
        {
            if (!initialized)
            {
                slipRest = resultSlip.anchoredPosition;
                initialized = true;
            }
            if (currentRun != run)
            {
                currentRun = run;
                previousCompleted = 0;
                previousQuota = -1;
                resultAt = double.NegativeInfinity;
            }
            if ((words.Language == RhythmLanguage.Korean || words.Language == RhythmLanguage.English)
                && displayLabels[0].font != displayFace)
            {
                foreach (Text label in displayLabels)
                    label.font = displayFace;
            }
            workLabel.text = words.Get("hud.workorder");
            quotaLabel.text = words.Get("hud.quota");
            int total = tutorial ? tutorialGoal : run.TotalBoxes;
            int target = tutorial ? tutorialGoal : Mathf.CeilToInt(total * .8f);
            if (previousQuota != target)
            {
                previousQuota = target;
                quotaValue.text = target.ToString();
            }
            float fraction = (float)(tutorial ? run.DeliveryStreak : run.Delivered) / total;
            float targetFraction = (float)target / total;
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            goalNotch.anchorMin = goalNotch.anchorMax = new Vector2(targetFraction, .5f);

            int first = box * BoxFoldingRun.BeatsPerBox;
            double beatSeconds = run.BeatLengthAt(first);
            double phase = (time - run.TimeAt(first)) / beatSeconds;
            bool onBeat = !preview && nearest >= 0 && nearest < run.TotalBeats;
            int step = onBeat ? nearest % BoxFoldingRun.BeatsPerBox : -1;
            for (int index = 0; index < tickets.Length; index++)
                tickets[index].Draw(this, run.BeatAt(box, index), step == index,
                    onBeat ? phase - index : 2.0, beatSeconds, time, options.ReduceFlash);
            float across = Mathf.Clamp01((float)((phase + .5) / BoxFoldingRun.BeatsPerBox));
            float bounce = (float)Math.Abs(Math.Sin(phase * Math.PI));
            shuttle.anchoredPosition = new Vector2(timingRail.rect.width * across, 3f + bounce * (options.ReduceFlash ? 2f : 5f));
            if (shuttle.gameObject.activeSelf != onBeat) shuttle.gameObject.SetActive(onBeat);
            DrawSlip(run, time, nearest, preview, words, options.ReduceFlash);
        }

        private void DrawSlip(BoxFoldingRun run, double time, int nearest, bool preview, RhythmWords words, bool reduceFlash)
        {
            int completed = run.Delivered + run.Rejected;
            if (completed != previousCompleted)
            {
                resultAt = time;
                previousCompleted = completed;
            }
            bool counting = !preview && nearest < 0;
            double age = time - resultAt;
            bool showing = !preview && (counting || (completed > 0 && age >= 0 && age < 1.16));
            if (resultSlip.gameObject.activeSelf != showing) resultSlip.gameObject.SetActive(showing);
            if (!showing) return;

            BoxResult result = completed > 0 ? run.ResultAt(completed - 1) : BoxResult.Pending;
            int count = run.CountInNumber(time);
            stampNumber.text = counting ? count.ToString() : completed.ToString("00");
            stampTitle.text = counting ? words.Get("hud.ready") : words.Get(result == BoxResult.Rejected ? "box.rejected" :
                result == BoxResult.Perfect ? "box.perfect" : "box.delivered");
            stampTitle.color = result == BoxResult.Rejected && !counting ? new Color32(137, 53, 41, 255) : new Color32(45, 83, 65, 255);
            stampDetail.text = counting ? words.Get("game.countin", count) :
                words.Get("hud.streak", run.DeliveryStreak);

            float punch = counting ? 0f : Mathf.Clamp01(1f - (float)age / .17f);
            float lift = !counting && !reduceFlash ? Mathf.SmoothStep(0, 12, Mathf.InverseLerp(.96f, 1.16f, (float)age)) : 0f;
            resultSlip.anchoredPosition = slipRest + Vector2.up * lift;
            float scale = 1f + punch * (reduceFlash ? .045f : .16f);
            resultSlip.localScale = new Vector3(scale, scale, 1f);
            resultSlip.localRotation = Quaternion.Euler(0, 0, -2f + punch * (reduceFlash ? 1f : 6f));
        }
    }
}
