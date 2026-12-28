using LanParty.Core;
using UnityEngine;
using Avatar = LanParty.Core.Avatar;

namespace LanParty.Client
{
    /// <summary>Haltung einer Figur für ein Bild. Alles prozedural, es gibt keine Animationsdateien.</summary>
    public struct ActorPose
    {
        public Vector3 Pos;

        public float Yaw, Speed, Phase, VelY, Lean, Roll, Squash, Stun, Cheer, Dance, Beat, Carry, Reach, Sneak, Swim, Fall, Sit, Scale, Flash, Glow,
            Alpha;

        public bool Air, Dash, NoFeet, NoOutline;
        public Quaternion? Rot;
        public float LookX;
        public bool Blink;
        public Color? Edge;

        public static ActorPose At(Vector3 p, float yawDeg) => new ActorPose { Pos = p, Yaw = yawDeg, Scale = 1, Alpha = 1 };
    }

    /// <summary>Zeichnet Spielfiguren in jeder Lebenslage.</summary>
    public static class Actors
    {
        public static readonly Color Ink = Conv.Hex(0x1B1230);

        public static void Draw(Avatar a, ActorPose p, float time)
        {
            int shape = a.Shape % AvatarKit.Bodies.Length;
            ref var body = ref AvatarKit.Bodies[shape];
            Color col = Conv.PlayerColor(a.Color);
            float sp = Mathf.Clamp01(p.Speed), s = Mathf.Sin(p.Phase), c = Mathf.Cos(p.Phase);
            bool outline = Settings.Outlines && !p.NoOutline || Gfx.IconMode;
            Color edge = p.Edge ?? Ink;
            float edgeW = p.Edge.HasValue ? 1.2f : 0;
            var mat = p.Alpha < 0.99f ? Mat.Alpha : Mat.Toon;

            float idle = Mathf.Sin(time * 2.6f + a.Color) * .5f + .5f,
                hop = p.Air ? 0 : Mathf.Abs(c) * .085f * sp + p.Dance * Mathf.Abs(Mathf.Sin(p.Beat * Mathf.PI)) * .16f;
            float sq = p.Squash + (p.Air ? Mathf.Clamp(-p.VelY * .012f, -.13f, .1f) : (idle - .5f) * .035f * (1 - sp))
                - p.Dance * (Mathf.Abs(Mathf.Cos(p.Beat * Mathf.PI)) - .5f) * .12f;
            sq = Mathf.Clamp(sq, -.35f, .45f);

            var root = Matrix4x4.TRS(p.Pos, p.Rot ?? Quaternion.Euler(0, p.Yaw, 0), new Vector3(p.Scale, p.Scale, p.Scale));
            float lean = p.Lean + sp * 9f + (p.Dash ? 38 : 0) + p.Sneak * 14f,
                roll = p.Roll + s * 3.5f * sp + p.Dance * Mathf.Sin(p.Beat * Mathf.PI) * 13f + (p.Stun > 0 ? Mathf.Sin(time * 17) * 16 : 0);
            float twist = p.Dance * Mathf.Sin(p.Beat * Mathf.PI * .5f) * 28f;
            float baseY = (body.Feet && !p.NoFeet ? .13f : .1f + (body.Feet ? 0 : idle * .05f)) + hop - p.Sneak * .08f - p.Sit * .1f;

            var b = root
                * Matrix4x4.TRS(new Vector3(0, baseY, 0), Quaternion.Euler(lean, twist, roll), new Vector3(1 + sq * .5f, 1 - sq, 1 + sq * .5f));
            void Part(Mesh m, in Matrix4x4 mx, Color tint, bool line, float glow = 0)
            {
                if (m == null) return;
                Gfx.Draw(m, mx, tint, p.Glow + glow, p.Flash, p.Alpha >= .99f, mat, p.Alpha);
                if (line && outline && p.Alpha > .4f) Gfx.Outline(m, mx, edge, edgeW);
            }

            Part(body.Mesh, b, col, true);
            var face = b * Matrix4x4.TRS(body.Face + new Vector3(p.LookX * .06f, 0, 0), Quaternion.Euler(0, p.LookX * 12f, 0), Vector3.one);
            bool shades = a.Eyes == 7;
            float blink = !shades && p.Blink ? .08f : 1f;
            Part(AvatarKit.Faces[shape, a.Eyes % AvatarKit.Faces.GetLength(1)],
                face * Matrix4x4.Scale(new Vector3(1, p.Stun > 0 && !shades ? .55f + Mathf.Sin(time * 23) * .3f : blink, 1)), col, false);

            if (a.Hat > 0)
            {
                float wob = Mathf.Clamp(p.VelY * -.6f, -9, 9) + s * 2f * sp;
                float lift = p.Air ? Mathf.Clamp(-p.VelY * .012f, 0, .14f) : hop * .25f;
                var hm = b * Matrix4x4.TRS(body.Hat + new Vector3(0, lift, 0), Quaternion.Euler(wob, 0, 0), Vector3.one * body.HatScale);
                Part(AvatarKit.Hats[a.Hat % AvatarKit.Hats.Length], hm, col, true);

                if (a.Hat == 2)
                    Part(AvatarKit.Propeller,
                        hm * Matrix4x4.TRS(new Vector3(0, .45f, 0), Quaternion.Euler(0, time * (380 + 900 * sp + (p.Air ? 900 : 0)), 0), Vector3.one),
                        col, false);
            }
            switch (a.Extra)
            {
                case 1: case 6: case 7: Part(AvatarKit.FaceExtras[shape, a.Extra], face, col, false); break;
                case 2:
                    Part(AvatarKit.Extras[2], b * Matrix4x4.Translate(new Vector3(0, body.Face.y - .36f, body.Face.z + body.Bulge(0, -.36f))), col,
                        true);
                    break;
                case 3:
                    {
                        float r = a.Shape == 1 ? .50f : a.Shape == 5 ? .40f : a.Shape == 4 ? .53f : .45f;
                        float y = body.Face.y - .36f;
                        Part(AvatarKit.Extras[3],
                            b * Matrix4x4.TRS(new Vector3(0, y, 0), Quaternion.identity, new Vector3(r, .42f, a.Shape == 5 ? .27f : r)), col,
                            true);
                        Part(Gfx.CubeMesh,
                            b
                                * Matrix4x4.TRS(new Vector3(.2f, y - .17f, (a.Shape == 5 ? .27f : r) + .02f),
                                    Quaternion.Euler(-6 - lean * .5f, 0, 8 + s * 10 * sp), new Vector3(.15f, .32f, .05f)),
                            Conv.Hex(0xFF4F6E), true);
                        break;
                    }
                case 4: Part(AvatarKit.Extras[4], b * Matrix4x4.Translate(new Vector3(0, .55f, -body.Back + .06f)), col, true); break;
                case 5:
                    Part(AvatarKit.Extras[5],
                        b
                            * Matrix4x4.TRS(new Vector3(0, .62f, -body.Back + .1f),
                                Quaternion.Euler(sp * 26 + (p.Air ? Mathf.Clamp(p.VelY * -3, -20, 55) : 0) + s * 4, 0, 0),
                                new Vector3(1.05f, 1, 1)),
                        col, false);
                    break;
            }
            // Füße
            if (body.Feet && !p.NoFeet)
                for (int i = -1; i <= 1; i += 2)
                {
                    float ph = i < 0 ? s : -s, up = i < 0 ? c : -c;
                    var f = new Vector3(i * .19f, Mathf.Max(0, up) * .17f * sp, ph * .27f * sp);
                    float pitch = up > 0 ? -20 * sp : 12 * sp;
                    if (p.Air)
                    {
                        f = new Vector3(i * .2f, .06f + Mathf.Clamp(p.VelY * .01f, -.05f, .1f), i * .13f);
                        pitch = 28;
                    }
                    if (p.Dance > 0) f.y += Mathf.Max(0, Mathf.Sin(p.Beat * Mathf.PI) * i) * .22f * p.Dance;
                    if (p.Sit > 0)
                    {
                        f = new Vector3(i * .2f, .02f, .34f);
                        pitch = -60;
                    }
                    if (p.Swim > 0)
                    {
                        f = new Vector3(i * .16f, Mathf.Sin(time * 14 + i) * .1f, -.32f);
                        pitch = 60;
                    }
                    Part(AvatarKit.Foot, root * Matrix4x4.TRS(f, Quaternion.Euler(pitch, i * 7, 0), Vector3.one), col, true);
                }
            // Hände
            for (int i = -1; i <= 1; i += 2)
            {
                float ph = i < 0 ? -s : s;
                var h = new Vector3(i * body.HandX, body.HandY + .1f + Mathf.Abs(ph) * .05f * sp + (idle - .5f) * .03f, ph * .3f * sp + .05f);

                if (p.Air)
                    h = Vector3.Lerp(h, new Vector3(i * (body.HandX + .12f), body.HandY + .38f + Mathf.Clamp(-p.VelY * .025f, -.1f, .45f), .05f),
                        .9f);
                if (p.Dash) h = new Vector3(i * .26f, body.HandY + .3f, .62f);
                if (p.Sneak > 0)
                    h = Vector3.Lerp(h, new Vector3(i * .3f, body.HandY + .16f + Mathf.Sin(p.Phase + i) * .06f, .42f), p.Sneak);

                if (p.Carry > 0) h = Vector3.Lerp(h, new Vector3(i * .3f, body.HandY + .62f, .5f), p.Carry);
                if (p.Reach > 0 && i > 0) h = Vector3.Lerp(h, new Vector3(.22f, body.HandY + .38f, .72f), p.Reach);
                if (p.Cheer > 0)
                    h = Vector3.Lerp(h,
                        new Vector3(i * (body.HandX + .02f), body.HandY + .78f + Mathf.Sin(time * 11 + i * .8f + a.Color) * .13f, .05f),
                        p.Cheer);

                if (p.Dance > 0)
                {
                    float q = Mathf.Sin(p.Beat * Mathf.PI + (i < 0 ? 0 : Mathf.PI));
                    h += new Vector3(i * .05f, .2f + q * .32f, .16f) * p.Dance;
                }
                if (p.Stun > 0)
                    h = new Vector3(i * (body.HandX + .1f), body.HandY + .3f + Mathf.Sin(time * 21 + i * 2) * .22f, Mathf.Cos(time * 18 + i) * .22f);
                if (p.Fall > 0)
                    h = Vector3.Lerp(h, new Vector3(i * (body.HandX + .22f), body.HandY + .28f + Mathf.Sin(time * 25 + i) * .05f, .2f), p.Fall);
                if (p.Sit > 0) h = Vector3.Lerp(h, new Vector3(i * .26f, body.HandY + .02f, .5f), p.Sit);

                Part(AvatarKit.Hand, b * Matrix4x4.TRS(h - new Vector3(0, .1f, 0), Quaternion.identity, Vector3.one), col, true);
            }
        }

