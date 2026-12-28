using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>
    /// Kleine 3D-Porträts aller sichtbaren Avatare in einer Textur. Dieselben Bilder stecken in Spielerlisten, Rangliste und
    /// im Wimmelbild. Neue Avatare werden beim ersten Gebrauch angefordert und im selben Bild gerendert.
    /// </summary>
    public static class IconAtlas
    {
        private const int Size = 2048, Cell = 128, BigCell = 256;
        private static readonly Vector3 Origin = new Vector3(5000, 5000, 5000);
        private static RenderTexture _rt;
        private static Camera _cam;

        private struct Slot
        {
            public Avatar A;
            public bool Used, Big;
            public int Px, Py, Size;
            public int Stamp;
        }

        private static Slot[] _slots;
        private static readonly Dictionary<long, int> _find = new Dictionary<long, int>();
        private static bool _dirty;
        private static int _stamp;

        public static Texture Texture => _rt;

        public static void Init(Transform parent)
        {
            _rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32)
            {
                name = "Avatare", antiAliasing = 4, filterMode = FilterMode.Bilinear, useMipMap = false
            };
            _rt.Create();
            var go = new GameObject("Avatar-Kamera");
            go.transform.SetParent(parent, false);
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = Size / (float)Cell / 2;
            _cam.aspect = 1;
            _cam.nearClipPlane = 1;
            _cam.farClipPlane = 60;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.targetTexture = _rt;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.depth = -10;
            _cam.cullingMask = 1 << 5;
            _cam.enabled = false;
            float half = Size / (float)Cell / 2;
            go.transform.position = Origin + new Vector3(half, half, -30);
            go.transform.rotation = Quaternion.identity;
            Gfx.IconCam = _cam;

            var l = new List<Slot>();
            for (int i = 0; i < 16; i++)
                l.Add(new Slot { Big = true, Px = i % 8 * BigCell, Py = i / 8 * BigCell, Size = BigCell });
            for (int i = 0; i < 16 * 12; i++)
                l.Add(new Slot { Px = i % 16 * Cell, Py = 512 + i / 16 * Cell, Size = Cell });
            _slots = l.ToArray();
        }

        private static long Key(Avatar a, bool big) =>
            a.Shape | ((long)a.Color << 8) | ((long)a.Hat << 16) | ((long)a.Eyes << 24) | ((long)a.Extra << 32) | (big ? 1L << 40 : 0);

        /// <summary>UV-Bereich (x0, y0, x1, y1) des Porträts.</summary>
        public static Vector4 Get(Avatar a, bool big = false)
        {
            long k = Key(a, big);
            if (!_find.TryGetValue(k, out int i))
            {
                i = -1;
                int oldest = int.MaxValue;
                for (int n = big ? 0 : 16; n < (big ? 16 : _slots.Length); n++)
                {
                    if (!_slots[n].Used)
                    {
                        i = n;
                        break;
                    }
                    if (_slots[n].Stamp < oldest)
                    {
                        oldest = _slots[n].Stamp;
                        i = n;
                    }
                }

                if (_slots[i].Used) _find.Remove(Key(_slots[i].A, big));
                _slots[i].Used = true;
                _slots[i].A = a;
                _find[k] = i;
                _dirty = true;
            }

            ref var s = ref _slots[i];
            s.Stamp = _stamp;
            const float inset = 1.5f;
            return new Vector4((s.Px + inset) / Size, (s.Py + inset) / Size, (s.Px + s.Size - inset) / Size, (s.Py + s.Size - inset) / Size);
        }

        /// <summary>Vor dem Ausgeben der Modelle: bei Bedarf alle Porträts neu zeichnen.</summary>
        public static void Render()
        {
            _stamp++;
            if (!_rt.IsCreated())
            {
                _rt.Create();
                _dirty = true;
            }
            _cam.enabled = _dirty;
            if (!_dirty) return;
            _dirty = false;
            Gfx.IconMode = true;

            foreach (var s in _slots)
                if (s.Used)
                {
                    float u = s.Size / (float)Cell;
                    var p = ActorPose.At(Origin + new Vector3((s.Px + s.Size / 2f) / Cell, s.Py / (float)Cell + .10f * u, 0), 180 + 14);
                    p.Scale = .50f * u;
                    p.LookX = -.2f;
                    Actors.Draw(s.A, p, 0);
                }
            Gfx.IconMode = false;
        }
    }
}
