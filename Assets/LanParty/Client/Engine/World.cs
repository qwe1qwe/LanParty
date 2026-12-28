using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Lichtstimmung einer Szene.</summary>
    public sealed class Mood
    {
        public int SkyTop = 0x4AA8FF, SkyMid = 0xCDEBFF, SkyLow = 0x9FC6E8, Sun = 0xFFF1D6, AmbTop = 0x9DB8E8, AmbLow = 0x6E6A8C, Fog = 0xCDEBFF,
            Rim = 0xCFE4FF;

        public float SunPower = 0.88f, AmbPower = 0.46f, FogDensity = 0.004f, FogStart = 30, FogHeight = 0, FogMax = 0.9f, RimPower = 0.22f,
            RimWidth = 3.2f, Bloom = 0.35f, Threshold = 1.1f, Vignette = 0.45f, Exposure = 1.0f, Saturation = 1.12f, Contrast = 1.04f, Rays, Stars,
            Clouds;

        public Vector3 SunDir = new Vector3(-0.45f, -1f, 0.55f);
        public float ShadowStrength = 0.75f;

        public Mood With(System.Action<Mood> f)
        {
            var m = (Mood)MemberwiseClone();
            f(m);
            return m;
        }

        /// <summary>Stufenlos zwischen zwei Stimmungen überblenden (Licht an/aus, Abenddämmerung ...).</summary>
        public static Mood Blend(Mood a, Mood b, float t)
        {
            t = Mathf.Clamp01(t);
            int C(int x, int y)
            {
                Color32 c = Conv.Mix(Conv.Hex(x), Conv.Hex(y), t);
                return c.r << 16 | c.g << 8 | c.b;
            }
            float F(float x, float y) => x + (y - x) * t;

            return new Mood
            {
                SkyTop = C(a.SkyTop, b.SkyTop), SkyMid = C(a.SkyMid, b.SkyMid), SkyLow = C(a.SkyLow, b.SkyLow), Sun = C(a.Sun, b.Sun),
                AmbTop = C(a.AmbTop, b.AmbTop), AmbLow = C(a.AmbLow, b.AmbLow), Fog = C(a.Fog, b.Fog), Rim = C(a.Rim, b.Rim),
                SunPower = F(a.SunPower, b.SunPower), AmbPower = F(a.AmbPower, b.AmbPower), FogDensity = F(a.FogDensity, b.FogDensity),
                FogStart = F(a.FogStart, b.FogStart), FogHeight = F(a.FogHeight, b.FogHeight), FogMax = F(a.FogMax, b.FogMax),
                RimPower = F(a.RimPower, b.RimPower), RimWidth = F(a.RimWidth, b.RimWidth), Bloom = F(a.Bloom, b.Bloom),
                Threshold = F(a.Threshold, b.Threshold), Vignette = F(a.Vignette, b.Vignette), Exposure = F(a.Exposure, b.Exposure),
                Saturation = F(a.Saturation, b.Saturation), Contrast = F(a.Contrast, b.Contrast), Rays = F(a.Rays, b.Rays),
                Stars = F(a.Stars, b.Stars), Clouds = F(a.Clouds, b.Clouds), SunDir = Vector3.Lerp(a.SunDir, b.SunDir, t),
                ShadowStrength = F(a.ShadowStrength, b.ShadowStrength)
            };
        }

        public static readonly Mood Day = new Mood { Clouds = 0.9f };

        /// <summary>LAN-Keller bei Nacht: dunkles Violett mit Neonlicht.</summary>
        public static readonly Mood Cellar = new Mood
        {
            SkyTop = 0x140C2E, SkyMid = 0x2A1A5E, SkyLow = 0x0E0820, Sun = 0xFFEAF6, AmbTop = 0xA99CE6, AmbLow = 0x5A4A86,
            Fog = 0x1D1240,
            Rim = 0xFF8FE0, SunPower = 0.7f, AmbPower = 0.5f, FogDensity = 0.012f, FogStart = 22, RimPower = 0.35f, Bloom = 0.6f,
            Threshold = 0.95f,
            Vignette = 0.85f, SunDir = new Vector3(-0.3f, -1f, 0.5f)
        };
    }

    /// <summary>Kamera, Sonne, Himmel und Nachbearbeitung. Es gibt genau eine Instanz, die alle Szenen gemeinsam nutzen.</summary>
    public sealed class World : MonoBehaviour
    {
        public static World I;
        public Camera Cam;
        public Light Sun;
        public Material SkyMat;
        public PostFx Post;
        private Mesh _sky;
        private float _shake, _shakeSeed;
        private Vector3 _pos, _look;
        private bool _snap = true;
        public float Fov = 50;
        public bool Ortho;
        public float OrthoSize = 10;
        public Quaternion? FixedRotation;
        public float Roll;
        public bool ShowSky = true;
        public static float SkySpin;

        public static World Create(Transform parent)
        {
            var go = new GameObject("Welt");
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<World>();
            I = w;

            var cg = new GameObject("Kamera");
            cg.transform.SetParent(go.transform, false);
            w.Cam = cg.AddComponent<Camera>();
            w.Cam.nearClipPlane = 0.12f;
            w.Cam.farClipPlane = 900;
            w.Cam.allowHDR = true;
            w.Cam.allowMSAA = true;
            w.Cam.clearFlags = CameraClearFlags.SolidColor;
            w.Cam.backgroundColor = Color.black;
            w.Cam.cullingMask = ~(1 << 5);
            w.Cam.depth = 0;
            cg.AddComponent<AudioListener>();
            w.Post = cg.AddComponent<PostFx>();
            Gfx.MainCam = w.Cam;

            var lg = new GameObject("Sonne");
            lg.transform.SetParent(go.transform, false);
            w.Sun = lg.AddComponent<Light>();
            w.Sun.type = LightType.Directional;
            w.Sun.shadows = LightShadows.Soft;
            w.Sun.shadowBias = 0.04f;
            w.Sun.shadowNormalBias = 0.35f;

            w.SkyMat = new Material(Gfx.Find("Sky"));
            w._sky = new MeshKit().Sphere(1, 40, 24).Build("Himmel");
            RenderSettings.skybox = null;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;
            w.Apply(Mood.Cellar);
            return w;
        }

        private static Vector4 Lin(int rgb, float power, float a = 1)
        {
            var c = Conv.Hex(rgb);
            float L(float x) => x * (x * (x * 0.305306011f + 0.682171111f) + 0.012522878f);
            return new Vector4(L(c.r) * power, L(c.g) * power, L(c.b) * power, a);
        }

        public Mood Current { get; private set; }

        public void Apply(Mood m)
        {
            Current = m;
            Post.Aberration = 0;    // Effekte der vorigen Ansicht nicht mitnehmen
            SkyMat.SetColor("_Top", Conv.Hex(m.SkyTop));
            SkyMat.SetColor("_Mid", Conv.Hex(m.SkyMid));
            SkyMat.SetColor("_Low", Conv.Hex(m.SkyLow));
            SkyMat.SetVector("_SkyFx", new Vector4(m.Rays, m.Stars, m.Clouds, 0));

            Shader.SetGlobalVector("_LP_SkyAmb", Lin(m.AmbTop, m.AmbPower));
            Shader.SetGlobalVector("_LP_GroundAmb", Lin(m.AmbLow, m.AmbPower));
            Shader.SetGlobalVector("_LP_Sun", Lin(m.Sun, m.SunPower));
            Shader.SetGlobalVector("_LP_Fog", Lin(m.Fog, 1, m.FogDensity));
            Shader.SetGlobalVector("_LP_FogParams", new Vector4(m.FogStart, m.FogHeight, 0, m.FogMax));
            Shader.SetGlobalVector("_LP_Rim", Lin(m.Rim, m.RimPower, m.RimWidth));

            Sun.color = Color.white;
            Sun.intensity = 1;
            Sun.shadowStrength = m.ShadowStrength;
            Sun.transform.rotation = Quaternion.LookRotation(m.SunDir.normalized, Vector3.up);
            Post.Mood = m;
        }

        /// <summary>Kamera weich an Position und Blickpunkt heranführen (speed 0 = sofort).</summary>
        public void Aim(Vector3 pos, Vector3 look, float dt, float speed = 8)
        {
            if (_snap || speed <= 0)
            {
                _pos = pos;
                _look = look;
                _snap = false;
            }
            else
            {
                float k = 1 - Mathf.Exp(-speed * dt);
                _pos = Vector3.Lerp(_pos, pos, k);
                _look = Vector3.Lerp(_look, look, k);
            }
            Place(_pos, Quaternion.LookRotation((_look - _pos).sqrMagnitude > 1e-6f ? _look - _pos : Vector3.forward, Vector3.up), dt);
        }

        /// <summary>Kamera exakt setzen (Ego-Perspektive).</summary>
        public void Set(Vector3 pos, Quaternion rot, float dt)
        {
            _pos = pos;
            _look = pos + rot * Vector3.forward;
            Place(pos, rot, dt);
        }

        private void Place(Vector3 p, Quaternion q, float dt)
        {
            if (_shake > 0.001f)
            {
                float t = Time.time * 31f + _shakeSeed;
                p += q * new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0) * (_shake * 1.6f);
                q = q * Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * _shake * 7f);
                _shake *= Mathf.Exp(-6f * dt);
            }
            if (Roll != 0) q = q * Quaternion.Euler(0, 0, Roll);
            var tr = Cam.transform;
            tr.position = p;
            tr.rotation = q;
            Cam.orthographic = Ortho;
            if (Ortho) Cam.orthographicSize = OrthoSize;
            else Cam.fieldOfView = Fov;
        }

        /// <summary>Beim nächsten Aim() nicht überblenden.</summary>
        public void Snap()
        {
            _snap = true;
            _shake = 0;
            Roll = 0;
        }

        public void Shake(float amount)
        {
            if (Settings.ScreenShake)
            {
                _shake = Mathf.Max(_shake, amount);
                _shakeSeed = Time.time % 77f;
            }
        }

        /// <summary>Weltpunkt → Koordinaten der 2D-Ebene (1080 Einheiten hoch, Ursprung oben links). z ≤ 0: hinter der Kamera.</summary>
        public Vector3 ToScreen(Vector3 world)
        {
            var s = Cam.WorldToScreenPoint(world);
            float k = 1080f / Mathf.Max(1, Screen.height);
            return new Vector3(s.x * k, 1080f - s.y * k, s.z);
        }

        /// <summary>Strahl unter einem Punkt der 2D-Ebene.</summary>
        public Ray FromScreen(Vector2 p)
        {
            float k = Screen.height / 1080f;
            return Cam.ScreenPointToRay(new Vector3(p.x * k, Screen.height - p.y * k, 0));
        }

        /// <summary>Schnitt des Sichtstrahls mit der waagerechten Ebene y.</summary>
        public Vector3 GroundPoint(Vector2 screen, float y = 0)
        {
            var r = FromScreen(screen);
            float d = Mathf.Abs(r.direction.y) < 1e-4f ? 100 : (y - r.origin.y) / r.direction.y;
            return r.origin + r.direction * Mathf.Clamp(d, 0, 500);
        }

        public void DrawSky()
        {
            if (!ShowSky) return;
            float s = Cam.farClipPlane * 0.5f;
            var fx = new Vector4(Current.Rays, Current.Stars, Current.Clouds, SkySpin);
            SkyMat.SetVector("_SkyFx", fx);
            Gfx.Static(_sky, SkyMat, Matrix4x4.TRS(Cam.transform.position, Quaternion.identity, new Vector3(s, s, s)), false);
        }
    }

    /// <summary>Bloom, Farbkurve und Vignette. Wandelt das lineare HDR-Bild am Ende nach sRGB.</summary>
    public sealed class PostFx : MonoBehaviour
    {
        public Mood Mood;
        public float Dim;
        public float Aberration;
        private Material _mat;
        private readonly RenderTexture[] _chain = new RenderTexture[6];

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_mat == null) _mat = new Material(Gfx.Find("Post"));
            var m = Mood ?? Mood.Day;
            bool bloom = Settings.Bloom;
            _mat.SetVector("_PostA", new Vector4(m.Threshold, bloom ? m.Bloom : 0, m.Vignette, m.Exposure));
            _mat.SetVector("_PostB", new Vector4(m.Saturation, m.Contrast, Aberration, Dim));
            int w = src.width / 2, h = src.height / 2, n = 0;

            if (bloom)
            {
                RenderTexture last = src;
                for (; n < _chain.Length && w > 8 && h > 8; n++)
                {
                    _chain[n] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf);
                    _chain[n].filterMode = FilterMode.Bilinear;
                    Graphics.Blit(last, _chain[n], _mat, n == 0 ? 0 : 1);
                    last = _chain[n];
                    w /= 2;
                    h /= 2;
                }
                for (int i = n - 1; i > 0; i--) Graphics.Blit(_chain[i], _chain[i - 1], _mat, 2);
                _mat.SetTexture("_Bloom", _chain[0]);
            }
            else _mat.SetTexture("_Bloom", Texture2D.blackTexture);
            Graphics.Blit(src, dst, _mat, 3);
            for (int i = 0; i < n; i++)
            {
                RenderTexture.ReleaseTemporary(_chain[i]);
                _chain[i] = null;
            }
        }
    }
}
