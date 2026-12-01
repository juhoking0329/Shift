using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmLightUnlock : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField, Tooltip("전등 클릭으로 모든 스테이지와 음악 감상을 해금하는 QA 기능을 켭니다.")]
        private bool unlockEnabled = true;
        [SerializeField, Min(1), Tooltip("해금에 필요한 왼쪽 마우스 클릭 횟수입니다. 단위는 회입니다.")]
        private int requiredClicks = 13;
        [SerializeField, Tooltip("배경 전등 위에 배치한 투명 클릭 영역입니다.")]
        private Graphic clickArea;
        [SerializeField, Tooltip("해금 성공 시 표시하는 전구 점등 그림입니다.")]
        private Graphic glow;
        [SerializeField, Range(0f, 1f), Tooltip("해금 성공 시 점등 그림의 불투명도입니다. 단위는 0에서 1 사이 비율입니다.")]
        private float glowOpacity = 0.8f;

        private BoxFoldingPrototype game;
        private int clickCount;
        private bool unlocked;

        internal void Bind(BoxFoldingPrototype owner)
        {
            game = owner;
            ResetClicks();
        }

        private void OnEnable() => ResetClicks();

        private void OnDisable() => ResetClicks();

        private void Update()
        {
            if (clickArea == null) return;
            bool available = IsAvailable;
            clickArea.raycastTarget = available;
            if (!available) ResetClicks();
        }

        internal void ResetClicks()
        {
            clickCount = 0;
            unlocked = false;
            if (clickArea != null) clickArea.raycastTarget = false;
            if (glow != null) glow.enabled = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || !IsAvailable || unlocked || eventData.button != PointerEventData.InputButton.Left)
                return;

            clickCount++;
            if (clickCount < Mathf.Max(1, requiredClicks)) return;
            if (!game.UnlockFromLight(out bool reduceFlash)) return;

            unlocked = true;
            if (glow == null) return;
            Color shade = glow.color;
            shade.a = reduceFlash ? glowOpacity * 0.65f : glowOpacity;
            glow.color = shade;
            glow.enabled = true;
        }

        private bool IsAvailable => Debug.isDebugBuild && unlockEnabled && game != null && game.CanUnlockFromLight;
    }
}
