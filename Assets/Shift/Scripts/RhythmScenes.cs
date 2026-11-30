using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift
{
    internal enum RhythmScreen
    {
        Opening, MainMenu, Settings, StageSelect, Tutorial, Calibration, TutorialLoading,
        StageEntry, StageLoading, Gameplay, Pause, StageResults, GameGuide, MusicGallery
    }

    internal sealed class RhythmScenes
    {
        private static readonly RhythmScreen[] Screens = (RhythmScreen[])Enum.GetValues(typeof(RhythmScreen));
        private readonly Dictionary<RhythmScreen, RhythmSceneContent> contents = new Dictionary<RhythmScreen, RhythmSceneContent>();

        private static string PathFor(RhythmScreen screen) => $"Assets/Shift/Scenes/{screen}.unity";

        internal static RhythmScreen ScreenAtStart()
        {
            Scene active = SceneManager.GetActiveScene();
            return Enum.TryParse(active.name, out RhythmScreen screen) && active.path == PathFor(screen)
                ? screen : RhythmScreen.Opening;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LoadOpeningForDirectPlay()
        {
            if (ScreenAtStart() != RhythmScreen.Opening && !SceneManager.GetSceneByPath(PathFor(RhythmScreen.Opening)).isLoaded)
                LoadScene(RhythmScreen.Opening);
        }

        internal IEnumerator Load()
        {
            foreach (RhythmScreen screen in Screens)
            {
                string path = PathFor(screen);
                Scene scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    yield return LoadScene(screen);
                    scene = SceneManager.GetSceneByPath(path);
                }

                contents.Add(screen, FindInScene<RhythmSceneContent>(scene));
            }
        }

        internal T Find<T>(RhythmScreen screen) where T : Component => FindInScene<T>(contents[screen].gameObject.scene);

        internal void Show(RhythmScreen front, RhythmScreen? backdrop = null, RhythmScreen? overlay = null)
        {
            RhythmScreen background = backdrop ?? front;
            foreach (var item in contents)
                item.Value.Show(item.Key == front || item.Key == backdrop || item.Key == overlay,
                    item.Key == background);
            Scene target = contents[background].gameObject.scene;
            if (SceneManager.GetActiveScene() != target)
                SceneManager.SetActiveScene(target);
        }

        internal void ShowOverlay(RhythmScreen screen, bool visible) => contents[screen].Show(visible);
        internal bool IsVisible(RhythmScreen screen) => contents[screen].Visible;

        internal void ApplyLanguage(RhythmWords words, Font font)
        {
            foreach (RhythmSceneContent content in contents.Values)
                content.ApplyLanguage(words, font);
        }

        private static AsyncOperation LoadScene(RhythmScreen screen)
        {
            int index = SceneUtility.GetBuildIndexByScenePath(PathFor(screen));
            if (index < 0)
                throw new InvalidOperationException($"{screen} 씬을 Build Settings에서 활성화해 주세요.");
            return SceneManager.LoadSceneAsync(index, LoadSceneMode.Additive);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                    return component;
            }
            throw new InvalidOperationException($"{scene.name} 씬에서 {typeof(T).Name} 컴포넌트를 찾을 수 없습니다.");
        }
    }
}
