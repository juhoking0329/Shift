using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [AddComponentMenu("Shift/Guide Book Pages")]
    public sealed class RhythmBookPages : RawImage
    {
        // Extra samples at the binding and the fore edge keep the crease and bevel crisp at any resolution.
        private static readonly float[] PaperColumns = { 0f, .014f, .04f, .09f, .18f, .4f, .992f, 1f };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float width = rect.width * .5f, height = rect.height * .5f;
            Color cover = new Color32(137, 55, 39, 255);
            Color foreEdge = new Color32(203, 183, 150, 255);
            Color paper = new Color32(255, 249, 231, 255);
            for (int side = -1; side <= 1; side += 2)
            {
                AddPage(mesh, side, rect.center + new Vector2(3, -19), width + 11, height + 8,
                    new Color32(40, 28, 20, 120));
                AddPage(mesh, side, rect.center + Vector2.down * 10, width + 9, height + 6, cover);
                for (int edge = 3; edge >= 1; edge--)
                    AddPage(mesh, side, rect.center + Vector2.down * (edge * 2.5f), width + edge, height,
                        edge % 2 == 0 ? paper : foreEdge);
                AddPage(mesh, side, rect.center, width, height, paper);
            }
        }

        private void AddPage(VertexHelper mesh, int side, Vector2 spine, float width, float halfHeight, Color tint)
        {
            int start = mesh.currentVertCount;
            for (int column = 0; column < PaperColumns.Length; column++)
            {
                float u = PaperColumns[column];
                Vector2 center = spine + Vector2.right * (side * width * u);
                float corner = column == PaperColumns.Length - 1 ? 6f : 0f;
                float shade = 1f - .22f * Mathf.Exp(-u * 14f);
                var ink = new Color(tint.r * shade, tint.g * shade, tint.b * shade, tint.a) * color;
                float sampleX = uvRect.x + (side < 0 ? 1f - u : u) * uvRect.width;
                mesh.AddVert(center + Vector2.down * (halfHeight - corner), ink, new Vector2(sampleX, uvRect.yMin));
                mesh.AddVert(center + Vector2.up * (halfHeight - corner), ink, new Vector2(sampleX, uvRect.yMax));
                if (column == 0) continue;
                int i = start + column * 2;
                mesh.AddTriangle(i - 2, i - 1, i);
                mesh.AddTriangle(i, i - 1, i + 1);
            }
        }
    }
}
