// Plays animated GIFs in an Image or ImageBrush. Static files go straight to
// BitmapImage; GIFs are decoded frame by frame and swapped by a timer.
using System;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BRStrap.UI
{
    internal sealed class GifPlayer
    {
        private readonly Action<BitmapSource> _show;
        private readonly DispatcherTimer _timer;
        private BitmapFrame[] _frames;
        private int _index;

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
                    for (int i = 0; i < _frames.Length; i++)
                    {
                        _frames[i] = decoder.Frames[i];
                        _frames[i].Freeze();
                    }
                }

                _index = 0;
                Show(_frames[0]);
                _timer.Interval = FrameDelay(_frames[0]);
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
            _index = 0;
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

            _index = (_index + 1) % _frames.Length;
            Show(_frames[_index]);
            _timer.Interval = FrameDelay(_frames[_index]);
        }

        private static TimeSpan FrameDelay(BitmapFrame frame)
        {
            try
            {
                BitmapMetadata meta = frame.Metadata as BitmapMetadata;
                if (meta != null)
                {
                    object value = meta.GetQuery("/grctlext/Delay");
                    if (value != null)
                    {
                        int hundredths = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                        int ms = hundredths * 10;
                        if (ms >= 20 && ms <= 2000) return TimeSpan.FromMilliseconds(ms);
                    }
                }
            }
            catch (Exception)
            {
            }

            return TimeSpan.FromMilliseconds(100);
        }
    }
}
