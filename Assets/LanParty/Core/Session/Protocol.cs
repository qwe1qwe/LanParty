namespace LanParty.Core
{
    public static class Proto
    {
        /// <summary>Bei jeder inkompatiblen Änderung am Netzwerkformat erhöhen.</summary>
        public const int Version = 3;
        public const string AppId = "LANPARTY";
        public const int DefaultPort = 27750;

        /// <summary>Ab DefaultPort werden so viele Ports nacheinander probiert bzw. bei der LAN-Suche abgefragt.</summary>
        public const int PortRange = 8;
        public const int MaxPlayers = 32;
        public const int MinPlayers = 2;
        public const int TickRate = 60;
        public const float Dt = 1f / TickRate;
        public const int MaxNameLength = 16;
        public const int CountdownTicks = 3 * TickRate;

        /// <summary>Spätestens nach so vielen Takten kommt der nächste Snapshot – daran hängt die Uhr der Clients.</summary>
        public const int MaxSnapshotGap = 6;
    }

    /// <summary>Nachrichtentypen. Bis 63: Client → Server, ab 64: Server → Client.</summary>
    public enum Msg : byte
    {
        Input = 1, Command = 2, Profile = 3, Ready = 4, Vote = 5, Settings = 6, Kick = 7, Start = 8,
        BackToLobby = 9, Pause = 10, Emote = 11, SkipPhase = 12, GiveLeader = 13, LeaveRoom = 14, WantFullState = 15, Speed = 16,

        Welcome = 64, State = 65, Snapshot = 66, GameEvent = 67, GameFull = 68, EmoteShown = 69, Toast = 70
    }

    /// <summary>Spieltempo. Schneller als normal geht nur, solange kein Mensch mehr mitspielt.</summary>
    public static class GameSpeed
    {
        public const byte Normal = 1, Fast = 4, Skip = 255;
    }

    public enum Phase : byte { Lobby, Voting, Reveal, Rules, Countdown, Playing, Outro, Results, Standings, Podium }

    /// <summary>Gründe für Ablehnung oder Trennung – werden dem Spieler im Klartext angezeigt.</summary>
    public enum Reject : byte
    {
        None, WrongVersion, RoomFull, RoomNotFound, RoomLocked, Kicked, ServerClosing, NoFreeRoom, BadData, Replaced, RoomClosed
    }

    public static class RejectText
    {
        public static string Of(Reject r) => r switch
            {
                Reject.WrongVersion => "Der Host benutzt eine andere Spielversion.",
                Reject.RoomFull => "Der Raum ist voll (32 Spieler).",
                Reject.RoomNotFound => "Diesen Raum gibt es nicht (mehr).",
                Reject.RoomLocked => "Der Raum ist abgeschlossen.",
                Reject.Kicked => "Du wurdest aus dem Raum entfernt.",
                Reject.ServerClosing => "Der Host ist weg.",
                Reject.RoomClosed => "Der Host hat den Raum geschlossen.",
                Reject.NoFreeRoom => "Auf diesem Server ist kein Raum mehr frei.",
                Reject.BadData => "Die Verbindung wurde wegen ungültiger Daten getrennt.",
                Reject.Replaced => "Du hast dich von woanders neu verbunden.",
                _ => "Verbindung getrennt."
            };
    }

    /// <summary>Eingabe eines Spielers für genau einen Simulationsschritt (1/60 s).</summary>
    public struct InputFrame
    {
        public ushort Seq;
        public sbyte MoveX, MoveY;
        public ushort AimYaw;
        public short AimPitch;
        public byte Buttons;

        public const byte A = 1, B = 2, C = 4, D = 8;

        public V2 Move => new V2(MoveX / 127f, MoveY / 127f);
        public float Yaw => Mx.Wrap(AimYaw / 65536f * Mx.Tau);
        public float Pitch => AimPitch / 32767f * (Mx.Pi / 2);
        public bool Has(byte b) => (Buttons & b) != 0;

        public void Set(byte b, bool on)
        {
            if (on) Buttons |= b;
            else Buttons &= (byte)~b;
        }

        public void SetMove(V2 m)
        {
            m = m.ClampLen(1f);
            MoveX = (sbyte)(m.X * 127f);
            MoveY = (sbyte)(m.Y * 127f);
        }

        public void SetAim(float yaw, float pitch = 0)
        {
            AimYaw = (ushort)((int)(Mx.Mod(yaw, Mx.Tau) / Mx.Tau * 65536f) & 65535);
            AimPitch = (short)(Mx.Clamp(pitch / (Mx.Pi / 2), -1f, 1f) * 32767f);
        }

        public void Write(NetWriter w)
        {
            w.UShort(Seq);
            w.SByte(MoveX);
            w.SByte(MoveY);
            w.UShort(AimYaw);
            w.UShort((ushort)AimPitch);
            w.Byte(Buttons);
        }

        public static InputFrame Read(NetReader r) => new InputFrame
            {
                Seq = r.UShort(), MoveX = r.SByte(), MoveY = r.SByte(), AimYaw = r.UShort(), AimPitch = r.Short(),
                Buttons = r.Byte()
            };

        /// <summary>true, wenn a neuer als b ist (mit Überlauf).</summary>
        public static bool Newer(ushort a, ushort b) => (short)(a - b) > 0;
    }
}
