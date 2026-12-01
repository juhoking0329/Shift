using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift
{
    internal sealed class CutterBladeHover
    {
        private readonly RectTransform blade, slider;
        private readonly Vector2 retracted, extended;
        private readonly Vector2 sliderOffset;
        private readonly Action playExtend;
        private const float TravelSeconds = .18f;
        private float progress;
        private bool hovered, locked;

        internal CutterBladeHover(Button button, RectTransform blade, RectTransform slider, Vector2 extended, float travel,
            Action playExtend, Action playRetract)
        {
            this.blade = blade;
            this.slider = slider;
            if (slider != null) sliderOffset = slider.anchoredPosition - blade.anchoredPosition;
            this.extended = extended;
            this.playExtend = playExtend;
            retracted = extended - Vector2.right * travel;
            EventTrigger trigger = button.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                if (locked || hovered || !button.IsInteractable()) return;
                hovered = true;
                playExtend?.Invoke();
            });
            trigger.triggers.Add(enter);
            var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            leave.callback.AddListener(_ =>
            {
                if (locked || !hovered) return;
                hovered = false;
                playRetract?.Invoke();
            });
            trigger.triggers.Add(leave);
        }

        internal void Reset()
        {
            hovered = locked = false;
            SetProgress(0f);
        }

        internal void Present()
        {
            if (locked) return;
            SetProgress(Mathf.MoveTowards(progress, hovered ? 1f : 0f, Time.unscaledDeltaTime / TravelSeconds));
        }

        internal void Lock() => locked = true;

        internal IEnumerator ExtendForCut()
        {
            Lock();
            if (progress >= 1f) yield break;
            if (!hovered) playExtend?.Invoke();
            float start = progress;
            yield return RhythmStageBoxView.Animate(TravelSeconds * (1f - start),
                amount => SetProgress(Mathf.Lerp(start, 1f, amount)));
        }

        private void SetProgress(float amount)
        {
            progress = amount;
            blade.anchoredPosition = Vector2.Lerp(retracted, extended, Mathf.SmoothStep(0f, 1f, progress));
            if (slider != null) slider.anchoredPosition = blade.anchoredPosition + sliderOffset;
        }
    }

    internal enum StageDifficulty
    {
        [InspectorName("쉬움")] Easy,
        [InspectorName("보통")] Normal,
        [InspectorName("어려움")] Hard
    }

    [DisallowMultipleComponent]
    public sealed class RhythmStageBoxView : MonoBehaviour
    {
        internal const float CuttingScale = 0.72f;

        [Serializable]
        private sealed class Note
        {
            [SerializeField, Tooltip("상자 위에 적히는 텍스트입니다.")]
            private Text label;
            [SerializeField, Tooltip("글씨와 밑줄이 왼쪽부터 드러나는 범위입니다.")]
            private RectMask2D reveal;

            public bool IsBound => label != null && reveal != null;

            public void SetText(string value) => label.text = value;

            public void Present(float amount)
            {
                reveal.gameObject.SetActive(amount > 0f);
                reveal.padding = new Vector4(0f, 0f, reveal.rectTransform.rect.width * (1f - amount), 0f);
            }
        }

        [Serializable]
        private sealed class GradeArtwork
        {
            [SerializeField, Tooltip("결과로 표시하는 등급입니다. 예를 들면 A+ 또는 B입니다.")]
            internal string grade;
            [SerializeField, Tooltip("이 등급의 도장에 사용할 스프라이트입니다.")]
            internal Sprite artwork;
        }

        [Header("뚜껑과 테이프")]
        [SerializeField, Tooltip("바깥쪽 경첩을 따라 회전하는 왼쪽과 오른쪽 뚜껑입니다.")]
        private RhythmStageLid leftLid, rightLid;
        [SerializeField, Tooltip("입장 씬을 에디터에서 열 때 중간으로 보이는 공장 시안입니다.")]
        private GameObject entryPreview;
        [SerializeField, Tooltip("입장 전환 사이에 바깥쪽 경첩 뒤로 보이는 상자의 옆면입니다.")]
        private CanvasGroup boxWalls;
        [SerializeField, Tooltip("전체 화면 상자 전환. 시트를 비우면 편집 가능한 종이 뚜껑을 사용합니다.")]
        private RawImage animatedCover;
        [SerializeField] private RhythmSpriteSheet coverFrames;
        [SerializeField, Min(0), Tooltip("상자가 닫혔고 테이프가 아직 붙지 않은 프레임입니다.")]
        private int shutFrame = 8;
        [SerializeField, Tooltip("닫힌 상자를 처음 표시할 때 중앙 봉인 테이프를 보여 줍니다.")]
        private bool showSealTape = true;
        [SerializeField, Range(90f, 135f), Tooltip("완전히 열렸을 때의 뚜껑 각도입니다. 각도의 단위는 도입니다.")]
        private float openDegrees = 106f;
        [SerializeField, Min(0.01f), Tooltip("뚜껑 한 장이 닫히는 데 걸리는 시간입니다. 단위는 초입니다.")]
        private float lidSeconds = 0.54f;
        [SerializeField, Min(0f), Tooltip("두 뚜껑이 맞닿고 테이프를 붙이기 전까지의 시간입니다. 단위는 초입니다.")]
        private float closeHoldSeconds = 0.08f;
        [SerializeField, Min(0.01f), Tooltip("두 뚜껑이 닫힌 뒤 테이프가 붙는 시간입니다. 단위는 초입니다.")]
        private float tapeSeconds = 0.34f;
        [SerializeField, Tooltip("로딩 중 테이프를 가르는 커터칼과 절개선입니다.")]
        private RectTransform cutter, cutLine;
        [SerializeField, Tooltip("일반 스테이지 로딩 화면의 송장과 작업 안내를 표시합니다.")]
        private GameObject[] loadingArtwork = Array.Empty<GameObject>();
        [SerializeField, Tooltip("스테이지 로딩에서 차례대로 붙거나 떨어지는 송장과 사원증입니다.")]
        private RectTransform loadingWaybill, loadingBadge, loadingTip;
        [SerializeField, Tooltip("이전 등급의 그림 도장이 있을 때 숨기는 기본 테두리입니다.")]
        private GameObject loadingStampOutline;
        [SerializeField, Tooltip("칼날이 그림의 오른쪽 변에 닿는 지점입니다. 커터칼 아트를 바꿀 때 이 점을 칼날 끝에 맞춥니다.")]
        private RectTransform bladeContact;
        [SerializeField, Tooltip("스테이지 로딩에서 커터칼을 움직이기 시작하는 버튼입니다.")]
        private Button startButton;
        [SerializeField, Tooltip("마우스를 올리면 앞으로 나오는 빨간 커터칼의 칼날입니다.")]
        private RectTransform loadingBlade, loadingSlider;
        [SerializeField, Tooltip("칼의 바깥 윤곽을 만드는 뒤판, 몸체와 칼날입니다.")]
        private Graphic[] cutterShadowParts;
        [SerializeField, Tooltip("대기 화면에서 접힌 칼의 단일 그림자 마스크입니다.")]
        private Texture cutterLandingMask;
        [SerializeField, Tooltip("직전 근무 등급 도장을 표시하는 준비 화면의 이미지입니다.")]
        private Image loadingStampImage;
        [SerializeField, Tooltip("테이프 위에서 커터칼이 내려오기 시작하는 위치와 끝나는 위치입니다.")]
        private RectTransform cutStart, cutEnd;
        [SerializeField, Min(0.01f), Tooltip("커터칼이 테이프의 위에서 아래까지 내려가는 시간입니다. 단위는 초입니다.")]
        private float cutSeconds = 3f;

        [Header("상자에 인쇄할 정보")]
        [SerializeField, Tooltip("챕터, 노래, 난이도, 닉네임, 팁, ESC 순서로 나타납니다.")]
        private Note chapter, song, difficulty, nickname, tip, escape;
        [SerializeField, Tooltip("시작 대기 화면에서 팁 위에 표시되는 도전자 이름입니다.")]
        private Note challenger;
        [SerializeField, Tooltip("오른쪽 위 도장 자리의 사각형 테두리입니다.")]
        private GameObject badgeSlot;
        [SerializeField, Min(0.01f), Tooltip("정보 한 줄을 쓰는 시간입니다. 단위는 초입니다.")]
        private float writeSeconds = 0.08f;

        [Header("결과 영수증")]
        [SerializeField, Tooltip("점수와 직원 평가를 담아 프린터에서 내려오는 영수증입니다.")]
        private RectTransform receipt;
        [SerializeField, Tooltip("영수증이 위쪽 화면 밖에서부터 내려오는 거리입니다. 단위는 UI 픽셀입니다.")]
        private float receiptTravel = 420f;
        [SerializeField, Min(0.01f), Tooltip("영수증이 아래로 내려오는 시간입니다. 단위는 초입니다.")]
        private float receiptSeconds = 1.2f;
        [SerializeField, Tooltip("판정별 상자 개수와 영수증의 등급, 직원 평가입니다.")]
        private Text perfect, good, miss, totalLabel, grade, evaluationLabel, evaluation;
        [SerializeField] private Text receiptShift;
        [SerializeField] private Text receiptFooter;
        [SerializeField, Tooltip("영수증이 멈추면 오른쪽 위 사각형 안에 찍히는 도장입니다.")]
        private RectTransform stamp;
        [SerializeField, Tooltip("도장에 찍힐 등급과 직원 평가 문구입니다.")]
        private Text stampGrade, stampCaption;
        [SerializeField, Tooltip("결과 도장에 스프라이트를 표시할 위치입니다.")]
        private RhythmArtworkSlot stampArtwork;
        [SerializeField, Tooltip("결과 등급마다 사용할 도장입니다. 비워 두면 기본 글자 도장을 사용합니다.")]
        private GradeArtwork[] gradeArtwork = Array.Empty<GradeArtwork>();
        [SerializeField, Tooltip("결과 연출이 끝나면 표시되는 다시하기 버튼과 문구입니다.")]
        private Button retry;
        [SerializeField] private Text retryHint;
        [SerializeField, Tooltip("결과 영수증과 다시하기 스티커를 인쇄하는 연출입니다.")]
        private RhythmStageResultsSequence resultsSequence;

        private Note[] notes;
        private Vector2 receiptRest, stampRest, cutterRest, waybillRest, badgeRest;
        private Vector3 cutLineScale, cutterScale, stampScale, waybillScale, badgeScale;
        private Quaternion receiptRotation;
        private bool startRequested;
        private bool hasLoadingStamp, printRetrySticker;
        private CutterBladeHover bladeHover;
        private Action finishLanding;
        private bool HasCoverSheet => animatedCover != null && coverFrames.IsAvailable;
        private int ShutFrame => Mathf.Clamp(shutFrame, 0, coverFrames.LastFrame);

        internal void Bind(Action replay = null, Action cutterExtend = null, Action cutterRetract = null)
        {
            if (entryPreview != null)
                entryPreview.SetActive(false);
            if (cutter != null)
            {
                cutterRest = cutter.anchoredPosition;
                cutterScale = cutter.localScale;
                cutLineScale = cutLine.localScale;
                if (startButton != null)
                {
                    startButton.onClick.AddListener(RequestStart);
                    if (loadingBlade != null)
                        bladeHover = new CutterBladeHover(startButton, loadingBlade, loadingSlider, loadingBlade.anchoredPosition,
                            82f, cutterExtend, cutterRetract);
                }
            }
            if (loadingWaybill != null)
            {
                waybillRest = loadingWaybill.anchoredPosition;
                waybillScale = loadingWaybill.localScale;
                badgeRest = loadingBadge.anchoredPosition;
                badgeScale = loadingBadge.localScale;
            }
            if (receipt != null)
            {
                receiptRest = receipt.anchoredPosition;
                receiptRotation = receipt.localRotation;
                stampRest = stamp.anchoredPosition;
                stampScale = stamp.localScale;
            }
            if (replay != null)
            {
                retry.onClick.AddListener(() => replay());
                resultsSequence?.Bind(replay, cutterExtend, cutterRetract);
            }
        }

        internal void ApplyReceiptFont(Font font)
        {
            foreach (Text label in receipt.GetComponentsInChildren<Text>(true))
                label.font = font;
        }

        internal void ResetCover(bool sealedBox)
        {
            leftLid.enabled = rightLid.enabled = !HasCoverSheet;
            if (HasCoverSheet)
            {
                if (boxWalls != null) boxWalls.alpha = 0f;
                int closedFrame = showSealTape ? coverFrames.LastFrame : ShutFrame;
                coverFrames.Show(animatedCover, sealedBox ? closedFrame : 0);
                return;
            }
            coverFrames.Show(animatedCover, -1);
            float angle = sealedBox ? 0f : openDegrees;
            PresentLids(angle, angle, 0f);
            SetTape(sealedBox && showSealTape ? 1f : 0f);
        }

        internal void Prepare(RhythmWords words, int stage, string songName, StageDifficulty level,
            string playerName, string stageTip, string lastGrade = null, string practiceLabel = null)
        {
            CancelLanding();
            ResetCover(true);
            foreach (GameObject artwork in loadingArtwork)
                artwork.SetActive(true);
            if (cutter != null)
            {
                ResetCutter();
                startButton.gameObject.SetActive(false);
                startRequested = false;
            }
            if (loadingWaybill != null)
            {
                loadingWaybill.gameObject.SetActive(false);
                loadingBadge.gameObject.SetActive(false);
                if (loadingTip != null) loadingTip.gameObject.SetActive(false);
                HideCutter();
                bladeHover?.Reset();
                hasLoadingStamp = !string.IsNullOrEmpty(lastGrade);
                if (hasLoadingStamp && loadingStampImage != null)
                {
                    Sprite artwork = GradeSprite(words, lastGrade);
                    loadingStampImage.sprite = artwork;
                    loadingStampImage.enabled = artwork != null;
                    if (loadingStampOutline != null) loadingStampOutline.SetActive(artwork == null);
                    stampGrade.gameObject.SetActive(artwork == null);
                    stampCaption.gameObject.SetActive(artwork == null);
                    SetGradeText(words, lastGrade);
                }
            }
            if (receipt != null)
            {
                receipt.gameObject.SetActive(false);
                receipt.anchoredPosition = receiptRest;
                receipt.localRotation = receiptRotation;
                stamp.gameObject.SetActive(false);
                retry.gameObject.SetActive(false);
                retryHint.gameObject.SetActive(false);
                resultsSequence?.Prepare(words);
            }
            notes ??= Array.FindAll(new[] { chapter, song, difficulty, nickname, cutter != null ? challenger : null, tip, escape },
                note => note != null && note.IsBound);
            badgeSlot.SetActive(false);
            foreach (Note note in notes)
                note.Present(0f);

            chapter.SetText(practiceLabel ?? (resultsSequence != null ? $"RM-001-{stage:00}" :
                words.Get("box.chapter", words.Get("factory.chapter"), stage)));
            song.SetText(words.Get("box.song", songName));
            string coloredLevel = level switch
            {
                StageDifficulty.Normal => "<color=#94640A>NORMAL</color>",
                StageDifficulty.Hard => "<color=#A03030>HARD</color>",
                _ => "<color=#24633F>EASY</color>"
            };
            difficulty.SetText(words.Get("box.difficulty", coloredLevel));
            if (nickname != null && nickname.IsBound)
                nickname.SetText(playerName);
            if (cutter != null && challenger != null && challenger.IsBound)
                challenger.SetText(words.Get("paper.challenger", playerName));
            tip.SetText(resultsSequence != null ? words.Get("receipt.worktip") + "\n\n" + stageTip :
                loadingWaybill != null ? stageTip : words.Get("box.tip", stageTip));
            escape.SetText(words.Get("box.escape"));
            if (receiptShift != null)
                receiptShift.text = practiceLabel != null ? $"{practiceLabel}   /   {songName}"
                    : resultsSequence != null ? $"STAGE 1-{stage}   /   {songName}"
                    : words.Get("paper.receipt.shift", stage, words.Get("factory.chapter"));
            if (receiptFooter != null)
                receiptFooter.text = $"RM   /   01-{stage:00}";
        }

        internal void ResetCutter(bool atTapeStart = false)
        {
            cutter.anchoredPosition = cutterRest;
            cutter.localScale = cutterScale * (atTapeStart ? CuttingScale : 1f);
            if (atTapeStart) PlaceBlade(cutStart.position);
            cutter.gameObject.SetActive(true);
            cutLine.gameObject.SetActive(false);
        }

        internal void HideCutter() => cutter.gameObject.SetActive(false);

        internal IEnumerator Seal(bool applyTape = true)
        {
            if (HasCoverSheet)
            {
                yield return Animate(lidSeconds * 2f, progress =>
                    coverFrames.Show(animatedCover, Mathf.RoundToInt(ShutFrame * progress)));
                if (!applyTape) yield break;
                if (closeHoldSeconds > 0f)
                    yield return new WaitForSecondsRealtime(closeHoldSeconds);
                yield return Animate(tapeSeconds, progress => coverFrames.Show(animatedCover,
                    Mathf.RoundToInt(Mathf.Lerp(ShutFrame, coverFrames.LastFrame, progress))));
                yield break;
            }

            yield return Animate(lidSeconds, progress =>
            {
                float angle = Mathf.SmoothStep(openDegrees, 0f, progress);
                float depth = Mathf.SmoothStep(0f, 1f, progress * 3f);
                PresentLids(angle, openDegrees, depth);
            });
            yield return Animate(lidSeconds, progress =>
            {
                float angle = Mathf.SmoothStep(openDegrees, 0f, progress);
                float settle = Mathf.InverseLerp(0.64f, 1f, progress);
                PresentLids(0f, angle, Mathf.SmoothStep(1f, 0f, settle));
            });
            if (!applyTape)
                yield break;
            if (closeHoldSeconds > 0f)
                yield return new WaitForSecondsRealtime(closeHoldSeconds);
            yield return Animate(tapeSeconds, SetTape);
        }

        internal IEnumerator WriteInformation()
        {
            if (resultsSequence != null)
                yield return resultsSequence.ShowWaybill(this);
            if (loadingWaybill != null)
            {
                yield return LandOnBox(loadingWaybill, 115f, 0.20f);
                yield return LandOnBox(loadingBadge, 185f, 0.25f);
                yield return LandOnBox(cutter, 190f, 0.27f, cutterShadowParts, cutterLandingMask);
                if (loadingTip != null) yield return LandOnBox(loadingTip, 140f, 0.23f);
            }

            for (int index = 0; index < notes.Length; index++)
            {
                if (resultsSequence != null && index == 3)
                    yield break;
                if (index == 3 && (loadingWaybill == null || hasLoadingStamp))
                    badgeSlot.SetActive(true);
                yield return Animate(writeSeconds, notes[index].Present);
            }
        }

        private void OnDisable() => CancelLanding();

        internal void CancelLanding()
        {
            finishLanding?.Invoke();
            finishLanding = null;
        }

        internal IEnumerator LandOnBox(RectTransform artwork, float height, float seconds,
            Graphic[] shadowParts = null, Texture bakedMask = null)
        {
            CancelLanding();
            Vector2 rest = artwork.anchoredPosition;
            Vector3 size = artwork.localScale;
            CanvasGroup opacity = artwork.GetComponent<CanvasGroup>();
            if (opacity == null) opacity = artwork.gameObject.AddComponent<CanvasGroup>();
            float restAlpha = opacity.alpha;
            var shadow = new LandingShadow(artwork, shadowParts, bakedMask);
            Action restore = () =>
            {
                artwork.anchoredPosition = rest;
                artwork.localScale = size;
                opacity.alpha = restAlpha;
                shadow.Dispose();
            };
            finishLanding = restore;
            try
            {
                yield return Animate(.10f, progress => shadow.Present(progress, 1f));
                artwork.anchoredPosition = rest + Vector2.up * height;
                artwork.localScale = size * 1.12f;
                opacity.alpha = 0f;
                artwork.gameObject.SetActive(true);
                yield return Animate(seconds, progress =>
                {
                    float drop = progress * progress;
                    opacity.alpha = restAlpha * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 3.5f));
                    artwork.anchoredPosition = rest + Vector2.up * Mathf.Lerp(height, 0f, drop);
                    artwork.localScale = size * Mathf.Lerp(1.12f, 0.95f, drop);
                    shadow.Present(1f, 1f - drop);
                });
                yield return Animate(0.12f, progress =>
                {
                    artwork.localScale = size * Mathf.SmoothStep(0.95f, 1f, progress);
                    shadow.Present(1f - progress, 0f);
                });
            }
            finally
            {
                if (finishLanding == restore) CancelLanding();
            }
        }

        private sealed class LandingShadow : IDisposable
        {
            private readonly RectTransform root;
            private readonly Vector2 landingPosition;
            private readonly List<CanvasRenderer> silhouettes = new();
            private readonly List<Mesh> meshes = new();
            private RawImage combined;
            private RenderTexture mask;

            internal LandingShadow(RectTransform artwork, Graphic[] shadowParts, Texture bakedMask)
            {
                root = (RectTransform)new GameObject("Paper landing shadow", typeof(RectTransform)).transform;
                root.gameObject.layer = artwork.gameObject.layer;
                root.SetParent(artwork.parent, false);
                root.SetSiblingIndex(artwork.GetSiblingIndex());
                root.anchorMin = artwork.anchorMin;
                root.anchorMax = artwork.anchorMax;
                root.pivot = artwork.pivot;
                landingPosition = artwork.anchoredPosition;
                root.anchoredPosition = landingPosition;

                bool visible = artwork.gameObject.activeSelf;
                artwork.gameObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
                Matrix4x4 toParent = artwork.parent.worldToLocalMatrix;
                Vector3 origin = artwork.localPosition;
                bool combine = shadowParts is { Length: > 0 };
                var textures = combine ? new List<Texture>() : null;
                foreach (Graphic graphic in combine ? shadowParts : artwork.GetComponentsInChildren<Graphic>())
                {
                    if (graphic == null || !graphic.isActiveAndEnabled || graphic is Text || graphic.color.a < 0.04f) continue;
                    Mesh source = graphic.canvasRenderer.GetMesh();
                    if (source == null || source.vertexCount == 0) continue;
                    Mesh mesh = Instantiate(source);
                    Matrix4x4 transform = toParent * graphic.transform.localToWorldMatrix;
                    Vector3[] vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                        vertices[i] = transform.MultiplyPoint3x4(vertices[i]) - origin;
                    mesh.vertices = vertices;
                    mesh.RecalculateBounds();
                    meshes.Add(mesh);
                    if (combine)
                    {
                        textures.Add(graphic.mainTexture);
                        continue;
                    }

                    var part = new GameObject(graphic.name, typeof(RectTransform), typeof(CanvasRenderer));
                    part.layer = root.gameObject.layer;
                    part.transform.SetParent(root, false);
                    var renderer = part.GetComponent<CanvasRenderer>();
                    renderer.SetMaterial(Graphic.defaultGraphicMaterial, graphic.mainTexture);
                    renderer.SetMesh(mesh);
                    silhouettes.Add(renderer);
                }
                if (combine && meshes.Count > 0) Combine(textures, bakedMask);
                artwork.gameObject.SetActive(visible);
                Present(0f, 1f);
            }

            private void Combine(List<Texture> textures, Texture bakedMask)
            {
                Bounds bounds = meshes[0].bounds;
                foreach (Mesh mesh in meshes) bounds.Encapsulate(mesh.bounds);
                bounds.Expand(4f);
                combined = new GameObject("Cutter outer silhouette", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
                combined.gameObject.layer = root.gameObject.layer;
                combined.raycastTarget = false;
                combined.texture = bakedMask != null ? bakedMask : RenderMask(textures, bounds);
                combined.rectTransform.SetParent(root, false);
                combined.rectTransform.anchoredPosition = bounds.center;
                combined.rectTransform.sizeDelta = bounds.size;
            }

            private Texture RenderMask(List<Texture> textures, Bounds bounds)
            {
                const int width = 512;
                int height = Mathf.Clamp(Mathf.CeilToInt(width * bounds.size.y / bounds.size.x), 1, width);
                mask = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                var material = new Material(Graphic.defaultGraphicMaterial);
                var previous = RenderTexture.active;
                GL.PushMatrix();
                try
                {
                    RenderTexture.active = mask;
                    GL.Clear(false, true, Color.clear);
                    GL.LoadPixelMatrix(bounds.min.x, bounds.max.x, bounds.min.y, bounds.max.y);
                    for (int i = 0; i < meshes.Count; i++)
                    {
                        material.mainTexture = textures[i];
                        if (material.SetPass(0)) Graphics.DrawMeshNow(meshes[i], Matrix4x4.identity);
                    }
                }
                finally
                {
                    GL.PopMatrix();
                    RenderTexture.active = previous;
                    Destroy(material);
                }

                return mask;
            }

            internal void Present(float opacity, float lift)
            {
                root.anchoredPosition = landingPosition + new Vector2(5f + 12f * lift, -6f - 15f * lift);
                root.localScale = Vector3.one * (1f + lift * .035f);
                var tint = new Color(0f, 0f, 0f, opacity * Mathf.Lerp(.27f, .17f, lift));
                if (combined != null) combined.color = tint;
                foreach (CanvasRenderer renderer in silhouettes) renderer.SetColor(tint);
            }

            public void Dispose()
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
                if (combined != null) combined.texture = null;
                if (mask != null) RenderTexture.ReleaseTemporary(mask);
                foreach (Mesh mesh in meshes) Destroy(mesh);
            }
        }

        internal void ShowAlreadyCut()
        {
            if (loadingWaybill != null)
            {
                loadingWaybill.anchoredPosition = waybillRest;
                loadingWaybill.localScale = waybillScale;
                loadingWaybill.gameObject.SetActive(true);
                loadingBadge.anchoredPosition = badgeRest;
                loadingBadge.localScale = badgeScale;
                loadingBadge.gameObject.SetActive(true);
            }
            foreach (Note note in notes)
                note.Present(1f);
            if (loadingTip != null) loadingTip.gameObject.SetActive(true);
            if (hasLoadingStamp) badgeSlot.SetActive(true);
            HideCutter();
        }

        internal void RequestStart()
        {
            if (startButton.gameObject.activeInHierarchy)
                startRequested = true;
        }

        internal IEnumerator WaitForStart()
        {
            startButton.gameObject.SetActive(true);
            while (!startRequested)
            {
                bladeHover?.Present();
                yield return null;
            }
            bladeHover?.Lock();
            startButton.gameObject.SetActive(false);
        }

        internal IEnumerator CutTape(bool approachTape = true, Action cutStarted = null, Action<float> cutProgress = null)
        {
            if (bladeHover != null) yield return bladeHover.ExtendForCut();
            if (approachTape)
            {
                Vector3 start = bladeContact.position;
                yield return Animate(0.24f, progress =>
                {
                    cutter.localScale = cutterScale * Mathf.Lerp(1f, CuttingScale, progress);
                    PlaceBlade(Vector3.Lerp(start, cutStart.position, progress));
                });
            }
            cutLine.position = cutStart.position;
            float height = Mathf.Abs(cutLine.parent.InverseTransformPoint(cutStart.position).y -
                cutLine.parent.InverseTransformPoint(cutEnd.position).y);
            cutLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            PresentCut(0f);
            cutLine.gameObject.SetActive(true);
            cutStarted?.Invoke();
            yield return Animate(cutSeconds, progress =>
            {
                PresentCut(progress);
                cutProgress?.Invoke(progress);
            });
            cutter.gameObject.SetActive(false);
        }

        internal IEnumerator Open()
        {
            foreach (GameObject artwork in loadingArtwork)
                artwork.SetActive(false);
            if (loadingBadge != null) loadingBadge.gameObject.SetActive(false);
            foreach (Note note in notes)
                note.Present(0f);
            badgeSlot.SetActive(false);
            yield return OpenCover();
        }

        internal IEnumerator OpenCover()
        {
            if (cutLine != null)
                cutLine.gameObject.SetActive(false);
            if (HasCoverSheet)
            {
                yield return Animate(lidSeconds, progress =>
                    coverFrames.Show(animatedCover, Mathf.RoundToInt(ShutFrame * (1f - progress))));
                yield break;
            }
            yield return Animate(lidSeconds, progress =>
            {
                float angle = Mathf.SmoothStep(0f, openDegrees, progress);
                PresentLids(angle, angle, 0f);
            });
        }

        private void PrepareReceipt(RhythmWords words, string earned)
        {
            string emptyCount = words.Get("paper.receipt.count", string.Empty);
            good.text = perfect.text = miss.text = emptyCount;
            totalLabel.text = words.Get("receipt.total");
            evaluationLabel.text = words.Get("receipt.evaluation");
            grade.text = evaluation.text = string.Empty;
            SetGradeText(words, earned);
            stampArtwork?.SetArtwork(GradeSprite(words, earned));
            retryHint.text = words.Get("paper.retry");
        }

        private void SetGradeText(RhythmWords words, string earned)
        {
            stampGrade.text = earned == "Perfect" ? "P" : earned;
            stampCaption.text = words.Get(earned switch
            {
                "Perfect" or "S" or "A+" or "A" => "paper.stamp.honors",
                "F" => "result.fail",
                _ => "paper.stamp.checked"
            });
        }

        private Sprite GradeSprite(RhythmWords words, string earned) => words.Language == RhythmLanguage.Korean
            ? Array.Find(gradeArtwork, entry => entry?.grade == earned)?.artwork : null;

        internal IEnumerator ShowReceipt(RhythmWords words, BoxFoldingRun run, Action stampImpact = null,
            Action printStarted = null, Action printFinished = null)
        {
            string earned = RhythmProgress.GradeFor(run);
            printRetrySticker = earned is "F" or "C";
            PrepareReceipt(words, earned);
            string delivered = run.Delivered.ToString("00");
            string perfectDeliveries = run.PerfectDeliveries.ToString("00");
            string rejected = run.Rejected.ToString("00");
            string group = earned is "B" or "B+" ? "B" : earned is "A" or "A+" or "S" ? "A" : earned;
            string gradeLabel = earned == "Perfect" ? "P" : earned;
            string comment = group == "Perfect" ? words.Get("result.perfect") :
                words.Get($"receipt.evaluation.{group}.{UnityEngine.Random.Range(1, 9)}");
            if (resultsSequence != null)
            {
                good.text = words.Get("paper.receipt.count", delivered);
                perfect.text = words.Get("paper.receipt.count", perfectDeliveries);
                miss.text = words.Get("paper.receipt.count", rejected);
                grade.text = gradeLabel;
                evaluation.text = comment;
                yield return resultsSequence.PrintReceipt(receipt, receiptRest, receiptSeconds, printStarted);
                printFinished?.Invoke();
                yield return resultsSequence.SettleReceipt(receipt, receiptRest);
            }
            else
            {
                Vector2 start = receiptRest + Vector2.up * receiptTravel;
                receipt.anchoredPosition = start;
                receipt.gameObject.SetActive(true);
                printStarted?.Invoke();
                yield return Animate(receiptSeconds, progress =>
                    receipt.anchoredPosition = Vector2.Lerp(start, receiptRest, Mathf.SmoothStep(0f, 1f, progress)));
                printFinished?.Invoke();
                yield return TypeReceiptValue(good, delivered, words);
                yield return TypeReceiptValue(perfect, perfectDeliveries, words);
                yield return TypeReceiptValue(miss, rejected, words);
                yield return TypeReceiptValue(grade, gradeLabel);
                yield return TypeReceiptValue(evaluation, comment, keepFullLayout: true);
            }
            yield return new WaitForSecondsRealtime(0.18f);

            badgeSlot.SetActive(true);
            stamp.gameObject.SetActive(true);
            yield return Animate(0.12f, progress =>
            {
                float fall = progress * progress;
                stamp.anchoredPosition = stampRest + Vector2.up * Mathf.Lerp(54f, 0f, fall);
                stamp.localScale = stampScale * Mathf.Lerp(1.65f, 0.90f, fall);
            });
            stampImpact?.Invoke();
            yield return Animate(0.13f, progress => stamp.localScale = stampScale * Mathf.Lerp(0.90f, 1f, progress));

            if (resultsSequence != null)
            {
                yield return resultsSequence.ShowDetails(this);
                for (int index = 3; index < notes.Length; index++)
                    yield return Animate(writeSeconds, notes[index].Present);
                resultsSequence.ShowRetryControls();
                yield break;
            }

            retry.gameObject.SetActive(true);
            retryHint.gameObject.SetActive(true);
        }

        internal IEnumerator PlayResultRetry(Action cutStarted = null)
        {
            if (resultsSequence != null)
            {
                resultsSequence.LockRetryControls();
                if (printRetrySticker) yield return resultsSequence.PrintRetrySticker();
                yield return resultsSequence.CutForRetry(receipt, cutStarted);
            }
        }

        private static IEnumerator TypeReceiptValue(Text label, string value, RhythmWords countWords = null, bool keepFullLayout = false)
        {
            const float secondsPerCharacter = 0.025f;
            float duration = Mathf.Max(0.12f, value.Length * secondsPerCharacter);
            int displayed = -1;
            yield return Animate(duration, progress =>
            {
                int length = Mathf.FloorToInt(value.Length * progress);
                if (length == displayed) return;
                displayed = length;
                string prefix = value.Substring(0, length);
                if (keepFullLayout && length < value.Length)
                    label.text = prefix + "<color=#00000000>" + value.Substring(length) + "</color>";
                else
                    label.text = countWords == null ? prefix : countWords.Get("paper.receipt.count", prefix);
            });
        }

        internal static IEnumerator Animate(float duration, Action<float> present)
        {
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                present(elapsed / duration);
                yield return null;
            }
            present(1f);
        }

        private void PresentLids(float leftDegrees, float rightDegrees, float depth)
        {
            float scale = Mathf.Lerp(1f, 0.965f, depth);
            leftLid.Present(leftDegrees, scale);
            rightLid.Present(rightDegrees, scale);
            if (boxWalls != null)
                boxWalls.alpha = depth;
        }

        private void SetTape(float height)
        {
            leftLid.SetTapeCoverage(height);
            rightLid.SetTapeCoverage(height);
        }

        private void PlaceBlade(Vector3 point) => PlaceBlade(cutter, bladeContact, point);

        internal static void PlaceBlade(RectTransform knife, RectTransform contact, Vector3 point) =>
            knife.position += point - contact.position;

        private void PresentCut(float progress)
        {
            PlaceBlade(Vector3.Lerp(cutStart.position, cutEnd.position, progress));
            cutLine.localScale = new Vector3(cutLineScale.x, progress, cutLineScale.z);
        }
    }
}
