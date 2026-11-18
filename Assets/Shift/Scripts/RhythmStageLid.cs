using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, AddComponentMenu("Shift/Stage Box Lid")]
    public sealed class RhythmStageLid : MaskableGraphic
    {
        private enum HingeSide { [InspectorName("왼쪽")] Left, [InspectorName("오른쪽")] Right }

        [SerializeField, Tooltip("기존 골판지와 테이프 아트가 담긴 텍스처입니다.")]
        private Texture paper;
        [SerializeField, Tooltip("텍스처에서 뚜껑의 골판지 면과 테이프를 가져오는 UV 범위입니다.")]
        private Rect paperUv, tapeUv;
        [SerializeField, Tooltip("상자에 고정되는 뚜껑의 바깥쪽 경첩입니다.")]
        private HingeSide hingeSide;
        [SerializeField, Range(0.01f, 0.25f), Tooltip("중앙 이음새에 붙는 테이프의 폭입니다. 뚜껑 너비에 대한 비율입니다.")]
        private float tapeWidth = 0.075f;
        [SerializeField, Range(0.001f, 0.04f), Tooltip("잘린 골판지 단면 두께입니다. 뚜껑 너비에 대한 비율입니다.")]
        private float edgeThickness = 0.014f;

        [Header("편집 모드 미리보기")]
        [SerializeField, Range(0f, 135f), Tooltip("바깥쪽 경첩을 기준으로 들어 올린 각도입니다. 0도는 완전히 닫힌 상태입니다.")]
        private float foldDegrees;
        [SerializeField, Range(0.8f, 1f), Tooltip("상자 가장자리를 보여 줄 때의 화면 배율입니다.")]
        private float viewScale = 1f;
        [SerializeField, Range(0f, 1f), Tooltip("테이프가 위에서부터 붙은 비율입니다.")]
        private float tapeCoverage = 1f;

        public override Texture mainTexture => paper != null ? paper : s_WhiteTexture;

        internal void Present(float degrees, float scale)
        {
            if (foldDegrees == degrees && viewScale == scale)
                return;

            foldDegrees = degrees;
            viewScale = scale;
            SetVerticesDirty();
        }

        internal void SetTapeCoverage(float coverage)
        {
            if (tapeCoverage == coverage)
                return;

            tapeCoverage = coverage;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            bool left = hingeSide == HingeSide.Left;
            float direction = left ? 1f : -1f;
            float rootX = left ? rect.xMin : rect.xMax;
            float angle = foldDegrees * Mathf.Deg2Rad;
            float sine = Mathf.Sin(angle);
            float cosine = Mathf.Cos(angle);
            var hingeTop = new Vector3(rootX, rect.yMax);
            var hingeBottom = new Vector3(rootX, rect.yMin);
            var wing = new Vector3(direction * rect.width * cosine, 0f, rect.width * sine);
            Vector3 lipTop = hingeTop + wing;
            Vector3 lipBottom = hingeBottom + wing;

            var frame = (RectTransform)rectTransform.parent;
            Vector2 center = rectTransform.InverseTransformPoint(frame.TransformPoint(frame.rect.center));
            var view = new Perspective(center, frame.rect.width * 1.13f, viewScale);
            Vector2 top = view.Project(lipTop);
            Vector2 bottom = view.Project(lipBottom);
            float light = Mathf.Lerp(0.76f, 1f, Mathf.Clamp01(cosine));

            if (foldDegrees > 0f)
            {
                Vector2 spread = new Vector2(direction * rect.width * (0.01f + 0.095f * sine), -rect.height * 0.016f * sine);
                var shadow = new Color(0.17f, 0.10f, 0.05f, color.a * sine * 0.39f);
                var transparent = new Color(shadow.r, shadow.g, shadow.b, 0f);
                AddQuad(mesh, top, bottom, bottom + spread, top + spread, paperUv, shadow, transparent);

                // A flap is a thin slab. Its underside stays a fixed distance from its paper face as it turns.
                var under = new Vector3(direction * sine, 0f, -cosine) * (rect.width * edgeThickness);
                DrawCutEdge(mesh, top, bottom, view.Project(lipTop + under), view.Project(lipBottom + under));
            }

            AddQuad(mesh, view.Project(hingeTop), view.Project(hingeBottom), bottom, top,
                paperUv, Shade(color, light - 0.08f * sine), Shade(color, light), mirrored: !left);

            if (tapeCoverage > 0f)
            {
                Vector3 tapeStart = wing * (1f - tapeWidth);
                Vector3 fall = Vector3.down * (rect.height * tapeCoverage);
                Vector3 innerTop = hingeTop + tapeStart;
                Rect uv = tapeUv;
                uv.yMin = Mathf.Lerp(uv.yMax, uv.yMin, tapeCoverage);
                Color tapeTint = Shade(color, light);
                AddQuad(mesh, view.Project(innerTop), view.Project(innerTop + fall),
                    view.Project(lipTop + fall), top, uv, tapeTint, tapeTint, mirrored: !left);
            }
        }

        private void DrawCutEdge(VertexHelper mesh, Vector2 top, Vector2 bottom, Vector2 underTop, Vector2 underBottom)
        {
            AddQuad(mesh, top, bottom, underBottom, underTop, paperUv, Shade(color, 0.59f), Shade(color, 0.39f));
            Color ridge = Shade(color, 0.67f);
            const int Ridges = 38;
            for (int index = 0; index < Ridges; index++)
            {
                float start = (float)index / Ridges;
                float end = (index + 0.30f) / Ridges;
                float offset = 0.45f / Ridges;
                AddQuad(mesh, Vector2.Lerp(top, bottom, start), Vector2.Lerp(top, bottom, end),
                    Vector2.Lerp(underTop, underBottom, end + offset), Vector2.Lerp(underTop, underBottom, start + offset),
                    paperUv, ridge, ridge);
            }
        }

        private static void AddQuad(VertexHelper mesh, Vector2 nearTop, Vector2 nearBottom, Vector2 farBottom, Vector2 farTop,
            Rect uv, Color nearColor, Color farColor, bool mirrored = false)
        {
            float nearU = mirrored ? uv.xMax : uv.xMin;
            float farU = mirrored ? uv.xMin : uv.xMax;
            int start = mesh.currentVertCount;
            mesh.AddVert(nearTop, nearColor, new Vector2(nearU, uv.yMax));
            mesh.AddVert(nearBottom, nearColor, new Vector2(nearU, uv.yMin));
            mesh.AddVert(farBottom, farColor, new Vector2(farU, uv.yMin));
            mesh.AddVert(farTop, farColor, new Vector2(farU, uv.yMax));
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private static Color Shade(Color tint, float light) => new Color(tint.r * light, tint.g * light, tint.b * light, tint.a);

        private readonly struct Perspective
        {
            private readonly Vector2 center;
            private readonly float distance, scale;

            internal Perspective(Vector2 center, float distance, float scale)
            {
                this.center = center;
                this.distance = Mathf.Max(1f, distance);
                this.scale = scale;
            }

            internal Vector2 Project(Vector3 point)
            {
                float magnification = scale * distance / Mathf.Max(distance * 0.2f, distance - point.z);
                return center + ((Vector2)point - center) * magnification;
            }
        }
    }
}
