using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using LanParty.Core;

namespace LanParty.Net
{
    /// <summary>
    /// Eine nackte Verbindung, die ganze Nachrichten überträgt: Unity Relay, WebSocket oder der direkte Draht im selben Programm.
    /// Send und Close dürfen aus einem anderen Thread kommen als der Empfang.
    /// </summary>
    public interface ILink
    {
        /// <summary>Unzuverlässige Nachrichten darf die Verbindung verwerfen, wenn sie nicht nachkommt.</summary>
        void Send(byte[] data, int length, bool reliable);

        /// <summary>Noch Ausstehendes verschicken, dann trennen.</summary>
        void Close();
    }

    /// <summary>Clientseite einer Verbindung. <see cref="Poll"/> läuft einmal je Bild.</summary>
    public interface IDialer : ILink
    {
        bool Open { get; }
        bool Closed { get; }

        /// <summary>Warum es nicht geklappt hat, falls bekannt.</summary>
        string Problem { get; }
        void Poll();
        bool TryReceive(out byte[] message);
    }

    /// <summary>Ein Gegenüber des Servers, egal über welchen Weg es verbunden ist.</summary>
    internal abstract class Peer
    {
        public object Room;
        public int Slot;

        public abstract int Ping { get; }
        public abstract void Send(byte[] data, int length, bool reliable);
        public abstract void Close(Reject why);
    }

    /// <summary>Ein Weg, auf dem Spieler zum Server kommen.</summary>
    internal interface IServerTransport
    {
        void Poll();
        void Flush();
        void Stop();
    }

    /// <summary>Nur für Tests: Absturz ohne Abschied.</summary>
    internal interface ICrashable
    {
        void Crash();
    }

    /// <summary>
    /// Handschlag und Lebenszeichen für alle Wege außer UDP – dort erledigt das LiteNetLib. Das erste Byte jeder Nachricht sagt,
    /// was sie ist.
    /// </summary>
    internal static class Frame
    {
        public const byte Hello = 1, Data = 2, Bye = 3, Ping = 4, Pong = 5;

        /// <summary>Sekunden ohne jede Nachricht, bis eine Verbindung als tot gilt.</summary>
        public const double Timeout = 9, PingEvery = 1;

        /// <summary>Größer ist nichts, was sich Client und Server zu sagen haben.</summary>
        public const int MaxSize = 128 * 1024;

        public static byte[] Pack(byte kind, byte[] data, int length)
        {
            var m = new byte[length + 1];
            m[0] = kind;
            Buffer.BlockCopy(data, 0, m, 1, length);
            return m;
        }
    }

    /// <summary>
    /// Nimmt fertige Verbindungen entgegen. Opened, Received und Closed dürfen aus jedem Thread kommen, verarbeitet wird im
    /// Takt des Servers.
    /// </summary>
    public sealed class LinkHub : IServerTransport
    {
        private enum Kind { Opened, Received, Closed }

        private struct Item
        {
            public Kind Kind;
            public ILink Link;
            public byte[] Data;
        }

        private sealed class LinkPeer : Peer
        {
            public ILink Link;
            public bool Welcome, Done;
            public double LastSeen, NextPing, PingSent;
            public int Rtt;

            public override int Ping => Rtt;
            public override void Send(byte[] data, int length, bool reliable) =>
                Link.Send(Frame.Pack(Frame.Data, data, length), length + 1, reliable);

            public override void Close(Reject why)
            {
                if (Done) return;
                Done = true;
                Link.Send(new[] { Frame.Bye, (byte)why }, 2, true);
                Link.Close();
            }
        }

        private readonly ConcurrentQueue<Item> _items = new ConcurrentQueue<Item>();
        private readonly Dictionary<ILink, LinkPeer> _peers = new Dictionary<ILink, LinkPeer>();
        private readonly List<LinkPeer> _all = new List<LinkPeer>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        internal ServerHost Host;

        public void Opened(ILink link) => _items.Enqueue(new Item { Kind = Kind.Opened, Link = link });
        public void Received(ILink link, byte[] message) => _items.Enqueue(new Item { Kind = Kind.Received, Link = link, Data = message });
        public void Closed(ILink link) => _items.Enqueue(new Item { Kind = Kind.Closed, Link = link });

        void IServerTransport.Poll()
        {
            double now = _clock.Elapsed.TotalSeconds;
            while (_items.TryDequeue(out var item)) Handle(item, now);

            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var p = _all[i];
                if (!p.Done && now - p.LastSeen > Frame.Timeout)
                {
                    p.Link.Close();
                    Lost(p);
                }
                if (p.Done)
                {
                    _all.RemoveAt(i);
                    _peers.Remove(p.Link);
                }
                else if (now >= p.NextPing)
                {
                    p.NextPing = now + Frame.PingEvery;
                    p.PingSent = now;
                    p.Link.Send(new[] { Frame.Ping }, 1, true);
                }
            }
        }

