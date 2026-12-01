using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
    public sealed class RhythmStageModePanel : Button
    {
        [Serializable]
        private struct Artwork
        {
            public Texture idle, hover, pressed;
        }

        [SerializeField] private Artwork easy, hard;
        [SerializeField, Tooltip("버튼 아래에 2초간 표시할 난이도 변경 안내입니다.")]
        private Text hint;
        private string easyHint, hardHint;
        private bool hardMode;
        private double hintStartedAt;

        internal void SetHints(string easyText, string hardText, Font font)
        {
            if (hint == null) return;
            easyHint = easyText;
            hardHint = hardText;
            hint.font = font;
            // The two boards fit different pieces of the panorama. Their lettering uses one size.
            Vector3 boardScale = transform.localScale;
            hint.rectTransform.localScale = new Vector3(1f / boardScale.x, 1f / boardScale.y, 1f);
            hint.text = hardMode ? hardHint : easyHint;
        }

        internal void ShowHint()
        {
            if (hint == null) return;
            hint.text = hardMode ? hardHint : easyHint;
            hintStartedAt = Time.unscaledTimeAsDouble;
            hint.canvasRenderer.SetAlpha(1f);
            hint.enabled = true;
        }

        private void Update()
        {
            if (!Application.isPlaying || hint == null || !hint.enabled) return;
            float elapsed = (float)(Time.unscaledTimeAsDouble - hintStartedAt);
            hint.canvasRenderer.SetAlpha(1f - Mathf.InverseLerp(1.6f, 2f, elapsed));
            if (elapsed >= 2f) hint.enabled = false;
        }

        protected override void OnDisable()
        {
            if (Application.isPlaying && hint != null) hint.enabled = false;
            base.OnDisable();
        }

        internal void SetHardMode(bool enabled)
        {
            hardMode = enabled;
            DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (!(targetGraphic is RawImage display)) return;
            Artwork frames = hardMode ? hard : easy;
            display.texture = state switch
            {
                SelectionState.Pressed => frames.pressed,
                SelectionState.Highlighted or SelectionState.Selected => frames.hover,
                _ => frames.idle
            };
        }
    }
}
