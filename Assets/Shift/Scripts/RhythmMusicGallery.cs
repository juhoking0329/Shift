using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmMusicGallery : MonoBehaviour
    {
        private const float SlideSeconds = 0.5f;

        [SerializeField, Tooltip("기타 설정으로 돌아가는 버튼입니다.")]
        private Button back;
        [SerializeField, Tooltip("스테이지 순서대로 놓은 곡 재생 버튼입니다.")]
        private Button[] trackButtons;
        [SerializeField, Tooltip("곡 버튼에 적는 곡 이름 또는 잠금 안내입니다. 곡 버튼과 같은 순서입니다.")]
        private Text[] trackTitles;
        [SerializeField, Tooltip("지금 재생 중인 곡 이름을 적는 글자입니다.")]
        private Text nowPlayingTitle;
        [SerializeField, Tooltip("스테이지별 한국어, 영어, 일본어, 중국어 간체 가사가 담긴 텍스트 에셋입니다.")]
        private TextAsset lyricsAsset;
        [SerializeField, Tooltip("현재 곡의 가사를 표시하는 스크롤 콘텐츠의 글자입니다.")]
        private Text lyricsText;
        [SerializeField, Tooltip("곡을 바꿀 때 가사를 맨 위로 되돌리는 세로 스크롤 영역입니다.")]
        private ScrollRect lyricsScroll;
        [SerializeField, Tooltip("재생 중인 곡과 나머지 곡 이름의 글자색입니다.")]
        private Color playingColor = new Color32(176, 74, 46, 255), idleColor = new Color32(57, 41, 31, 255);
        [SerializeField, Tooltip("한글과 영문 본문에 사용하는 인쇄체입니다.")]
        private Font printFont;

        private RectTransform book;
        private Vector2 readingPosition;
        private Coroutine entrySlide;
        private RhythmWords words;
        private RhythmLyrics lyrics;

        internal void Bind(Action close, Action<int> toggleTrack)
        {
            book = (RectTransform)transform;
            readingPosition = book.anchoredPosition;
            back.onClick.AddListener(() => close());
            for (int index = 0; index < trackButtons.Length; index++)
            {
                int track = index;
                trackButtons[index].onClick.AddListener(() => toggleTrack(track));
            }
        }

        internal void Open(RhythmWords words, string[] titles, bool[] unlocked)
        {
            this.words = words;
            lyrics = new RhythmLyrics(lyricsAsset);
            book.anchoredPosition = readingPosition;
            if (words.Language is RhythmLanguage.Korean or RhythmLanguage.English)
                foreach (Text label in GetComponentsInChildren<Text>(true))
                    label.font = printFont;
            if (lyricsText != null) lyricsText.font = nowPlayingTitle.font;

            for (int index = 0; index < trackButtons.Length; index++)
            {
                bool available = index < unlocked.Length && unlocked[index];
                trackButtons[index].interactable = available;
                trackTitles[index].text = available ? titles[index] : words.Get("stage.requirement", index + 1);
            }
            ShowPlaying(-1);
            entrySlide = StartCoroutine(SlideIntoPlace());
        }

        internal void ShowPlaying(int track)
        {
            for (int index = 0; index < trackTitles.Length; index++)
                trackTitles[index].color = index == track ? playingColor : idleColor;
            nowPlayingTitle.text = track >= 0 && track < trackTitles.Length
                ? trackTitles[track].text : words.Get("gallery.idle");
            if (lyricsText != null)
                lyricsText.text = track >= 0 && words != null && lyrics != null
                    ? lyrics.Get(track + 1, words.Language) : string.Empty;
            if (lyricsScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                lyricsScroll.StopMovement();
                lyricsScroll.verticalNormalizedPosition = 1f;
            }
        }

        internal void StopEntrySlide()
        {
            if (entrySlide == null) return;
            StopCoroutine(entrySlide);
            entrySlide = null;
        }

        private IEnumerator SlideIntoPlace()
        {
            RectTransform pageArea = (RectTransform)book.parent;
            float startY = pageArea.rect.height * 0.5f - book.rect.yMin + 32f;
            double end = Time.unscaledTimeAsDouble + SlideSeconds;
            while (Time.unscaledTimeAsDouble < end)
            {
                float remaining = (float)((end - Time.unscaledTimeAsDouble) / SlideSeconds);
                float y = Mathf.Lerp(readingPosition.y, startY, remaining * remaining);
                book.anchoredPosition = new Vector2(readingPosition.x, y);
                yield return null;
            }
            book.anchoredPosition = readingPosition;
            entrySlide = null;
        }
    }
}
