using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LanParty.Client
{
    /// <summary>
    /// Konsolenausgabe für den Dedicated Server unter Windows. Eine Unity-EXE hat von sich aus keine Konsole, deshalb hängt sie
    /// sich an das Fenster, aus dem sie gestartet wurde, oder öffnet ein eigenes. Strg+C und Schließen beenden den Server geordnet.
    /// Startet ein Launcher den Server mit umgeleiteter Ein- und Ausgabe, läuft alles darüber und es geht kein Fenster auf.
    /// </summary>
    internal static class ServerConsole
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private delegate bool CloseHandler(uint kind);

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(uint processId);

        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        private static extern bool SetConsoleCtrlHandler(CloseHandler handler, bool add);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool WriteConsoleW(IntPtr console, string text, uint length, out uint written, IntPtr reserved);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int which);

        [DllImport("kernel32.dll")]
        private static extern uint GetFileType(IntPtr handle);

        [DllImport("kernel32.dll")]
        private static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, uint size, IntPtr read, out uint available, IntPtr left);

        [DllImport("kernel32.dll")]
        private static extern bool ReadFile(IntPtr file, byte[] buffer, uint size, out uint read, IntPtr overlapped);

        [DllImport("kernel32.dll")]
        private static extern bool WriteFile(IntPtr file, byte[] buffer, uint size, out uint written, IntPtr overlapped);

        private const int StdInput = -10, StdOutput = -11;
        private const uint Pipe = 3;
        private const uint ParentProcess = 0xFFFFFFFF, ReadWrite = 0xC0000000, ShareReadWrite = 3, OpenExisting = 3;
        private static readonly IntPtr Invalid = new IntPtr(-1);

        private static IntPtr _out;
        private static IntPtr _pipeIn, _pipeOut;
        private static readonly byte[] Buffer = new byte[1024];
        private static readonly StringBuilder Typed = new StringBuilder();
        private static CloseHandler _handler;    // muss gehalten werden, sonst räumt ihn der Garbage Collector weg

        public static void Open(Action onClose)
        {
            try
            {
                IntPtr input = GetStdHandle(StdInput), output = GetStdHandle(StdOutput);
                if (GetFileType(input) == Pipe) _pipeIn = input;
                if (GetFileType(output) == Pipe)
                {
                    _pipeOut = output;
                    return;
                }
                if (!AttachConsole(ParentProcess)) AllocConsole();
                _out = CreateFileW("CONOUT$", ReadWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                _handler = kind =>
                {
                    onClose();
                    return false;    // danach beendet Windows den Prozess wie gewohnt
                };
                SetConsoleCtrlHandler(_handler, true);
            }
            catch (Exception)
            {
                _out = IntPtr.Zero;    // ohne Konsole steht alles weiterhin in der Player.log
            }
        }

        /// <summary>
        /// Nächster Befehl des Launchers oder null. Es wird nur gelesen, was schon da ist: Ein wartender Lese-Thread würde das
        /// Beenden von Unity blockieren. Ist der Launcher weg, kommt "stop", damit kein unsichtbarer Server übrig bleibt.
        /// </summary>
        public static string ReadCommand()
        {
            if (_pipeIn == IntPtr.Zero) return null;
            while (true)
            {
                string all = Typed.ToString();
                int end = all.IndexOf('\n');
                if (end >= 0)
                {
                    Typed.Remove(0, end + 1);
                    return all.Substring(0, end).Trim();
                }
                if (!PeekNamedPipe(_pipeIn, IntPtr.Zero, 0, IntPtr.Zero, out uint waiting, IntPtr.Zero))
                {
                    _pipeIn = IntPtr.Zero;
                    return "stop";
                }
                if (waiting == 0 || !ReadFile(_pipeIn, Buffer, Math.Min(waiting, (uint)Buffer.Length), out uint read, IntPtr.Zero))
                    return null;
                Typed.Append(Encoding.UTF8.GetString(Buffer, 0, (int)read));
            }
        }

        public static void Write(string line)
        {
            if (_pipeOut != IntPtr.Zero)
            {
                byte[] raw = Encoding.UTF8.GetBytes(line + "\n");
                WriteFile(_pipeOut, raw, (uint)raw.Length, out _, IntPtr.Zero);
                return;
            }
            if (_out == IntPtr.Zero || _out == Invalid) return;
            string text = line + "\r\n";
            WriteConsoleW(_out, text, (uint)text.Length, out _, IntPtr.Zero);
        }
#else
        public static void Open(Action onClose) { }

        public static string ReadCommand() => null;
        public static void Write(string line) => Console.WriteLine(line);
#endif

    }
}
