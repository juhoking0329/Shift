using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmRoundPanelView : MonoBehaviour
    {
        [SerializeField, Tooltip("일시정지, 재개와 튜토리얼 결과에 표시할 제목, 설명, 조작 안내입니다.")]
        private Text modeTitle, modeDetail, modeKeys;

        [SerializeField, Tooltip("일시정지와 재개 카운트다운에 표시할 종이 표식입니다.")]
        private GameObject pauseSeal, resumeSeal;

        internal void Present(FoldingMode mode, string title, string detail, string keys)
        {
            if (pauseSeal != null) pauseSeal.SetActive(mode == FoldingMode.Paused);
            if (resumeSeal != null) resumeSeal.SetActive(mode == FoldingMode.Resuming);
            modeTitle.text = title;
            bool showDetail = mode == FoldingMode.Results && !string.IsNullOrEmpty(detail);
            if (showDetail) modeDetail.text = detail;
            modeDetail.gameObject.SetActive(showDetail);
            modeKeys.text = keys;
        }
    }
}
