using LanParty.Core;
using UnityEngine;

namespace LanParty.Client
{
    /// <summary>Spielplatz im LAN-Keller, während alle auf den Start warten.</summary>
    public sealed class LobbyView : WalkView
    {
        private LobbyGame G => (LobbyGame)Game;

        private Quaternion _roll = Quaternion.identity;
        private Vector3 _lastBall;
        private float _goalAt = -9;
        private bool _goalRight;
        private float _bounce = -9;

        public override Mood Mood => Mood.Cellar;
        public override string Music => "lobby";
        protected override Color Dust => Conv.Hex(0xB9A3E8);
        protected override float GroundY(Vector3 p) => G.World.Ground(p.Core(), p.y + .2f);

        public override void Frame()
        {
            UpdatePoses();
            Gfx.Static(Cellar.Room);
            Cellar.Glow(T);
            var b = G.BallTrack.Sample(RTick).Pos.U();
            var d = b - _lastBall;
            if (d.sqrMagnitude < 4)
            {
                var ax = Vector3.Cross(Vector3.up, d);
                if (ax.sqrMagnitude > 1e-7f)
                    _roll = Quaternion.AngleAxis(d.magnitude / LobbyGame.BallR * Mathf.Rad2Deg, ax) * _roll;
            }
            _lastBall = b;
            Gfx.Draw(Cellar.BallMesh, b, _roll, Vector3.one, Color.white);
            Gfx.Outline(Cellar.BallMesh, Matrix4x4.TRS(b, _roll, Vector3.one), Actors.Ink);
            Actors.Blob(new Vector3(b.x, G.World.Ground(b.Core(), b.y), b.z), Mathf.Max(0, b.y - LobbyGame.BallR), 1.4f);

            DrawActors();
            W.Fov = 40;
            Vector3 focus = Me >= 0 && Visible(Me) ? Shown[Me] : Vector3.zero;
            focus = Vector3.Lerp(new Vector3(0, 0, .6f), focus, .28f);
            W.Aim(focus + new Vector3(0, 16.5f, -20.5f), focus + new Vector3(0, .3f, 0), Dt, 4);

            foreach (int s in Game.Setup.Slots)
                if (Visible(s))
                {
                    var q = Poses[s];
                    if (q.Vel.Y > 11 && T - _bounce > .1f && Shown[s].x > 9.5f)
                    {
                        _bounce = T;
                        Sound.At("boing", Shown[s], .6f);
                    }
                }
        }

        protected override void OnCue(in Cue c)
        {
            if (c.Type == LobbyGame.CueKick)
            {
                Sound.At("kick", c.Pos.U(), c.Value > 0 ? .9f : .4f, c.Value > 0 ? 1 : 1.25f);
                if (c.Value > 0) Fx.Puff(c.Pos.U(), Color.white, 6, 2.5f, .2f);
            }
            else if (c.Type == LobbyGame.CueGoal)
            {
                _goalAt = T;
                _goalRight = c.Value > 0;
                Sound.Play("goal", .8f);
                Fx.Confetti(c.Pos.U() + Vector3.up, 70, 11);
            }
            else base.OnCue(c);
        }

        public override void Hud(Painter p)
        {
            DrawTags(p, 1, null, 60);
            if (G.GoalsL + G.GoalsR > 0)
            {
                float a = T - _goalAt;
                float k = a < 1 ? 1 + Ease.Pulse(a) * .4f : 1;
                p.Push();
                p.ScaleAt(p.W / 2, 60, k);
                p.Rect(p.W / 2 - 105, 26, 210, 68, Pal.Night.A(.75f), 24);
                p.Title(G.GoalsL.ToString(), p.W / 2 - 56, 60, 46, Pal.Pink);
                p.Title(":", p.W / 2, 57, 40, Color.white);
                p.Title(G.GoalsR.ToString(), p.W / 2 + 56, 60, 46, Pal.Cyan);
                p.Pop();
            }
            if (T - _goalAt < 1.6f)
            {
                float s = Ease.OutBack((T - _goalAt) / .3f);
                p.Push();
                p.Alpha(Mathf.Clamp01((1.6f - T + _goalAt) * 3));
                p.Title("TOOOR!", p.W / 2, 300, 130 * s, _goalRight ? Pal.Pink : Pal.Cyan);
                p.Pop();
            }
        }
    }
}
