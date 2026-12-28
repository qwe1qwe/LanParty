using System;
using System.Runtime.InteropServices;

namespace LanParty.Net
{
    /// <summary>
    /// Windows weckt schlafende Threads sonst nur etwa alle 15,6 ms – zu grob für 60 Servertakte pro Sekunde.
    /// Auf anderen Systemen passiert hier nichts.
    /// </summary>
    internal static class FineTimer
    {
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint Begin(uint milliseconds);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint End(uint milliseconds);
#if UNITY_WEBGL && !UNITY_EDITOR
        private static bool Windows => false;
#else
        private static bool Windows => Environment.OSVersion.Platform == PlatformID.Win32NT;
#endif
        public static void Enter()
        {
            if (!Windows) return;
            try
            {
                Begin(1);
            }
            catch (Exception)
            {
                // ohne feinen Takt läuft der Server trotzdem, nur etwas unruhiger
            }
        }

        public static void Leave()
        {
            if (!Windows) return;
            try
            {
                End(1);
            }
            catch (Exception)
            {
                // siehe oben
            }
        }
    }
}
