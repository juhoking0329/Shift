using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmNoteLane : MonoBehaviour
    {
        private static readonly Rect FullImage = new Rect(0f, 0f, 1f, 1f);
        private static readonly Rect HoldHead = new Rect(9f / 1024f, 9f / 280f, 90f / 1024f, 264f / 280f);
        private static readonly Rect HoldMiddle = new Rect(99f / 1024f, 9f / 280f, 826f / 1024f, 264f / 280f);
        private static readonly Rect HoldTail = new Rect(925f / 1024f, 9f / 280f, 90f / 1024f, 264f / 280f);
        private static readonly Rect PawCrop = new Rect(42f / 1024f, 73f / 280f, 200f / 1024f, 153f / 280f);
        private const float PawScaleX = 0.8f;
        private const float PawWidth = 38f * PawScaleX;
        private const float ReleasePawOpacity = 0.33f;
        private static readonly Rect ArrowCrop = new Rect(279f / 1024f, 54f / 280f, 93f / 1024f, 184f / 280f);
        private static readonly Color FastPaper = new Color32(203, 100, 38, 100);
        private static readonly Color SlowPaper = new Color32(38, 110, 114, 111);

        [SerializeField, Tooltip("흘러오는 노트가 보이는 안쪽 통로입니다.")]
        private RectTransform track;
        [SerializeField, Tooltip("노트 중심이 이 원의 중심에 도착할 때 입력합니다.")]
        private RawImage judgementRing;
        [SerializeField, Tooltip("판정원 위에 표시할 탭 판정과 홀드 연출의 이미지입니다.")]
        private RawImage tapEffect, holdEffect;
        [SerializeField, Tooltip("성공한 입력의 정확도에 따라 재생하는 스프라이트 시트입니다.")]
        private RhythmSpriteSheet tapGood, tapGreat, tapPerfect;
        [SerializeField, Tooltip("누르는 순간과 유지하는 동안 이어서 재생하는 스프라이트 시트입니다.")]
        private RhythmSpriteSheet holdPress, holdLoop;
        [SerializeField, Min(1f), Tooltip("판정 이펙트의 초당 프레임 수입니다.")]
        private float effectFramesPerSecond = 50f;
        [SerializeField, Tooltip("왼쪽 접기, 오른쪽 접기, 발도장 누르기와 떼기의 노트입니다.")]
        private Texture leftNote, rightNote, stampNote;
        [SerializeField, Tooltip("길게 누르기 띠, 발도장과 누르는 방향을 표시하는 원본 이미지입니다.")]
        private Texture holdPaper, holdPaw, pressArrow;
        [SerializeField, Tooltip("통로 안에서 움직이는 노트 이미지입니다.")]
        private RawImage[] notes;
        [SerializeField, Tooltip("채보 마디의 시작 위치를 따라 이동하는 구분선입니다.")]
        private RectTransform[] measureMarkers;
        [SerializeField, Min(1f), Tooltip("노트가 1초에 이동하는 UI 좌표 거리입니다.")]
        private float speed = 164f;
        [SerializeField, Min(0.1f), Tooltip("빠른 구간에서 노트 이동 속도에 곱하는 배율입니다.")]
        private float fastSpeedScale = 2f;
        [SerializeField, Min(0.1f), Tooltip("느린 구간에서 노트 이동 속도에 곱하는 배율입니다.")]
        private float slowSpeedScale = 0.5f;
        [SerializeField, Range(0.1f, 1f), Tooltip("기존 크기 대비 노트 아이콘의 배율입니다.")]
        private float iconScale = 0.75f;
        [SerializeField, Min(0.01f), Tooltip("성공한 노트가 최대 크기에 도달하고 다시 줄어드는 각 단계의 시간입니다. 단위는 초입니다.")]
        private float hitPhaseSeconds = 0.1f;
        [SerializeField, Min(1f), Tooltip("성공 직후 노트가 커지는 최대 배율입니다.")]
        private float hitPeakScale = 1.1f;
        [SerializeField, Range(0f, 1f), Tooltip("성공한 노트가 빠져나갈 때의 크기 배율입니다.")]
        private float hitExitScale = 0.75f;
        [SerializeField, Range(0f, 1f), Tooltip("성공한 노트가 빠져나갈 때의 불투명도입니다.")]
        private float hitExitOpacity = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("실패한 노트에 섞는 검은색의 비율입니다.")]
        private float missDarkness = 0.25f;

        private BoxFoldingRun scrollRun;
        private readonly List<(double time, double distance, float scale, bool ramp)> scrollChanges = new();
        private readonly List<RawImage> tempoBands = new();
        private readonly List<RawImage> holdParts = new();
        private readonly List<RawImage> tapImages = new();
        private RawImage heldPaw;

        private void OnValidate() => scrollRun = null;

        private void PrepareScroll(BoxFoldingRun run)
        {
            if (scrollRun == run) return;
            scrollRun = run;
            scrollChanges.Clear();
            if (!run.UsesSongChart) return;

            var points = run.ScrollPoints;
            bool hasManualScroll = points is { Count: > 0 };
            double manualStart = hasManualScroll ? points[0].time : double.PositiveInfinity;
            if (hasManualScroll)
                scrollChanges.Add((0d, 0d, 1f, false));

            // 기본 배율은 BPM에서 유도하고, 첫 수동 지점부터는 채보의 배율을 사용합니다.
            int baseTempo = Mathf.Max(1, run.TempoAt(0));
            float scale = 1f;
            for (int box = 0; box < run.TotalBoxes; box++)
            {
                double time = run.TimeAt(box * BoxFoldingRun.BeatsPerBox);
                if (time >= manualStart) break;
                float ratio = (float)run.TempoAt(box) / baseTempo;
                float next = ratio >= 1.5f ? fastSpeedScale : ratio <= 0.67f ? slowSpeedScale : 1f;
                if (Mathf.Approximately(next, scale)) continue;
                scale = next;
                scrollChanges.Add((time, 0d, scale, false));
            }
            if (hasManualScroll)
            {
                foreach (RhythmScrollPoint point in points)
                    scrollChanges.Add((point.time, 0d, point.scale, point.ramp));
            }

            // 수동 램프도 직전 BPM 전환에서 이어지도록 전체 거리를 한 번에 누적합니다.
            double changedAt = 0d, distance = 0d;
            scale = 1f;
            for (int index = 0; index < scrollChanges.Count; index++)
            {
                var point = scrollChanges[index];
                distance += (point.time - changedAt) * (point.ramp ? (scale + point.scale) * 0.5f : scale);
                scrollChanges[index] = (point.time, distance, point.scale, point.ramp);
                changedAt = point.time;
                scale = point.scale;
            }
        }

        private double ScrollTimeAt(double time)
        {
            int index = ScrollIndex(time);
            if (index < 0) return time;
            var change = scrollChanges[index];
            double elapsed = time - change.time;
            return change.distance + elapsed * (change.scale + ScrollScaleAt(time, index)) * 0.5;
        }

        private int ScrollIndex(double time)
        {
            for (int index = scrollChanges.Count - 1; index >= 0; index--)
                if (time >= scrollChanges[index].time) return index;
            return -1;
        }

        private float ScrollScaleAt(double time, int index)
        {
            if (index < 0) return 1f;
            var change = scrollChanges[index];
            if (index + 1 < scrollChanges.Count && scrollChanges[index + 1].ramp)
            {
                var next = scrollChanges[index + 1];
                return Mathf.Lerp(change.scale, next.scale, (float)((time - change.time) / (next.time - change.time)));
            }
            return change.scale;
        }

        internal void Present(BoxFoldingRun run, double time, double judgementTime, bool preview, float resumeLead, int boxLimit)
        {
            double playhead = preview ? run.TimeAt(0) - 0.65 : judgementTime;
            RectTransform judgementLine = judgementRing.rectTransform;
            float judgementX = track.InverseTransformPoint(judgementLine.TransformPoint(judgementLine.rect.center)).x;
            float leftEdge = track.rect.xMin;
            float rightEdge = track.rect.xMax;
            PrepareScroll(run);
            double endSlope = 3d * ScrollScaleAt(playhead, ScrollIndex(playhead));
            double leadDistance = System.Math.Max((rightEdge - judgementX + 12f) / speed, endSlope * 0.5);
            double leadOffset = resumeLead * (leadDistance + (1d - resumeLead) * (endSlope - leadDistance));
            double scrollTime = ScrollTimeAt(playhead) - leadOffset;
            int first = FirstVisibleBox(run, boxLimit, scrollTime + (leftEdge - judgementX - 48f) / speed) * BoxFoldingRun.BeatsPerBox;
            PresentTempoBands(run, scrollTime, judgementX, leftEdge, rightEdge);
            PresentMeasureMarkers(run, scrollTime, first / BoxFoldingRun.BeatsPerBox, boxLimit, judgementX, leftEdge, rightEdge);
            int visible = 0;
            int holdPart = 0;
            double latestArrival = double.NegativeInfinity;

            for (int index = first; index < boxLimit * BoxFoldingRun.BeatsPerBox && visible < notes.Length; index++)
            {
                double noteScrollTime = ScrollTimeAt(run.TimeAt(index));
                float centerX = judgementX + (float)(noteScrollTime - scrollTime) * speed;
                if (centerX > rightEdge + 24f)
                    break;

                int box = index / BoxFoldingRun.BeatsPerBox;
                int step = index % BoxFoldingRun.BeatsPerBox;
                FoldingBeat beat = run.BeatAt(box, step);
                bool activeHold = beat.Action == FoldingAction.StampPress && beat.Passed && time < beat.ReleaseTime;
                if (resumeLead > 0f && beat.Resolved && !activeHold)
                    continue;
                (Texture texture, float width, float height) = beat.Action switch
                {
                    FoldingAction.FoldLeft => (leftNote, 44f, 43f),
                    FoldingAction.FoldRight => (rightNote, 44f, 43f),
                    FoldingAction.StampPress => (holdPaw != null ? holdPaw : stampNote, PawWidth, 29f),
                    FoldingAction.SwipeRelease => (holdPaw, PawWidth, 29f),
                    _ => (null, 0f, 0f)
                };
                if (texture == null)
                    continue;
                if (run.TimeAt(index) <= playhead)
                    latestArrival = run.TimeAt(index);

                float scale = 1f;
                Color tint = Color.white;
                if (!preview && beat.Resolved)
                {
                    double age = beat.HasInput ? time - beat.InputTime : playhead - run.BeatDeadline(index);
                    if (beat.Passed)
                    {
                        float rise = Mathf.Clamp01((float)(age / hitPhaseSeconds));
                        float settle = Mathf.Clamp01((float)(age / hitPhaseSeconds) - 1f);
                        scale = Mathf.Lerp(Mathf.Lerp(1f, hitPeakScale, rise), hitExitScale, settle);
                        tint.a = Mathf.Lerp(1f, hitExitOpacity, settle);
                    }
                    else
                    {
                        float shade = 1f - missDarkness * Mathf.Clamp01((float)(age / 0.045d));
                        tint = new Color(shade, shade, shade, 1f);
                    }
                }

                width *= iconScale;
                width *= scale;
                bool showIcon = centerX + width * 0.5f >= leftEdge;
                bool stamp = beat.Action == FoldingAction.StampPress;
                if (stamp && holdPaper != null)
                {
                    float holdEnd = judgementX + (float)(ScrollTimeAt(run.NextNoteTime(index)) - scrollTime) * speed;
                    float halfPaw = PawWidth * iconScale * 0.5f;
                    holdEnd += halfPaw;
                    float holdStart = (activeHold ? Mathf.Max(judgementX, centerX) : centerX) - halfPaw;
                    if (holdEnd >= leftEdge && holdEnd > holdStart)
                        DrawHold(holdStart, holdEnd - holdStart, tint, !beat.Passed, ref holdPart);
                }

                if (showIcon && !(stamp && beat.Passed))
                {
                    if (beat.Action == FoldingAction.SwipeRelease)
                        tint.a *= ReleasePawOpacity;
                    Draw(notes[visible++], texture, texture == holdPaw ? PawCrop : FullImage,
                        centerX, width, height * iconScale * scale, tint);
                }
            }
            for (int index = visible; index < notes.Length; index++)
                notes[index].enabled = false;
            for (int index = holdPart; index < holdParts.Count; index++) holdParts[index].enabled = false;
            PresentHeldPaw(run.RecentStamp, time, judgementX, preview);
            FoldingBeat held = run.RecentStamp;
            bool showEffects = !preview && resumeLead <= 0f;
            bool holding = showEffects && held.Passed && time >= held.InputTime && time < held.ReleaseTime;
            PresentHoldEffect(held, time, holding);
            PresentTapEffects(run, time, judgementTime, boxLimit, showEffects);
            float pulse = 0f;
            if (showEffects)
            {
                if (holding)
                    pulse = Mathf.PingPong((float)((time - held.InputTime) / hitPhaseSeconds), 1f);
                else
                    pulse = Mathf.Clamp01(1f - Mathf.Abs((float)((playhead - latestArrival) / hitPhaseSeconds) - 1f));
            }
            judgementLine.localScale = Vector3.one * Mathf.Lerp(1f, hitPeakScale, pulse);
        }

        private void PresentHoldEffect(FoldingBeat held, double time, bool holding)
        {
            judgementRing.color = holding ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
            if (!holding)
            {
                holdEffect.enabled = false;
                return;
            }

            int frame = (int)((time - held.InputTime) * effectFramesPerSecond);
            if (frame <= holdPress.LastFrame)
                holdPress.Show(holdEffect, frame);
            else if (holdLoop.IsAvailable)
                holdLoop.Show(holdEffect, (frame - holdPress.LastFrame - 1) % (holdLoop.LastFrame + 1));
            else
                holdEffect.enabled = false;
        }

        private void PresentTapEffects(BoxFoldingRun run, double time, double judgementTime, int boxLimit, bool visible)
        {
            int count = 0;
            if (visible)
            {
                // 판정 탐색은 보정된 채보 시간, 이펙트 재생은 실제 입력 시간을 사용합니다.
                double window = run.Timing.RecognitionWindowMs / 1000d;
                int lastFrame = System.Math.Max(tapPerfect.LastFrame, System.Math.Max(tapGreat.LastFrame, tapGood.LastFrame));
                double lifetime = (lastFrame + 1) / effectFramesPerSecond;
                int first = run.FirstBeatAtOrAfter(judgementTime - lifetime - window);
                int end = boxLimit * BoxFoldingRun.BeatsPerBox;
                for (int index = first; index < end && run.TimeAt(index) <= judgementTime + window; index++)
                {
                    FoldingBeat beat = run.BeatAt(index / BoxFoldingRun.BeatsPerBox, index % BoxFoldingRun.BeatsPerBox);
                    if (!beat.Passed || beat.Action == FoldingAction.StampPress) continue;
                    double age = time - beat.InputTime;
                    if (age < 0d || age >= lifetime) continue;

                    RhythmSpriteSheet sheet = beat.Judgement == TimingJudgement.Perfect ? tapPerfect
                        : System.Math.Abs(beat.OffsetMs) <= run.Timing.GreatWindowMs ? tapGreat : tapGood;
                    int frame = (int)(age * effectFramesPerSecond);
                    if (!sheet.IsAvailable || frame > sheet.LastFrame) continue;

                    if (count == tapImages.Count)
                        tapImages.Add(count == 0 ? tapEffect : Instantiate(tapEffect, tapEffect.transform.parent, false));
                    sheet.Show(tapImages[count++], frame);
                }
            }
            for (int index = count; index < tapImages.Count; index++)
                tapImages[index].enabled = false;
        }

        private RawImage TrackImage(List<RawImage> pool, int index, string label)
        {
            if (index < pool.Count) return pool[index];
            RawImage image = NewTrackImage(label);
            image.rectTransform.SetSiblingIndex(pool == tempoBands ? 0 : notes[0].transform.GetSiblingIndex());
            pool.Add(image);
            return image;
        }

        private RawImage NewTrackImage(string label)
        {
            var image = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            image.gameObject.layer = track.gameObject.layer;
            image.rectTransform.SetParent(track, false);
            image.raycastTarget = false;
            return image;
        }

        private void DrawHold(float left, float width, Color tint, bool showPressArrow, ref int part)
        {
            float height = 24f * iconScale;
            float cap = Mathf.Min(height * 90f / 264f, width * 0.5f);
            Draw(TrackImage(holdParts, part++, "Hold start"), holdPaper, HoldHead, left + cap * 0.5f, cap, height, tint);
            Draw(TrackImage(holdParts, part++, "Hold paper"), holdPaper, HoldMiddle, left + width * 0.5f, width - 2f * cap, height, tint);
            Draw(TrackImage(holdParts, part++, "Hold end"), holdPaper, HoldTail, left + width - cap * 0.5f, cap, height, tint);
            if (showPressArrow && pressArrow != null && width >= 48f)
                Draw(TrackImage(holdParts, part++, "Hold press arrow"), pressArrow, ArrowCrop, left + 29f, 7f, 14f, tint);
        }

        private void PresentHeldPaw(FoldingBeat stamp, double time, float x, bool preview)
        {
            double releaseAge = time - stamp.ReleaseTime;
            if (preview || !stamp.Passed || time < stamp.InputTime || releaseAge >= 0.19d || holdPaw == null)
            {
                if (heldPaw != null) heldPaw.enabled = false;
                return;
            }
            if (heldPaw == null) heldPaw = NewTrackImage("Held paw at judgement line");
            float lift = Mathf.Clamp01((float)(releaseAge / 0.19d));
            float shake = Mathf.Sin((float)(time - stamp.InputTime) * 57f) * (1f - lift);
            float scale = Mathf.SmoothStep(0.82f, 1f, lift);
            Draw(heldPaw, holdPaw, PawCrop, x + shake * 1.1f, 35f * PawScaleX * scale, 25f * scale,
                new Color(1f, 1f, 1f, 1f - lift));
            heldPaw.rectTransform.anchoredPosition += Vector2.up * (14f * lift + shake * 0.65f);
        }

        private void PresentTempoBands(BoxFoldingRun run, double scrollTime, float line, float left, float right)
        {
            int count = 0;
            for (int index = 0; index < scrollChanges.Count; index++)
            {
                var point = scrollChanges[index];
                bool hasNext = index + 1 < scrollChanges.Count;
                float tintScale = hasNext && scrollChanges[index + 1].ramp ? scrollChanges[index + 1].scale : point.scale;
                if (Mathf.Approximately(tintScale, 1f)) continue;
                double end = hasNext ? scrollChanges[index + 1].time : run.EndTime;
                float startX = Mathf.Max(left, line + (float)(point.distance - scrollTime) * speed);
                float endX = Mathf.Min(right, line + (float)(ScrollTimeAt(end) - scrollTime) * speed);
                if (endX <= startX) continue;
                RawImage band = TrackImage(tempoBands, count++, "Tempo paper tint");
                Draw(band, Texture2D.whiteTexture, FullImage, (startX + endX) * 0.5f, endX - startX,
                    track.rect.height + 2f, tintScale > 1f ? FastPaper : SlowPaper);
            }
            for (int index = count; index < tempoBands.Count; index++) tempoBands[index].enabled = false;
        }

        private int FirstVisibleBox(BoxFoldingRun run, int boxLimit, double leftTime)
        {
            int first = 0, last = boxLimit;
            while (first < last)
            {
                int middle = (first + last) / 2;
                double end = ScrollTimeAt(run.TimeAt((middle + 1) * BoxFoldingRun.BeatsPerBox - 1));
                if (end < leftTime) first = middle + 1;
                else last = middle;
            }
            return first;
        }

        private void PresentMeasureMarkers(BoxFoldingRun run, double scrollTime, int firstBox, int boxLimit, float lineX, float left, float right)
        {
            if (measureMarkers == null) return;
            int visible = 0;
            var authored = run.MeasureTimes;
            int count = authored != null ? authored.Count : boxLimit;
            for (int box = authored != null ? 0 : firstBox; box < count && visible < measureMarkers.Length; box++)
            {
                double measureTime = authored != null ? authored[box] : run.TimeAt(box * BoxFoldingRun.BeatsPerBox);
                float x = lineX + (float)(ScrollTimeAt(measureTime) - scrollTime) * speed;
                if (x > right) break;
                if (x < left) continue;
                RectTransform marker = measureMarkers[visible++];
                marker.anchoredPosition = new Vector2(x, 0f);
                if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
            }
            for (int index = visible; index < measureMarkers.Length; index++)
                if (measureMarkers[index].gameObject.activeSelf) measureMarkers[index].gameObject.SetActive(false);
        }

        private static void Draw(RawImage note, Texture texture, Rect uv, float x, float width, float height, Color tint)
        {
            note.texture = texture;
            note.uvRect = uv;
            note.color = tint;
            note.rectTransform.anchoredPosition = new Vector2(x, -1f);
            note.rectTransform.sizeDelta = new Vector2(width, height);
            note.enabled = true;
        }
    }
}
