using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [AddComponentMenu("Shift/Paper Image")]
    public sealed class RhythmPaperImage : RawImage
    {
        [SerializeField, Tooltip("UV Rect 안에서 오려낼 윤곽입니다. 왼쪽 아래가 (0, 0)입니다. 비워 두면 사각형을 그립니다.")]
        private Vector2[] outline;
        [SerializeField, Range(0f, 0.45f), Tooltip("사각형 종이 질감이 아래 그림과 자연스럽게 이어지는 가장자리 비율입니다.")]
        private float feather;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if (outline != null && outline.Length >= 3)
            {
                if (DrawOutline(mesh))
                    return;
            }
            else if (feather > 0f)
            {
                DrawFeatheredRectangle(mesh);
                return;
            }

            base.OnPopulateMesh(mesh);
        }

        public override bool Raycast(Vector2 screenPoint, Camera eventCamera)
        {
            if (!base.Raycast(screenPoint, eventCamera))
                return false;
            if (outline == null || outline.Length < 3)
                return true;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local))
                return false;

            Rect rect = rectTransform.rect;
            var point = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
            bool inside = false;
            for (int index = 0, previous = outline.Length - 1; index < outline.Length; previous = index++)
            {
                Vector2 a = outline[previous], b = outline[index];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private bool DrawOutline(VertexHelper mesh)
        {
            mesh.Clear();
            var remaining = new int[outline.Length];
            float signedArea = 0;
            Rect rect = GetPixelAdjustedRect();
            for (int index = 0; index < outline.Length; index++)
            {
                remaining[index] = index;
                Vector2 point = outline[index];
                signedArea += Cross(point, outline[(index + 1) % outline.Length]);
                AddVertex(mesh, rect, point, color);
            }

            float direction = Mathf.Sign(signedArea);
            int count = outline.Length;
            while (count > 3)
            {
                int ear = FindEar(remaining, count, direction);
                if (ear < 0)
                    return false;
                mesh.AddTriangle(remaining[(ear + count - 1) % count], remaining[ear], remaining[(ear + 1) % count]);
                System.Array.Copy(remaining, ear + 1, remaining, ear, count - ear - 1);
                count--;
            }

            mesh.AddTriangle(remaining[0], remaining[1], remaining[2]);
            return true;
        }

        private int FindEar(int[] remaining, int count, float direction)
        {
            for (int index = 0; index < count; index++)
            {
                int previous = remaining[(index + count - 1) % count];
                int current = remaining[index];
                int next = remaining[(index + 1) % count];
                Vector2 a = outline[previous], b = outline[current], c = outline[next];
                if (Cross(b - a, c - a) * direction <= 0.000001f)
                    continue;

                bool containsPoint = false;
                for (int candidate = 0; candidate < count; candidate++)
                {
                    int other = remaining[candidate];
                    if (other == previous || other == current || other == next)
                        continue;
                    Vector2 p = outline[other];
                    if (Cross(b - a, p - a) * direction >= 0f &&
                        Cross(c - b, p - b) * direction >= 0f &&
                        Cross(a - c, p - c) * direction >= 0f)
                    {
                        containsPoint = true;
                        break;
                    }
                }
                if (!containsPoint)
                    return index;
            }

            return -1;
        }

        private void DrawFeatheredRectangle(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    Color tint = color;
                    if (x == 0 || x == 3 || y == 0 || y == 3)
                        tint.a = 0f;
                    AddVertex(mesh, rect, new Vector2(GridEdge(x), GridEdge(y)), tint);
                }
            }
            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 3; x++)
                {
                    int vertex = y * 4 + x;
                    mesh.AddTriangle(vertex, vertex + 4, vertex + 5);
                    mesh.AddTriangle(vertex, vertex + 5, vertex + 1);
                }
            }
        }

        private float GridEdge(int index) => index == 0 ? 0f : index == 1 ? feather : index == 2 ? 1f - feather : 1f;

        private void AddVertex(VertexHelper mesh, Rect rect, Vector2 point, Color tint)
        {
            Rect uv = uvRect;
            var position = new Vector2(rect.x + rect.width * point.x, rect.y + rect.height * point.y);
            var sample = new Vector2(uv.x + uv.width * point.x, uv.y + uv.height * point.y);
            mesh.AddVert(position, tint, sample);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
