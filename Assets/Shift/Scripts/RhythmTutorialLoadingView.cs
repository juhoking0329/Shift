using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTutorialLoadingView : MonoBehaviour
    {
        [SerializeField, Tooltip("튜토리얼 로딩의 이름과 진행 바입니다.")]
        private Text loadingStage;
        [SerializeField] private Image loadingProgress;

        internal void ShowLoading(string stage, float fraction)
        {
            loadingStage.text = stage;
            loadingProgress.rectTransform.localScale = new Vector3(Mathf.Clamp01(fraction), 1f, 1f);
        }

    }
}
