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
        [SerializeField, Min(1f), Tooltip("노트가 1초에 이동하는 UI 좌표 거리입니다.")]
        private float speed = 164f;

        internal void Present(BoxFoldingRun run, double time, bool preview)
        {
            double playhead = preview ? run.TimeAt(0) - 0.65 : time;
            int first = Mathf.Max(0, run.NearestBeat(playhead) - BoxFoldingRun.BeatsPerBox);
            float judgementX = track.InverseTransformPoint(judgementLine.position).x;
            float leftEdge = track.rect.xMin;
            float rightEdge = track.rect.xMax;
            int visible = 0;

            for (int index = first; index < run.TotalBeats && visible < notes.Length; index++)
            {
                int box = index / BoxFoldingRun.BeatsPerBox;
                int step = index % BoxFoldingRun.BeatsPerBox;
                FoldingAction action = run.BeatAt(box, step).Action;
                float x = judgementX + (float)(run.TimeAt(index) - playhead) * speed;
                if (x > rightEdge + 28f)
                    break;

                Texture texture = action switch
                {
                    FoldingAction.FoldLeft => leftNote,
                    FoldingAction.FoldRight => rightNote,
                    FoldingAction.StampPress => stampNote,
                    FoldingAction.SwipeRelease when run.UsesSongChart => releaseNote,
                    _ => null
                };
                if (texture == null)
                    continue;

                bool stamp = action == FoldingAction.StampPress;
                float holdWidth = stamp ? (float)run.BeatLengthAt(index) * speed : 0f;
                if (stamp && run.UsesSongChart)
                {
                    if (x + holdWidth >= leftEdge && visible < notes.Length - 1)
                        Draw(notes[visible++], stampNote, HoldPaper, x + holdWidth * 0.5f, holdWidth, 12f);
                    if (x + 24f >= leftEdge)
                        Draw(notes[visible++], stampNote, FullImage, x, 48f, 35f);
                    continue;
                }
                float width = stamp ? holdWidth + 22f : action == FoldingAction.SwipeRelease ? 28f : 44f;
                float height = stamp ? 35f : action == FoldingAction.SwipeRelease ? 26f : 43f;
                float centerX = x + holdWidth * 0.5f;
                if (centerX + width * 0.5f < leftEdge)
                    continue;

                Draw(notes[visible++], texture, FullImage, centerX, width, height);
            }
            for (int index = visible; index < notes.Length; index++)
                notes[index].enabled = false;
        }

        private static void Draw(RawImage note, Texture texture, Rect uv, float x, float width, float height)
        {
            note.texture = texture;
            note.uvRect = uv;
            note.rectTransform.anchoredPosition = new Vector2(x, -1f);
            note.rectTransform.sizeDelta = new Vector2(width, height);
            note.enabled = true;
        }
    }
}
