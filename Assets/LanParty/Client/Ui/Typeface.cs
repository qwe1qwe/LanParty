using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Schrift aus dem SDF-Atlas (erzeugt mit Tools/Fonts/make_atlas.py).</summary>
    public sealed class Typeface
    {
        public struct Glyph
        {
            public float Adv, X, Y, W, H;
            public Vector4 Uv;
            public bool Ink;
        }    // Maße in Geviert, Y = Oberkante über der Grundlinie

        public float Ascent, Descent, Cap;
        private readonly Dictionary<int, Glyph> _g = new Dictionary<int, Glyph>();
        private readonly Dictionary<int, float> _kern = new Dictionary<int, float>();
        public static Typeface Title, Body;
        public static Texture2D Atlas;

        /// <summary>Breite des Abstandsfelds in Geviert – begrenzt die Konturdicke.</summary>
        public static float Spread;

        public static void Load()
        {
            using (var r = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Fonts/metrics").bytes)))
            {
                int w = r.ReadInt32(), h = r.ReadInt32(), em = r.ReadInt32(), spread = r.ReadInt32(), n = r.ReadInt32();
                Spread = spread / (float)em;
                Atlas = new Texture2D(w, h, TextureFormat.R8, false, true)
                {
                    name = "Schrift", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                Atlas.LoadRawTextureData(Resources.Load<TextAsset>("Fonts/atlas").bytes);
                Atlas.Apply(false, true);
                var faces = new Typeface[n];

                for (int f = 0; f < n; f++)
                {
                    var t = faces[f] = new Typeface { Ascent = r.ReadSingle(), Descent = r.ReadSingle(), Cap = r.ReadSingle() };
                    int count = r.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        int c = r.ReadUInt16();
                        var g = new Glyph { Adv = r.ReadSingle(), X = r.ReadSingle(), Y = r.ReadSingle() };
                        r.ReadSingle();
                        int px = r.ReadInt16(), py = r.ReadInt16(), gw = r.ReadInt16(), gh = r.ReadInt16();
                        g.W = gw / (float)em;
                        g.H = gh / (float)em;
                        g.Ink = gw > 0;
                        g.Uv = new Vector4(px / (float)w, 1f - (py + gh) / (float)h, (px + gw) / (float)w, 1f - py / (float)h);
                        t._g[c] = g;
                    }
                    int k = r.ReadInt32();
                    for (int i = 0; i < k; i++)
                    {
                        int a = r.ReadUInt16(), b = r.ReadUInt16();
                        t._kern[(a << 16) | b] = r.ReadSingle();
                    }
                }
                Title = faces[0];
                Body = faces[1];
            }
        }

        public Glyph Get(char c) => _g.TryGetValue(c, out var g) ? g : c == '\u00A0' ? _g[' '] : Body._g.TryGetValue(c, out g) ? g : _g['?'];
        public bool Has(char c) => _g.ContainsKey(c);
        public float Kern(char a, char b) => _kern.TryGetValue((a << 16) | b, out float k) ? k : 0;

        public float Width(string s, float size, float spacing = 0)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            float w = 0;
            for (int i = 0; i < s.Length; i++)
            {
                w += Get(s[i]).Adv + spacing;
                if (i > 0) w += Kern(s[i - 1], s[i]);
            }
            return (w - spacing) * size;
        }

        /// <summary>Text auf eine Breite umbrechen.</summary>
        public List<string> Wrap(string text, float size, float width)
        {
            var lines = new List<string>();
            foreach (var para in text.Split('\n'))
            {
                string line = "";
                foreach (var word in para.Split(' '))
                {
                    string t = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Width(t, size) > width)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else line = t;
                }
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>Text mit … kürzen, falls er nicht passt.</summary>
        public string Fit(string s, float size, float width)
        {
            if (Width(s, size) <= width) return s;
            while (s.Length > 1 && Width(s + "…", size) > width) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "…";
        }
    }
}
