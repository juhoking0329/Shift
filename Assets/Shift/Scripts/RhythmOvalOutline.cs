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

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 outer = rect.size * 0.5f;
            Vector2 inner = Vector2.Max(Vector2.zero, outer - Vector2.one * strokeWidth);
            for (int index = 0; index < Segments; index++)
            {
                float angle = index * (2f * Mathf.PI / Segments);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(rect.center + Vector2.Scale(direction, outer), color, Vector2.zero);
                mesh.AddVert(rect.center + Vector2.Scale(direction, inner), color, Vector2.zero);

                int current = index * 2;
                int next = ((index + 1) % Segments) * 2;
                mesh.AddTriangle(current, next, current + 1);
                mesh.AddTriangle(next, next + 1, current + 1);
            }
        }
    }
}
