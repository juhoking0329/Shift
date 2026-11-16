using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class RhythmArtworkSlot : MonoBehaviour
    {
        [SerializeField, Tooltip("이 자리에 표시할 스프라이트입니다. 비워 두면 아래 레이아웃과 글자가 보입니다.")]
        private Sprite artwork;

        [SerializeField, Tooltip("아트가 없을 때 보여 줄 제목이나 자리 표시 요소입니다.")]
        private GameObject fallback;

        private Image graphic;

        private void OnEnable()
        {
            graphic = GetComponent<Image>();
            Refresh();
        }

        private void Update()
        {
            if (!Application.IsPlaying(gameObject))
                Refresh();
        }

        private void Refresh()
        {
            if (graphic.sprite != artwork)
                graphic.sprite = artwork;
            if (graphic.enabled != (artwork != null))
                graphic.enabled = artwork != null;
            if (fallback != null && fallback.activeSelf != (artwork == null))
                fallback.SetActive(artwork == null);
        }
    }
}
