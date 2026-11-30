using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryLighting : MonoBehaviour
    {
        [SerializeField, Tooltip("램프 빛을 받는 작업자, 기계, 표지판이 속한 오브젝트입니다.")]
        private RectTransform[] litGroups;
        [SerializeField, Tooltip("밤 파노라마에 그려진 램프 중심의 가로 위치입니다. 전체 너비에 대한 비율입니다.")]
        private float[] lampPositions;
        [SerializeField, Tooltip("램프 사이 그늘에 있는 종이의 색입니다.")]
        private Color shade = new Color32(145, 150, 180, 255);
        [SerializeField, Tooltip("램프 바로 아래에 있는 종이의 색입니다.")]
        private Color lamplight = new Color32(255, 226, 175, 255);

        private readonly List<Graphic> artwork = new();
        private RectTransform panorama;
        private float[] lampStrengths;
        private bool night;

        internal void SetNight(bool enabled)
        {
            if (panorama == null)
            {
                panorama = (RectTransform)transform;
                lampStrengths = new float[lampPositions.Length];
                foreach (RectTransform group in litGroups)
                    foreach (Graphic graphic in group.GetComponentsInChildren<Graphic>(true))
                        if (!(graphic is Text)) artwork.Add(graphic);
            }
            night = enabled;
            if (night) UpdateLighting();
            else
                foreach (Graphic graphic in artwork)
                    Tint(graphic, Color.white);
        }

        private void LateUpdate()
        {
            if (night) UpdateLighting();
        }

        private void UpdateLighting()
        {
            Rect bounds = panorama.rect;
            if (bounds.width <= 0f || bounds.height <= 0f) return;
            Matrix4x4 toPanorama = panorama.worldToLocalMatrix;
            float phase = (float)(Time.unscaledTimeAsDouble % (2.0 * System.Math.PI));
            for (int i = 0; i < lampStrengths.Length; i++)
                lampStrengths[i] = .93f + .07f * Mathf.Sin(phase + i * 1.7f);
            foreach (Graphic graphic in artwork)
            {
                if (!graphic.isActiveAndEnabled) continue;
                RectTransform rect = graphic.rectTransform;
                Vector3 point = toPanorama.MultiplyPoint3x4(rect.TransformPoint(rect.rect.center));
                float x = (point.x - bounds.xMin) / bounds.width;
                float height = Mathf.InverseLerp(bounds.yMin, bounds.yMax, point.y);
                float radius = Mathf.Lerp(.145f, .096f, height);
                float strength = 0f;
                for (int i = 0; i < lampPositions.Length; i++)
                {
                    float distance = Mathf.Abs(x - lampPositions[i]);
                    float falloff = Mathf.SmoothStep(0f, 1f, 1f - distance / radius);
                    strength = Mathf.Max(strength, lampStrengths[i] * falloff);
                }
                Tint(graphic, Color.Lerp(shade, lamplight, strength));
            }
        }

        private static void Tint(Graphic graphic, Color tint)
        {
            CanvasRenderer renderer = graphic.canvasRenderer;
            Color previous = renderer.GetColor();
            tint.a = previous.a;
            if (previous != tint) renderer.SetColor(tint);
        }
    }
}
