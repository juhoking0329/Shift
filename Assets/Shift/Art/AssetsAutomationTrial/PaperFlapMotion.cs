using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
    public sealed class PaperFlapMotion : BaseMeshEffect
    {
        // Front hinge, rear hinge, far rear corner, far front corner, in registered source pixels.
        private static readonly Vector2[,] LeftCorners =
        {
            { new(178,443), new(297,314), new(163,294), new(42,414) },
            { new(175,448), new(295,318), new(274,104), new(160,218) },
            { new(179,441), new(296,313), new(541,320), new(446,438) }
        };
        private static readonly Vector2[,] RightCorners =
        {
            { new(710,452), new(793,325), new(969,312), new(885,440) },
            { new(709,448), new(796,330), new(821,121), new(740,231) },
            { new(696,451), new(799,325), new(551,320), new(444,445) }
        };

        private float fold;
        private int face;
        private bool isLeft;

        internal void SetPose(bool left, float amount, int sourcePose)
        {
            if (Mathf.Approximately(fold, amount) && face == sourcePose && isLeft == left)
                return;
            fold = amount;
            face = sourcePose;
            isLeft = left;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || fold <= 0f || fold >= 1f)
                return;

            Vector2[,] corners = isLeft ? LeftCorners : RightCorners;
            float angle = fold * Mathf.PI;
            float swing = (1f - Mathf.Cos(angle)) * .5f;
            float lift = Mathf.Sin(angle);
            Rect bounds = graphic.rectTransform.rect;
            mesh.Clear();
            Color tint = graphic.color;
            float shade = 1f - .17f * lift;
            tint.r *= shade;
            tint.g *= shade;
            tint.b *= shade;

            for (int i = 0; i < 4; i++)
            {
                Vector2 open = corners[0, i];
                Vector2 closed = corners[2, i];
                Vector2 point = Vector2.Lerp(open, closed, swing) + lift * (corners[1, i] - (open + closed) * .5f);
                Vector2 source = corners[face, i];
                var position = new Vector2(bounds.xMin + bounds.width * point.x / 1024f,
                    bounds.yMax - bounds.height * point.y / 1024f);
                mesh.AddVert(position, tint, new Vector2(source.x / 1024f, 1f - source.y / 1024f));
            }
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }
}
