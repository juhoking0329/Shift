using System;
using UnityEngine.InputSystem;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using AOT;
#endif

namespace Shift
{
    internal static class WebShiftKeys
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private static Action<Key, bool> changed;
        private static readonly Action<int> BrowserCallback = Receive;

        [DllImport("__Internal")]
        private static extern void ShiftListenForModifiers(Action<int> callback);

        [DllImport("__Internal")]
        private static extern void ShiftStopListeningForModifiers();

        [MonoPInvokeCallback(typeof(Action<int>))]
        private static void Receive(int code)
        {
            Key key = Math.Abs(code) switch
            {
                1 => Key.LeftShift,
                2 => Key.RightShift,
                _ => Key.None
            };
            changed?.Invoke(key, code > 0);
        }
#endif

        internal static void Start(Action<Key, bool> callback)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            changed = callback;
            ShiftListenForModifiers(BrowserCallback);
#endif
        }

        internal static void Stop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShiftStopListeningForModifiers();
            changed = null;
#endif
        }

        internal static bool UsesBrowserEvents(Key key)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return key is Key.LeftShift or Key.RightShift;
#else
            return false;
#endif
        }
    }
}
