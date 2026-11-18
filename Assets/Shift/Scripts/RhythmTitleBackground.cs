using System;
using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTitleBackground : MonoBehaviour
    {
        [Serializable]
        private sealed class ScrollStrip
        {
            [SerializeField, Tooltip("같은 그림이 반복되는 띠입니다. 부모 마스크가 창문이나 컨베이어 바깥을 가립니다.")]
            private RectTransform strip;
            [SerializeField, Min(1f), Tooltip("반복되는 두 묶음 사이 거리입니다. 단위는 UI 픽셀입니다.")]
            private float repeatWidth;
            [SerializeField, Min(0f), Tooltip("오른쪽으로 움직이는 속도입니다. 단위는 초당 UI 픽셀입니다.")]
            private float speed;

            private Vector2 rest;

            internal void Capture() => rest = strip.anchoredPosition;

            internal void Present(double elapsed) =>
                strip.anchoredPosition = rest + Vector2.right * (float)(elapsed * speed % Mathf.Max(1f, repeatWidth));
        }

        [SerializeField, Tooltip("좌측 크레인 집게와 상단을 기준으로 늘어나는 연결부입니다.")]
        private RectTransform claw, clawLink;
        [SerializeField, Min(0f), Tooltip("집게가 아래로 움직이는 거리입니다. 단위는 UI 픽셀입니다.")]
        private float clawTravel = 53f;
        [SerializeField, Min(0.1f), Tooltip("집게가 내려왔다 올라가는 데 걸리는 시간입니다. 단위는 초입니다.")]
        private float clawCycleSeconds = 3.8f;
        [SerializeField, Tooltip("창문 구름과 컨베이어 상자처럼 오른쪽으로 이어지는 종이 그림입니다.")]
        private ScrollStrip[] strips;

        private Vector2 clawRest;
        private Vector3 linkScale;
        private double startedAt;

        private void Awake()
        {
            startedAt = Time.unscaledTimeAsDouble;
            clawRest = claw.anchoredPosition;
            linkScale = clawLink.localScale;
            foreach (ScrollStrip strip in strips)
                strip.Capture();
        }

        private void LateUpdate()
        {
            double elapsed = Time.unscaledTimeAsDouble - startedAt;
            float phase = (float)(elapsed % clawCycleSeconds) / clawCycleSeconds;
            float offset = clawTravel * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * phase));
            claw.anchoredPosition = clawRest + Vector2.down * offset;
            clawLink.localScale = new Vector3(linkScale.x, linkScale.y + offset / Mathf.Max(1f, clawLink.rect.height), linkScale.z);

            foreach (ScrollStrip strip in strips)
                strip.Present(elapsed);
        }
    }
}
