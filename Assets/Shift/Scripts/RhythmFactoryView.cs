using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmFactoryView : MonoBehaviour
    {
        [SerializeField, Tooltip("화면에 보이는 범위, 공장 전체와 스테이지를 담은 프레임입니다.")]
        private RectTransform viewport, route, modules;
        [SerializeField, Tooltip("스테이지 카드에 최고 등급을 찍는 햄스터입니다.")]
        private RhythmStampHamster stampHamster;
        [SerializeField, Tooltip("첫 화면 오른쪽에 이어지는 공장 배경입니다. 너비로 카메라의 오른쪽 끝을 조절합니다.")]
        private RectTransform backdropExtension;
        [SerializeField, Tooltip("이동 경로 전체를 덮는 공장 파노라마입니다.")]
        private RectTransform panoramaArtwork;
        [SerializeField] private Texture hardPanorama;
        [SerializeField] private RhythmStageModePanel[] modePanels;
        [SerializeField] private RhythmWindowPanes[] factoryWindows;
        [SerializeField] private RhythmFactoryLighting factoryLighting;
        [SerializeField, Min(1f), Tooltip("다음 스테이지 카드를 배치하는 가로 간격입니다. 1920×1080 기준 픽셀입니다.")]
        private float stageSpacing = 690f;
        [SerializeField, Min(0.01f), Tooltip("카메라가 작업자의 가로 위치를 따라가는 반응 속도입니다.")]
        private float cameraFollow = 6.5f;

        [SerializeField, Tooltip("공장 안에서 이동하는 종이 작업자입니다.")]
        private RectTransform player;
        [SerializeField] private CanvasGroup playerVisibility;
        [SerializeField, Tooltip("작업자를 옮기는 기계팔과 좌우 집게입니다.")]
        private RectTransform transferArm, leftJaw, rightJaw;
        [SerializeField, Tooltip("작업자 발 위치부터 기계팔의 집는 지점까지의 높이입니다. 단위는 UI 좌표입니다.")]
        private float gripHeight = 212f;
        [SerializeField, Range(0f, 90f), Tooltip("씬에 배치한 열린 자세에서 좌우 집게가 안쪽으로 회전하는 각도입니다.")]
        private float gripRotationDegrees = 28.45f;
        [SerializeField, Min(0.05f), Tooltip("기계팔이 내려오거나 올라가는 시간입니다. 단위는 초입니다.")]
        private float armTravelSeconds = 0.48f;
        [SerializeField, Tooltip("대기 중 작업자, 선택한 작업자와 선택 표시입니다.")]
        private GameObject idlePose, selectedPose;
        [SerializeField] private Text playerSelection;
        [SerializeField, Tooltip("한글과 영문 조작 안내에 쓰는 글꼴입니다.")]
        private Font shortcutFont;
        [SerializeField, Tooltip("모든 언어에서 스테이지 등급 도장에 사용하는 글꼴입니다.")]
        private Font gradeFont;
        [SerializeField, Tooltip("강아지의 걷기, 달리기, 대기 프레임을 표시합니다.")]
        private RawImage playerMotion;
        [SerializeField] private RhythmSpriteSheet playerMotionFrames, playerIdleFrames;
        [SerializeField, Min(1f), Tooltip("작업자가 걸어가는 초당 거리입니다. 1920×1080 기준 픽셀입니다.")]
        private float walkSpeed = 720f;

        [SerializeField] private Text rank, tutorialShortcut;
        [SerializeField, Tooltip("추가 스테이지의 임시 채보 안내입니다. 위치와 크기는 씬의 RectTransform에서 UI 픽셀 단위로 조절합니다.")]
        private Text provisionalChartNotice;
        [SerializeField] private Button tutorial;
        [SerializeField, Tooltip("연습곡 목록을 여닫는 버튼과 그 글자입니다.")]
        private Button practice;
        [SerializeField] private Text practiceShortcut;
        [SerializeField, Tooltip("연습곡을 고르는 버튼입니다. 연습하기를 눌렀을 때만 보이며 연습곡 순서대로 놓습니다.")]
        private Button[] practiceSongs;
        [SerializeField, Tooltip("연습곡 버튼에 번호와 곡 이름을 적는 글자입니다. 연습곡 버튼과 같은 순서입니다.")]
        private Text[] practiceSongLabels;
        [SerializeField, Tooltip("로딩과 결과 사원증에 적을 이름입니다. 빈칸이면 현지화된 기본 이름을 씁니다.")]
        private string playerNickname;

        private RhythmFactoryStage[] stages;
        private Vector2 playerStart, routeStart;
        private Vector3 playerScale;
        private Vector3 idleScale, selectedScale;
        private bool walking, playerFacesLeft;
        private double idleStartedAt;
        private Quaternion playerRotation;
        private float authoredExtensionWidth, authoredPanoramaWidth;
        private RhythmFactoryStage cameraStage;
        private bool hamsterPinnedForUnlock;
        private Quaternion leftJawOpen, rightJawOpen;
        private RawImage panoramaImage, panoramaExtension;
        private float extraPanoramaWidth;
        private Texture easyPanorama;
        private RhythmFactoryTraffic traffic;
        internal bool HardMode { get; private set; }
        internal RhythmProgress Progress => RhythmProgress.ForMode(HardMode);

        internal void BindMode(Action toggle)
        {
            panoramaImage = panoramaArtwork.GetComponent<RawImage>();
            easyPanorama = panoramaImage.texture;
            traffic = panoramaArtwork.GetComponent<RhythmFactoryTraffic>();
            if (factoryLighting == null)
                factoryLighting = panoramaArtwork.GetComponent<RhythmFactoryLighting>();
            foreach (RhythmStageModePanel panel in modePanels)
                panel.onClick.AddListener(() => toggle());
            SetHardMode(false);
        }

        internal void SetHardMode(bool enabled)
        {
            bool changed = HardMode != enabled;
            HardMode = enabled;
            panoramaImage.texture = enabled ? hardPanorama : easyPanorama;
            if (panoramaExtension != null) panoramaExtension.texture = panoramaImage.texture;
            foreach (RhythmStageModePanel panel in modePanels)
            {
                panel.SetHardMode(enabled);
                if (changed) panel.ShowHint();
            }
            foreach (RhythmWindowPanes window in factoryWindows)
                if (window != null) window.SetNight(enabled);
            if (factoryLighting != null) factoryLighting.SetNight(enabled);
            if (traffic != null) traffic.SetNightShift(enabled);
        }

        internal string PlayerName(RhythmWords words) =>
            string.IsNullOrWhiteSpace(playerNickname) ? words.Get("factory.player") : playerNickname.Trim();

        internal void BindPractice(Action toggleList, Action<int> play)
        {
            if (practice == null || practiceSongs == null) return;
            practice.onClick.AddListener(() => toggleList());
            for (int index = 0; index < practiceSongs.Length; index++)
            {
                int number = index + 1;
                practiceSongs[index].onClick.AddListener(() => play(number));
            }
            ShowPracticeSongs(false, null);
        }

        internal void ShowPracticeSongs(bool visible, string[] titles)
        {
            if (practiceSongs == null) return;
            for (int index = 0; index < practiceSongs.Length; index++)
            {
                bool shown = visible && titles != null && index < titles.Length;
                practiceSongs[index].gameObject.SetActive(shown);
                if (shown && practiceSongLabels != null && index < practiceSongLabels.Length)
                    practiceSongLabels[index].text = titles[index];
            }
        }

        internal bool Initialize(int stageCount, Action openTutorial)
        {
            var authored = modules.GetComponentsInChildren<RhythmFactoryStage>(true);
            if (authored.Length == 0 || backdropExtension == null || transferArm == null || leftJaw == null || rightJaw == null)
                return false;

            playerStart = player.anchoredPosition;
            playerScale = player.localScale;
            playerRotation = player.localRotation;
            idleScale = idlePose.transform.localScale;
            selectedScale = selectedPose.transform.localScale;
            leftJawOpen = leftJaw.localRotation;
            rightJawOpen = rightJaw.localRotation;
            routeStart = route.anchoredPosition;
            authoredExtensionWidth = backdropExtension.rect.width;
            authoredPanoramaWidth = panoramaArtwork != null ? panoramaArtwork.rect.width : 0f;
            tutorial.onClick.AddListener(() => openTutorial());
            idleStartedAt = Time.unscaledTimeAsDouble;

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
                RectTransform previous = stages[index - 1].Card;
                if (authoredPanoramaWidth > 0f)
                {
                    Vector2 offset = Vector2.right * (stageSpacing / authoredPanoramaWidth);
                    stage.Card.anchorMin = previous.anchorMin + offset;
                    stage.Card.anchorMax = previous.anchorMax + offset;
                }
                else stage.Card.anchoredPosition = previous.anchoredPosition + Vector2.right * stageSpacing;
                stages[index] = stage;
            }

            for (int index = stageCount; index < authored.Length; index++)
                authored[index].gameObject.SetActive(false);
            if (stageCount > authored.Length && authoredPanoramaWidth > 0f)
                ExtendPanorama((stageCount - authored.Length) * stageSpacing);

            return true;
        }

        // 배경 그림에 그려진 자리보다 스테이지가 많으면 그림의 오른쪽 끝 구간을 이어 붙여 컨베이어를 늘립니다.
        private void ExtendPanorama(float width)
        {
            var source = panoramaArtwork.GetComponent<RawImage>();
            if (source == null) return;

            extraPanoramaWidth = width;
            var extension = new GameObject("Factory panorama extension", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var area = (RectTransform)extension.transform;
            area.SetParent(panoramaArtwork, false);
            area.SetAsFirstSibling();
            area.anchorMin = new Vector2(1f, 0f);
            area.anchorMax = Vector2.one;
            area.pivot = new Vector2(0f, 0.5f);
            area.anchoredPosition = Vector2.zero;
            area.sizeDelta = new Vector2(width, 0f);
            panoramaExtension = extension.GetComponent<RawImage>();
            panoramaExtension.texture = source.texture;
            panoramaExtension.color = source.color;
            panoramaExtension.material = source.material;
            panoramaExtension.raycastTarget = false;
            float share = width / authoredPanoramaWidth;
            panoramaExtension.uvRect = new Rect(1f - share, 0f, share, 1f);
        }

        internal void ApplyLanguage(RhythmWords words, Font font)
        {
            rank.text = words.Get("factory.rank", words.Get("factory.chapter"));
            tutorialShortcut.text = words.Get("factory.tutorial");
            if (practiceShortcut != null)
                practiceShortcut.text = words.Get("factory.practice");
            playerSelection.text = words.Get("factory.enter");
            if (provisionalChartNotice != null)
            {
                provisionalChartNotice.text = words.Get("factory.provisionalCharts");
                if (font != null) provisionalChartNotice.font = font;
            }
            if (shortcutFont != null && words.Language is RhythmLanguage.Korean or RhythmLanguage.English)
            {
                tutorialShortcut.font = playerSelection.font = shortcutFont;
                if (practiceShortcut != null) practiceShortcut.font = shortcutFont;
                if (practiceSongLabels != null)
                    foreach (Text label in practiceSongLabels)
                        label.font = shortcutFont;
            }
            foreach (RhythmStageModePanel panel in modePanels)
                panel.SetHints(words.Get("factory.mode.easy"), words.Get("factory.mode.hard"), playerSelection.font);
            for (int index = 0; index < stages.Length; index++)
                stages[index].Initialize(words, font, gradeFont, index + 1);
        }

        internal void ShowProgress(Func<int, bool> isUnlocked, int stampStage = 0)
        {
            if (provisionalChartNotice != null)
                provisionalChartNotice.gameObject.SetActive(stages.Length >= 10 && isUnlocked(10));
            for (int index = 0; index < stages.Length; index++)
            {
                int stage = index + 1;
                stages[index].Refresh(isUnlocked(stage));
                stages[index].ShowGrade(stage == stampStage ? null : Progress.ClearGrade(stage));
            }
        }

        internal IEnumerator StampClear(int stage, Action impact) =>
            StampStage(stages[stage - 1], Progress.ClearGrade(stage), impact);

        private IEnumerator StampStage(RhythmFactoryStage stage, string grade, Action impact)
        {
            if (string.IsNullOrEmpty(grade)) yield break;

            cameraStage = stage;
            try
            {
                void ShowGrade()
                {
                    stage.ShowGrade(grade);
                    impact?.Invoke();
                }

                if (stampHamster != null)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return stampHamster.Stamp(stage.GradeStampPoint, ShowGrade);
                }
                else ShowGrade();
            }
            finally
            {
                cameraStage = null;
            }
        }

