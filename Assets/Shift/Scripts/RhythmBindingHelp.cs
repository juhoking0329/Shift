using UnityEngine;
using UnityEngine.EventSystems;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmBindingHelp : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private GameObject bubble;

        public void OnPointerEnter(PointerEventData eventData) => bubble.SetActive(true);
        public void OnPointerExit(PointerEventData eventData) => bubble.SetActive(false);
        private void OnDisable()
        {
            if (bubble != null) bubble.SetActive(false);
        }
    }
}
