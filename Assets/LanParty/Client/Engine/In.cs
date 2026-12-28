using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>
    /// Einzige Stelle, die Tastatur, Maus und Controller abfragt. Spiele und Menüs lesen nur die abstrakten Aktionen –
    /// neue Minispiele brauchen deshalb keinen eigenen Gerätecode.
    /// </summary>
    public static class In
    {
        public static Vector2 Pointer, PointerDelta;
        public static bool Click, ClickHeld, ClickUp, AltDown, AltHeld;
        public static float Wheel;
        public static string Typed = "";
        public static V2 Move;
        public static Vector2 Look;    // Look: Drehung in Grad seit dem letzten Bild

        /// <summary>Aktionen: A springen/bestätigen, B rempeln/Schub, C werfen, D nachladen/schleichen.</summary>
        public static bool A, B, C, D, ADown, BDown, CDown, DDown;
        public static readonly bool[] ArrowDown = new bool[4], ArrowHeld = new bool[4];    // links, runter, hoch, rechts
        public static bool Confirm, Back, Tab, PauseDown;

        /// <summary>Vorspulen und Überspringen, wenn nur noch Bots spielen (V / U oder RB / Y).</summary>
        public static bool FastDown, SkipDown;
        public static Vector2 Nav;
        public static int Digit = -1;
        public static bool Backspace, Paste, Enter;

        /// <summary>true, wenn zuletzt ein Controller benutzt wurde (für Tastenhinweise und Fokusrahmen).</summary>
        public static bool Pad;
        public static bool KeyboardNav;
        private static bool _axes = true;
        private static Vector2 _lastMouse;
        private static float _navAt;
        private static Vector2 _navHeld;
        private static readonly bool[] _padPrev = new bool[4];

        private static float Axis(string n)
        {
            if (!_axes) return 0;
            try
            {
                return Input.GetAxisRaw(n);
            }
            catch (System.ArgumentException)
            {
                _axes = false;
                Debug.LogWarning("Controller-Achsen fehlen im InputManager – Controller ist deaktiviert.");
                return 0;
            }
        }

        private static float Dead(float v)
        {
            float a = Mathf.Abs(v);
            return a < .2f ? 0 : Mathf.Sign(v) * (a - .2f) / .8f;
        }

        private static bool K(KeyCode a) => Input.GetKey(a);
        private static bool KD(KeyCode a) => Input.GetKeyDown(a);
        private static bool J(int b) => Input.GetKey(KeyCode.JoystickButton0 + b);
        private static bool JD(int b) => Input.GetKeyDown(KeyCode.JoystickButton0 + b);

        public static void Poll(float dt)
        {
            float k = 1080f / Mathf.Max(1, Screen.height);
            var m = Input.mousePosition;
            Pointer = new Vector2(m.x * k, 1080f - m.y * k);
            PointerDelta = Pointer - _lastMouse;
            if (PointerDelta.sqrMagnitude > 4)
            {
                KeyboardNav = false;
                Pad = false;
            }
            _lastMouse = Pointer;

            Click = Input.GetMouseButtonDown(0);
            ClickHeld = Input.GetMouseButton(0);
            ClickUp = Input.GetMouseButtonUp(0);
            AltDown = Input.GetMouseButtonDown(1);
            AltHeld = Input.GetMouseButton(1);
            Wheel = Input.mouseScrollDelta.y;
            Typed = Input.inputString ?? "";
            Backspace = KD(KeyCode.Backspace);
            Enter = KD(KeyCode.Return) || KD(KeyCode.KeypadEnter);
            Paste = (K(KeyCode.LeftControl) || K(KeyCode.RightControl)) && KD(KeyCode.V);

            // Bewegung
            float x = (K(KeyCode.D) || K(KeyCode.RightArrow) ? 1 : 0) - (K(KeyCode.A) || K(KeyCode.LeftArrow) ? 1 : 0),
                y = (K(KeyCode.W) || K(KeyCode.UpArrow) ? 1 : 0) - (K(KeyCode.S) || K(KeyCode.DownArrow) ? 1 : 0);
            float jx = Dead(Axis("JoyX")) + Mathf.Round(Axis("JoyDX")), jy = Dead(Axis("JoyY")) + Mathf.Round(Axis("JoyDY")),
                rx = Dead(Axis("JoyRX")), ry = Dead(Axis("JoyRY")), lt = Axis("JoyLT"), rt = Axis("JoyRT");
            bool pad = Mathf.Abs(jx) + Mathf.Abs(jy) + Mathf.Abs(rx) + Mathf.Abs(ry) > .3f || lt > .3f || rt > .3f;
            for (int i = 0; i < 8 && !pad; i++) pad = J(i);
            if (pad) Pad = true;
            else if (x != 0 || y != 0 || Click) Pad = false;

            Move = new V2(Mathf.Clamp(x + jx, -1, 1), Mathf.Clamp(y + jy, -1, 1)).ClampLen(1);
            if (rt > .3f && Move.Y == 0) TriggerGas = 1;
            else if (lt > .3f && Move.Y == 0) TriggerGas = -1;
            else TriggerGas = 0;
            float ms = Settings.MouseSpeed;
            Look = new Vector2(Axis("Mouse X") * ms * 2.2f + rx * 210 * dt * ms,
                (Axis("Mouse Y") * ms * 2.2f + ry * 140 * dt * ms) * (Settings.InvertY ? -1 : 1));

            // Aktionen
            bool a = K(KeyCode.Space) || J(0), b = K(KeyCode.LeftShift) || K(KeyCode.RightShift) || J(2) || J(1),
                c = Input.GetMouseButton(0) || rt > .4f, d = K(KeyCode.R) || K(KeyCode.LeftControl) || K(KeyCode.C) || AltHeld || lt > .4f;
            ADown = a && !A;
            BDown = b && !B;
            CDown = c && !C;
            DDown = d && !D;
            A = a;
            B = b;
            C = c;
            D = d;

            // Pfeile für das Rhythmusspiel: Pfeiltasten, WASD, Steuerkreuz oder ABXY
            ArrowHeld[0] = K(KeyCode.LeftArrow) || K(KeyCode.A) || J(2);
            ArrowHeld[1] = K(KeyCode.DownArrow) || K(KeyCode.S) || J(0);
            ArrowHeld[2] = K(KeyCode.UpArrow) || K(KeyCode.W) || J(3);
            ArrowHeld[3] = K(KeyCode.RightArrow) || K(KeyCode.D) || J(1);

            ArrowDown[0] = KD(KeyCode.LeftArrow) || KD(KeyCode.A) || JD(2);
            ArrowDown[1] = KD(KeyCode.DownArrow) || KD(KeyCode.S) || JD(0);
            ArrowDown[2] = KD(KeyCode.UpArrow) || KD(KeyCode.W) || JD(3);
            ArrowDown[3] = KD(KeyCode.RightArrow) || KD(KeyCode.D) || JD(1);
            float px = Axis("JoyDX"), py = Axis("JoyDY");
            var dp = new[] { px < -.5f, py < -.5f, py > .5f, px > .5f };
            for (int i = 0; i < 4; i++)
            {
                if (dp[i] && !_padPrev[i]) ArrowDown[i] = true;
                ArrowHeld[i] |= dp[i];
                _padPrev[i] = dp[i];
            }

            if (Auto)
            {
                Move = AutoMove;
                Look = AutoLook;
                ADown = AutoA && !A;
                BDown = AutoB && !B;
                CDown = AutoC && !C;
                A = AutoA;
                B = AutoB;
                C = AutoC;
            }
            // Menüs
            Confirm = Enter || JD(0);
            Back = KD(KeyCode.Escape) || JD(1);
            PauseDown = KD(KeyCode.Escape) || JD(7);
            Tab = K(KeyCode.Tab) || J(6);
            FastDown = KD(KeyCode.V) || JD(5);
            SkipDown = KD(KeyCode.U) || JD(3);
            Digit = -1;
            for (int i = 0; i < 10; i++)
                if (KD(KeyCode.Alpha0 + i)) Digit = i;

            var nav = new Vector2((K(KeyCode.RightArrow) ? 1 : 0) - (K(KeyCode.LeftArrow) ? 1 : 0) + Mathf.Round(jx),
                (K(KeyCode.DownArrow) ? 1 : 0) - (K(KeyCode.UpArrow) ? 1 : 0) - Mathf.Round(jy));
            nav = new Vector2(Mathf.Clamp(nav.x, -1, 1), Mathf.Clamp(nav.y, -1, 1));
            if (nav.x != 0) nav.y = 0;
            Nav = Vector2.zero;
            if (nav != _navHeld)
            {
                _navHeld = nav;
                Nav = nav;
                _navAt = Time.unscaledTime + .38f;
            }
            else if (nav != Vector2.zero && Time.unscaledTime > _navAt)
            {
                Nav = nav;
                _navAt = Time.unscaledTime + .11f;
            }
            if (Nav != Vector2.zero) KeyboardNav = true;
        }

        public static float TriggerGas;

        /// <summary>Nur für den Selbsttest: ersetzt die Geräte durch vorgegebene Werte.</summary>
        public static bool Auto, AutoA, AutoB, AutoC;
        public static V2 AutoMove;
        public static Vector2 AutoLook;
    }
}
