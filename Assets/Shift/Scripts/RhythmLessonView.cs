using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmLessonView : MonoBehaviour
    {
        [SerializeField, Tooltip("튜토리얼의 단계 이름과 판정 보정용 박자 표시입니다.")]
        private Text[] lessonLabels, calibrationBeats;
        [SerializeField, Tooltip("튜토리얼 제목, 설명과 진행 버튼의 글자입니다.")]
        private Text tutorialTitle, tutorialDetail, tutorialContinueLabel, tutorialSkipLabel;
        [SerializeField, Tooltip("계속과 건너뛰기 버튼입니다.")]
        private Button tutorialContinue, tutorialSkip;

        private RhythmWords words;

        internal void Bind(BoxFoldingPrototype game, RhythmWords language, bool calibration)
        {
            words = language;
            tutorialContinue.interactable = !calibration;
            tutorialContinue.onClick.AddListener(game.ContinueTutorial);
            tutorialSkip.onClick.AddListener(game.SkipTutorial);
        }

        internal void ShowLesson(int step, string title, string detail, string action)
        {
            for (int index = 0; index < lessonLabels.Length; index++)
                lessonLabels[index].color = index == step ? new Color32(115, 56, 28, 255) : new Color32(105, 98, 82, 255);
            tutorialTitle.text = title;
            tutorialDetail.text = detail;
            tutorialContinueLabel.text = action;
            tutorialSkipLabel.text = words.Get("lesson.skip");
        }

        internal void ShowCalibration(int beat, int received, double currentOffset, bool countIn, bool standalone)
        {
            ShowLesson(0, words.Get("cal.title"), words.Get(countIn ? "cal.countin" : "cal.tap", received, currentOffset),
                words.Get("cal.listening"));
            tutorialSkipLabel.text = words.Get(standalone ? "cal.cancel" : "lesson.skip");
            for (int i = 0; i < calibrationBeats.Length; i++)
                calibrationBeats[i].color = i == beat ? new Color32(148, 68, 36, 255) : new Color32(110, 105, 88, 255);
        }

    }
}
