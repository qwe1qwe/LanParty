using System.Collections.Generic;
using LanParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanParty.Client
{
    public enum Mat { Toon, Alpha, Outline, Glow, Soft, IconToon, IconOutline }

    /// <summary>
    /// Zeichnet alles Bewegliche. Ansichten rufen je Bild einfach Draw() auf; gleiche Modelle werden gesammelt und mit
    /// GPU-Instancing in wenigen Zeichenaufrufen ausgegeben. So bleiben auch 32 Figuren mit Hüten und Konturen günstig.
    /// </summary>
    public static class Gfx
    {
        private const int Chunk = 500;

        private sealed class Batch
        {
            public Mesh Mesh;
            public Mat Mat;
            public bool Shadow;
            public Camera Cam;
            public int Layer;
            public int Count;
            public readonly List<Block> Blocks = new List<Block>();
        }

        private sealed class Block
        {
            public readonly Matrix4x4[] M = new Matrix4x4[Chunk];
            public readonly Vector4[] Tint = new Vector4[Chunk];
            public readonly Vector4[] Fx = new Vector4[Chunk];
            public readonly MaterialPropertyBlock Props = new MaterialPropertyBlock();
            public Vector3 Min, Max;
        }

        private struct Key : System.IEquatable<Key>
        {
            public Mesh Mesh;
            public Mat Mat;
            public bool Shadow;
            public bool Icon;

            public bool Equals(Key o) => ReferenceEquals(Mesh, o.Mesh) && Mat == o.Mat && Shadow == o.Shadow && Icon == o.Icon;

            public override int GetHashCode() =>
                System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Mesh) * 31 + (int)Mat * 4 + (Shadow ? 2 : 0) + (Icon ? 1 : 0);
        }

        private static readonly Dictionary<Key, Batch> _batches = new Dictionary<Key, Batch>();
        private static readonly List<Batch> _order = new List<Batch>();
        private static Material[] _mats;
        private static readonly int IdTint = Shader.PropertyToID("_Tint"), IdFx = Shader.PropertyToID("_Fx");

        public static Mesh QuadMesh, BallMesh, LowBall, CubeMesh, DiscMesh, StarMesh, ConfettiMesh, RingMesh, DropMesh;
        public static Camera MainCam, IconCam;

        /// <summary>true, solange für den Avatar-Atlas gezeichnet wird.</summary>
        public static bool IconMode;

        public static Shader Find(string name)
        {
            var s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("Shader fehlt: " + name);
            return s;
        }

        public static void Init()
        {
            Material Make(string sh, System.Action<Material> set)
            {
                var m = new Material(Find(sh)) { enableInstancing = true };
                set(m);
                return m;
            }
            _mats = new[]
            {
                Make("Toon", m =>
                {
                    m.SetFloat("_Src", 1);
                    m.SetFloat("_Dst", 0);
                    m.SetFloat("_ZW", 1);
                }),
                Make("Toon", m =>
                {
                    m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZW", 0);
                    m.renderQueue = 3000;
                }),
                Make("Outline", m => { }),
                Make("Glow", m =>
                {
                    m.SetFloat("_Src", 1);
                    m.SetFloat("_Dst", 1);
                    m.renderQueue = 3100;
                }),
                Make("Glow", m =>
                {
                    m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                    m.renderQueue = 2950;
                }),
                Make("Toon", m =>
                {
                    m.SetFloat("_Src", 1);
                    m.SetFloat("_Dst", 0);
                    m.SetFloat("_ZW", 1);
                    m.SetFloat("_Icon", 1);
                }),
                Make("Outline", m =>
                {
                    m.SetFloat("_Icon", 1);
                    m.SetFloat("_Width", 0.0022f);
                })
            };
            QuadMesh = MakeQuad();
            BallMesh = new MeshKit().Sphere(1, 20, 14).Build("Kugel");
            LowBall = new MeshKit().Sphere(1, 9, 6).Build("Kugel klein");
            CubeMesh = new MeshKit().Box(1, 1, 1, 0.08f).Build("Würfel");
            DiscMesh = new MeshKit().Cyl(1, 1, 0.1f, 28, 0.03f).Build("Scheibe");

            StarMesh = new MeshKit().Extrude(MeshKit.Star(1f, 0.48f, 5), 0.35f, 0.08f).Build("Stern");
            ConfettiMesh = new MeshKit().Box(1, 0.08f, 0.6f, 0).Build("Konfetti");
            RingMesh = new MeshKit().Torus(1, 0.09f, 40, 10).Build("Ring");
            DropMesh = new MeshKit().Lathe(new[]
            {
                new Vector2(0, -0.5f), new Vector2(0.32f, -0.38f), new Vector2(0.42f, -0.1f), new Vector2(0.3f, 0.25f),
                new Vector2(0.1f, 0.6f),
                new Vector2(0, 0.8f)
            }, 10).Build("Tropfen");
        }

        private static Mesh MakeQuad()
        {
            var m = new Mesh { name = "Fläche" };
            m.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0)
            });
            m.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });

            m.SetColors(new List<Color32>
            {
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255)
            });
            m.SetUVs(0, new List<Vector4> { new Vector4(0, 0, 0, 0), new Vector4(0, 1, 0, 0), new Vector4(1, 1, 0, 0), new Vector4(1, 0, 0, 0) });
            m.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- Zeichnen

        /// <summary>Modell zeichnen. tint.a bestimmt die Einfärbung, glow = Leuchten, flash = Aufblitzen (0..1).</summary>
        public static void Draw(Mesh mesh, in Matrix4x4 m, Color tint, float glow = 0, float flash = 0, bool shadow = true, Mat mat = Mat.Toon,
            float alpha = 1)
        {
            if (IconMode) mat = mat == Mat.Outline ? Mat.IconOutline : Mat.IconToon;
            Push(mesh, mat, m, new Vector4(tint.r, tint.g, tint.b, tint.a), new Vector4(glow, flash, alpha, 0),
                shadow && mat != Mat.Outline && mat != Mat.Alpha);
        }

        public static void Draw(Mesh mesh, Vector3 p, Quaternion q, Vector3 s, Color tint, float glow = 0, float flash = 0, bool shadow = true,
            Mat mat = Mat.Toon, float alpha = 1) => Draw(mesh, Matrix4x4.TRS(p, q, s), tint, glow, flash, shadow, mat, alpha);

        public static void Draw(Mesh mesh, Vector3 p, float yaw, float s, Color tint, float glow = 0, float flash = 0, bool shadow = true,
            Mat mat = Mat.Toon, float alpha = 1) =>
            Draw(mesh, Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), new Vector3(s, s, s)), tint, glow, flash, shadow, mat, alpha);

        /// <summary>Dunkle Kontur um ein Modell (width = zusätzliche Dicke).</summary>
        public static void Outline(Mesh mesh, in Matrix4x4 m, Color c, float width = 0)
        {
            Push(mesh, IconMode ? Mat.IconOutline : Mat.Outline, m, new Vector4(c.r, c.g, c.b, 1), new Vector4(width, 0, 1, 0), false);
        }

        public enum Shape { Soft = 0, Disc = 1, Ring = 2, Plain = 3, Fade = 4, Star = 5 }

        /// <summary>Zur Kamera gedrehte Fläche, z. B. für Funken und Lichtschein.</summary>
        public static void Sprite(Vector3 p, float size, Color c, Shape shape = Shape.Soft, float power = 1.5f, bool additive = true,
            float param = 0.2f, float roll = 0)
        {
            if (MainCam == null) return;
            var q = MainCam.transform.rotation;
            if (roll != 0) q = q * Quaternion.Euler(0, 0, roll);
            Push(QuadMesh, additive ? Mat.Glow : Mat.Soft, Matrix4x4.TRS(p, q, new Vector3(size, size, size)), new Vector4(c.r, c.g, c.b, c.a),
                new Vector4(power, (float)shape, 1, param), false);
        }

        /// <summary>Flach auf dem Boden liegende Fläche (Schatten, Zielkreise, Pfützen).</summary>
        public static void Decal(Vector3 p, float sizeX, float sizeZ, Color c, Shape shape = Shape.Soft, float yaw = 0, bool additive = false,
            float param = 0.15f, float power = 1f) =>
            Push(QuadMesh, additive ? Mat.Glow : Mat.Soft, Matrix4x4.TRS(p, Quaternion.Euler(90, yaw, 0), new Vector3(sizeX, sizeZ, 1)),
                new Vector4(c.r, c.g, c.b, c.a), new Vector4(power, (float)shape, 1, param), false);

        /// <summary>Beliebig ausgerichtete Fläche.</summary>
        public static void Panel(in Matrix4x4 m, Color c, Shape shape, bool additive, float power = 1, float param = 0.1f) =>
            Push(QuadMesh, additive ? Mat.Glow : Mat.Soft, m, new Vector4(c.r, c.g, c.b, c.a), new Vector4(power, (float)shape, 1, param), false);

        /// <summary>Strecke als Zylinder.</summary>
        public static void Rod(Vector3 a, Vector3 b, float r, Color c, float glow = 0, bool shadow = true)
        {
            var d = b - a;
            float l = d.magnitude;
            if (l < 1e-4f) return;
            Draw(DiscMesh, Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / l), new Vector3(r, l * 10f, r)), c, glow, 0, shadow);
        }

        private static void Push(Mesh mesh, Mat mat, in Matrix4x4 m, in Vector4 tint, in Vector4 fx, bool shadow)
        {
            if (mesh == null) return;
            var key = new Key { Mesh = mesh, Mat = mat, Shadow = shadow, Icon = IconMode };
            if (!_batches.TryGetValue(key, out var b))
            {
                b = new Batch { Mesh = mesh, Mat = mat, Shadow = shadow, Layer = IconMode ? 5 : 0 };
                _batches[key] = b;
                _order.Add(b);
            }
            int k = b.Count / Chunk, i = b.Count % Chunk;
            if (k >= b.Blocks.Count) b.Blocks.Add(new Block());
            var bl = b.Blocks[k];
            bl.M[i] = m;
            bl.Tint[i] = tint;
            bl.Fx[i] = fx;
            b.Count++;
            b.Cam = IconMode ? IconCam : MainCam;

            var p = new Vector3(m.m03, m.m13, m.m23);
            if (i == 0)
            {
                bl.Min = bl.Max = p;
            }
            else
            {
                bl.Min = Vector3.Min(bl.Min, p);
                bl.Max = Vector3.Max(bl.Max, p);
            }
            float s = Mathf.Abs(m.m00) + Mathf.Abs(m.m11) + Mathf.Abs(m.m22) + Mathf.Abs(m.m01) + Mathf.Abs(m.m12) + Mathf.Abs(m.m20);
            if (s > _maxScale) _maxScale = s;
        }

        private static float _maxScale;

        /// <summary>Am Ende des Bildes: gesammelte Modelle an Unity übergeben.</summary>
        public static void Flush()
        {
            foreach (var b in _order)
            {
                if (b.Count == 0) continue;
                float ext = b.Mesh.bounds.extents.magnitude * _maxScale + 1f;
                for (int k = 0, left = b.Count; left > 0; k++, left -= Chunk)
                {
                    var bl = b.Blocks[k];
                    bl.Props.SetVectorArray(IdTint, bl.Tint);
                    bl.Props.SetVectorArray(IdFx, bl.Fx);

                    var rp = new RenderParams(_mats[(int)b.Mat])
                    {
                        camera = b.Cam, layer = b.Layer, matProps = bl.Props, receiveShadows = !IsFlat(b.Mat),
                        shadowCastingMode = b.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        worldBounds = new Bounds((bl.Min + bl.Max) * 0.5f, bl.Max - bl.Min + Vector3.one * (ext * 2))
                    };
                    Graphics.RenderMeshInstanced(rp, b.Mesh, 0, bl.M, Mathf.Min(left, Chunk));
                }
                b.Count = 0;
            }
            _maxScale = 0;
            if (_order.Count > 900)
            {
                _batches.Clear();
                _order.Clear();
            }    // nach vielen Szenenwechseln aufräumen
        }

        private static bool IsFlat(Mat m) => m == Mat.Glow || m == Mat.Soft || m == Mat.Outline;

        /// <summary>Unbewegte Kulisse: ein großes Netz, ein Zeichenaufruf.</summary>
        public static void Static(Mesh mesh, Material mat = null, Matrix4x4? m = null, bool shadow = true, float alpha = 1f)
        {
            if (mesh == null) return;
            if (_staticProps == null)
            {
                _staticProps = new MaterialPropertyBlock();
                _staticProps.SetVector(IdTint, new Vector4(1, 1, 1, 0));
                _staticProps.SetVector(IdFx, new Vector4(0, 0, 1, 0));
            }
            if (_staticMat == null) _staticMat = new Material(_mats[0]) { enableInstancing = false };
            var rp = new RenderParams(mat != null ? mat : _staticMat)
            {
                camera = MainCam, layer = 0, matProps = _staticProps, receiveShadows = true,
                shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off
            };
            Graphics.RenderMesh(rp, mesh, 0, m ?? Matrix4x4.identity);
        }

        private static MaterialPropertyBlock _staticProps;
        private static Material _staticMat;

        public static Material Liquid(int deep, int light, int foam, float foamAlpha, float scale, float speed, float height, float glow)
        {
            var m = new Material(Find("Liquid"));
            m.SetColor("_ColA", Conv.Hex(deep));
            m.SetColor("_ColB", Conv.Hex(light));
            m.SetColor("_ColC", Conv.Hex(foam, foamAlpha));
            m.SetVector("_Params", new Vector4(scale, speed, height, glow));
            return m;
        }

        /// <summary>Fein unterteilte Wasserfläche.</summary>
        public static Mesh Plane(float hx, float hz, int nx, int nz)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            var uv = new List<Vector4>();
            var t = new List<int>();

            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    v.Add(new Vector3(Mathf.Lerp(-hx, hx, x / (float)nx), 0, Mathf.Lerp(-hz, hz, z / (float)nz)));
                    n.Add(Vector3.up);
                    c.Add(new Color32(255, 255, 255, 0));
                    uv.Add(new Vector4(x / (float)nx, z / (float)nz, 0, 0));
                }
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + nx + 1;
                    t.Add(a);
                    t.Add(b);
                    t.Add(b + 1);
                    t.Add(a);
                    t.Add(b + 1);
                    t.Add(a + 1);
                }
            var m = new Mesh { name = "Wasserfläche", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