#if UNITY_EDITOR
        internal IEnumerator StampPerfectStages(Action impact)
        {
            for (int index = 0; index < stages.Length; index++)
            {
                int stage = index + 1;
                yield return StampStage(stages[index], "Perfect", () =>
                {
                    Progress.RecordPerfect(stage);
                    impact?.Invoke();
                });
            }
        }

        internal IEnumerator RevealLockedStages()
        {
            for (int stage = 1; stage <= stages.Length; stage++)
                yield return RevealStage(stage);
        }
#endif

        internal IEnumerator RevealStage(int stage, Action unlocked = null)
        {
            RhythmFactoryStage card = stages[stage - 1];
            if (!card.Locked) yield break;

            cameraStage = card;
            hamsterPinnedForUnlock = stampHamster != null;
            if (hamsterPinnedForUnlock) stampHamster.HoldOnRoute();
            try
            {
                yield return new WaitForSecondsRealtime(0.45f);
                yield return card.RevealLock(unlocked);
            }
            finally
            {
                cameraStage = null;
            }
        }

        private void Focus(int stage)
        {
            idlePose.SetActive(stage == 0);
            selectedPose.SetActive(stage > 0);
            playerSelection.gameObject.SetActive(false);

            for (int index = 0; index < stages.Length; index++)
                stages[index].Focus(index + 1 == stage);
        }

        internal bool TryPick(Vector2 point, out int stage)
        {
            stage = 0;
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, point))
                return false;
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
            RhythmFactoryStage card = stages[stage - 1];
            try { yield return WalkTo(CardPosition(card).x); }
            finally
            {
                walking = false;
                idleStartedAt = Time.unscaledTimeAsDouble;
            }
            FaceLeft(false);
            playerSelection.gameObject.SetActive(true);
        }

        internal void PreparePlayerArrival() => playerVisibility.alpha = 0f;

        internal IEnumerator TransferPlayer(bool arriving)
        {
            Vector2 restingPosition = player.anchoredPosition;
            Vector3 gripOffset = Vector3.up * gripHeight;
            Vector3 contact = route.InverseTransformPoint(player.position) + gripOffset;
            Vector3 parked = new Vector3(contact.x, viewport.rect.yMax + gripHeight + 64f, contact.z);
            playerSelection.gameObject.SetActive(false);
            transferArm.localPosition = parked;
            SetGrip(arriving ? 1f : 0f);
            if (arriving)
            {
                player.position = route.TransformPoint(parked - gripOffset);
                playerVisibility.alpha = 1f;
            }
            transferArm.gameObject.SetActive(true);
            yield return MoveArm(parked, contact, gripOffset, arriving);
            yield return AnimateGrip(arriving);
            yield return MoveArm(contact, parked, gripOffset, !arriving);
            transferArm.gameObject.SetActive(false);
            if (!arriving) playerVisibility.alpha = 0f;
            player.anchoredPosition = restingPosition;
            playerSelection.gameObject.SetActive(arriving && selectedPose.activeSelf);
        }

        private IEnumerator MoveArm(Vector3 from, Vector3 to, Vector3 gripOffset, bool carrying)
        {
            for (float elapsed = 0f; elapsed < armTravelSeconds; elapsed += Time.unscaledDeltaTime)
            {
                transferArm.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / armTravelSeconds));
                if (carrying) player.position = route.TransformPoint(transferArm.localPosition - gripOffset);
                yield return null;
            }
            transferArm.localPosition = to;
            if (carrying) player.position = route.TransformPoint(to - gripOffset);
        }

        private IEnumerator AnimateGrip(bool release)
        {
            const float seconds = 0.16f;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float amount = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
                SetGrip(release ? 1f - amount : amount);
                yield return null;
            }
            SetGrip(release ? 0f : 1f);
        }

        private void SetGrip(float amount)
        {
            float angle = gripRotationDegrees * amount;
            leftJaw.localRotation = leftJawOpen * Quaternion.AngleAxis(angle, Vector3.forward);
            rightJaw.localRotation = rightJawOpen * Quaternion.AngleAxis(-angle, Vector3.forward);
        }

        internal void ResetPlayer()
        {
            player.anchoredPosition = playerStart;
            player.localRotation = playerRotation;
            player.localScale = playerScale;
            playerVisibility.alpha = 1f;
            route.anchoredPosition = routeStart;
            cameraStage = null;
            walking = false;
            idleStartedAt = Time.unscaledTimeAsDouble;
            if (hamsterPinnedForUnlock)
            {
                hamsterPinnedForUnlock = false;
                stampHamster.ResetAtHome();
            }
            transferArm.gameObject.SetActive(false);
            FaceLeft(false);
            Focus(0);
        }

        internal void Present()
        {
            if (!walking && playerMotion != null && playerMotionFrames.IsAvailable)
            {
                const float idleFramesPerSecond = 12f;
                if (playerIdleFrames.IsAvailable)
                {
                    int frame = (int)((Time.unscaledTimeAsDouble - idleStartedAt) * idleFramesPerSecond)
                        % (playerIdleFrames.LastFrame + 1);
                    playerIdleFrames.Show(playerMotion, frame, playerFacesLeft);
                }
                else playerMotionFrames.Show(playerMotion, 17, playerFacesLeft);
            }
            float scrollLimit = authoredExtensionWidth;
            if (panoramaArtwork != null)
            {
                float panoramaWidth = Mathf.Max(authoredPanoramaWidth, route.rect.width + authoredExtensionWidth);
                if (!Mathf.Approximately(panoramaArtwork.rect.width, panoramaWidth))
                    panoramaArtwork.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panoramaWidth);
                scrollLimit = panoramaWidth - route.rect.width + extraPanoramaWidth;
            }
            else
            {
                RhythmFactoryStage last = stages[stages.Length - 1];
                float requiredWidth = CardPosition(last).x + last.Card.rect.xMax - route.rect.xMax + 160f;
                scrollLimit = Mathf.Max(authoredExtensionWidth, requiredWidth);
                if (!Mathf.Approximately(backdropExtension.rect.width, scrollLimit))
                    backdropExtension.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, scrollLimit);
            }

            float focus = cameraStage != null ? CardPosition(cameraStage).x : player.anchoredPosition.x;
            float target = routeStart.x - Mathf.Clamp(focus, 0f, scrollLimit);

            Vector2 position = route.anchoredPosition;
            float blend = 1f - Mathf.Exp(-cameraFollow * Time.unscaledDeltaTime);
            position.x = Mathf.Lerp(position.x, target, blend);
            if (Mathf.Abs(position.x - target) < 0.5f)
                position.x = target;
            route.anchoredPosition = position;
            if (hamsterPinnedForUnlock && cameraStage == null && position.x == target)
            {
                hamsterPinnedForUnlock = false;
                stampHamster.ResumeFollowing();
            }
        }

        private Vector2 CardPosition(RhythmFactoryStage stage) => route.InverseTransformPoint(stage.Card.position);

        private void FaceLeft(bool left)
        {
            playerFacesLeft = left;
            float side = left ? -1f : 1f;
            idlePose.transform.localScale = new Vector3(idleScale.x * side, idleScale.y, idleScale.z);
            selectedPose.transform.localScale = new Vector3(selectedScale.x * side, selectedScale.y, selectedScale.z);
        }

        private IEnumerator WalkTo(float targetX)
        {
            Vector2 start = player.anchoredPosition;
            float distance = Mathf.Abs(targetX - start.x);
            bool left = targetX < start.x;
            if (Mathf.Approximately(distance, 0f)) yield break;
            FaceLeft(left);
            walking = true;
            bool hasMotion = playerMotion != null && playerMotionFrames.IsAvailable;
            const float walkFraction = .20f;
            const float runMultiplier = 1.65f;
            float walkSeconds = distance * walkFraction / walkSpeed;
            float runSeconds = distance * (1f - 2f * walkFraction) / (walkSpeed * runMultiplier);
            float seconds = 2f * walkSeconds + runSeconds;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                bool running = elapsed >= walkSeconds && elapsed < walkSeconds + runSeconds;
                float runTravel = Mathf.Clamp(elapsed - walkSeconds, 0f, runSeconds);
                float travel = Mathf.Clamp01((elapsed + runTravel * (runMultiplier - 1f)) * walkSpeed / distance);
                player.anchoredPosition = new Vector2(Mathf.Lerp(start.x, targetX, travel), start.y);
                if (hasMotion)
                {
                    int frame = running ? (20 + (int)((elapsed - walkSeconds) * 22f) % 10) % 25 :
                        5 + (int)(elapsed * 16f) % 15;
                    playerMotionFrames.Show(playerMotion, frame, left);
                }
                yield return null;
            }
            player.anchoredPosition = new Vector2(targetX, start.y);
            player.localRotation = playerRotation;
            player.localScale = playerScale;
        }
    }
}
