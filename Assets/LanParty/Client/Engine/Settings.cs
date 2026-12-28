using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Persönliche Einstellungen, gespeichert in den PlayerPrefs.</summary>
    public static class Settings
    {
        public static string Name = "", Token = "", LastAddress = "", RoomName = "";
        public static Avatar Look;
        public static float Music = 0.55f, Sound = 0.85f, MouseSpeed = 1f;
        public static int AudioOffset;
        public static bool Fullscreen = true, VSync = true, Shadows = true, Bloom = true, ScreenShake = true, InvertY, Outlines = true;
        public static int LastBots, LastRounds = 5;

        /// <summary>Beim ersten Start wird ein zufälliger Avatar ausgewürfelt.</summary>
        public static bool FirstRun;

        public static void Load()
        {
            FirstRun = PlayerPrefs.GetString("token", "") == "";
            Token = PlayerPrefs.GetString("token", System.Guid.NewGuid().ToString("N"));
            Name = PlayerPrefs.GetString("name", "");
            LastAddress = PlayerPrefs.GetString("addr", "");
            RoomName = PlayerPrefs.GetString("room", "");
            var rnd = Avatar.Random(new Rng(System.Environment.TickCount));

            Look = new Avatar
            {
                Shape = (byte)PlayerPrefs.GetInt("a0", rnd.Shape), Color = (byte)PlayerPrefs.GetInt("a1", rnd.Color),
                Hat = (byte)PlayerPrefs.GetInt("a2", rnd.Hat), Eyes = (byte)PlayerPrefs.GetInt("a3", rnd.Eyes),
                Extra = (byte)PlayerPrefs.GetInt("a4", rnd.Extra)
            }.Sanitized();
            Music = PlayerPrefs.GetFloat("music", Music);
            Sound = PlayerPrefs.GetFloat("sound", Sound);
            MouseSpeed = PlayerPrefs.GetFloat("mouse", 1f);
            AudioOffset = PlayerPrefs.GetInt("offset", 0);
            Fullscreen = PlayerPrefs.GetInt("full", 1) != 0;
            VSync = PlayerPrefs.GetInt("vsync", 1) != 0;
            Shadows = PlayerPrefs.GetInt("shadow", 1) != 0;
            Bloom = PlayerPrefs.GetInt("bloom", 1) != 0;
            ScreenShake = PlayerPrefs.GetInt("shake", 1) != 0;
            InvertY = PlayerPrefs.GetInt("invy", 0) != 0;
            Outlines = PlayerPrefs.GetInt("outline", 1) != 0;
            LastBots = PlayerPrefs.GetInt("bots", 0);
            HostOnline = PlayerPrefs.GetInt("online", 0) != 0;
            LastRounds = PlayerPrefs.GetInt("rounds", 5);
            if (FirstRun) Save();
        }

        public static void Save()
        {
            if (SelfTest.Running) return;    // der Selbsttest soll nichts verstellen
            PlayerPrefs.SetString("token", Token);
            PlayerPrefs.SetString("name", Name);
            PlayerPrefs.SetString("addr", LastAddress);
            PlayerPrefs.SetString("room", RoomName);
            PlayerPrefs.SetInt("a0", Look.Shape);
            PlayerPrefs.SetInt("a1", Look.Color);
            PlayerPrefs.SetInt("a2", Look.Hat);
            PlayerPrefs.SetInt("a3", Look.Eyes);
            PlayerPrefs.SetInt("a4", Look.Extra);

            PlayerPrefs.SetFloat("music", Music);
            PlayerPrefs.SetFloat("sound", Sound);
            PlayerPrefs.SetFloat("mouse", MouseSpeed);
            PlayerPrefs.SetInt("offset", AudioOffset);
            PlayerPrefs.SetInt("full", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt("shadow", Shadows ? 1 : 0);
            PlayerPrefs.SetInt("bloom", Bloom ? 1 : 0);
            PlayerPrefs.SetInt("shake", ScreenShake ? 1 : 0);
            PlayerPrefs.SetInt("invy", InvertY ? 1 : 0);
            PlayerPrefs.SetInt("outline", Outlines ? 1 : 0);
            PlayerPrefs.SetInt("bots", LastBots);
            PlayerPrefs.SetInt("rounds", LastRounds);
            PlayerPrefs.SetInt("online", HostOnline ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Hostet man, ist der Raum auch übers Internet erreichbar.</summary>
        public static bool HostOnline;

        public static void ApplyGraphics()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : 240;
            QualitySettings.shadows = Shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowDistance = 90;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = 4;

            if (LanParty.Online.WebPage.Active) return;    // die Größe bestimmt das Browserfenster
            var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode)
            {
                if (Fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, mode);
                else
                    Screen.SetResolution(Mathf.Min(1600, Display.main.systemWidth * 4 / 5), Mathf.Min(900, Display.main.systemHeight * 4 / 5), mode);
            }
        }
    }
}
