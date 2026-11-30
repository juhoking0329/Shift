using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmGameGuide : MonoBehaviour
    {
        private const float SlideSeconds = 0.5f;

        [SerializeField, Tooltip("기타 설정으로 돌아가는 버튼입니다.")]
        private Button back;
        [SerializeField, Tooltip("기본 조작 네 줄에 표시하는 왼쪽, 오른쪽, 홀드, 떼기 키입니다.")]
        private Text leftKey, rightKey, holdKey, releaseKey;
        [SerializeField, Tooltip("현재 발도장 키를 사용하는 납품 과정의 두 번째와 세 번째 설명입니다.")]
        private Text stampStep, dispatchStep;
        [SerializeField, Tooltip("한글과 영문 본문에 사용하는 인쇄체입니다.")]
        private Font printFont;

        private RectTransform book;
        private Vector2 readingPosition;
        private Coroutine entrySlide;

        internal void Bind(Action close)
        {
            book = (RectTransform)transform;
            readingPosition = book.anchoredPosition;
            back.onClick.AddListener(() => close());
        }

        internal void Open(RhythmWords words, RhythmOptions options)
        {
            book.anchoredPosition = readingPosition;
            if (words.Language is RhythmLanguage.Korean or RhythmLanguage.English)
                foreach (Text label in GetComponentsInChildren<Text>(true))
                    label.font = printFont;

            leftKey.text = BindingName(options.Left, options.AlternateLeft);
            rightKey.text = BindingName(options.Right, options.AlternateRight);
            string stamp = BindingName(options.Stamp, options.AlternateStamp);
            holdKey.text = words.Get("guide.holdKey", stamp);
            releaseKey.text = words.Get("guide.releaseKey", stamp);
            stampStep.text = words.Get("guide.stampStep", stamp);
            dispatchStep.text = words.Get("guide.dispatchStep", stamp);
            entrySlide = StartCoroutine(SlideIntoPlace());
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

        private static string BindingName(Key primary, Key alternate)
        {
            Key key = primary != Key.None ? primary : alternate;
            return key switch
            {
                Key.LeftShift => "Left Shift",
                Key.RightShift => "Right Shift",
                Key.Space => "Spacebar",
                Key.None => "—",
                _ => RhythmWords.KeyName(key)
            };
        }
    }
}
