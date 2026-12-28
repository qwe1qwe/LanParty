using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Farben der Oberfläche an einer Stelle.</summary>
    public static class Pal
    {
        public static readonly Color Night = Conv.Hex(0x160B33), Panel = Conv.Hex(0x34207A), PanelDark = Conv.Hex(0x24155A),
            PanelLite = Conv.Hex(0x4A32A0), Yellow = Conv.Hex(0xFFD93B), Pink = Conv.Hex(0xFF4FA8), Cyan = Conv.Hex(0x35E0FF),
            Lime = Conv.Hex(0x8CF23B), Red = Conv.Hex(0xFF4656), Orange = Conv.Hex(0xFF9A2E), Text = Color.white, Soft = Conv.Hex(0xCFC4F5),
            Dim = Conv.Hex(0x9A8BD0), Ink = Conv.Hex(0x1B1036), Gold = Conv.Hex(0xFFC928), Silver = Conv.Hex(0xD5DCEB),
            Bronze = Conv.Hex(0xE09A5A);

        public static Color Place(int p) => p == 1 ? Gold : p == 2 ? Silver : p == 3 ? Bronze : Soft;
    }

    public enum BtnStyle { Primary, Normal, Quiet, Danger, Good }

    /// <summary>
    /// Bedienelemente im Sofortmodus: Aufruf zeichnet und liefert zugleich die Eingabe. Maus, Tastatur und Controller
    /// funktionieren überall gleich, weil sich jedes Element hier als Fokusziel anmeldet.
    /// </summary>
    public static class Ui
    {
        private struct Focusable
        {
            public string Id;
            public Vector2 C;
            public float W, H;
        }

        private static readonly List<Focusable> _now = new List<Focusable>(), _prev = new List<Focusable>();
        private static readonly Dictionary<string, float> _anim = new Dictionary<string, float>();
        private static string _focus, _press, _edit;
        private static float _dt;
        public static Painter P;

        /// <summary>Gesperrt, solange ein Dialog darüber liegt.</summary>
        public static bool Blocked;
        private static int _layer, _topLayer, _lastTop;
        private static string _lastHover = "";

        public static bool Editing => _edit != null;
        public static string FocusId => _focus;

        public static void BeginFrame(Painter p, float dt)
        {
            P = p;
            _dt = dt;
            _prev.Clear();
            _prev.AddRange(_now);
            _now.Clear();
            _lastTop = _topLayer;
            _topLayer = 0;
            _layer = 0;
            Blocked = false;

            if (_edit == null && In.Nav != Vector2.zero && _prev.Count > 0)
            {
                int cur = _prev.FindIndex(f => f.Id == _focus);
                if (cur < 0)
                {
                    _focus = _prev[0].Id;
                    return;
                }
                var c = _prev[cur];
                float best = 1e9f;
                string id = null;

                foreach (var f in _prev)
                {
                    if (f.Id == c.Id) continue;
                    var d = f.C - c.C;
                    float along = Vector2.Dot(d, In.Nav);
                    if (along < 4) continue;
                    float side = Mathf.Abs(d.x * In.Nav.y + d.y * In.Nav.x);
                    float score = along + side * 2.4f;
                    if (score < best)
                    {
                        best = score;
                        id = f.Id;
                    }
                }
                if (id != null)
                {
                    _focus = id;
                    Sound.Play("ui_hover", .7f);
                }
            }
        }

        public static void EndFrame()
        {
            if (!In.ClickHeld) _press = null;
            if (_focus != null && !_now.Exists(f => f.Id == _focus))
                _focus = _now.Count > 0 && (In.Pad || In.KeyboardNav) ? _now[0].Id : null;
        }

        /// <summary>Alles danach liegt über dem Bisherigen; Elemente darunter reagieren nicht mehr.</summary>
        public static void Layer()
        {
            _layer++;
            _topLayer = Mathf.Max(_topLayer, _layer);
            if (_layer == _lastTop)
            {
                _now.Clear();
            }
        }

        private static bool Active => _layer >= _lastTop && !Blocked;
        public static void Focus(string id) => _focus = id;

        /// <summary>Weich nachgeführter Wert je Schlüssel.</summary>
        public static float Anim(string key, float target, float speed = 14, float start = 0)
        {
            if (!_anim.TryGetValue(key, out float v)) v = start;
            v = Mathf.Lerp(v, target, 1 - Mathf.Exp(-speed * _dt));
            if (Mathf.Abs(v - target) < .0005f) v = target;
            _anim[key] = v;
            return v;
        }

        public static void ResetAnim(string key) => _anim.Remove(key);

        private static bool Over(float x, float y, float w, float h)
        {
            var a = P.Map(x, y);
            var b = P.Map(x + w, y + h);
            return In.Pointer.x >= a.x && In.Pointer.x <= b.x && In.Pointer.y >= a.y && In.Pointer.y <= b.y;
        }

        /// <summary>Unsichtbare Klickfläche. hover: 0..1 für die Darstellung.</summary>
        public static bool Hit(string id, float x, float y, float w, float h, out float hover, out float press, bool enabled = true)
        {
            bool act = enabled && Active && P.CurrentAlpha > .5f;
            if (act)
            {
                var c = P.Map(x + w / 2, y + h / 2);
                _now.Add(new Focusable { Id = id, C = c, W = w, H = h });
            }

            bool mouse = act && !In.Pad && !In.KeyboardNav && Over(x, y, w, h), foc = act && _focus == id && (In.Pad || In.KeyboardNav);
            if (mouse)
            {
                _focus = id;
                if (_lastHover != id)
                {
                    _lastHover = id;
                    Sound.Play("ui_hover", .5f);
                }
            }
            bool hot = mouse || foc;
            bool fire = false;

            if (mouse && In.Click) _press = id;
            if (mouse && In.ClickUp && _press == id) fire = true;
            if (foc && In.Confirm && _edit == null) fire = true;
            hover = Anim(id + "~h", hot ? 1 : 0, 18);
            press = Anim(id + "~p", _press == id && mouse ? 1 : 0, 26);
            if (foc)
                P.Frame(x - 7, y - 7, w + 14, h + 14, Color.white.A(.55f + .35f * Mathf.Sin(Time.unscaledTime * 6)), 4, 30);
            return fire;
        }

        public static bool Button(string id, float x, float y, float w, float h, string label, BtnStyle style = BtnStyle.Normal, bool enabled = true,
            float textSize = 0, string sound = "ui_click")
        {
            bool fire = Hit(id, x, y, w, h, out float ho, out float pr, enabled);
            var c = style == BtnStyle.Primary ? Pal.Yellow
                : style == BtnStyle.Danger ? Pal.Red
                : style == BtnStyle.Good ? Pal.Lime
                : style == BtnStyle.Quiet ? Pal.PanelDark
                : Pal.PanelLite;
            if (!enabled) c = Conv.Mix(c, Conv.Hex(0x4A4468), .8f);
            var ink = !enabled ? Pal.Dim : Conv.Ink(c);
            float s = textSize > 0 ? textSize : Mathf.Min(h * .44f, 40);
            float r = Mathf.Min(h * .34f, 26), lift = 7 * (1 - pr) * (enabled ? 1 : .4f);

            P.Push();
            P.ScaleAt(x + w / 2, y + h / 2, 1 + ho * .035f - pr * .03f, ho * -.6f);
            P.Shadow(x + 3, y + 12, w - 6, h, Conv.Hex(0x080212, .5f), r, 16);
            P.Rect(x, y + 7, w, h, Conv.Mix(c, Conv.Hex(0x14062E), .5f), r);
            P.RectV(x, y + 7 - lift, w, h, Conv.Mix(c, Color.white, .16f + ho * .16f), Conv.Mix(c, Color.white, ho * .1f), r);
            P.Rect(x + r * .6f, y + 11 - lift, w - r * 1.2f, 5, Color.white.A(.32f), 2.5f);
            P.Text(label, x + w / 2, y + h / 2 + 7 - lift, s, ink, Align.Center, Typeface.Title, 0, null, 0, w - 24);
            P.Pop();
            if (fire) Sound.Play(sound, .9f);
            return fire;
        }

        /// <summary>Kleiner runder Knopf mit Zeichen.</summary>
        public static bool Round(string id, float cx, float cy, float r, string sign, Color c, bool enabled = true)
        {
            bool fire = Hit(id, cx - r, cy - r, r * 2, r * 2, out float ho, out float pr, enabled);
            if (!enabled) c = Conv.Mix(c, Conv.Hex(0x4A4468), .8f);
            P.Push();
            P.ScaleAt(cx, cy, 1 + ho * .1f - pr * .08f);
            P.Circle(cx, cy + 5, r, Conv.Mix(c, Color.black, .45f));
            P.Circle(cx, cy, r, Conv.Mix(c, Color.white, ho * .25f));
            P.Text(sign, cx, cy, r * 1.1f, enabled ? Conv.Ink(c) : Pal.Dim, Align.Center, Typeface.Title);
            P.Pop();
            if (fire) Sound.Play("ui_click", .8f, 1.15f);
            return fire;
        }

        public static bool Toggle(string id, float x, float y, float w, string label, ref bool value, bool enabled = true)
        {
            const float h = 58;
            bool fire = Hit(id, x, y, w, h, out float ho, out _, enabled);
            if (fire)
            {
                value = !value;
                Sound.Play("ui_click", .8f, value ? 1.2f : .9f);
            }
            float t = Anim(id + "~v", value ? 1 : 0, 18, value ? 1 : 0);
            P.Rect(x, y, w, h, Color.white.A(.05f + ho * .07f), 18);
            P.Text(label, x + 20, y + h / 2, 28, enabled ? Color.white : Pal.Dim, Align.Left, null, 0, null, 0, w - 140);
            float bx = x + w - 94, by = y + 13;
            P.Rect(bx, by, 74, 32, Conv.Mix(Conv.Hex(0x1A0D3E), Pal.Lime, t), 16);
            P.Circle(bx + 16 + 42 * t, by + 16, 12.5f, Color.white);
            return fire;
        }

        public static bool Slider(string id, float x, float y, float w, string label, ref float value, float min, float max, string text,
            float step = 0)
        {
            const float h = 58;
            Hit(id, x, y, w, h, out float ho, out _);
            P.Rect(x, y, w, h, Color.white.A(.05f + ho * .07f), 18);
            P.Text(label, x + 20, y + h / 2, 28, Color.white, Align.Left, null, 0, null, 0, w * .42f);
            float bx = x + w * .46f, bw = w * .54f - 124, old = value;
            bool foc = _focus == id && (In.Pad || In.KeyboardNav);
            if (step <= 0) step = (max - min) / 20;

            if (_press == id && In.ClickHeld)
            {
                var a = P.Map(bx, 0).x;
                var b = P.Map(bx + bw, 0).x;
                value = Mathf.Lerp(min, max, Mathf.InverseLerp(a, b, In.Pointer.x));
            }
            if (foc && In.Nav.x != 0) value += step * In.Nav.x;
            value = Mathf.Clamp(Mathf.Round(value / step) * step, min, max);
            float t = Mathf.InverseLerp(min, max, value);
            P.Bar(bx, y + h / 2 - 7, bw, 14, t, Pal.Cyan, Conv.Hex(0x1A0D3E));
            P.Circle(bx + bw * t, y + h / 2, 14 + ho * 3, Color.white);
            P.Text(text, x + w - 20, y + h / 2, 26, Pal.Yellow, Align.Right);
            if (Mathf.Abs(old - value) > step * .5f)
            {
                Sound.Play("ui_hover", .6f, .8f + t * .6f);
                return true;
            }
            return false;
        }

        /// <summary>Auswahl mit Pfeilen links/rechts; Rückgabe: Änderung (-1, 0, +1).</summary>
        public static int Choice(string id, float x, float y, float w, string label, string value, bool enabled = true, float h = 58)
        {
            P.Rect(x, y, w, h, Color.white.A(.05f), 18);
            P.Text(label, x + 20, y + h / 2, 28, enabled ? Color.white : Pal.Dim, Align.Left, null, 0, null, 0, w * .44f);
            float cx = x + w * .74f, half = w * .22f;
            int d = 0;
            if (enabled)
            {
                if (Round(id + "<", cx - half, y + h / 2, 19, "‹", Pal.PanelLite)) d = -1;
                if (Round(id + ">", cx + half, y + h / 2, 19, "›", Pal.PanelLite)) d = 1;
            }
            P.Text(value, cx, y + h / 2, 27, enabled ? Pal.Yellow : Pal.Soft, Align.Center, null, 0, null, 0, half * 2 - 52);
            return d;
        }

        public static bool TextField(string id, float x, float y, float w, float h, ref string text, int max, string hint, bool upper = false,
            float size = 34, bool center = false)
        {
            bool fire = Hit(id, x, y, w, h, out float ho, out _);
            if (fire)
            {
                _edit = id;
                Sound.Play("ui_click", .7f);
            }
            bool ed = _edit == id;
            bool done = false;

            if (ed)
            {
                if (In.Click && !Over(x, y, w, h))
                {
                    _edit = null;
                    ed = false;
                }
                string t = text;
                if (In.Paste) t += (GUIUtility.systemCopyBuffer ?? "").Trim().Replace("\n", " ").Replace("\r", "");
                else
                    foreach (char c in In.Typed)
                        if (!char.IsControl(c)) t += c;
                if (In.Backspace && t.Length > 0) t = t.Substring(0, t.Length - 1);
                if (upper) t = t.ToUpperInvariant();
                if (t.Length > max) t = t.Substring(0, max);
                if (t != text)
                {
                    text = t;
                    Sound.Play("ui_type", .7f);
                }
                if (In.Enter)
                {
                    _edit = null;
                    done = true;
                }
                else if (In.Back) _edit = null;
            }
            float r = Mathf.Min(h * .32f, 20);
            P.Rect(x, y, w, h, Conv.Hex(0x12082C), r);
            P.Frame(x, y, w, h, ed ? Pal.Cyan : Conv.Mix(Pal.PanelLite, Color.white, ho * .4f), ed ? 4 : 3, r);
            bool empty = text.Length == 0;
            string show = empty ? hint : text;
            float tx = center ? x + w / 2 : x + 22;
            P.Push();
            P.Clip(x + 8, y, w - 16, h);
            float tw = Typeface.Body.Width(text, size), shift = !center && tw > w - 60 ? w - 60 - tw : 0;
            P.Text(show, tx + shift, y + h / 2, size, empty ? Pal.Dim.A(ed ? .28f : .75f) : Color.white, center ? Align.Center : Align.Left);
            if (ed && Time.unscaledTime % 1 < .55f)
            {
                float cx = center ? tx + tw / 2 + 4 : tx + tw + shift + 4;
                if (empty && center) cx = tx;
                P.Rect(cx, y + h * .24f, 3.5f, h * .52f, Pal.Cyan, 2);
            }
            P.Pop();
            return done;
        }

        public static void Edit(string id)
        {
            _edit = id;
        }

        public static void StopEdit() => _edit = null;

        /// <summary>Seite, die eine Mindestbreite braucht, auf schmalen Bildschirmen (4:3) passend verkleinern.</summary>
        public static void Fit(Painter p, float need, System.Action page)
        {
            bool small = p.W < need;
            if (small)
            {
                p.Push();
                p.ScaleAt(p.W / 2, Painter.H / 2, p.W / need);
            }
            page();
            if (small) p.Pop();
        }

        /// <summary>Einblenden eines Elements: liefert 0..1 je nach Alter des Bildschirms und Reihenfolge.</summary>
        public static float In01(float age, int order, float gap = .045f, float time = .38f) => Mathf.Clamp01((age - order * gap) / time);

        /// <summary>Beginnt eine Gruppe, die von der Seite hereinfedert. Immer mit P.Pop() abschließen.</summary>
        public static void SlideIn(float age, int order, float fromX, float fromY)
        {
            float t = In01(age, order);
            float e = Ease.OutBack(t);
            P.Push();
            P.Alpha(Mathf.Clamp01(t * 2.4f));
            P.Move(fromX * (1 - e), fromY * (1 - e));
        }

        public static void Heading(string s, float x, float y, float size, Color c, Align a = Align.Left) => P.Title(s, x, y, size, c, a);

        /// <summary>Avatarporträt im farbigen Kreis.</summary>
        public static void Face(Avatar a, float cx, float cy, float r, bool ring = true, float alpha = 1)
        {
            var c = Conv.PlayerColor(a.Color);
            if (ring)
            {
                P.Circle(cx, cy, r, Conv.Mix(c, Pal.Night, .62f).A(alpha));
            }
            P.Push();
            P.Alpha(alpha);
            P.Sprite(IconAtlas.Get(a, r > 70), cx - r * 1.0f, cy - r * 1.06f, r * 2.0f, r * 2.0f, Color.white);
            P.Pop();
            if (ring) P.Ring(cx, cy, r, Mathf.Max(2.5f, r * .1f), c.A(alpha));
        }
    }
}
