using System.Collections.Generic;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Soundeffekte, Dauergeräusche und Musik mit Überblendung.</summary>
    public static class Sound
    {
        private sealed class LoopVoice
        {
            public AudioSource Src;
            public float Want, Pitch;
            public int Frame;
        }

        private static AudioSource[] _pool;
        private static int _next;
        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, float> _last = new Dictionary<string, float>();
        private static readonly Dictionary<string, LoopVoice> _loops = new Dictionary<string, LoopVoice>();
        private static AudioSource _a, _b;
        private static string _music;
        private static float _fade = 1, _fadeTime = 1;
        private static GameObject _go;
        private static float _musicScale = 1, _duck = 1;

        public static AudioSource MusicSource => _a;

        /// <summary>Tempo der Musik: 1 = normal, beim Vorspulen schneller.</summary>
        public static float Tempo = 1;

        public static string MusicName => _music;

        public static void Init(Transform parent)
        {
            _go = new GameObject("Ton");
            _go.transform.SetParent(parent, false);
            _pool = new AudioSource[28];
            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i] = _go.AddComponent<AudioSource>();
                _pool[i].playOnAwake = false;
            }
            _a = _go.AddComponent<AudioSource>();
            _b = _go.AddComponent<AudioSource>();
            _a.playOnAwake = _b.playOnAwake = false;
            _a.priority = _b.priority = 0;
        }

        private static AudioClip Clip(string n)
        {
            if (!_clips.TryGetValue(n, out var c))
            {
                c = Resources.Load<AudioClip>("Sfx/" + n);
                if (c == null) Debug.LogWarning("Geräusch fehlt: " + n);
                _clips[n] = c;
            }
            return c;
        }

        public static void Play(string name, float volume = 1, float pitch = 1, float jitter = .05f, float pan = 0)
        {
            if (_pool == null || volume <= .01f || Settings.Sound <= 0) return;
            float now = Time.unscaledTime;
            if (_last.TryGetValue(name, out float t) && now - t < .028f) return;
            _last[name] = now;
            var c = Clip(name);
            if (c == null) return;

            var s = _pool[_next];
            for (int i = 0; i < _pool.Length; i++)
            {
                var q = _pool[(_next + i) % _pool.Length];
                if (!q.isPlaying)
                {
                    s = q;
                    _next = (_next + i) % _pool.Length;
                    break;
                }
            }
            _next = (_next + 1) % _pool.Length;
            s.clip = c;
            s.volume = Mathf.Clamp01(volume * Settings.Sound);
            s.pitch = pitch * (1 + Random.Range(-jitter, jitter));
            s.panStereo = Mathf.Clamp(pan, -.8f, .8f);
            s.loop = false;
            s.Play();
        }

        /// <summary>Geräusch an einem Ort: leiser mit der Entfernung zur Kamera, links/rechts verteilt.</summary>
        public static void At(string name, Vector3 world, float volume = 1, float pitch = 1, float range = 32)
        {
            var cam = Gfx.MainCam;
            if (cam == null) return;
            var d = world - cam.transform.position;
            float dist = d.magnitude, v = Mathf.Clamp01(1 - dist / (range * 1.8f));
            float pan = Vector3.Dot(d, cam.transform.right) / Mathf.Max(6, dist) * .8f;
            Play(name, volume * v * v, pitch, .06f, pan);
        }

        /// <summary>Dauergeräusch: solange es jedes Bild angefordert wird, läuft es weiter.</summary>
        public static void Loop(string name, float volume, float pitch = 1)
        {
            if (_go == null) return;
            if (!_loops.TryGetValue(name, out var v))
            {
                var c = Clip(name);
                if (c == null) return;
                v = new LoopVoice { Src = _go.AddComponent<AudioSource>() };
                v.Src.clip = c;
                v.Src.loop = true;
                v.Src.playOnAwake = false;
                v.Src.volume = 0;
                _loops[name] = v;
            }
            v.Want = volume;
            v.Pitch = pitch;
            v.Frame = Time.frameCount;
        }

        public static void Music(string track, bool loop = true, float fade = .8f, float scale = 1)
        {
            if (_a == null || _music == track)
            {
                _musicScale = scale;
                return;
            }
            _music = track;
            _musicScale = scale;
            var t = _a;
            _a = _b;
            _b = t;
            _fade = 0;
            _fadeTime = Mathf.Max(.02f, fade);
            _a.Stop();
            if (string.IsNullOrEmpty(track))
            {
                _a.clip = null;
                return;
            }
            _a.clip = Resources.Load<AudioClip>("Music/" + track);
            _a.loop = loop;
            _a.pitch = 1;
            _a.volume = 0;
            _a.time = 0;
            if (_a.clip != null) _a.Play();
        }

        /// <summary>Musik für einen Moment leiser drehen (Fanfaren, Ansagen).</summary>
        public static void Duck(float to = .25f) => _duck = to;

        public static void Update(float dt)
        {
            if (_a == null) return;
            _fade = Mathf.Min(1, _fade + dt / _fadeTime);
            _duck = Mathf.MoveTowards(_duck, 1, dt * .45f);
            float m = Settings.Music * .8f * _musicScale * _duck;
            _a.volume = m * _fade;
            _a.pitch = Mathf.MoveTowards(_a.pitch, Tempo, dt * 2);
            _b.volume = Mathf.Min(_b.volume, m * (1 - _fade));
            if (_fade >= 1 && _b.isPlaying) _b.Stop();

            foreach (var v in _loops.Values)
            {
                float want = Time.frameCount - v.Frame <= 1 ? v.Want * Settings.Sound : 0;
                v.Src.volume = Mathf.MoveTowards(v.Src.volume, want, dt * 3);
                v.Src.pitch = Mathf.Lerp(v.Src.pitch, v.Pitch, 1 - Mathf.Exp(-10 * dt));
                if (v.Src.volume > .001f)
                {
                    if (!v.Src.isPlaying) v.Src.Play();
                }
                else if (v.Src.isPlaying) v.Src.Stop();
            }
        }
    }
}
