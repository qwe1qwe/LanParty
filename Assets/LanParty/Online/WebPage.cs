using System;
using System.Collections.Generic;
using LanParty.Core;
using LanParty.Net;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;
#endif
namespace LanParty.Online
{
    /// <summary>Alles, was nur im Browser vorkommt: die Adresse der Seite, deren Server und die Zwischenablage.</summary>
    public static class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public static readonly bool Active = true;

        [DllImport("__Internal")]
        private static extern void LPW_Copy(string text);

        public static void Copy(string text) => LPW_Copy(text);

        private static Uri Page => new Uri(Application.absoluteURL);

        /// <summary>Angaben hinter dem Fragezeichen als Startparameter: ?name=Max&amp;code=… wird zu -name Max -code …</summary>
        public static string[] Arguments()
        {
            var list = new List<string>();
            foreach (var part in Page.Query.TrimStart('?').Split('&'))
            {
                int i = part.IndexOf('=');
                if (i <= 0) continue;
                string key = part.Substring(0, i);
                if (key != "name" && key != "code") continue;
                list.Add("-" + key);
                list.Add(Uri.UnescapeDataString(part.Substring(i + 1).Replace('+', ' ')));
            }
            return list.ToArray();
        }

        /// <summary>Einladung zum Anklicken.</summary>
        public static string Invite(string code) => Page.GetLeftPart(UriPartial.Path) + "?code=" + code;

        public static RoomSearch Search() => new WebSearch(new Uri(Page, "rooms").AbsoluteUri);
        public static IDialer Dial() => new WebDialer((Page.Scheme == "https" ? "wss" : "ws") + new Uri(Page, "ws").AbsoluteUri.Substring(Page.Scheme.Length));

        private sealed class WebSearch : RoomSearch
        {
            private readonly string _url;
            private UnityWebRequest _request;
            private float _next, _asked;

            public WebSearch(string url) => _url = url;

            public override void Poll()
            {
                float now = Time.realtimeSinceStartup;
                if (_request == null)
                {
                    if (now < _next) return;
                    _asked = now;
                    _next = now + 1.5f;
                    _request = UnityWebRequest.Get(_url);
                    _request.SendWebRequest();
                    return;
                }
                if (!_request.isDone) return;
                try
                {
                    var found = _request.result == UnityWebRequest.Result.Success
                        ? FoundRoom.ReadAll(new NetReader(_request.downloadHandler.data), out _)
                        : new List<FoundRoom>();
                    Rooms.Clear();
                    foreach (var r in found) r.Ping = (int)((now - _asked) * 1000);
                    Rooms.AddRange(found);
                }
                catch (ProtocolException)
                {
                    Rooms.Clear();    // die Seite liegt auf einem gewöhnlichen Webserver
                }
                _request.Dispose();
                _request = null;
            }

            public override void Dispose()
            {
                _request?.Dispose();
                _request = null;
            }
        }

        private sealed class WebDialer : IDialer
        {
            [DllImport("__Internal")]
            private static extern int LPW_Open(string url);

            [DllImport("__Internal")]
            private static extern int LPW_State(int id);

            [DllImport("__Internal")]
            private static extern int LPW_Next(int id);

            [DllImport("__Internal")]
            private static extern void LPW_Read(int id, byte[] target);

            [DllImport("__Internal")]
            private static extern int LPW_Waiting(int id);

            [DllImport("__Internal")]
            private static extern void LPW_Send(int id, byte[] data, int length);

            [DllImport("__Internal")]
            private static extern void LPW_Close(int id);

            private readonly int _id;
            private bool _was;

            public WebDialer(string url) => _id = LPW_Open(url);

            public bool Open => LPW_State(_id) == 1;
            public bool Closed => LPW_State(_id) == 2 && LPW_Next(_id) < 0;
            public string Problem => _was ? "" : "Der Server dieser Seite antwortet nicht.";
            public void Poll() => _was |= Open;

            public bool TryReceive(out byte[] message)
            {
                int n = LPW_Next(_id);
                message = n < 0 ? null : new byte[n];
                if (n >= 0) LPW_Read(_id, message);
                return n >= 0;
            }

            public void Send(byte[] data, int length, bool reliable)
            {
                if (reliable || LPW_Waiting(_id) < 8192) LPW_Send(_id, data, length);
            }

            public void Close() => LPW_Close(_id);
        }
#else
        public static readonly bool Active = false;

        public static void Copy(string text) => UnityEngine.GUIUtility.systemCopyBuffer = text;
        public static string[] Arguments() => Array.Empty<string>();
        public static string Invite(string code) => code;
        public static RoomSearch Search() => new LanSearch();
        public static IDialer Dial() => throw new NotSupportedException();
#endif

    }
}
