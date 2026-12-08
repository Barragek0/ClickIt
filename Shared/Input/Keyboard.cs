namespace ClickIt.Shared.Input
{
    internal static class Keyboard
    {
        private const int KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const int KEYEVENTF_KEYUP = 0x0002;
        [DllImport("user32.dll")]
        private static extern uint keybd_event(byte bVk, byte bScan, int dwFlags, int dwExtraInfo);
#if CLICKIT_POE2
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int nVirtKey);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
#else
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);
#endif
        public static void KeyDown(Keys key)
        {
            _ = keybd_event((byte)key, 0, KEYEVENTF_EXTENDEDKEY, 0);
        }
        public static void KeyUp(Keys key)
        {
            _ = keybd_event((byte)key, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, 0);
        }
        public static void KeyPress(Keys key, int delay)
        {
            KeyDown(key);
            Thread.Sleep(delay);
            KeyUp(key);
        }
        public static bool IsKeyDown(Keys key)
        {
#if CLICKIT_POE2
            // GetAsyncKeyState reports physical mouse buttons; preserve logical button mapping.
            if (key == Keys.LButton || key == Keys.RButton)
                key = ResolvePhysicalMouseKey(key, GetSystemMetrics(23) != 0);
            return GetAsyncKeyState((int)key) < 0;
#else
            return GetKeyState((int)key) < 0;
#endif
        }

#if CLICKIT_POE2
        internal static Keys ResolvePhysicalMouseKey(Keys key, bool buttonsSwapped)
            => !buttonsSwapped ? key : key == Keys.LButton ? Keys.RButton : key == Keys.RButton ? Keys.LButton : key;
#endif

        internal static bool IsHostKeyDown(Keys key)
        {
#if CLICKIT_POE2
            return IsKeyDown(key);
#else
            return global::ExileCore.Input.GetKeyState(key);
#endif
        }
    }
}
