namespace ClickIt.Shared.Input
{
    internal class Mouse
    {
        public static bool DisableNativeInput;

        [DllImport("user32.dll", EntryPoint = "SetCursorPos", SetLastError = true)]
        private static extern bool NativeSetCursorPos(int x, int y);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ReadSystemParameter(uint action, uint parameter, out int value, uint flags);

        internal static int GetPointerSpeed()
        {
            const uint getMouseSpeed = 0x0070;
            return ReadSystemParameter(getMouseSpeed, 0, out int speed, 0) ? speed : 10;
        }

        public static bool SetCursorPos(int x, int y)
        {
            if (DisableNativeInput) return true;
            return NativeSetCursorPos(x, y);
        }
        [DllImport("user32.dll")]
        private static extern void mouse_event(int dwFlags, int dx, int dy, int cButtons, int dwExtraInfo);

        public const int MOUSEEVENTF_LEFTDOWN = 0x02;
        public const int MOUSEEVENTF_LEFTUP = 0x04;
        public const int MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const int MOUSEEVENTF_RIGHTUP = 0x0010;
        private const int MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const int MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const int MOUSEEVENTF_WHEEL = 0x0800;
        private const int MOVEMENT_DELAY = 10;
        private const int CLICK_DELAY = 1;
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public static implicit operator SystemDrawingPoint(POINT point)
            {
                return new SystemDrawingPoint(point.X, point.Y);
            }
        }
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);
        public static SystemDrawingPoint GetCursorPosition()
        {
            GetCursorPos(out POINT lpPoint);
            return lpPoint;
        }

        public static bool TryGetCursorPosition(out SystemDrawingPoint position)
        {
            bool success = GetCursorPos(out POINT point);
            position = point;
            return success;
        }
        public static void LeftMouseDown()
        {
            if (DisableNativeInput) return;
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
        }
        public static void LeftMouseUp()
        {
            if (DisableNativeInput) return;
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
        }
        public static void RightMouseDown()
        {
            if (DisableNativeInput) return;
            mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
        }
        public static void RightMouseUp()
        {
            if (DisableNativeInput) return;
            mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
        }
        internal static void Scroll(int delta)
        {
            if (DisableNativeInput || delta == 0) return;
            mouse_event(MOUSEEVENTF_WHEEL, 0, 0, delta, 0);
        }
        internal static void PressButton(Keys button, int delay)
        {
            if (DisableNativeInput) return;
            int down = button switch { Keys.LButton => MOUSEEVENTF_LEFTDOWN, Keys.RButton => MOUSEEVENTF_RIGHTDOWN, Keys.MButton => MOUSEEVENTF_MIDDLEDOWN, _ => 0 };
            int up = button switch { Keys.LButton => MOUSEEVENTF_LEFTUP, Keys.RButton => MOUSEEVENTF_RIGHTUP, Keys.MButton => MOUSEEVENTF_MIDDLEUP, _ => 0 };
            if (down == 0) return;
            mouse_event(down, 0, 0, 0, 0);
            try { if (delay > 0) ClickPipelineTiming.Sleep(delay); }
            finally { mouse_event(up, 0, 0, 0, 0); }
        }
        public static void LeftClick()
        {
            if (DisableNativeInput) return;
            LeftMouseDown();
            Thread.Sleep(CLICK_DELAY);
            LeftMouseUp();
        }
        public static void RightClick()
        {
            if (DisableNativeInput) return;
            RightMouseDown();
            Thread.Sleep(CLICK_DELAY);
            RightMouseUp();
        }
    }
}
