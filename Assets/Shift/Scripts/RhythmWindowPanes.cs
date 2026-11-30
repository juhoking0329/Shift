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

        [SerializeField, Tooltip("유리 칸 안에서 가로로 움직이는 구름 띠입니다.")]
        private RectTransform cloudStrip;
        [SerializeField, Tooltip("초당 이동량입니다. 창문 폭을 1로 봅니다.")]
        private float cloudSpeed;
        [SerializeField, Min(0.01f), Tooltip("구름 무늬가 한 번 반복되는 폭입니다. 창문 폭을 1로 봅니다.")]
        private float cloudRepeatWidth = 1f;
        [SerializeField, Range(0f, 1f), Tooltip("구름 띠가 이동을 시작하는 위치입니다. 창문 폭을 1로 봅니다.")]
        private float cloudPhase;

        private Vector2 cloudRestPosition;
        private double cloudStartedAt;
        [SerializeField, Tooltip("밤에 별이 있는 파노라마가 비쳐 보이도록 숨기는 낮 하늘입니다.")]
        private GameObject daySky;
        [SerializeField, Tooltip("밤하늘에서 움직이는 구름의 색입니다.")]
        private Color nightCloudTint = new Color32(111, 127, 182, 220);
        [SerializeField, Tooltip("밤 배경의 창틀 안쪽에 맞춘 유리 칸입니다. 창문 로컬 비율입니다.")]
        private Rect[] nightPanes;
        private bool night;

        internal void SetNight(bool enabled)
        {
            night = enabled;
            daySky.SetActive(!night);
            foreach (Transform cloud in cloudStrip)
                cloud.GetComponent<RawImage>().canvasRenderer.SetColor(night ? nightCloudTint : Color.white);
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (cloudStrip == null || !Application.isPlaying)
                return;

            cloudRestPosition = cloudStrip.anchoredPosition;
            cloudStartedAt = Time.unscaledTimeAsDouble;
        }

        protected override void OnDisable()
        {
            if (cloudStrip != null && Application.isPlaying)
                cloudStrip.anchoredPosition = cloudRestPosition;
            base.OnDisable();
        }

        private void LateUpdate()
        {
            if (cloudStrip == null || !Application.isPlaying)
                return;

            double travel = (Time.unscaledTimeAsDouble - cloudStartedAt) * cloudSpeed;
            float offset = Mathf.Repeat(cloudPhase + (float)(travel % cloudRepeatWidth), cloudRepeatWidth);
            cloudStrip.anchoredPosition = cloudRestPosition + Vector2.right * (offset * rectTransform.rect.width);
        }


        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (windowArtwork == null || panes == null)
                return;

            Rect art = windowArtwork.rect;
            Matrix4x4 toMask = rectTransform.worldToLocalMatrix * windowArtwork.localToWorldMatrix;
            foreach (Rect pane in night ? nightPanes : panes)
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
