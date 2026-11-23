using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, AddComponentMenu("Shift/Paper Box Lid")]
    public sealed class RhythmPaperLid : MaskableGraphic
    {
        [Serializable]
        private struct Face
        {
            [SerializeField] internal Texture texture;
            [SerializeField, Tooltip("텍스처에서 경첩 앞, 경첩 뒤, 날개 뒤, 날개 앞 순서의 UV입니다.")]
            internal Vector2 hingeFrontUv, hingeBackUv, edgeBackUv, edgeFrontUv;
        }

        [SerializeField, Tooltip("뚜껑이 닫혀 있을 때 보이는 종이 면입니다.")]
        private Face outside;
        [SerializeField, Tooltip("뚜껑을 뒤집은 뒤 보이는 종이 면입니다.")]
        private Face inside;
        [SerializeField, Tooltip("상자에 고정된 경첩의 앞뒤 위치입니다. 왼쪽 아래를 (0, 0), 오른쪽 위를 (1, 1)로 봅니다.")]
        private Vector2 hingeFront, hingeBack;
        [SerializeField, Tooltip("뚜껑이 닫혔을 때 경첩 반대쪽 앞뒤 꼭짓점입니다.")]
        private Vector2 closedFront, closedBack;
        [SerializeField, Tooltip("뚜껑이 완전히 열렸을 때 경첩 반대쪽 앞뒤 꼭짓점입니다.")]
        private Vector2 openFront, openBack;
        [SerializeField, Min(0f), Tooltip("뚜껑이 돌아갈 때 위로 드는 높이입니다. 뚜껑 RectTransform 높이에 대한 비율입니다.")]
        private float liftHeight = 0.32f;
        [SerializeField, Range(0f, 1f), Tooltip("에디터에서 열림을 확인하는 값입니다. 0은 닫힘, 1은 완전히 열림입니다.")]
        private float openness;

        [SerializeField, Tooltip("같은 피벗의 임시 상자 이미지 세 장을 재생합니다.")]
        private TrialParcelFrames trialFrames;

        public override Texture mainTexture => ActiveFace.texture != null ? ActiveFace.texture : s_WhiteTexture;

        private Face ActiveFace => ShowsInside(openness) ? inside : outside;

        internal void Present(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (trialFrames != null)
                trialFrames.Present(amount);
            if (openness == amount)
                return;

            bool turned = ShowsInside(openness) != ShowsInside(amount);
            openness = amount;
            SetVerticesDirty();
            if (turned)
                SetMaterialDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Face face = ActiveFace;
            Color tint = color;
            float shade = 1f - 0.17f * Mathf.Sin(openness * Mathf.PI);
            tint = new Color(tint.r * shade, tint.g * shade, tint.b * shade, tint.a);

            AddVertex(mesh, rect, hingeFront, face.hingeFrontUv, tint);
            AddVertex(mesh, rect, hingeBack, face.hingeBackUv, tint);
            AddVertex(mesh, rect, SwingEdge(hingeBack, closedBack, openBack, openness), face.edgeBackUv, tint);
            AddVertex(mesh, rect, SwingEdge(hingeFront, closedFront, openFront, openness), face.edgeFrontUv, tint);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }

        private bool ShowsInside(float amount)
        {
            Vector2 hinge = hingeBack - hingeFront;
            Vector2 edge = SwingEdge(hingeFront, closedFront, openFront, amount) - hingeFront;
            return Cross(hinge, closedFront - hingeFront) * Cross(hinge, edge) < 0f;
        }

        private Vector2 SwingEdge(Vector2 hinge, Vector2 closed, Vector2 open, float amount)
        {
            float angle = amount * Mathf.PI;
            float reach = Mathf.Cos(angle);
            Vector2 edge = reach >= 0f ? closed : open;
            return Vector2.LerpUnclamped(hinge, edge, Mathf.Abs(reach)) + Vector2.up * (liftHeight * Mathf.Sin(angle));
        }

        private static void AddVertex(VertexHelper mesh, Rect rect, Vector2 point, Vector2 uv, Color tint) =>
            mesh.AddVert(new Vector2(rect.x + rect.width * point.x, rect.y + rect.height * point.y), tint, uv);

        private static float Cross(Vector2 first, Vector2 second) => first.x * second.y - first.y * second.x;
    }
}
