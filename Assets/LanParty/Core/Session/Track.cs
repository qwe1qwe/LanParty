using System;

namespace LanParty.Core
{
    /// <summary>Zustand eines beweglichen Objekts zu einem Zeitpunkt.</summary>
    public struct Pose
    {
        public V3 Pos;
        public float Yaw;
        public byte Flags, Extra;
        public V3 Vel;    // aus den Nachbarwerten abgeleitet (für Animationen)
        public bool Valid;
    }

    /// <summary>
    /// Empfangspuffer eines Objekts auf dem Client. Gezeichnet wird leicht in der Vergangenheit und dazwischen
    /// interpoliert – so laufen fremde Figuren auch bei schwankender Verbindung (WLAN) flüssig.
    /// </summary>
    public sealed class Track
    {
        private const int N = 32;
        private readonly int[] _t = new int[N];
        private readonly Pose[] _p = new Pose[N];
        private int _count, _head;    // _head = Index des neuesten Eintrags

        /// <summary>Größere Sprünge werden nicht interpoliert (Teleport, Neustart).</summary>
        public float SnapDistance = 4f;

        public void Clear()
        {
            _count = 0;
        }

        public bool Empty => _count == 0;
        public int LastTick => _count == 0 ? int.MinValue : _t[_head];
        public Pose Last => _count == 0 ? default : _p[_head];

        public void Add(int tick, in Pose p)
        {
            if (_count > 0 && tick <= _t[_head]) return;
            _head = (_head + 1) % N;
            _t[_head] = tick;
            _p[_head] = p;
            _p[_head].Valid = true;

            if (_count < N) _count++;
        }

        public Pose Sample(float tick)
        {
            if (_count == 0) return default;
            int newer = _head;
            if (tick >= _t[newer])
            {
                // Etwas in die Zukunft rechnen, wenn ein Paket fehlt – aber höchstens 6 Takte.
                var last = _p[newer];
                if (_count < 2) return last;
                int prev = (newer + N - 1) % N;
                float span = _t[newer] - _t[prev];
                last.Vel = Diff(_p[prev], _p[newer], span);
                float ahead = MathF.Min(tick - _t[newer], 6f) * Proto.Dt;
                last.Pos += last.Vel * ahead;
                return last;
            }
            for (int i = 1; i < _count; i++)
            {
                int older = (_head + N - i) % N;
                if (_t[older] <= tick)
                {
                    var a = _p[older];
                    var b = _p[newer];
                    float span = _t[newer] - _t[older];
                    var vel = Diff(a, b, span);
                    if (vel == V3.Zero && V3.Dist(a.Pos, b.Pos) > SnapDistance)
                        return tick - _t[older] < span * 0.5f ? a : b;
                    float k = (tick - _t[older]) / span;
                    return new Pose
                    {
                        Pos = V3.Lerp(a.Pos, b.Pos, k), Yaw = Mx.LerpAngle(a.Yaw, b.Yaw, k), Flags = a.Flags, Extra = a.Extra, Vel = vel,
                        Valid = true
                    };
                }
                newer = older;
            }
            return _p[newer];
        }

        private V3 Diff(in Pose a, in Pose b, float ticks)
        {
            var d = b.Pos - a.Pos;
            if (d.SqrLen > SnapDistance * SnapDistance || ticks <= 0) return V3.Zero;
            return d / (ticks * Proto.Dt);
        }
    }
}
