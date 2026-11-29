using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmTutorialLoadingView : MonoBehaviour
    {
        [SerializeField, Tooltip("상자 뚜껑과 테이프, 커터칼을 움직이는 컴포넌트입니다.")]
        private RhythmStageBoxView cover;
        [SerializeField, Tooltip("상자가 열리기 전까지 뚜껑 위에 표시하는 로딩 문구입니다.")]
        private GameObject loadingText;
        [SerializeField, Tooltip("튜토리얼 로딩에 이름을 쓰는 곳입니다.")]
        private Text loadingStage;

        internal void Bind() => cover.Bind();

        internal void Prepare(string stage)
        {
            loadingStage.text = stage;
            loadingText.SetActive(true);
            cover.ResetCover(true);
            cover.ResetCutter(atTapeStart: true);
        }

        internal IEnumerator CutTape(System.Action cutStarted = null) => cover.CutTape(approachTape: false, cutStarted: cutStarted);

        internal IEnumerator Open()
        {
            loadingText.SetActive(false);
            yield return cover.OpenCover();
        }
    }
}
