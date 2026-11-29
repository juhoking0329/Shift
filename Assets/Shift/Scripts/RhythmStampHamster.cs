using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmStampHamster : MonoBehaviour
    {
        [SerializeField, Tooltip("도장을 들고 있는 햄스터와 카메라가 이동시키는 공장 경로입니다.")]
        private RawImage artwork;
        [SerializeField] private RectTransform route;
        [SerializeField] private RhythmSpriteSheet idleFrames, runFrames, stampFrames;
        [SerializeField, Min(0f), Tooltip("카메라가 움직이기 시작한 뒤 햄스터가 출발하기까지 기다리는 시간입니다. 단위는 초입니다.")]
        private float followDelay = 0.5f;
        [SerializeField, Min(1f), Tooltip("햄스터의 뛰는 속도입니다. 단위는 초당 UI 픽셀입니다.")]
        private float runSpeed = 960f;
        [SerializeField, Tooltip("도장이 찍히는 프레임에서 스프라이트 왼쪽 아래를 기준으로 한 인장 접점입니다.")]
        private Vector2 stampContact = new Vector2(0.82f, 0.43f);

        private const float IdleRate = 10f;
        private const float RunRate = 21f;
        private const float WallRate = 24f;
        private const int ImpactFrame = 14;
        private RectTransform actor, viewport;
        private Vector2 home, factoryPosition;
        private float previousRouteX;
        private double cameraMoveStartedAt;
        private bool cameraWasMoving;
        private bool stamping;
        private bool lookingLeft;
        private Vector3? pinnedRoutePosition;

        private void Awake()
        {
            actor = artwork.rectTransform;
            viewport = (RectTransform)actor.parent;
            home = actor.anchoredPosition;
        }

        private void OnEnable()
        {
            ResetAtHome();
            stamping = false;
            lookingLeft = false;
            idleFrames.Show(artwork, 0);
        }

        private void LateUpdate()
        {
            if (stamping) return;
            if (pinnedRoutePosition is Vector3 pinnedPosition)
            {
                actor.position = route.TransformPoint(pinnedPosition);
                ShowPose(moving: false);
                return;
            }

            double now = Time.unscaledTimeAsDouble;
            float routeX = route.anchoredPosition.x;
            bool cameraMoving = routeX != previousRouteX;
            if (cameraMoving && !cameraWasMoving && now - cameraMoveStartedAt >= followDelay)
                cameraMoveStartedAt = now;
            cameraWasMoving = cameraMoving;
            previousRouteX = routeX;

            Vector2 cameraOffset = Vector2.right * routeX;
            actor.anchoredPosition = factoryPosition + cameraOffset;
            if (now - cameraMoveStartedAt < followDelay)
            {
                ShowPose(moving: false);
                return;
            }

            MoveTowards(home);
            factoryPosition = actor.anchoredPosition - cameraOffset;
        }

        internal void HoldOnRoute() => pinnedRoutePosition ??= route.InverseTransformPoint(actor.position);

        internal void ResumeFollowing()
        {
            if (pinnedRoutePosition is not Vector3 pinnedPosition) return;
            actor.position = route.TransformPoint(pinnedPosition);
            pinnedRoutePosition = null;
            ResetCameraTracking();
        }

        internal void ResetAtHome()
        {
            pinnedRoutePosition = null;
            actor.anchoredPosition = home;
            ResetCameraTracking();
        }

        private void ResetCameraTracking()
        {
            previousRouteX = route.anchoredPosition.x;
            factoryPosition = actor.anchoredPosition - Vector2.right * previousRouteX;
            cameraMoveStartedAt = double.NegativeInfinity;
            cameraWasMoving = false;
        }

        internal IEnumerator Stamp(RectTransform target, Action impact)
        {
            stamping = true;
            try
            {
                Vector2 destination = StampPosition(target);
                while (Vector2.Distance(actor.anchoredPosition, destination) > 1f)
                {
                    MoveTowards(destination);
                    yield return null;
                    destination = StampPosition(target);
                }

                lookingLeft = false;
                for (int frame = 0; frame <= stampFrames.LastFrame; frame++)
                {
                    actor.anchoredPosition = StampPosition(target);
                    stampFrames.Show(artwork, frame);
                    if (frame == Mathf.Min(ImpactFrame, stampFrames.LastFrame))
                        impact?.Invoke();
                    yield return new WaitForSecondsRealtime(1f / WallRate);
                }

                while (Vector2.Distance(actor.anchoredPosition, home) > 1f)
                {
                    MoveTowards(home);
                    yield return null;
                }
                actor.anchoredPosition = home;
            }
            finally
            {
                ResetCameraTracking();
                stamping = false;
            }
        }

        private Vector2 StampPosition(RectTransform target)
        {
            Vector2 point = viewport.InverseTransformPoint(target.position);
            Vector2 origin = viewport.rect.min;
            Vector2 contact = Rect.NormalizedToPoint(actor.rect, stampContact);
            return point - origin - contact;
        }

        private void MoveTowards(Vector2 destination)
        {
            Vector2 before = actor.anchoredPosition;
            Vector2 after = Vector2.MoveTowards(before, destination, runSpeed * Time.unscaledDeltaTime);
            actor.anchoredPosition = after;
            bool moving = (after - before).sqrMagnitude > 0.001f;
            if (Mathf.Abs(after.x - before.x) > 0.03f)
                lookingLeft = after.x < before.x;
            ShowPose(moving);
        }

        private void ShowPose(bool moving)
        {
            RhythmSpriteSheet frames = moving ? runFrames : idleFrames;
            double frame = Time.unscaledTimeAsDouble * (moving ? RunRate : IdleRate);
            frames.Show(artwork, (int)(frame % (frames.LastFrame + 1)), moving && lookingLeft);
        }
    }
}
