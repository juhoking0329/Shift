using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RhythmArtworkSlot : MonoBehaviour
    {
        [SerializeField, Tooltip("이 자리에 표시할 스프라이트입니다. 비워 두면 기존 도형이나 글자를 사용합니다.")]
        private Sprite artwork;

        [SerializeField, Tooltip("스프라이트가 비어 있을 때 표시할 임시 오브젝트입니다.")]
        private GameObject fallback;

        private Image graphic;
        private SpriteRenderer worldGraphic;

        private void OnEnable()
        {
            TryGetComponent(out graphic);
            TryGetComponent(out worldGraphic);
            Refresh();
        }

        internal void SetArtwork(Sprite sprite)
        {
            artwork = sprite;
            Refresh();
        }

        private void Update()
        {
            if (!Application.IsPlaying(gameObject))
                Refresh();
        }

        private void Refresh()
        {
            bool hasArtwork = artwork != null;
            if (graphic != null)
            {
                if (graphic.sprite != artwork)
                    graphic.sprite = artwork;
                if (graphic.enabled != hasArtwork)
                    graphic.enabled = hasArtwork;
            }
            if (worldGraphic != null)
            {
                if (worldGraphic.sprite != artwork)
                    worldGraphic.sprite = artwork;
                if (worldGraphic.enabled != hasArtwork)
                    worldGraphic.enabled = hasArtwork;
            }
            if (fallback != null && fallback.activeSelf == hasArtwork)
                fallback.SetActive(!hasArtwork);
        }
    }
}
