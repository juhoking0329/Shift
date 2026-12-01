using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryTraffic : MonoBehaviour
    {
        [Serializable]
        private sealed class Worker
        {
            public RawImage artwork;
            public RhythmSpriteSheet frames;
            [Tooltip("초당 이동하는 파노라마 너비의 비율입니다.")]
            public float speed;
            [Tooltip("걷기 또는 달리기 시트의 초당 프레임 수입니다.")]
            public float framesPerSecond;
            [Tooltip("오브젝트마다 다른 출발 위치를 정합니다.")]
            public float phase;
            public bool frontLane, rearOnly;
        }

        [SerializeField, Tooltip("아래로 갈수록 앞에 표시되는 세 이동선의 작업자입니다.")]
        private Worker[] workers;
        [SerializeField, Tooltip("메인메뉴에서 지정된 작업자 위치 중 앞뒤 한 명씩과 선택적으로 한 명을 표시합니다.")]
        private bool randomizeMenuWorkers;
        [SerializeField, Tooltip("한 방향으로 이동한 뒤 화면 밖에서 다음 이동을 시작합니다.")]
        private bool loopOffscreen;
        private int visibleWorkers;
        private int[] appearanceOrder;
        private bool nightShift;

        internal void SetNightShift(bool enabled)
        {
            nightShift = enabled;
            for (int index = 0; index < workers.Length; index++)
                workers[index].artwork.enabled = IsOnShift(index);
        }

        // Each lane has four workers. Keep a walker and a runner moving in opposite directions.
        private bool IsOnShift(int index) => !nightShift || index % 4 is 0 or 3;

        private void OnEnable()
        {
            visibleWorkers = workers.Length;
            if (!randomizeMenuWorkers) return;

            visibleWorkers = UnityEngine.Random.Range(2, workers.Length + 1);
            appearanceOrder ??= new int[workers.Length];
            for (int index = 0; index < workers.Length; index++)
            {
                appearanceOrder[index] = index;
                workers[index].artwork.enabled = index < visibleWorkers;
                workers[index].phase = (index + UnityEngine.Random.Range(0f, 0.5f)) / workers.Length;
            }
            for (int index = workers.Length - 1; index > 0; index--)
            {
                int other = UnityEngine.Random.Range(0, index + 1);
                (appearanceOrder[index], appearanceOrder[other]) = (appearanceOrder[other], appearanceOrder[index]);
            }
            for (int index = 0; index < workers.Length; index++)
            {
                if (!workers[index].frontLane || !workers[appearanceOrder[index]].rearOnly) continue;
                for (int rear = 0; rear < workers.Length; rear++)
                {
                    if (workers[rear].frontLane || workers[appearanceOrder[rear]].rearOnly) continue;
                    (appearanceOrder[index], appearanceOrder[rear]) = (appearanceOrder[rear], appearanceOrder[index]);
                    break;
                }
            }
        }

        private const float Left = 0.07f;
        private const float Right = 0.97f;
        private const float TurnSeconds = 0.32f;

        private void LateUpdate()
        {
            double now = Time.unscaledTimeAsDouble;
            for (int index = 0; index < visibleWorkers; index++)
            {
                Worker worker = workers[index];
                if (!IsOnShift(index)) continue;
                RhythmSpriteSheet frames = randomizeMenuWorkers ? workers[appearanceOrder[index]].frames : worker.frames;
                RectTransform actor = worker.artwork.rectTransform;
                float width = ((RectTransform)actor.parent).rect.width;
                int frameCount = frames.LastFrame + 1;
                float frameTime = (float)(now * worker.framesPerSecond % frameCount);
                int frame = (int)frameTime;
                if (loopOffscreen)
                {
                    float margin = (Mathf.Max(actor.pivot.x, 1f - actor.pivot.x) * actor.rect.width + 8f) / Mathf.Max(1f, width);
                    float distance = 1f + 2f * margin;
                    float travelProgress = Mathf.Repeat((float)(now * worker.speed / distance % 1d) + worker.phase, 1f);
                    bool facesLeft = index % 2 != 0;
                    float loopX = -margin + distance * (facesLeft ? 1f - travelProgress : travelProgress);
                    Vector2 loopPosition = actor.anchoredPosition;
                    loopPosition.x = (loopX - actor.anchorMin.x) * width;
                    loopPosition.y = 2.5f * (1f - Mathf.Cos(frameTime * (4f * Mathf.PI / frameCount)));
                    actor.anchoredPosition = loopPosition;
                    frames.Show(worker.artwork, frame, facesLeft);
                    continue;
                }

                float oneWay = (Right - Left) / worker.speed;
                float leg = oneWay + TurnSeconds;
                float t = (float)((now + worker.phase * leg * 2f) % (2f * leg));
                bool leftward = t >= leg;
                if (leftward) t -= leg;
                float travel = Mathf.Clamp01(t / oneWay);
                float x = leftward ? Mathf.Lerp(Right, Left, travel) : Mathf.Lerp(Left, Right, travel);
                float flip = Mathf.Cos(Mathf.PI * Mathf.InverseLerp(oneWay, leg, t));
                float facing = leftward ? -flip : flip;

                Vector2 position = actor.anchoredPosition;
                position.x = (x - actor.anchorMin.x) * width;
                actor.anchoredPosition = position;
                actor.localScale = new Vector3(Mathf.Max(0.03f, Mathf.Abs(facing)), 1f, 1f);
                frames.Show(worker.artwork, frame, facing < 0f);
            }
        }
    }
}
