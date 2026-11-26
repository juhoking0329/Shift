using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [AddComponentMenu("Shift/Oval Outline"), DisallowMultipleComponent]
    public sealed class RhythmOvalOutline : MaskableGraphic
    {
        private const int Segments = 48;

        [SerializeField, Min(0.1f), Tooltip("타원 선의 두께입니다. 단위는 UI 좌표입니다.")]
        private float strokeWidth = 1.6f;
        [SerializeField] private Image inkArtwork;
        private float strokeProgress = 1f;

        internal void ShowStroke(float progress)
        {
            progress = Mathf.Clamp01(progress);
            if (Mathf.Approximately(strokeProgress, progress)) return;
            strokeProgress = progress;
            if (inkArtwork != null) inkArtwork.fillAmount = progress;
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (inkArtwork != null || strokeProgress <= 0f) return;
            Rect rect = GetPixelAdjustedRect();
            Vector2 outer = rect.size * 0.5f;
            Vector2 inner = Vector2.Max(Vector2.zero, outer - Vector2.one * strokeWidth);
            float sweep = Segments * strokeProgress;
            int steps = Mathf.CeilToInt(sweep);
            for (int index = 0; index <= steps; index++)
            {
                float angle = Mathf.Min(index, sweep) * (-2f * Mathf.PI / Segments) + Mathf.PI * 0.5f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(rect.center + Vector2.Scale(direction, outer), color, Vector2.zero);
                mesh.AddVert(rect.center + Vector2.Scale(direction, inner), color, Vector2.zero);

                if (index == 0) continue;
                int current = index * 2;
                int previous = current - 2;
                mesh.AddTriangle(current, previous, previous + 1);
                mesh.AddTriangle(current + 1, current, previous + 1);
            }
        }
    }
}
