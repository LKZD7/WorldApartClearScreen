using System;
using System.Runtime.InteropServices;

namespace WorldApartClearScreen
{
    /// <summary>
    /// 键鼠空闲与前台窗口判断。刻意不依赖 Unity 的旧/新输入系统，
    /// 因为游戏的 Active Input Handling 可能在后续版本切换。
    /// </summary>
    internal static class NativeInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        private static uint _pid;

        public static uint IdleMilliseconds()
        {
            var info = new LASTINPUTINFO
            {
                cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO))
            };

            if (!GetLastInputInfo(ref info)) return 0;

            // GetLastInputInfo 的 dwTime 是 32 位 tick，直接做无符号减法可安全处理回绕。
            return unchecked((uint)Environment.TickCount - info.dwTime);
        }

        public static bool IsGameForeground()
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);

            if (_pid == 0) _pid = GetCurrentProcessId();
            return pid == _pid;
        }
    }
}
