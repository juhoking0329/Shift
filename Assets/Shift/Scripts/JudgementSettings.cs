using System;
using UnityEngine;

namespace Shift
{
    public enum TimingJudgement
    {
        OutsideWindow,
        TooEarly,
        Early,
        Perfect,
        Late,
        TooLate
    }

    [CreateAssetMenu(fileName = "JudgementSettings", menuName = "Shift/Judgement Settings")]
    public sealed class JudgementSettings : ScriptableObject
    {
        [Header("판정 범위 (밀리초)")]
        [SerializeField, Min(1)]
        [Tooltip("완벽으로 판정하는 최대 오차입니다. 50을 넣으면 목표 박자 기준 50ms 전부터 50ms 후까지 완벽입니다.")]
        private int perfectWindowMs = 50;

        [SerializeField, Min(1)]
        [Tooltip("완벽 범위 밖에서도 성공으로 인정하는 최대 오차입니다. 박자보다 이르면 빠름, 늦으면 느림으로 표시합니다.")]
        private int successWindowMs = 100;

        [SerializeField, Min(1)]
        [Tooltip("실패로 표시하더라도 입력을 인식하는 최대 오차입니다. 성공 범위 밖에서는 너무 빠름 또는 너무 느림으로 표시하며, 이 범위까지 벗어나면 해당 박의 입력으로 인식하지 않습니다.")]
        private int recognitionWindowMs = 150;

        public int RecognitionWindowMs => recognitionWindowMs;
        internal double GreatWindowMs => (perfectWindowMs + successWindowMs) * 0.5d;
        internal bool IsEasy { get; private set; }

        internal JudgementSettings CreateEasy()
        {
            const int extraMs = 50;
            JudgementSettings settings = Instantiate(this);
            settings.IsEasy = true;
            settings.successWindowMs += extraMs;
            settings.recognitionWindowMs += extraMs;
            return settings;
        }

        // A negative offset means the input arrived before the target beat.
        public TimingJudgement Evaluate(double offsetMs)
        {
            double distanceMs = Math.Abs(offsetMs);
            if (double.IsNaN(distanceMs) || distanceMs > recognitionWindowMs)
                return TimingJudgement.OutsideWindow;

            if (distanceMs <= perfectWindowMs)
                return TimingJudgement.Perfect;

            if (distanceMs <= successWindowMs)
                return offsetMs < 0 ? TimingJudgement.Early : TimingJudgement.Late;

            return offsetMs < 0 ? TimingJudgement.TooEarly : TimingJudgement.TooLate;
        }

        private void OnValidate()
        {
            perfectWindowMs = Mathf.Max(1, perfectWindowMs);
            successWindowMs = Mathf.Max(perfectWindowMs, successWindowMs);
            recognitionWindowMs = Mathf.Max(successWindowMs, recognitionWindowMs);
        }
    }
}
