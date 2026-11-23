using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class PaperContactBurst : MaskableGraphic
    {
        private static readonly Color32[] PaperColors =
        {
            new(255, 228, 151, 255), new(243, 151, 65, 255),
            new(124, 181, 151, 255), new(255, 243, 201, 255)
        };
        private readonly Vector2[] corners = new Vector2[4];
        private float phase = 1f;
        private int seed;
        private bool failed, perfect;

        internal void Show(float progress, int variation, bool missed, bool precise)
        {
            if (Mathf.Approximately(phase, progress) && seed == variation && failed == missed && perfect == precise)
                return;
            phase = progress;
            seed = variation;
            failed = missed;
            perfect = precise;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (phase >= 1f)
                return;

            float unit = rectTransform.rect.width / 320f;
            float scale = Mathf.Lerp(1f, .27f, phase * phase) * unit;
            int count = failed ? 4 : perfect ? 9 : 6;
            for (int i = 0; i < count; i++)
            {
                float spread = Mathf.Lerp(12f, 172f, (i + .25f) / count);
                float angle = (spread + Mathf.Sin(seed + i * 17f) * 9f) * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = 16f + (82f + (i * 17 + seed * 5) % 54) * (1f - (1f - phase) * (1f - phase));
                Vector2 center = (direction * distance + Vector2.down * (96f * phase * phase)) * unit;
                float spin = angle + phase * (i % 2 == 0 ? 5f : -4f);
                Vector2 axis = new Vector2(Mathf.Cos(spin), Mathf.Sin(spin));
                Vector2 along = axis * ((i % 3 == 0 ? 11f : 7f) * scale);
                Vector2 across = new Vector2(-axis.y, axis.x) * ((i % 3 == 0 ? 3f : 4f) * scale);
                corners[0] = center - along;
                corners[1] = center + across;
                corners[2] = center + along;
                corners[3] = center - across;
                Color32 tint = failed ? new Color32(137, 86, 50, 255) : PaperColors[(i + seed) % PaperColors.Length];
                tint.a = (byte)(255f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, phase))));
                int start = mesh.currentVertCount;
                for (int j = 0; j < corners.Length; j++)
                    mesh.AddVert(corners[j], tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
