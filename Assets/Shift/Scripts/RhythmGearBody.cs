using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmGearBody : MaskableGraphic
    {
        private const int Segments = 48;

        [SerializeField, Range(0.05f, 0.9f), Tooltip("몸체 반지름을 기준으로 한 원형 구멍의 반지름 비율입니다.")]
        private float holeRadiusRatio = 0.43f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float outerRadius = Mathf.Min(rect.width, rect.height) * 0.5f;
            float innerRadius = outerRadius * holeRadiusRatio;
            Vector2 center = rect.center;
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * (2f * Mathf.PI / Segments);
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + radial * outerRadius, color, Vector2.zero);
                mesh.AddVert(center + radial * innerRadius, color, Vector2.zero);

                int outer = i * 2;
                int nextOuter = ((i + 1) % Segments) * 2;
                mesh.AddTriangle(outer, nextOuter, outer + 1);
                mesh.AddTriangle(nextOuter, nextOuter + 1, outer + 1);
            }
        }
    }
}
