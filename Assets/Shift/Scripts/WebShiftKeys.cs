using UnityEngine.InputSystem;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;
#endif

namespace Shift
{
    internal static class WebShiftKeys
    {
        private static bool active;
        internal static bool Diagnostics { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int ShiftStartModifierInput();

        [DllImport("__Internal")]
        private static extern void ShiftStopModifierInput();

        [DllImport("__Internal")]
        private static extern int ShiftReadModifierEvent();

        [DllImport("__Internal")]
        private static extern double ShiftModifierEventAge();

        [DllImport("__Internal")]
        private static extern void ShiftTraceModifierEvent(string message);
#endif

        internal static void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int status = ShiftStartModifierInput();
            active = status != 0;
            Diagnostics = status == 2;
#endif
        }

        internal static void Stop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (active) ShiftStopModifierInput();
#endif
            active = false;
            Diagnostics = false;
        }

        internal static bool UsesBrowserEvents(Key key) => active && key is (Key.LeftShift or Key.RightShift);

        internal static bool TryRead(out Key key, out bool pressed, out double inputTime)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (active)
            {
                int code = ShiftReadModifierEvent();
                if (code != 0)
                {
                    key = code switch
                    {
                        1 or -1 => Key.LeftShift,
                        2 or -2 => Key.RightShift,
                        _ => Key.None // Focus was lost. Clear held state without scoring a release.
                    };
                    pressed = code is 1 or 2;
                    inputTime = Time.realtimeSinceStartupAsDouble - ShiftModifierEventAge();
                    return true;
                }
            }
#endif
            key = Key.None;
            pressed = false;
            inputTime = 0;
            return false;
        }

        internal static void Trace(string message)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Diagnostics) ShiftTraceModifierEvent(message);
#endif
        }
    }
}
