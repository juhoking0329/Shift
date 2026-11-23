using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    internal enum StageDifficulty
    {
        [InspectorName("쉬움")] Easy,
        [InspectorName("보통")] Normal,
        [InspectorName("어려움")] Hard
    }

    [DisallowMultipleComponent]
    public sealed class RhythmStageBoxView : MonoBehaviour
    {
        [Serializable]
        private sealed class Note
        {
            [SerializeField, Tooltip("상자 위에 적히는 텍스트입니다.")]
            private Text label;
            [SerializeField, Tooltip("글씨와 밑줄이 왼쪽부터 드러나는 범위입니다.")]
            private RectMask2D reveal;

            public void SetText(string value) => label.text = value;

            public void Present(float amount)
            {
                reveal.gameObject.SetActive(amount > 0f);
                reveal.padding = new Vector4(0f, 0f, reveal.rectTransform.rect.width * (1f - amount), 0f);
            }
        }

        [Header("뚜껑과 테이프")]
        [SerializeField, Tooltip("바깥쪽 경첩을 따라 회전하는 왼쪽과 오른쪽 뚜껑입니다.")]
        private RhythmStageLid leftLid, rightLid;
        [SerializeField, Tooltip("입장 씬을 에디터에서 열 때 중간으로 보이는 공장 시안입니다.")]
        private GameObject entryPreview;
        [SerializeField, Tooltip("입장 전환 사이에 바깥쪽 경첩 뒤로 보이는 상자의 옆면입니다.")]
        private CanvasGroup boxWalls;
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
        [SerializeField, Tooltip("시작 버튼과 테이프를 자르는 양 끝의 위치입니다.")]
        private Button startButton;
        [SerializeField] private RectTransform cutStart, cutEnd;
        [SerializeField, Min(0.01f), Tooltip("커터칼이 테이프의 위에서 아래까지 내려가는 시간입니다. 단위는 초입니다.")]
        private float cutSeconds = 5f;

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
        [SerializeField, Tooltip("점수와 직원 평가를 담아 한꺼번에 아래로 내려오는 영수증입니다.")]
        private RectTransform receipt;
        [SerializeField, Tooltip("영수증이 위에서 아래로 한 줄씩 인쇄되는 범위입니다.")]
        private RectMask2D printWindow;
        [SerializeField, Tooltip("영수증이 위쪽 화면 밖에서부터 내려오는 거리입니다. 단위는 UI 픽셀입니다.")]
        private float receiptTravel = 420f;
        [SerializeField, Min(0.01f), Tooltip("영수증이 아래로 내려오는 시간입니다. 단위는 초입니다.")]
        private float receiptSeconds = 1.2f;
        [SerializeField, Tooltip("판정별 상자 개수와 영수증의 등급, 직원 평가입니다.")]
        private Text perfect, good, miss, totalLabel, grade, evaluationLabel, evaluation;
        [SerializeField] private Text receiptShift;
        [SerializeField, Tooltip("영수증이 멈추면 오른쪽 위 사각형 안에 찍히는 도장입니다.")]
        private RectTransform stamp;
        [SerializeField, Tooltip("도장이 종이에 닿는 순간 가장자리로 퍼지는 먹 자국입니다.")]
        private RectTransform[] inkFlecks;
        [SerializeField, Tooltip("도장에 찍힐 등급과 직원 평가 문구입니다.")]
        private Text stampGrade, stampCaption;
        [SerializeField, Tooltip("결과 연출 뒤 테이프를 눌러 재도전하는 버튼과 안내입니다.")]
        private Button retry;
        [SerializeField] private Text retryHint;

        private Note[] notes;
        private Vector2 receiptRest, stampRest, cutterRest;
        private Vector3 cutLineScale, cutterScale, stampScale;
        private Quaternion stampRotation;
        private bool startRequested;

        internal void Bind(Action replay = null)
        {
            if (entryPreview != null)
                entryPreview.SetActive(false);
            if (cutter != null)
            {
                cutterRest = cutter.anchoredPosition;
                cutterScale = cutter.localScale;
                cutLineScale = cutLine.localScale;
                startButton.onClick.AddListener(RequestStart);
            }
            if (receipt != null)
            {
                receiptRest = receipt.anchoredPosition;
                stampRest = stamp.anchoredPosition;
                stampScale = stamp.localScale;
                stampRotation = stamp.localRotation;
            }
            if (replay != null)
                retry.onClick.AddListener(() => replay());
        }

        internal void ResetCover(bool sealedBox)
        {
            float angle = sealedBox ? 0f : openDegrees;
            PresentLids(angle, angle, 0f);
            SetTape(sealedBox ? 1f : 0f);
        }

        internal void Prepare(RhythmWords words, int stage, string songName, StageDifficulty level,
            string playerName, string stageTip)
        {
            ResetCover(true);
            if (cutter != null)
            {
                cutter.anchoredPosition = cutterRest;
                cutter.localScale = cutterScale;
                cutter.gameObject.SetActive(true);
                cutLine.gameObject.SetActive(false);
                startButton.gameObject.SetActive(false);
                startRequested = false;
            }
            if (receipt != null)
            {
                if (inkFlecks != null)
                    foreach (RectTransform fleck in inkFlecks) fleck.gameObject.SetActive(false);
                receipt.gameObject.SetActive(false);
                stamp.gameObject.SetActive(false);
                retry.gameObject.SetActive(false);
                retryHint.gameObject.SetActive(false);
            }
            notes ??= cutter == null
                ? new[] { chapter, song, difficulty, nickname, tip, escape }
                : new[] { chapter, song, difficulty, nickname, challenger, tip, escape };
            badgeSlot.SetActive(false);
            foreach (Note note in notes)
                note.Present(0f);

            chapter.SetText(words.Get("box.chapter", words.Get("factory.chapter"), stage));
            song.SetText(words.Get("box.song", songName));
            string coloredLevel = level switch
            {
                StageDifficulty.Normal => "<color=#94640A>NORMAL</color>",
                StageDifficulty.Hard => "<color=#A03030>HARD</color>",
                _ => "<color=#24633F>EASY</color>"
            };
            difficulty.SetText(words.Get("box.difficulty", coloredLevel));
            nickname.SetText(playerName);
            if (cutter != null)
                challenger.SetText(words.Get("paper.challenger", playerName));
            tip.SetText(words.Get("box.tip", stageTip));
            escape.SetText(words.Get("box.escape"));
            if (receiptShift != null)
                receiptShift.text = words.Get("paper.receipt.shift", stage, words.Get("factory.chapter"));
        }

        internal IEnumerator Seal()
        {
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
            if (closeHoldSeconds > 0f)
                yield return new WaitForSecondsRealtime(closeHoldSeconds);
            yield return Animate(tapeSeconds, SetTape);
        }

        internal IEnumerator WriteInformation()
        {
            for (int index = 0; index < notes.Length; index++)
            {
                if (index == 3)
                    badgeSlot.SetActive(true);
                yield return Animate(writeSeconds, notes[index].Present);
            }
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
                yield return null;
            startButton.gameObject.SetActive(false);
        }

        internal IEnumerator CutTape()
        {
            yield return Animate(0.24f, progress =>
            {
                cutter.anchoredPosition = Vector2.Lerp(cutterRest, cutStart.anchoredPosition, progress);
                cutter.localScale = cutterScale * Mathf.Lerp(1f, 0.72f, progress);
            });
            PresentCut(0f);
            cutLine.gameObject.SetActive(true);
            yield return Animate(cutSeconds, PresentCut);
            cutter.gameObject.SetActive(false);
        }

        internal IEnumerator Open()
        {
            foreach (Note note in notes)
                note.Present(0f);
            badgeSlot.SetActive(false);
            cutLine.gameObject.SetActive(false);
            yield return Animate(lidSeconds, progress =>
            {
                float angle = Mathf.SmoothStep(0f, openDegrees, progress);
                PresentLids(angle, angle, 0f);
            });
        }

        internal IEnumerator ShowReceipt(RhythmWords words, BoxFoldingRun run, Action feedClick, Action stampImpact)
        {
            string earned = GradeFor(run);
            int shownPerfect = -1, shownGood = -1, shownMiss = -1;
            totalLabel.text = words.Get("receipt.total");
            grade.text = earned;
            evaluationLabel.text = words.Get("receipt.evaluation");
            evaluation.text = words.Get($"receipt.comment.{earned}");
            stampGrade.text = earned;
            stampCaption.text = words.Get(earned == "A+" || earned == "A" ? "paper.stamp.honors" : "paper.stamp.checked");
            retryHint.text = words.Get("paper.retry");

            Color ink = run.Cleared ? new Color32(42, 79, 58, 255) : new Color32(141, 52, 43, 255);
            stampGrade.color = ink;
            stampCaption.color = ink;
            receipt.anchoredPosition = receiptRest;
            receipt.gameObject.SetActive(true);
            int lastFeedClick = -1;
            yield return Animate(receiptSeconds, progress =>
            {
                float teeth = progress * 29f;
                int feedClickIndex = Mathf.FloorToInt(teeth / 3f);
                if (feedClickIndex != lastFeedClick)
                {
                    lastFeedClick = feedClickIndex;
                    feedClick();
                }
                float feed = (Mathf.Floor(teeth) + Mathf.SmoothStep(0f, 1f, Mathf.Repeat(teeth, 1f))) / 29f;
                if (printWindow != null)
                {
                    printWindow.padding = new Vector4(0f, receipt.rect.height * (1f - feed), 0f, 0f);
                    receipt.anchoredPosition = receiptRest + Vector2.up * (Mathf.Sin(teeth * Mathf.PI * 2f) * 1.6f);
                }
                else
                    receipt.anchoredPosition = receiptRest + Vector2.up * (receiptTravel * (1f - feed));
                PrintCount(words, perfect, run.PerfectDeliveries, Mathf.InverseLerp(.25f, .60f, feed), ref shownPerfect);
                PrintCount(words, good, run.Delivered - run.PerfectDeliveries, Mathf.InverseLerp(.35f, .71f, feed), ref shownGood);
                PrintCount(words, miss, run.Rejected, Mathf.InverseLerp(.44f, .81f, feed), ref shownMiss);
            });
            yield return new WaitForSecondsRealtime(0.18f);

            stamp.gameObject.SetActive(true);
            float tilt = run.Cleared ? 5f : -8f;
            yield return Animate(0.12f, progress =>
            {
                float fall = progress * progress;
                stamp.anchoredPosition = stampRest + Vector2.up * Mathf.Lerp(54f, 0f, fall);
                stamp.localRotation = stampRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(tilt * 3f, tilt, fall));
                stamp.localScale = stampScale * Mathf.Lerp(1.55f, 0.90f, fall);
            });
            stampImpact();
            if (inkFlecks != null)
                foreach (RectTransform fleck in inkFlecks) fleck.gameObject.SetActive(true);
            yield return Animate(.27f, progress =>
            {
                stamp.localScale = stampScale * (1f - .10f * Mathf.Cos(progress * Mathf.PI * 2f) * (1f - progress));
                if (inkFlecks == null) return;
                for (int i = 0; i < inkFlecks.Length; i++)
                {
                    float angle = (i + .30f) * 2f * Mathf.PI / inkFlecks.Length;
                    float distance = Mathf.Lerp(.39f, .55f, 1f - (1f - progress) * (1f - progress));
                    inkFlecks[i].anchoredPosition = new Vector2(Mathf.Cos(angle) * stamp.rect.width,
                        Mathf.Sin(angle) * stamp.rect.height) * distance;
                    inkFlecks[i].localScale = Vector3.one * (1f - progress);
                }
            });
            if (inkFlecks != null)
                foreach (RectTransform fleck in inkFlecks) fleck.gameObject.SetActive(false);
            retry.gameObject.SetActive(true);
            retryHint.gameObject.SetActive(true);
        }

        private static void PrintCount(RhythmWords words, Text label, int total, float progress, ref int shown)
        {
            int value = Mathf.RoundToInt(total * progress);
            if (value == shown) return;
            shown = value;
            label.text = words.Get("paper.receipt.count", value);
        }

        private static string GradeFor(BoxFoldingRun run)
        {
            if (run.PerfectRun) return "A+";
            if (run.Delivered == run.TotalBoxes) return "A";
            if ((long)run.Delivered * 10 >= (long)run.TotalBoxes * 9) return "B+";
            return run.Cleared ? "B" : "C";
        }

        private static IEnumerator Animate(float duration, Action<float> present)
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

        private void PresentCut(float progress)
        {
            cutter.anchoredPosition = Vector2.Lerp(cutStart.anchoredPosition, cutEnd.anchoredPosition, progress);
            cutLine.localScale = new Vector3(cutLineScale.x, progress, cutLineScale.z);
        }
    }
}
