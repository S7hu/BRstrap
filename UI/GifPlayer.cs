// Plays animated GIFs in an Image or ImageBrush. Static files go straight to
// BitmapImage; GIF frames are composited over the previous frame (GIF frames
// often only update a small region) and swapped by a timer.
using System;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BRStrap.UI
{
    internal sealed class GifPlayer
    {
        private readonly Action<BitmapSource> _show;
        private readonly DispatcherTimer _timer;
        private BitmapFrame[] _frames;
        private TimeSpan[] _delays;
        private byte[] _canvas;
        private byte[] _saved;
        private bool _savedValid;
        private int _index = -1;
        private int _width;
        private int _height;
        private int _prevLeft;
        private int _prevTop;
        private int _prevWidth;
        private int _prevHeight;
        private int _prevDisposal;

        public GifPlayer(Action<BitmapSource> show)
        {
            _show = show;
            _timer = new DispatcherTimer();
            _timer.Tick += NextFrame;
        }

        public void Play(string path)
        {
            Stop();

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Show(null);
                return;
            }

            if (!path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
            {
                Show(Palette.LoadImage(path));
                return;
            }

            try
            {
                byte[] data = File.ReadAllBytes(path);
                using (MemoryStream stream = new MemoryStream(data))
                {
                    GifBitmapDecoder decoder = new GifBitmapDecoder(stream,
                        BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

                    if (decoder.Frames.Count <= 1)
                    {
                        BitmapFrame only = decoder.Frames[0];
                        only.Freeze();
                        Show(only);
                        return;
                    }

                    _frames = new BitmapFrame[decoder.Frames.Count];
                    _delays = new TimeSpan[decoder.Frames.Count];
                    for (int i = 0; i < _frames.Length; i++)
                    {
                        _frames[i] = decoder.Frames[i];
                        _frames[i].Freeze();
                        _delays[i] = FrameDelay(_frames[i]);
                    }
                }

                _width = _frames[0].PixelWidth;
                _height = _frames[0].PixelHeight;
                _canvas = new byte[_width * _height * 4];

                Draw(0);
                _timer.Interval = _delays[0];
                _timer.Start();
            }
            catch (Exception)
            {
                Show(Palette.LoadImage(path));
            }
        }

        public void Stop()
        {
            _timer.Stop();
            _frames = null;
            _delays = null;
            _canvas = null;
            _saved = null;
            _savedValid = false;
            _index = -1;
            _prevDisposal = 0;
        }

        public void Clear()
        {
            Stop();
            Show(null);
        }

        private void Show(BitmapSource frame)
        {
            if (_show != null) _show(frame);
        }

        private void NextFrame(object sender, EventArgs e)
        {
            if (_frames == null || _frames.Length == 0)
            {
                Stop();
                return;
            }

            int next = (_index + 1) % _frames.Length;
            Draw(next);
            _timer.Interval = _delays[next];
        }

        private void Draw(int i)
        {
            if (_index >= 0) ApplyDisposal();

            BitmapFrame frame = _frames[i];

            int left, top, width, height;
            ReadRect(frame, out left, out top, out width, out height);

            int disposal = ReadDisposal(frame);
            if (disposal == 3)
            {
                _saved = (byte[])_canvas.Clone();
                _savedValid = true;
            }

            Composite(frame, left, top);

            _prevLeft = left;
            _prevTop = top;
            _prevWidth = width;
            _prevHeight = height;
            _prevDisposal = disposal;
            _index = i;

            Show(Snapshot());
        }

        private void ApplyDisposal()
        {
            if (_prevDisposal == 2)
            {
                ClearRect(_prevLeft, _prevTop, _prevWidth, _prevHeight);
            }
            else if (_prevDisposal == 3 && _savedValid)
            {
                Buffer.BlockCopy(_saved, 0, _canvas, 0, _canvas.Length);
                _savedValid = false;
            }
        }

        private void ClearRect(int left, int top, int width, int height)
        {
            for (int y = 0; y < height; y++)
            {
                int row = top + y;
                if (row < 0 || row >= _height) continue;

                int x0 = Math.Max(0, left);
                int x1 = Math.Min(_width, left + width);
                if (x1 <= x0) continue;

                Array.Clear(_canvas, (row * _width + x0) * 4, (x1 - x0) * 4);
            }
        }

        private void Composite(BitmapFrame frame, int left, int top)
        {
            FormatConvertedBitmap source = new FormatConvertedBitmap(frame,
                PixelFormats.Pbgra32, null, 0);

            int fw = source.PixelWidth;
            int fh = source.PixelHeight;
            int stride = fw * 4;

            byte[] pixels = new byte[stride * fh];
            source.CopyPixels(pixels, stride, 0);

            for (int y = 0; y < fh; y++)
            {
                int row = top + y;
                if (row < 0 || row >= _height) continue;

                for (int x = 0; x < fw; x++)
                {
                    int col = left + x;
                    if (col < 0 || col >= _width) continue;

                    int src = y * stride + x * 4;
                    int alpha = pixels[src + 3];
                    if (alpha == 0) continue;

                    int dst = (row * _width + col) * 4;
                    if (alpha == 255)
                    {
                        _canvas[dst] = pixels[src];
                        _canvas[dst + 1] = pixels[src + 1];
                        _canvas[dst + 2] = pixels[src + 2];
                        _canvas[dst + 3] = 255;
                        continue;
                    }

                    // Both sides are premultiplied, so source-over is just
                    // src + dst * (1 - alpha).
                    int keep = 255 - alpha;
                    _canvas[dst] = (byte)(pixels[src] + _canvas[dst] * keep / 255);
                    _canvas[dst + 1] = (byte)(pixels[src + 1] + _canvas[dst + 1] * keep / 255);
                    _canvas[dst + 2] = (byte)(pixels[src + 2] + _canvas[dst + 2] * keep / 255);
                    _canvas[dst + 3] = (byte)(alpha + _canvas[dst + 3] * keep / 255);
                }
            }
        }

        private BitmapSource Snapshot()
        {
            BitmapSource image = BitmapSource.Create(_width, _height, 96, 96,
                PixelFormats.Pbgra32, null, _canvas, _width * 4);
            image.Freeze();
            return image;
        }

        private static void ReadRect(BitmapFrame frame, out int left, out int top,
            out int width, out int height)
        {
            left = 0;
            top = 0;
            width = frame.PixelWidth;
            height = frame.PixelHeight;

            BitmapMetadata meta = frame.Metadata as BitmapMetadata;
            if (meta == null) return;

            left = Query(meta, "/imgdesc/Left", left);
            top = Query(meta, "/imgdesc/Top", top);
            width = Query(meta, "/imgdesc/Width", width);
            height = Query(meta, "/imgdesc/Height", height);
        }

        private static int ReadDisposal(BitmapFrame frame)
        {
            BitmapMetadata meta = frame.Metadata as BitmapMetadata;
            if (meta == null) return 0;
            return Query(meta, "/grctlext/Disposal", 0);
        }

        private static int Query(BitmapMetadata meta, string path, int fallback)
        {
            try
            {
                object value = meta.GetQuery(path);
                if (value == null) return fallback;
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static TimeSpan FrameDelay(BitmapFrame frame)
        {
            int hundredths = 0;

            BitmapMetadata meta = frame.Metadata as BitmapMetadata;
            if (meta != null)
            {
                try
                {
                    object value = meta.GetQuery("/grctlext/Delay");
                    if (value != null) hundredths = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                }
            }

            // Browsers treat a zero or near-zero delay as 10 fps.
            if (hundredths < 2) return TimeSpan.FromMilliseconds(100);
            return TimeSpan.FromMilliseconds(Math.Min(hundredths * 10, 2000));
        }
    }
}
