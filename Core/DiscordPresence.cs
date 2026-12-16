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
        // Public client id used by the app. The activity name is sent in the
        // payload, so the card reads INJETOR BR DE FLAGS instead of the app name.
        private const string ClientId = "1522680215409660155";

        // Real icons of the three BR Rankings communities, served by Discord's
        // own CDN. They do not depend on an external image host and are the
        // same pictures shown on the support page.
        private static readonly string[] LogoUrls = new string[]
        {
            "https://cdn.discordapp.com/icons/1576664934438277380/" +
                "3d76670e60247b11e397f80a3a53c656.png?size=512",
            "https://cdn.discordapp.com/icons/1454985051539378327/" +
                "dbc8213f26b75447e60a409cdf7ada0f.png?size=512",
            "https://cdn.discordapp.com/icons/1472183134916186326/" +
                "c4acab02d04290b1552d4c83d55ad71a.png?size=512"
        };

        private static readonly string[] LogoNames = new string[]
        {
            "BR Rankings | BLR",
            "DR Rankings | BLR",
            "SR Rankings | BLR"
        };

        // Small badge over the server icon. Hosted by jsDelivr, which serves
        // the repository file as a regular image instead of raw text.
        private const string BadgeUrl =
            "https://cdn.jsdelivr.net/gh/S7hu/BRstrap@main/assets/brstrap-badge.png";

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
        private int _logoIndex;
        private long _logoAt = Now();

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
                int logoIndex;

                lock (_sync)
                {
                    enabled = _enabled;
                    revision = _revision;
                    details = _details;
                    state = _state;
                    logoIndex = _logoIndex;
                }

                if (_closed) break;

                // Rotate the three community icons every ten seconds. It is
                // the only "animation" Rich Presence supports without an
                // uploaded animated asset, and it keeps all three servers
                // visible on the profile card.
                if (enabled && Now() - _logoAt >= 10)
                {
                    lock (_sync)
                    {
                        _logoIndex = (_logoIndex + 1) % LogoUrls.Length;
                        _revision++;
                        logoIndex = _logoIndex;
                        revision = _revision;
                        _logoAt = Now();
                    }
                }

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
                    if (!Send(details, state, revision, logoIndex))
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

        private bool Send(string details, string state, long revision, int logoIndex)
        {
            NamedPipeClientStream pipe = Pipe();
            if (pipe == null || _closed) return false;

            try
            {
                if (logoIndex < 0) logoIndex = 0;
                int slot = logoIndex % LogoUrls.Length;

                JObj activity = new JObj();
                activity["name"] = "INJETOR BR DE FLAGS";
                activity["type"] = 0L;
                activity["details"] = details;
                activity["state"] = state;

                JObj timestamps = new JObj();
                timestamps["start"] = _start;
                activity["timestamps"] = timestamps;

                JObj assets = new JObj();
                assets["large_image"] = LogoUrls[slot];
                assets["large_text"] = LogoNames[slot];
                assets["small_image"] = BadgeUrl;
                assets["small_text"] = "BRstrap · S7HU";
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
