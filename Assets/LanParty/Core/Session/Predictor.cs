using System;

namespace LanParty.Core
{
    public delegate void StepFn<T>(ref T state, in InputFrame input) where T : struct;

    /// <summary>
    /// Vorhersage der eigenen Figur: Eingaben wirken sofort, der Server hat aber das letzte Wort. Weicht seine Antwort ab,
    /// wird ab dem bestätigten Zustand neu gerechnet und der Sprung über ein paar Bilder weich ausgeblendet.
    /// </summary>
    public sealed class Predictor<T> where T : struct
    {
        private const int N = 128;
        private readonly InputFrame[] _in = new InputFrame[N];
        private readonly T[] _after = new T[N];
        private readonly StepFn<T> _step;
        private readonly Func<T, V3> _pos;
        private ushort _next;    // nächste zu vergebende Sequenznummer
        private ushort _oldest;    // älteste noch gespeicherte
        public T Current, Previous;
        public bool Active;
        public V3 Offset;    // sichtbarer Restfehler
        public int Corrections;    // Statistik für Tests

        public Predictor(StepFn<T> step, Func<T, V3> pos)
        {
            _step = step;
            _pos = pos;
        }

        public void Reset(T state, ushort nextSeq)
        {
            Current = Previous = state;
            Active = true;
            Offset = V3.Zero;
            _next = nextSeq;
            _oldest = nextSeq;
        }

        public void Stop()
        {
            Active = false;
        }

        public void Step(in InputFrame f)
        {
            if (!Active) return;
            if (f.Seq != _next)
            {
                _next = f.Seq;
                _oldest = f.Seq;
            }
            Previous = Current;
            _step(ref Current, f);
            _in[f.Seq % N] = f;
            _after[f.Seq % N] = Current;
            _next = (ushort)(f.Seq + 1);
            if ((ushort)(_next - _oldest) > N - 1) _oldest = (ushort)(_next - (N - 1));
        }

        /// <summary>Serverzustand nach Verarbeitung der Eingabe ack einarbeiten.</summary>
        public void Correct(T server, ushort ack, Func<T, T, bool> same)
        {
            if (!Active)
            {
                Reset(server, (ushort)(ack + 1));
                return;
            }
            ushort age = (ushort)(_next - 1 - ack);
            bool known = age < N && (ushort)(ack - _oldest) < N && _next != _oldest;
            if (known && same(_after[ack % N], server)) return;
            Corrections++;
            var oldPos = _pos(Current);
            var prevOld = _pos(Previous);
            var s = server;
            var prev = server;
            if (age < N)
                for (ushort q = (ushort)(ack + 1); q != _next; q++)
                {
                    if ((ushort)(q - _oldest) >= N) break;
                    prev = s;
                    _step(ref s, _in[q % N]);
                    _after[q % N] = s;
                }
            Current = s;
            Previous = prev;
            _after[ack % N] = server;
            var d = oldPos - _pos(Current);
            if (d.SqrLen > 9f) Offset = V3.Zero;
            else Offset += d;
            if (Offset.SqrLen > 4f) Offset = V3.Zero;
        }

        /// <summary>Restfehler ausklingen lassen; je Bild aufrufen.</summary>
        public void Relax(float dt)
        {
            Offset *= MathF.Exp(-14f * dt);
        }

        /// <summary>Position zwischen den letzten beiden Schritten plus Restfehler.</summary>
        public V3 View(float alpha) => V3.Lerp(_pos(Previous), _pos(Current), Mx.Clamp01(alpha)) + Offset;
    }
}
