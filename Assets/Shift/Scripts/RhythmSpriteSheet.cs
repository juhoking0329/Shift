using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [Serializable]
    internal struct RhythmSpriteSheet
    {
        [SerializeField] private Texture2D texture;
        [SerializeField, Min(1)] private int columns, rows;

        public bool IsAvailable => texture != null && columns > 0 && rows > 0;
        public int LastFrame => columns * rows - 1;

        public void Show(RawImage image, int frame, bool mirrored = false)
        {
            if (image == null)
                return;

            image.enabled = IsAvailable && frame >= 0;
            if (!image.enabled)
                return;

            frame = Mathf.Min(frame, LastFrame);
            float width = 1f / columns;
            float height = 1f / rows;
            float insetX = 0.5f / texture.width;
            float insetY = 0.5f / texture.height;
            float left = frame % columns * width + insetX;
            float bottom = 1f - (frame / columns + 1) * height + insetY;
            float sampleWidth = width - 2f * insetX;
            image.texture = texture;
            image.uvRect = new Rect(mirrored ? left + sampleWidth : left, bottom,
                mirrored ? -sampleWidth : sampleWidth, height - 2f * insetY);
        }

        public void ShowProgress(RawImage image, float progress) =>
            Show(image, Mathf.RoundToInt(Mathf.Clamp01(progress) * LastFrame));
    }
}
