using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(Mask))]
    public sealed class RhythmWindowPanes : MaskableGraphic
    {
        [SerializeField, Tooltip("구름 앞에 있는 창문 아트의 Rect Transform입니다.")]
        private RectTransform windowArtwork;
        [SerializeField, Tooltip("아트에서 빛이 드는 유리 칸의 범위입니다. 왼쪽 아래를 (0, 0), 오른쪽 위를 (1, 1)로 지정합니다.")]
        private Rect[] panes;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (windowArtwork == null || panes == null)
                return;

            Rect art = windowArtwork.rect;
            Matrix4x4 toMask = rectTransform.worldToLocalMatrix * windowArtwork.localToWorldMatrix;
            foreach (Rect pane in panes)
            {
                Vector2 min = Rect.NormalizedToPoint(art, pane.min);
                Vector2 max = Rect.NormalizedToPoint(art, pane.max);
                int first = mesh.currentVertCount;
                mesh.AddVert(toMask.MultiplyPoint3x4(min), color, Vector2.zero);
                mesh.AddVert(toMask.MultiplyPoint3x4(new Vector2(min.x, max.y)), color, Vector2.zero);
                mesh.AddVert(toMask.MultiplyPoint3x4(max), color, Vector2.zero);
                mesh.AddVert(toMask.MultiplyPoint3x4(new Vector2(max.x, min.y)), color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first + 2, first + 3, first);
            }
        }
    }
}
