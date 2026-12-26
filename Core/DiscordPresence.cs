// Discord Rich Presence over the local IPC pipe. No external packages:
// the protocol is an 8 byte header (opcode, length) plus UTF-8 JSON.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace BRStrap.Core
{
    public sealed class DiscordPresence : IDisposable
    {
        // Public client id used by the app.
        private const string ClientId = "1522680215409660155";

        // BRstrap's own icon. Hosted by jsDelivr, which serves the repository
        // file as a regular image instead of raw text.
        private const string LogoUrl =
            "https://cdn.jsdelivr.net/gh/S7hu/BRstrap@main/assets/brstrap-badge.png";
        private const string LogoName = "BRstrap";

        private const string ServerUrl = "https://discord.gg/blrbr";
        private const string RepoUrl = "https://github.com/S7hu/BRstrap";

        private readonly object _sync = new object();
        private readonly object _pipeSync = new object();
        private readonly Thread _worker;
        private readonly long _pid;
        private readonly long _start = Now();

        private NamedPipeClientStream _pipe;
        private bool _enabled;
        private volatile bool _closed;
        private long _revision;
        private long _sentRevision = -1;
        private string _details = "Roblox rodando";
        private string _state = "0 flags";

        public DiscordPresence(bool enabled)
        {
            _enabled = enabled;

            using (Process current = Process.GetCurrentProcess())
                _pid = current.Id;

            _worker = new Thread(Loop);
            _worker.IsBackground = true;
            _worker.Name = "BRstrap discord";
        }

        public bool Enabled
        {
            get
            {
                lock (_sync) return _enabled;
            }
            set
            {
                lock (_sync)
                {
                    if (_enabled == value) return;
                    _enabled = value;
                    _revision++;
                }
            }
        }

        public void Start()
        {
            if (!_worker.IsAlive) _worker.Start();
        }

        public void SetState(string details, string state)
        {
            lock (_sync)
            {
                if (_details == details && _state == state) return;
                _details = details;
                _state = state;
                _revision++;
            }
        }

        public void Dispose()
        {
            _closed = true;
            ClosePipe();
            if (_worker.IsAlive) _worker.Join(800);
        }

        private void Loop()
        {
            while (!_closed)
            {
                bool enabled;
                long revision;
                string details;
                string state;

                lock (_sync)
                {
                    enabled = _enabled;
                    revision = _revision;
                    details = _details;
                    state = _state;
                }

                if (_closed) break;

                if (!enabled)
                {
                    ClosePipe();
                    Thread.Sleep(500);
                    continue;
                }

                if (Pipe() == null && !Connect())
                {
                    Thread.Sleep(5000);
                    continue;
                }

                if (_closed) break;

                if (revision != SentRevision())
                {
                    if (!Send(details, state, revision))
                    {
                        ClosePipe();
                        Thread.Sleep(1000);
                        continue;
                    }
                }

                Thread.Sleep(250);
            }

            ClosePipe();
        }

        private bool Connect()
        {
            for (int i = 0; i < 10 && !_closed; i++)
            {
                NamedPipeClientStream pipe = new NamedPipeClientStream(".", "discord-ipc-" + i,
                    PipeDirection.InOut);

                try
                {
                    pipe.Connect(120);
                    JObj hello = new JObj();
                    hello["v"] = 1L;
                    hello["client_id"] = ClientId;
                    WriteFrame(pipe, 0, Json.Write(hello, false));

                    if (_closed)
                    {
                        pipe.Dispose();
                        return false;
                    }

                    SetPipe(pipe);

                    // Discord replies with READY before it accepts activity.
                    Thread.Sleep(150);
                    return true;
                }
                catch (Exception)
                {
                    pipe.Dispose();
                }
            }

            return false;
        }

        private bool Send(string details, string state, long revision)
        {
            NamedPipeClientStream pipe = Pipe();
            if (pipe == null || _closed) return false;

            try
            {
                JObj activity = new JObj();
                activity["name"] = "BRstrap";
                activity["type"] = 0L;
                activity["details"] = details;
                activity["state"] = state;

                JObj timestamps = new JObj();
                timestamps["start"] = _start;
                activity["timestamps"] = timestamps;

                JObj assets = new JObj();
                assets["large_image"] = LogoUrl;
                assets["large_text"] = LogoName;
                activity["assets"] = assets;

                List<object> buttons = new List<object>();
                buttons.Add(LinkButton("BR Rankings", ServerUrl));
                buttons.Add(LinkButton("BRstrap", RepoUrl));
                activity["buttons"] = buttons;

                JObj args = new JObj();
                args["pid"] = _pid;
                args["activity"] = activity;

                JObj payload = new JObj();
                payload["cmd"] = "SET_ACTIVITY";
                payload["args"] = args;
                payload["nonce"] = Guid.NewGuid().ToString();

                WriteFrame(pipe, 1, Json.Write(payload, false));
                SetSentRevision(revision);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static JObj LinkButton(string label, string url)
        {
            JObj button = new JObj();
            button["label"] = label;
            button["url"] = url;
            return button;
        }

        private NamedPipeClientStream Pipe()
        {
            lock (_pipeSync) return _pipe;
        }

        private void SetPipe(NamedPipeClientStream pipe)
        {
            lock (_pipeSync)
            {
                _pipe = pipe;
                _sentRevision = -1;
            }
        }

        private long SentRevision()
        {
            lock (_pipeSync) return _sentRevision;
        }

        private void SetSentRevision(long revision)
        {
            lock (_pipeSync) _sentRevision = revision;
        }

        private void ClosePipe()
        {
            NamedPipeClientStream pipe;
            lock (_pipeSync)
            {
                pipe = _pipe;
                _pipe = null;
                _sentRevision = -1;
            }

            if (pipe == null) return;

            try
            {
                pipe.Dispose();
            }
            catch (Exception)
            {
            }
        }

        private static void WriteFrame(Stream stream, int opcode, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            byte[] header = new byte[8];

            header[0] = (byte)opcode;
            header[4] = (byte)body.Length;
            header[5] = (byte)(body.Length >> 8);
            header[6] = (byte)(body.Length >> 16);
            header[7] = (byte)(body.Length >> 24);

            stream.Write(header, 0, header.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static long Now()
        {
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return (long)(DateTime.UtcNow - epoch).TotalSeconds;
        }
    }
}
