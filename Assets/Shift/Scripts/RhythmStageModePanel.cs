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
        private bool hardMode;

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
