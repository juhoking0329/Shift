using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryView : MonoBehaviour
    {
        [SerializeField, Tooltip("종이 공장 화면과 스테이지 길이 움직이는 프레임입니다.")]
        private RectTransform viewport, route, modules;
        [SerializeField, Min(1f), Tooltip("다음 스테이지 카드를 배치하는 가로 간격입니다. 1920×1080 기준 픽셀입니다.")]
        private float stageSpacing = 690f;
        [SerializeField, Tooltip("스테이지 길이 움직이기 시작하는 캐릭터의 X 위치입니다. 화면 중심을 0으로 봅니다.")]
        private float cameraLead = -265f;
        [SerializeField, Min(0.01f), Tooltip("종이 공장 길이 캐릭터를 따라가는 속도입니다.")]
        private float cameraFollow = 6.5f;

        [SerializeField, Tooltip("종이 작업자와 출구 위치입니다.")]
        private RectTransform player, exitApproach, exitBehind, exitTarget;
        [SerializeField] private CanvasGroup playerVisibility;
        [SerializeField, Tooltip("대기 중 작업자, 선택한 작업자와 선택 표시입니다.")]
        private GameObject idlePose, selectedPose;
        [SerializeField] private Text playerSelection;
        [SerializeField, Min(1f), Tooltip("작업자가 걸어가는 초당 거리입니다. 1920×1080 기준 픽셀입니다.")]
        private float walkSpeed = 720f;

        [SerializeField] private Text rank, tutorialShortcut;
        [SerializeField] private Button tutorial;
        [SerializeField, Tooltip("로딩과 결과 사원증에 적을 이름입니다. 빈칸이면 현지화된 기본 이름을 씁니다.")]
        private string playerNickname;

        private RhythmFactoryStage[] stages;
        private Vector2 playerStart, routeStart;
        private Vector3 playerScale;
        private Quaternion playerRotation;
        private int focusedStage;

        internal string PlayerName(RhythmWords words) =>
            string.IsNullOrWhiteSpace(playerNickname) ? words.Get("factory.player") : playerNickname.Trim();

        internal bool Initialize(int stageCount, Action openTutorial)
        {
            var authored = modules.GetComponentsInChildren<RhythmFactoryStage>(true);
            if (authored.Length == 0)
                return false;

            playerStart = player.anchoredPosition;
            playerScale = player.localScale;
            playerRotation = player.localRotation;
            routeStart = route.anchoredPosition;
            tutorial.onClick.AddListener(() => openTutorial());

            stages = new RhythmFactoryStage[stageCount];
            for (int index = 0; index < stageCount; index++)
            {
                if (index < authored.Length)
                {
                    stages[index] = authored[index];
                    continue;
                }

                RhythmFactoryStage stage = Instantiate(authored[authored.Length - 1], modules);
                stage.name = $"Stage {index + 1}";
                stage.Card.anchoredPosition = stages[index - 1].Card.anchoredPosition + Vector2.right * stageSpacing;
                stages[index] = stage;
            }

            for (int index = stageCount; index < authored.Length; index++)
                authored[index].gameObject.SetActive(false);

            return true;
        }

        internal void ApplyLanguage(RhythmWords words, Font font)
        {
            rank.text = words.Get("factory.rank", words.Get("factory.chapter"));
            tutorialShortcut.text = words.Get("factory.tutorial");
            playerSelection.text = words.Get("paper.selected");
            for (int index = 0; index < stages.Length; index++)
                stages[index].Initialize(words, font, index + 1);
        }

        internal void ShowProgress(Func<int, bool> isUnlocked)
        {
            Focus(0);
            for (int index = 0; index < stages.Length; index++)
                stages[index].Refresh(isUnlocked(index + 1));
        }

        internal void Focus(int stage)
        {
            focusedStage = stage;
            idlePose.SetActive(stage == 0);
            selectedPose.SetActive(stage > 0);
            playerSelection.gameObject.SetActive(stage > 0);

            for (int index = 0; index < stages.Length; index++)
                stages[index].Focus(index + 1 == stage);
        }

        internal bool TryPick(Vector2 point, out int stage)
        {
            stage = 0;
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, point))
                return false;
            if (RectTransformUtility.RectangleContainsScreenPoint(exitTarget, point))
                return true;

            for (int index = 0; index < stages.Length; index++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(stages[index].Card, point))
                    continue;
                stage = index + 1;
                return true;
            }
            return false;
        }

        internal IEnumerator WalkToStage(int stage)
        {
            Focus(stage);
            yield return WalkTo(stages[stage - 1].Arrival);
            yield return new WaitForSecondsRealtime(0.18f);
        }

        internal IEnumerator WalkOut(float fadeSeconds, Action<float> fadeScreen)
        {
            Focus(0);
            yield return WalkTo(exitApproach.anchoredPosition);
            yield return WalkTo(exitBehind.anchoredPosition, fadeSeconds, progress =>
            {
                playerVisibility.alpha = 1f - progress;
                fadeScreen(progress);
            });
        }

        internal void ResetPlayer()
        {
            player.anchoredPosition = playerStart;
            player.localRotation = playerRotation;
            player.localScale = playerScale;
            playerVisibility.alpha = 1f;
            route.anchoredPosition = routeStart;
        }

        internal void Present()
        {
            foreach (RhythmFactoryStage stage in stages)
                stage.AnimatePath(Time.unscaledDeltaTime);

            float ahead = player.anchoredPosition.x;
            if (focusedStage > 0)
                ahead = Mathf.Max(ahead, stages[focusedStage - 1].Arrival.x);
            float target = routeStart.x - Mathf.Max(0f, ahead - cameraLead);

            Vector2 position = route.anchoredPosition;
            float blend = 1f - Mathf.Exp(-cameraFollow * Time.unscaledDeltaTime);
            position.x = Mathf.Lerp(position.x, target, blend);
            route.anchoredPosition = position;
        }

        private IEnumerator WalkTo(Vector2 target, float? duration = null, Action<float> onProgress = null)
        {
            Vector2 start = player.anchoredPosition;
            float distance = Vector2.Distance(start, target);
            float seconds = duration ?? distance / walkSpeed;
            float strides = Mathf.Max(1f, Mathf.Round(distance / 75f));
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float progress = elapsed / seconds;
                float stride = progress * strides * Mathf.PI;
                float lift = Mathf.Abs(Mathf.Sin(stride));
                float travel = Mathf.SmoothStep(0f, 1f, progress);
                player.anchoredPosition = Vector2.Lerp(start, target, travel) + Vector2.up * (13f * lift);
                player.localRotation = playerRotation * Quaternion.AngleAxis(Mathf.Sin(stride * 2f) * 6f, Vector3.forward);
                player.localScale = Vector3.Scale(playerScale, new Vector3(1f - 0.035f * lift, 1f + 0.045f * lift, 1f));
                onProgress?.Invoke(progress);
                yield return null;
            }
            player.anchoredPosition = target;
            player.localRotation = playerRotation;
            player.localScale = playerScale;
            onProgress?.Invoke(1f);
        }
    }
}
