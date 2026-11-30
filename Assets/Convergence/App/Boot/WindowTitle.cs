#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2252: the Windows player's title bar shows <see cref="GameApp.Title"/>. Unity titles the window with productName,
    /// which is the short "Convergence" because on Windows it names the save folder, so the window is retitled at startup.
    /// Every other platform has no title bar to set, and this does nothing.
    /// </summary>
    public static class WindowTitle
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                pid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                EnumWindows(RetitleOwn, IntPtr.Zero);
            }
            catch (Exception) { }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static uint pid;

        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool RetitleOwn(IntPtr hwnd, IntPtr lParam)
        {
            GetWindowThreadProcessId(hwnd, out uint owner);
            if (owner != pid || !IsWindowVisible(hwnd)) return true;
            SetWindowTextW(hwnd, GameApp.Title);
            return false;
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowTextW(IntPtr hwnd, string text);
#endif
    }
}
