using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace QFrame.Debugger
{
    public sealed class DebugLocals
    {
        public List<KeyValuePair<string, string>> Items = new List<KeyValuePair<string, string>>();
    }

    public sealed class DebugSession
    {
        private NamedPipeServerStream _server;
        private StreamReader _reader;
        private StreamWriter _writer;
        private Thread _readThread;
        private volatile bool _running;
        private volatile bool _childConnected;
        private readonly object _writeLock = new object();
        private bool _disposed;

        public event Action<int, int, int, DebugLocals> Hit;
        public event Action Disconnected;
        public event Action Ready;

        public bool ChildConnected { get { return _childConnected; } }

        public void Start(string pipeName)
        {
            _server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            _running = true;
            _readThread = new Thread(ReadLoop);
            _readThread.IsBackground = true;
            _readThread.Start();
        }

        private void ReadLoop()
        {
            try
            {
                _server.WaitForConnection();
                _childConnected = true;
                _reader = new StreamReader(_server);
                _writer = new StreamWriter(_server);
                _writer.AutoFlush = true;
                while (_running)
                {
                    string line = _reader.ReadLine();
                    if (line == null) break;
                    if (line.StartsWith("READY"))
                    {
                        if (Ready != null) Ready();
                    }
                    else if (line.StartsWith("HIT "))
                    {
                        ParseHit(line.Substring(4));
                    }
                }
            }
            catch
            {
            }
            finally
            {
                _running = false;
                if (!_disposed && Disconnected != null) Disconnected();
            }
        }

        private void ParseHit(string payload)
        {
            string[] parts = payload.Split(' ');
            if (parts.Length < 4) return;
            int fileId;
            if (!int.TryParse(parts[0], out fileId)) return;
            int line;
            if (!int.TryParse(parts[1], out line)) return;
            int depth;
            if (!int.TryParse(parts[2], out depth)) return;
            DebugLocals locals = new DebugLocals();
            if (parts.Length > 3 && parts[3].Length > 0)
            {
                string[] pairs = parts[3].Split('|');
                for (int i = 0; i < pairs.Length; i++)
                {
                    string pair = pairs[i];
                    int eq = pair.IndexOf('=');
                    if (eq < 0) continue;
                    string name = Decode(pair.Substring(0, eq));
                    string value = Decode(pair.Substring(eq + 1));
                    locals.Items.Add(new KeyValuePair<string, string>(name, value));
                }
            }
            if (Hit != null) Hit(fileId, line, depth, locals);
        }

        private static string Decode(string s)
        {
            if (s.IndexOf('%') < 0) return s;
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '%' && i + 2 < s.Length)
                {
                    string hex = s.Substring(i + 1, 2);
                    int v;
                    if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out v))
                    {
                        sb.Append((char)v);
                        i += 2;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        public void SendBreakpoints(string[] breakpoints)
        {
            Send("BREAK:" + Join(breakpoints));
        }

        public void Continue(string[] breakpoints)
        {
            Send("CONTINUE:" + Join(breakpoints));
        }

        public void StepOver(string[] breakpoints)
        {
            Send("STEPOVER:" + Join(breakpoints));
        }

        public void StepInto(string[] breakpoints)
        {
            Send("STEPINTO:" + Join(breakpoints));
        }

        public void StepOut(string[] breakpoints)
        {
            Send("STEPOUT:" + Join(breakpoints));
        }

        private static string Join(string[] arr)
        {
            if (arr == null || arr.Length == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < arr.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(arr[i]);
            }
            return sb.ToString();
        }

        private void Send(string message)
        {
            if (_writer == null) return;
            lock (_writeLock)
            {
                try
                {
                    _writer.WriteLine(message);
                    _writer.Flush();
                }
                catch
                {
                }
            }
        }

        public void Stop()
        {
            Send("STOP:");
            _running = false;
        }

        public void Dispose()
        {
            _disposed = true;
            _running = false;
            try
            {
                if (_server != null) _server.Close();
            }
            catch
            {
            }
            if (_readThread != null && _readThread != Thread.CurrentThread)
            {
                try { _readThread.Join(500); }
                catch { }
            }
        }
    }
}