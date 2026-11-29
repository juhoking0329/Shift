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

        [Header("납품 집계")]
        [SerializeField, Tooltip("작업 지시서와 할당량 인쇄 문구입니다.")]
        private Text workLabel, quotaLabel, quotaValue;
        [SerializeField, Tooltip("납품 막대 안쪽과 목표 수량의 기준선입니다.")]
        private RectTransform fill, goalNotch;
        private int previousQuota = -1;

        internal void ApplyLanguage(RhythmWords words)
        {
            workLabel.text = words.Get("hud.workorder");
            quotaLabel.text = words.Get("hud.quota");
        }

        internal void Present(BoxFoldingRun run, int box, int step, double time, double inputTime,
            bool tutorial, int tutorialGoal, int tutorialDelivered, RhythmOptions options)
        {
            int total = tutorial ? tutorialGoal : run.TotalBoxes;
            int target = tutorial ? tutorialGoal : Mathf.CeilToInt(total * BoxFoldingRun.ClearPercent / 100f);
            if (previousQuota != target)
            {
                previousQuota = target;
                quotaValue.text = target.ToString();
            }
            float fraction = (float)(tutorial ? tutorialDelivered : run.Delivered) / total;
            float targetFraction = (float)target / total;
            Vector2 fillAnchor = new Vector2(Mathf.Clamp01(fraction), 1f);
            Vector2 goalAnchor = new Vector2(targetFraction, .5f);
            if (fill.anchorMax != fillAnchor)
                fill.anchorMax = fillAnchor;
            if (goalNotch.anchorMin != goalAnchor || goalNotch.anchorMax != goalAnchor)
                goalNotch.anchorMin = goalNotch.anchorMax = goalAnchor;

            int first = box * BoxFoldingRun.BeatsPerBox;
            double beatSeconds = run.UsesSongChart ? 60d / run.TempoAt(box) : run.BeatLengthAt(first);
            for (int index = 0; index < tickets.Length; index++)
            {
                FoldingBeat beat = run.BeatAt(box, index);
                double distance = step >= 0 && (!run.UsesSongChart || beat.Action != FoldingAction.Rest)
                    ? (inputTime - run.TimeAt(first + index)) / beatSeconds : 2.0;
                tickets[index].Draw(this, beat, step == index, distance, beatSeconds, time, options.ReduceFlash);
            }
        }
    }
}