        private void Handle(in Item item, double now)
        {
            if (item.Kind == Kind.Opened)
            {
                var fresh = new LinkPeer { Link = item.Link, LastSeen = now, NextPing = now + Frame.PingEvery };
                _peers[item.Link] = fresh;
                _all.Add(fresh);
                return;
            }
            if (!_peers.TryGetValue(item.Link, out var p) || p.Done) return;
            if (item.Kind == Kind.Closed)
            {
                Lost(p);
                return;
            }
            p.LastSeen = now;
            var d = item.Data;
            if (d.Length == 0) return;

            switch (d[0])
            {
                case Frame.Hello when !p.Welcome:
                    var hello = new byte[d.Length - 1];
                    Buffer.BlockCopy(d, 1, hello, 0, hello.Length);
                    var why = Host.Admit(hello, 0, p);
                    if (why != Reject.None)
                    {
                        p.Close(why);
                        return;
                    }
                    p.Welcome = true;
                    Host.Connected(p);
                    break;
                case Frame.Data when p.Welcome: Host.Received(p, d, 1, d.Length - 1); break;
                case Frame.Ping: p.Link.Send(new[] { Frame.Pong }, 1, true); break;
                case Frame.Pong: p.Rtt = (int)((now - p.PingSent) * 1000); break;
                case Frame.Bye: p.Link.Close(); Lost(p); break;
            }
        }

        private void Lost(LinkPeer p)
        {
            p.Done = true;
            if (p.Welcome) Host.Lost(p);
        }

        void IServerTransport.Flush() { }

        void IServerTransport.Stop()
        {
            foreach (var p in _all) p.Close(Reject.ServerClosing);
            _all.Clear();
            _peers.Clear();
        }
    }

    /// <summary>Direkter Draht vom Client zum Server im selben Programm – für den Host im Browser, der keine UDP-Ports hat.</summary>
    public sealed class LocalLink : IDialer
    {
        private sealed class ServerSide : ILink
        {
            public LocalLink Client;

            public void Send(byte[] data, int length, bool reliable)
            {
                if (!Client.Closed) Client._inbox.Enqueue(Cut(data, length));
            }

            public void Close() => Client._closing = true;
        }

        private readonly LinkHub _hub;
        private readonly ServerSide _far;
        private readonly ConcurrentQueue<byte[]> _inbox = new ConcurrentQueue<byte[]>();
        private volatile bool _closing;

        public LocalLink(LinkHub hub)
        {
            _hub = hub;
            _far = new ServerSide { Client = this };
            hub.Opened(_far);
        }

        public bool Open => !Closed;
        public bool Closed => _closing && _inbox.IsEmpty;
        public string Problem => "";
        public void Poll() { }
        public bool TryReceive(out byte[] message) => _inbox.TryDequeue(out message);
        public void Send(byte[] data, int length, bool reliable) => _hub.Received(_far, Cut(data, length));

        public void Close()
        {
            _closing = true;
            _hub.Closed(_far);
        }

        private static byte[] Cut(byte[] data, int length)
        {
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            return copy;
        }
    }

    /// <summary>
    /// Zerlegt Nachrichten beliebiger Länge in einen Strom handlicher Stücke und setzt sie auf der anderen Seite wieder zusammen.
    /// Setzt voraus, dass die Stücke vollständig und in der richtigen Reihenfolge ankommen.
    /// </summary>
    public sealed class StreamOut
    {
        private readonly Queue<byte[]> _queue = new Queue<byte[]>();
        private int _at;    // Position in der vordersten Nachricht, einschließlich der vier Längenbytes

        public bool Empty => _queue.Count == 0;
        public void Add(byte[] message) => _queue.Enqueue(message);

        /// <summary>Füllt den Puffer mit dem nächsten Stück, ohne es abzuhaken.</summary>
        public int Peek(byte[] into, int max)
        {
            int n = 0, at = _at;
            foreach (var m in _queue)
            {
                while (at < 4 && n < max) into[n++] = (byte)(m.Length >> (8 * at++));
                if (at < 4) break;
                int part = Math.Min(max - n, m.Length + 4 - at);
                Buffer.BlockCopy(m, at - 4, into, n, part);
                n += part;
                if (at + part < m.Length + 4) break;
                at = 0;
                if (n == max) break;
            }
            return n;
        }

        /// <summary>So viele Bytes sind verschickt.</summary>
        public void Advance(int n)
        {
            _at += n;
            while (_queue.Count > 0 && _at >= _queue.Peek().Length + 4) _at -= _queue.Dequeue().Length + 4;
        }
    }

    public sealed class StreamIn
    {
        private readonly byte[] _head = new byte[4];
        private int _headAt, _bodyAt;
        private byte[] _body;

        /// <summary>Wirft eine <see cref="ProtocolException"/>, wenn die Gegenseite Unsinn schickt.</summary>
        public void Feed(byte[] data, int length, Action<byte[]> message)
        {
            int i = 0;
            while (i < length)
            {
                if (_body == null)
                {
                    _head[_headAt++] = data[i++];
                    if (_headAt < 4) continue;
                    int size = _head[0] | _head[1] << 8 | _head[2] << 16 | _head[3] << 24;
                    if (size < 1 || size > Frame.MaxSize) throw new ProtocolException("Ungültige Länge");
                    _body = new byte[size];
                    _headAt = _bodyAt = 0;
                }
                int part = Math.Min(length - i, _body.Length - _bodyAt);
                Buffer.BlockCopy(data, i, _body, _bodyAt, part);
                i += part;
                _bodyAt += part;
                if (_bodyAt < _body.Length) return;
                var done = _body;
                _body = null;
                message(done);
            }
        }
    }
}
