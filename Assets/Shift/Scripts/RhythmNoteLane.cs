using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmNoteLane : MonoBehaviour
    {
        private static readonly Rect FullImage = new Rect(0f, 0f, 1f, 1f);
        private static readonly Rect HoldPaper = new Rect(0.13f, 0.26f, 0.10f, 0.50f);

        [SerializeField, Tooltip("흘러오는 노트가 보이는 안쪽 통로입니다.")]
        private RectTransform track;
        [SerializeField, Tooltip("노트가 이 기준선에 닿을 때 입력합니다.")]
        private RectTransform judgementLine;
        [SerializeField, Tooltip("왼쪽 접기, 오른쪽 접기, 발도장 누르기와 떼기의 노트입니다.")]
        private Texture leftNote, rightNote, stampNote, releaseNote;
        [SerializeField, Tooltip("통로 안에서 움직이는 노트 이미지입니다.")]
        private RawImage[] notes;
        [SerializeField, Tooltip("채보 마디의 시작 위치를 따라 이동하는 구분선입니다.")]
        private RectTransform[] measureMarkers;
        [SerializeField, Min(1f), Tooltip("노트가 1초에 이동하는 UI 좌표 거리입니다.")]
        private float speed = 164f;
        [SerializeField, Min(0.1f), Tooltip("채보의 '빠르게' 구간에서 노트 이동 속도에 곱하는 배율입니다. 2를 넣으면 노트 사이 거리가 기본 구간과 같아집니다.")]
        private float fastSpeedScale = 2f;
        [SerializeField, Min(0.1f), Tooltip("채보의 '느리게' 구간에서 노트 이동 속도에 곱하는 배율입니다.")]
        private float slowSpeedScale = 0.5f;
        [SerializeField, Range(0.1f, 1f), Tooltip("기존 크기 대비 노트 아이콘의 배율입니다.")]
        private float iconScale = 0.75f;
        [SerializeField, Tooltip("L, R, 누르기, 떼기 그림의 왼쪽 투명 여백 비율입니다.")]
        private Vector4 leadingPadding = new Vector4(0.055f, 0.050f, 0.024f, 0.136f);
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

        // 구간 속도가 바뀌는 시각과 그 시각까지 누적된 이동량(기본 속도 기준 초)입니다.
        private BoxFoldingRun scrollRun;
        private double[] scrollTimes = System.Array.Empty<double>();
        private double[] scrollOffsets = System.Array.Empty<double>();
        private float[] scrollScales = System.Array.Empty<float>();

        private void OnValidate() => scrollRun = null;

        internal void Present(BoxFoldingRun run, double time, double judgementTime, bool preview, float resumeLead)
        {
            double playhead = preview ? run.TimeAt(0) - 0.65 : judgementTime;
            Vector3 lineEdge = judgementLine.TransformPoint(Vector3.right * judgementLine.rect.xMax);
            float judgementX = track.InverseTransformPoint(lineEdge).x;
            float leftEdge = track.rect.xMin;
            float rightEdge = track.rect.xMax;
            PrepareScroll(run);
            double scroll = ScrollAt(playhead) - resumeLead * ((rightEdge - judgementX + 12f) / speed);
            if (resumeLead > 0f)
                playhead = TimeAtScroll(scroll);
            int first = Mathf.Max(0, run.NearestBeat(playhead) - BoxFoldingRun.BeatsPerBox);
            PresentMeasureMarkers(run, scroll, first / BoxFoldingRun.BeatsPerBox, judgementX, leftEdge, rightEdge);
            int visible = 0;

            for (int index = first; index < run.TotalBeats && visible < notes.Length; index++)
            {
                double noteScroll = ScrollAt(run.TimeAt(index));
                float leadingX = judgementX + (float)(noteScroll - scroll) * speed;
                if (leadingX > rightEdge)
                    break;

                int box = index / BoxFoldingRun.BeatsPerBox;
                int step = index % BoxFoldingRun.BeatsPerBox;
                FoldingBeat beat = run.BeatAt(box, step);
                if (resumeLead > 0f && beat.Resolved)
                    continue;
                (Texture texture, float width, float height, float padding) = beat.Action switch
                {
                    FoldingAction.FoldLeft => (leftNote, 44f, 43f, leadingPadding.x),
                    FoldingAction.FoldRight => (rightNote, 44f, 43f, leadingPadding.y),
                    FoldingAction.StampPress => (stampNote, 48f, 35f, leadingPadding.z),
                    FoldingAction.SwipeRelease => (releaseNote, 28f, 26f, leadingPadding.w),
                    _ => (null, 0f, 0f, 0f)
                };
                if (texture == null)
                    continue;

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
                float centerX = leadingX + (0.5f - padding) * width;
                width *= scale;
                bool showIcon = centerX + width * 0.5f >= leftEdge;
                if (beat.Action == FoldingAction.StampPress)
                {
                    // 띠의 끝이 Space를 떼는 위치에 닿도록 입력 사이의 실제 간격을 유지합니다.
                    float holdWidth = (float)(ScrollAt(run.NextNoteTime(index)) - noteScroll) * speed;
                    if (leadingX + holdWidth >= leftEdge && visible + (showIcon ? 1 : 0) < notes.Length)
                        Draw(notes[visible++], stampNote, HoldPaper, leadingX + holdWidth * 0.5f, holdWidth, 12f * iconScale, tint);
                }

                if (showIcon)
                    Draw(notes[visible++], texture, FullImage, centerX, width, height * iconScale * scale, tint);
            }
            for (int index = visible; index < notes.Length; index++)
                notes[index].enabled = false;
        }

        // 박스의 첫 노트가 기준선에 닿는 순간부터 그 박스의 구간 속도를 적용합니다.
        private void PrepareScroll(BoxFoldingRun run)
        {
            if (scrollRun == run) return;
            scrollRun = run;
            var times = new System.Collections.Generic.List<double>();
            var offsets = new System.Collections.Generic.List<double>();
            var scales = new System.Collections.Generic.List<float>();
            if (run.UsesSongChart)
            {
                int baseTempo = Mathf.Max(1, run.TempoAt(0));
                float scale = 1f;
                double changedAt = 0d, offset = 0d;
                for (int box = 0; box < run.TotalBoxes; box++)
                {
                    float ratio = (float)run.TempoAt(box) / baseTempo;
                    float next = ratio >= 1.5f ? fastSpeedScale : ratio <= 0.67f ? slowSpeedScale : 1f;
                    if (Mathf.Approximately(next, scale)) continue;
                    double time = run.TimeAt(box * BoxFoldingRun.BeatsPerBox);
                    offset += (time - changedAt) * scale;
                    changedAt = time;
                    scale = next;
                    times.Add(time);
                    offsets.Add(offset);
                    scales.Add(scale);
                }
            }
            scrollTimes = times.ToArray();
            scrollOffsets = offsets.ToArray();
            scrollScales = scales.ToArray();
        }

        private double ScrollAt(double time)
        {
            int index = scrollTimes.Length - 1;
            while (index >= 0 && time < scrollTimes[index]) index--;
            return index < 0 ? time : scrollOffsets[index] + (time - scrollTimes[index]) * scrollScales[index];
        }

        private double TimeAtScroll(double scroll)
        {
            int index = scrollOffsets.Length - 1;
            while (index >= 0 && scroll < scrollOffsets[index]) index--;
            return index < 0 ? scroll : scrollTimes[index] + (scroll - scrollOffsets[index]) / scrollScales[index];
        }

        private void PresentMeasureMarkers(BoxFoldingRun run, double scroll, int firstBox, float lineX, float left, float right)
        {
            if (measureMarkers == null) return;
            int visible = 0;
            for (int box = firstBox; box < run.TotalBoxes && visible < measureMarkers.Length; box++)
            {
                float x = lineX + (float)(ScrollAt(run.TimeAt(box * BoxFoldingRun.BeatsPerBox)) - scroll) * speed;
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
