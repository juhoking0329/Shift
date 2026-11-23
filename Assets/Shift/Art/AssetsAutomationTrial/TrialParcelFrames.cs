using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class TrialParcelFrames : MonoBehaviour
    {
        [SerializeField, Tooltip("오프닝 또는 시작 버튼의 상자를 표시합니다.")]
        private RawImage image;
        [SerializeField, Tooltip("닫힘, 세움, 열림 순서로 정렬된 상자 그림입니다.")]
        private Texture[] frames;

        internal void Present(float openness)
        {
            image.texture = frames[openness < 0.27f ? 0 : openness < 0.72f ? 1 : 2];
        }
    }
}
