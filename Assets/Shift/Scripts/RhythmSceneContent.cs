using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DefaultExecutionOrder(-1000), DisallowMultipleComponent]
    public sealed class RhythmSceneContent : MonoBehaviour
    {
        [Serializable]
        private sealed class Caption
        {
            [SerializeField] internal Text label;
            [SerializeField] internal string key;
        }

        [SerializeField, Tooltip("이 화면에 들어올 때 켜지는 씬의 최상위 오브젝트입니다.")]
        private GameObject[] displayRoots;
        [SerializeField, Tooltip("이 UI 씬이 단독 화면이나 다른 UI의 배경일 때 렌더링하는 카메라입니다.")]
        private Camera editorBackdrop;
        [SerializeField, Tooltip("이 씬의 고정 문구와 번역 키입니다.")]
        private Caption[] captions;

        internal bool Visible { get; private set; }

        private void Awake() => Show(false);

        internal void Show(bool visible, bool renderCamera = false)
        {
            Visible = visible;
            if (editorBackdrop != null)
                editorBackdrop.enabled = visible && renderCamera;
            foreach (GameObject root in displayRoots)
                if (root.activeSelf != visible)
                    root.SetActive(visible);
        }

        internal void ApplyLanguage(RhythmWords words, Font font)
        {
            if (font != null)
            {
                foreach (GameObject root in displayRoots)
                    foreach (Text label in root.GetComponentsInChildren<Text>(true))
                        label.font = font;
            }
            foreach (Caption caption in captions)
                caption.label.text = words.Get(caption.key);
        }
    }
}
