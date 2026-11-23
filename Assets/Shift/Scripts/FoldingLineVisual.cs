using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class FoldingLineVisual : MonoBehaviour
    {
        [Header("상자와 컨베이어")]
        [SerializeField, Tooltip("상자 본체입니다. 씬에서 지정한 위치가 대기 화면에 사용됩니다.")]
        private Transform box;

        [SerializeField, Tooltip("상자가 이동을 시작하는 위치입니다.")]
        private Transform boxEntry;

        [SerializeField, Tooltip("상자가 컨베이어를 빠져나가는 위치입니다.")]
        private Transform boxExit;

        [SerializeField, Tooltip("왼쪽 날개 회전축입니다. 닫힌 자세가 되도록 날개 메시를 피벗 안쪽에 배치합니다.")]
        private Transform leftHinge;

        [SerializeField, Tooltip("오른쪽 날개 회전축입니다.")]
        private Transform rightHinge;

        [SerializeField, Tooltip("누르고 있는 동안 앞에서 뒤로 길어지는 테이프입니다.")]
        private Transform tape;

        [SerializeField, Tooltip("컨베이어 위에서 일정 간격으로 반복되는 가로 줄의 부모 오브젝트입니다.")]
        private Transform slats;

        [SerializeField, Min(0.01f), Tooltip("벨트 줄 사이의 씬 단위 간격입니다.")]
        private float slatSpacing = 0.58f;

        [SerializeField, Range(90, 180), Tooltip("열린 날개의 각도입니다. 180도에 가까울수록 좌우로 넓게 펼쳐집니다.")]
        private float openAngle = 145f;

        [Header("판정 연출")]
        [SerializeField, Tooltip("판정 실패 시 색이 바뀌는 왼쪽 날개 메시입니다.")]
        private MeshRenderer leftFlap;

        [SerializeField, Tooltip("판정 실패 시 색이 바뀌는 오른쪽 날개 메시입니다.")]
        private MeshRenderer rightFlap;

        [SerializeField, Tooltip("테이프의 색을 표시하는 메시입니다.")]
        private MeshRenderer tapeSurface;

        [SerializeField, Tooltip("최근 상자의 납품 결과를 색으로 표시하는 작업대 신호등입니다.")]
        private MeshRenderer signal;

        [SerializeField, Tooltip("실패한 날개나 테이프, 반려 신호등에 쓰는 색입니다.")]
        private Color failureColor = new Color(0.95f, 0.32f, 0.28f);

        [SerializeField, Tooltip("납품 신호등에 쓰는 색입니다.")]
        private Color successColor = new Color(0.31f, 0.84f, 0.63f);

        [SerializeField, Tooltip("임시 종이공예 작업대의 상태별 그림을 표시합니다.")]
        private TrialWorkstation trialWorkstation;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock tint;
        private Vector3 previewPosition;
        private Vector3 slatStart;
        private Vector3 tapeScale;
        private Quaternion previewRotation;

        internal bool InitializeDisplay()
        {
            if (box == null || boxEntry == null || boxExit == null || leftHinge == null || rightHinge == null
                || tape == null || slats == null || leftFlap == null || rightFlap == null || tapeSurface == null || signal == null)
            {
                Debug.LogError("상자, 날개, 테이프와 컨베이어의 씬 참조를 확인해 주세요.", this);
                return false;
            }

            previewPosition = box.position;
            previewRotation = box.rotation;
            tapeScale = tape.localScale;
            slatStart = slats.localPosition;
            tint = new MaterialPropertyBlock();
            return true;
        }

        internal void Present(BoxFoldingRun run, int boxIndex, double time, bool preview)
        {
            if (trialWorkstation != null)
            {
                trialWorkstation.Present(run, boxIndex, time, preview);
                return;
            }

            float progress = preview ? 0f : run.BoxProgress(boxIndex, time);
            Vector3 position = preview ? previewPosition : Vector3.Lerp(boxEntry.position, boxExit.position, progress);
            float reject = run.ResultAt(boxIndex) == BoxResult.Rejected ? Mathf.InverseLerp(0.83f, 1f, progress) : 0f;
            position.y += Mathf.Sin(reject * Mathf.PI) * 0.42f;
            box.SetPositionAndRotation(position, previewRotation * Quaternion.Euler(0, 0, 28f * reject));

            float beltShift = preview ? 0f : Mathf.Repeat((float)time * 1.65f, Mathf.Max(0.01f, slatSpacing));
            slats.localPosition = slatStart - Vector3.right * beltShift;

            BoxPattern pattern = run.PatternAt(boxIndex);
            FoldingBeat left = run.BeatAt(boxIndex, pattern == BoxPattern.LeftOpen ? 1 : 0);
            FoldingBeat right = run.BeatAt(boxIndex, 1);
            UpdateFlap(leftHinge, leftFlap, left, pattern is BoxPattern.BothOpen or BoxPattern.LeftOpen, openAngle, time);
            UpdateFlap(rightHinge, rightFlap, right, pattern is BoxPattern.BothOpen or BoxPattern.RightOpen, -openAngle, time);

            FoldingBeat press = run.BeatAt(boxIndex, 2);
            FoldingBeat release = run.BeatAt(boxIndex, 3);
            float length = release.HasInput ? 1f : 0f;
            if (press.HasInput && !release.HasInput)
            {
                int beat = boxIndex * BoxFoldingRun.BeatsPerBox + 2;
                float hold = Mathf.Clamp01((float)((time - press.InputTime) / run.BeatLengthAt(beat)));
                length = Mathf.Lerp(0.1f, 0.85f, hold);
            }

            tape.localScale = new Vector3(tapeScale.x, tapeScale.y, tapeScale.z * length);
            SetTint(tapeSurface, Failed(press) || Failed(release) ? failureColor : null);

            int completed = run.Delivered + run.Rejected;
            if (completed == 0)
            {
                SetTint(signal, null);
                return;
            }

            BoxResult outcome = run.ResultAt(completed - 1);
            SetTint(signal, outcome == BoxResult.Rejected ? failureColor : successColor);
        }

        private void UpdateFlap(Transform hinge, MeshRenderer surface, FoldingBeat beat, bool startsOpen, float angle, double time)
        {
            float fold = startsOpen ? 0f : 1f;
            if (startsOpen && beat.HasInput)
                fold = Mathf.SmoothStep(0, 1, (float)((time - beat.InputTime) / 0.12));

            hinge.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(angle, 0, fold));
            SetTint(surface, startsOpen && Failed(beat) ? failureColor : null);
        }

        private static bool Failed(FoldingBeat beat) => beat.HasInput && !beat.Passed;

        private void SetTint(MeshRenderer surface, Color? color)
        {
            if (!color.HasValue)
            {
                surface.SetPropertyBlock(null);
                return;
            }

            tint.Clear();
            tint.SetColor(ColorId, color.Value);
            surface.SetPropertyBlock(tint);
        }
    }
}
