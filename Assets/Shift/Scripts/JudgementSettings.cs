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
        [SerializeField, Min(1)]
        [Tooltip("Maximum absolute offset for a Perfect judgement, in milliseconds.")]
        private int perfectWindowMs = 50;

        [SerializeField, Min(1)]
        [Tooltip("Maximum absolute offset for a successful input, in milliseconds.")]
        private int successWindowMs = 100;

        [SerializeField, Min(1)]
        [Tooltip("Maximum absolute offset at which the input is recognized, in milliseconds.")]
        private int recognitionWindowMs = 150;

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
