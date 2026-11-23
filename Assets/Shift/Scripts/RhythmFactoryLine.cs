using UnityEngine;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryLine : MonoBehaviour
    {
        [SerializeField, Tooltip("벨트 위에서 이동할 상자와 제자리에서 일할 작업자입니다.")]
        private RectTransform[] parcels, workers;
        [SerializeField, Min(1f), Tooltip("상자 하나가 벨트를 끝까지 통과하는 시간입니다. 단위는 초입니다.")]
        private float cycleSeconds = 12f;
        [SerializeField, Tooltip("선택하면 상자가 오른쪽에서 왼쪽으로 이동합니다.")]
        private bool reverse;
        private RectTransform line;
        private Quaternion[] workerRotation;
        private Vector3[] workerScale;
        private double started;

        private void Awake()
        {
            line = (RectTransform)transform;
            workerRotation = new Quaternion[workers.Length];
            workerScale = new Vector3[workers.Length];
            for (int i = 0; i < workers.Length; i++)
            {
                workerRotation[i] = workers[i].localRotation;
                workerScale[i] = workers[i].localScale;
            }
        }

        private void OnEnable() => started = Time.unscaledTimeAsDouble;

        private void LateUpdate()
        {
            float elapsed = (float)(Time.unscaledTimeAsDouble - started);
            float travel = elapsed / Mathf.Max(1f, cycleSeconds);
            for (int i = 0; i < parcels.Length; i++)
            {
                RectTransform parcel = parcels[i];
                float phase = Mathf.Repeat(travel + (i + .55f) / parcels.Length, 1f);
                float distance = line.rect.width + parcel.rect.width;
                Vector2 position = parcel.anchoredPosition;
                position.x = ((reverse ? 1f - phase : phase) - .5f) * distance;
                parcel.anchoredPosition = position;
                parcel.localRotation = Quaternion.Euler(0f, 0f, 1.1f * Mathf.Sin(phase * 65f + i));
            }
            for (int i = 0; i < workers.Length; i++)
            {
                float beat = elapsed * Mathf.PI * 1.8f + i * 2.4f + (reverse ? 1.1f : 0f);
                float lean = Mathf.Sin(beat);
                workers[i].localRotation = workerRotation[i] * Quaternion.Euler(0f, 0f, lean * 3.2f);
                workers[i].localScale = Vector3.Scale(workerScale[i], new Vector3(1f - .013f * lean, 1f + .031f * lean, 1f));
            }
        }
    }
}