        /// <summary>Weicher runder Schatten unter Figuren, die über dem Boden schweben (Sprunghöhe besser einschätzbar).</summary>
        public static void Blob(Vector3 ground, float height, float size = 1.1f)
        {
            float k = Mathf.Clamp01(1 - height * .12f);
            Gfx.Decal(ground + new Vector3(0, .02f, 0), size * (1 + height * .06f), size * (1 + height * .06f),
                new Color(.05f, .02f, .12f, .34f * k));
        }
    }

    /// <summary>Glättet Netzwerkzustände zu einer laufenden Animation – je Spieler eine Instanz.</summary>
    public sealed class ActorAnim
    {
        public float Phase, Speed, Squash, Cheer;
        private float _lastVy;
        private bool _wasAir;
        private float _blinkAt;
        public bool JustLanded, JustJumped;
        public float YawDeg;
        private bool _yawSet;

        public ActorPose Step(Vector3 pos, float yawRad, Vector3 vel, bool ground, float topSpeed, float dt)
        {
            float v = new Vector2(vel.x, vel.z).magnitude;
            float want = ground ? Mathf.Clamp01(v / topSpeed) : 0;
            if (v < .25f) want = 0;
            Speed = Mathf.Lerp(Speed, want, 1 - Mathf.Exp(-14 * dt));
            Phase += dt * (6f + 9f * Mathf.Clamp01(v / topSpeed)) * (Speed > .02f ? 1 : 0);
            JustLanded = _wasAir && ground;
            JustJumped = !_wasAir && !ground && vel.y > 2;
            if (JustLanded) Squash = Mathf.Max(Squash, Mathf.Clamp(-_lastVy * .035f, .08f, .34f));
            if (JustJumped) Squash = -.18f;
            Squash = Mathf.Lerp(Squash, 0, 1 - Mathf.Exp(-11 * dt));
            _wasAir = !ground;
            _lastVy = vel.y;

            float y = yawRad * Mathf.Rad2Deg;
            if (!_yawSet)
            {
                YawDeg = y;
                _yawSet = true;
            }
            else YawDeg = Mathf.LerpAngle(YawDeg, y, 1 - Mathf.Exp(-20 * dt));
            if (_blinkAt < Time.time - 0.13f) _blinkAt = Time.time + Random.Range(1.2f, 4.5f);

            return new ActorPose
            {
                Pos = pos, Yaw = YawDeg, Speed = Speed, Phase = Phase, VelY = vel.y, Air = !ground, Squash = Squash, Scale = 1, Alpha = 1,
                Cheer = Cheer, Blink = Time.time > _blinkAt
            };
        }

        public void Reset()
        {
            Phase = Speed = Squash = Cheer = 0;
            _wasAir = false;
            _yawSet = false;
        }
    }
}
