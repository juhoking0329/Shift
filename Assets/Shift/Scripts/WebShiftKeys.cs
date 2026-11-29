using UnityEngine.InputSystem;

#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
#endif

namespace Shift
{
    internal static class WebShiftKeys
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)]
        internal struct ShiftState : IInputStateTypeInfo
        {
            public FourCC format => new FourCC('S', 'H', 'F', 'T');

            [InputControl(name = "leftShift", layout = "Button", bit = 0)]
            [InputControl(name = "rightShift", layout = "Button", bit = 1)]
            public uint buttons;
        }

        [InputControlLayout(stateType = typeof(ShiftState))]
        internal sealed class WebShiftDevice : InputDevice { }

        private static WebShiftDevice device;
        private static ButtonControl left, right;
        private static bool layoutRegistered;
        private static readonly Action<int> StateChanged = ReceiveState;

        [DllImport("__Internal")]
        private static extern void ShiftListenForModifiers(Action<int> callback);

        [DllImport("__Internal")]
        private static extern void ShiftStopListeningForModifiers();

        [MonoPInvokeCallback(typeof(Action<int>))]
        private static void ReceiveState(int buttons)
        {
            if (device == null) return;
            if (buttons < 0)
                InputSystem.ResetDevice(device);
            else
                InputSystem.QueueStateEvent(device, new ShiftState { buttons = (uint)buttons },
                    Time.realtimeSinceStartupAsDouble);
        }
#endif

        internal static void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (device != null) return;
            if (!layoutRegistered)
            {
                InputSystem.RegisterLayout<WebShiftDevice>();
                layoutRegistered = true;
            }
            device = InputSystem.AddDevice<WebShiftDevice>();
            left = device.GetChildControl<ButtonControl>("leftShift");
            right = device.GetChildControl<ButtonControl>("rightShift");
            ShiftListenForModifiers(StateChanged);
#endif
        }

        internal static void Stop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (device == null) return;
            ShiftStopListeningForModifiers();
            InputSystem.RemoveDevice(device);
            device = null;
            left = right = null;
#endif
        }

        internal static string BindingPath(Key key)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (key == Key.LeftShift) return "<WebShiftDevice>/leftShift";
            if (key == Key.RightShift) return "<WebShiftDevice>/rightShift";
#endif
            return null;
        }

        internal static Key PressedThisFrame()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (right?.wasPressedThisFrame == true) return Key.RightShift;
            if (left?.wasPressedThisFrame == true) return Key.LeftShift;
#endif
            return Key.None;
        }
    }
}
