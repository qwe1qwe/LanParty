using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using LanParty.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanParty.Server
{
    /// <summary>
    /// Webseite mit der Browserversion. Gespielt wird über WebSockets auf demselben Port, in denselben Räumen wie die
    /// PC-Spieler: /rooms listet sie auf, /ws verbindet.
    /// </summary>
    internal sealed class WebHost : IDisposable
    {
        private WebApplication _app;

        public static WebHost Start(ServerHost server, int port, string root, Action<string> log)
        {
            var b = WebApplication.CreateSlimBuilder();
            b.Logging.ClearProviders();
            b.WebHost.UseKestrel(k =>
            {
                k.ListenAnyIP(port);
                k.AddServerHeader = false;
            });
            // SIGTERM und Strg+C behandelt das Hauptprogramm
            b.Services.Add(new Microsoft.Extensions.DependencyInjection.ServiceDescriptor(typeof(IHostLifetime), typeof(NoLifetime),
                Microsoft.Extensions.DependencyInjection.ServiceLifetime.Singleton));
            var app = b.Build();
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

            app.MapGet("/rooms", c =>
            {
                c.Response.ContentType = "application/octet-stream";
                c.Response.Headers.CacheControl = "no-store";
                return c.Response.Body.WriteAsync(server.Describe()).AsTask();
            });
            app.MapGet("/health", (Func<string>)(() => "ok"));
            app.Map("/ws", async c =>
            {
                if (!c.WebSockets.IsWebSocketRequest)
                {
                    c.Response.StatusCode = 400;
                    return;
                }
                using (var socket = await c.WebSockets.AcceptWebSocketAsync())
                    await new WebLink(socket, server.Links).Run(c.RequestAborted);
            });

            if (File.Exists(Path.Combine(root, "index.html"))) ServeGame(app, Path.GetFullPath(root));
            else
            {
                log($"Keine Browserversion in {root}, der Webserver nimmt nur WebSockets an.");
                app.MapGet("/", (Func<string>)(() => "LAN PARTY – dieser Server wurde ohne Browserversion gebaut."));
            }
            app.StartAsync().GetAwaiter().GetResult();
            log($"Browserversion auf http://localhost:{port}");
            return new WebHost { _app = app };
        }

        private static void ServeGame(WebApplication app, string root)
        {
            var files = new PhysicalFileProvider(root);
            var types = new FileExtensionContentTypeProvider();
            types.Mappings[".unityweb"] = "application/octet-stream";
            types.Mappings[".data"] = "application/octet-stream";
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = files, ContentTypeProvider = types,
                OnPrepareResponse = c =>
                {
                    string name = c.File.Name;
                    var h = c.Context.Response.Headers;
                    // Der Build ist bereits gepackt. Mit diesen Angaben entpackt ihn der Browser selbst und startet deutlich schneller.
                    if (name.EndsWith(".unityweb", StringComparison.Ordinal))
                    {
                        h.ContentEncoding = "gzip";
                        if (name.EndsWith(".wasm.unityweb", StringComparison.Ordinal))
                            h.ContentType = "application/wasm";
                        else if (name.EndsWith(".js.unityweb", StringComparison.Ordinal))
                            h.ContentType = "application/javascript";
                    }
                    h.CacheControl = "no-cache";    // immer nachfragen, geladen wird nur bei Änderungen
                }
            });
        }

        public void Dispose()
        {
            using (var limit = new CancellationTokenSource(1500))
                try
                {
                    _app.StopAsync(limit.Token).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                { }
        }

        private sealed class NoLifetime : IHostLifetime
        {
            public Task WaitForStartAsync(CancellationToken cancel) => Task.CompletedTask;
            public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
        }
    }

    /// <summary>Ein Browser-Spieler. Der Servertakt darf nie auf ein langsames Netz warten, deshalb verschickt eine eigene Schleife.</summary>
    internal sealed class WebLink : ILink
    {
        /// <summary>So viel darf sich anstauen: Momentaufnahmen entfallen früh, bei zu viel Rückstand endet die Verbindung.</summary>
        private const int DropAbove = 48 * 1024, GiveUpAbove = 4 * 1024 * 1024;

        private readonly WebSocket _socket;
        private readonly LinkHub _hub;
        private readonly Queue<byte[]> _out = new Queue<byte[]>();
        private readonly SemaphoreSlim _work = new SemaphoreSlim(0);
        private readonly CancellationTokenSource _dead = new CancellationTokenSource();
        private int _waiting;
        private bool _closing;

        public WebLink(WebSocket socket, LinkHub hub)
        {
            _socket = socket;
            _hub = hub;
        }

        public void Send(byte[] data, int length, bool reliable)
        {
            lock (_out)
            {
                if (_closing || !reliable && _waiting > DropAbove) return;
                if (_waiting > GiveUpAbove)
                {
                    _closing = true;
                    _dead.Cancel();
                    return;
                }
                _out.Enqueue(data.AsSpan(0, length).ToArray());
                _waiting += length;
            }
            _work.Release();
        }

        public void Close()
        {
            lock (_out) _closing = true;
            _work.Release();
        }

        public async Task Run(CancellationToken aborted)
        {
            using (aborted.Register(_dead.Cancel))
            {
                _hub.Opened(this);
                var sending = SendLoop();
                try
                {
                    await ReceiveLoop();
                }
                catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is IOException)
                {
                    // Verbindung weg – genau das meldet der nächste Aufruf
                }
                _hub.Closed(this);
                Close();
                _dead.CancelAfter(2000);
                await sending;
            }
        }

        private async Task ReceiveLoop()
        {
            var buffer = new byte[64 * 1024];
            int at = 0;
            while (true)
            {
                var part = await _socket.ReceiveAsync(buffer.AsMemory(at), _dead.Token);
                if (part.MessageType == WebSocketMessageType.Close) return;
                at += part.Count;
                if (part.EndOfMessage)
                {
                    _hub.Received(this, buffer.AsSpan(0, at).ToArray());
                    at = 0;
                }
                else if (at == buffer.Length) return;    // so lange Nachrichten schickt kein Spiel
            }
        }

        private async Task SendLoop()
        {
            try
            {
                while (true)
                {
                    await _work.WaitAsync(_dead.Token);
                    byte[] next = null;
                    lock (_out)
                    {
                        if (_out.Count > 0)
                        {
                            next = _out.Dequeue();
                            _waiting -= next.Length;
                        }
                        else if (_closing) break;
                    }
                    if (next != null)
                        await _socket.SendAsync(next.AsMemory(), WebSocketMessageType.Binary, true, _dead.Token);
                }
                if (_socket.State == WebSocketState.Open || _socket.State == WebSocketState.CloseReceived)
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, _dead.Token);
            }
            catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is IOException || e is ObjectDisposedException)
            {
                _dead.Cancel();
            }
        }
    }
}
