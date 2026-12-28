namespace LanParty.Core
{
    /// <summary>
    /// Sammelt die Eingaben eines Spielers auf dem Server. Jede Eingabe treibt genau einen Bewegungsschritt an; ein kleines
    /// Zeitkonto verhindert, dass jemand durch mehr Pakete schneller wird. Bei Funkstille übernimmt eine neutrale Eingabe.
    /// </summary>
    public sealed class InputBuffer
    {
        private const int N = 32;
        private readonly InputFrame[] _f = new InputFrame[N];
        private readonly bool[] _has = new bool[N];
        private bool _started;
        private ushort _last;    // zuletzt verarbeitete Sequenznummer
        private ushort _newest;
        private float _credit;
        private int _silent;
        public InputFrame Latest;

        public ushort LastSeq => _last;

        public void Reset()
        {
            _started = false;
            _credit = 0;
            _silent = 0;
            Latest = default;
            for (int i = 0; i < N; i++) _has[i] = false;
        }

        public void Push(in InputFrame f)
        {
            if (!_started)
            {
                _started = true;
                _last = (ushort)(f.Seq - 1);
                _newest = f.Seq;
            }
            ushort ahead = (ushort)(f.Seq - _last);
            if (ahead == 0 || ahead > 0x8000) return;    // alt oder doppelt
            if (ahead >= N)    // Client war lange weg: neu aufsetzen
            {
                for (int i = 0; i < N; i++) _has[i] = false;
                _last = (ushort)(f.Seq - 1);
                _newest = f.Seq;
            }
            _f[f.Seq % N] = f;
            _has[f.Seq % N] = true;
            if (InputFrame.Newer(f.Seq, _newest)) _newest = f.Seq;
        }

        public void BeginTick()
        {
            _credit = System.Math.Min(_credit + 1f, 8f);
        }

        /// <summary>Nächste fällige Eingabe dieses Takts; false = keine (mehr).</summary>
        public bool Next(int already, out InputFrame f)
        {
            f = default;
            if (!_started || already >= 4 || _credit < 1f) return false;
            for (ushort s = (ushort)(_last + 1); !InputFrame.Newer(s, _newest); s++)
            {
                if (!_has[s % N] || _f[s % N].Seq != s) continue;    // verloren gegangen, überspringen
                f = _f[s % N];
                _has[s % N] = false;
                _last = s;
                _credit -= 1f;
                _silent = 0;
                Latest = f;
                return true;
            }
            return false;
        }

        /// <summary>Nach 0,25 s Funkstille läuft die Figur mit losgelassenen Tasten weiter.</summary>
        public bool Silent(out InputFrame neutral)
        {
            neutral = Latest;
            neutral.MoveX = neutral.MoveY = 0;
            neutral.Buttons = 0;
            neutral.Seq = _last;

            return ++_silent > 15;
        }
    }
}
