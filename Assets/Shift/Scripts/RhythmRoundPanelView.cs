using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmRoundPanelView : MonoBehaviour
    {
        [SerializeField, Tooltip("일시정지, 재개와 튜토리얼 결과에 표시할 제목, 설명, 조작 안내입니다.")]
        private Text modeTitle, modeDetail, modeKeys;

        internal void Present(string title, string detail, string keys)
        {
            modeTitle.text = title;
            modeDetail.text = detail;
            modeKeys.text = keys;
        }
    }
}
