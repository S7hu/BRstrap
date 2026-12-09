// Brings the chosen backdrop into the data folder. Animated GIFs are rebuilt
// frame by frame so every frame is a full picture; the player can swap them
// without showing the transparent patches used to shrink the file.
using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BRStrap.UI
{
    internal static class Backdrop
    {
        public static void Import(string source, string destination)
        {
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination),
                StringComparison.OrdinalIgnoreCase))
                return;

            if (string.Equals(Path.GetExtension(source), ".gif", StringComparison.OrdinalIgnoreCase) &&
                FlattenGif(source, destination))
                return;

            File.Copy(source, destination, true);
        }

        private static bool FlattenGif(string source, string destination)
        {
            string temp = destination + ".tmp";

            try
            {
                byte[] data = File.ReadAllBytes(source);
                GifBitmapDecoder decoder;

                using (MemoryStream stream = new MemoryStream(data))
                {
                    decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat,
                        BitmapCacheOption.OnLoad);
                }

                int count = decoder.Frames.Count;
                if (count < 2) return false;

                int width = Query(decoder.Metadata, "/logscrdesc/Width", decoder.Frames[0].PixelWidth);
                int height = Query(decoder.Metadata, "/logscrdesc/Height", decoder.Frames[0].PixelHeight);
                if (width < 1 || height < 1) return false;

                bool needsFix = false;
                for (int i = 0; i < count; i++)
                {
                    BitmapFrame probe = decoder.Frames[i];
                    int disposal = Query(probe.Metadata, "/grctlext/Disposal", 0);

                    if (disposal > 1 ||
                        Query(probe.Metadata, "/grctlext/TransparencyFlag", 0) != 0 ||
                        Query(probe.Metadata, "/imgdesc/Left", 0) != 0 ||
                        Query(probe.Metadata, "/imgdesc/Top", 0) != 0 ||
                        probe.PixelWidth != width || probe.PixelHeight != height)
                    {
                        needsFix = true;
                        break;
                    }
                }

                if (!needsFix) return false;

                byte[] canvas = new byte[width * height * 4];
                byte[] saved = null;
                int prevLeft = 0;
                int prevTop = 0;
                int prevWidth = 0;
                int prevHeight = 0;
                int prevDisposal = 0;

                GifBitmapEncoder encoder = new GifBitmapEncoder();
                int[] delays = new int[count];

                for (int i = 0; i < count; i++)
                {
                    if (i > 0)
                    {
                        if (prevDisposal == 2)
                        {
                            ClearRect(canvas, width, height, prevLeft, prevTop, prevWidth, prevHeight);
                        }
                        else if (prevDisposal == 3 && saved != null)
                        {
                            Buffer.BlockCopy(saved, 0, canvas, 0, canvas.Length);
                        }

                        saved = null;
                    }

                    BitmapFrame frame = decoder.Frames[i];
                    int left = Query(frame.Metadata, "/imgdesc/Left", 0);
                    int top = Query(frame.Metadata, "/imgdesc/Top", 0);
                    int disposal = Query(frame.Metadata, "/grctlext/Disposal", 0);

                    if (disposal == 3) saved = (byte[])canvas.Clone();

                    Composite(canvas, width, height, frame, left, top);

                    delays[i] = Delay(frame);

                    BitmapSource picture = BitmapSource.Create(width, height, 96, 96,
                        PixelFormats.Pbgra32, null, (byte[])canvas.Clone(), width * 4);
                    picture.Freeze();
                    encoder.Frames.Add(BitmapFrame.Create(picture));

                    prevLeft = left;
                    prevTop = top;
                    prevWidth = frame.PixelWidth;
                    prevHeight = frame.PixelHeight;
                    prevDisposal = disposal;
                }

                using (MemoryStream encoded = new MemoryStream())
                {
                    encoder.Save(encoded);
                    encoded.Position = 0;

                    using (FileStream file = new FileStream(temp, FileMode.Create, FileAccess.Write))
                    {
                        Patch(encoded, file, delays);
                    }
                }

                if (File.Exists(destination)) File.Replace(temp, destination, null);
                else File.Move(temp, destination);
                return true;
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch (Exception)
                {
                }

                return false;
            }
        }

        private static void Composite(byte[] canvas, int width, int height, BitmapFrame frame,
            int left, int top)
        {
            FormatConvertedBitmap source = new FormatConvertedBitmap(frame,
                PixelFormats.Pbgra32, null, 0);

            int frameWidth = source.PixelWidth;
            int frameHeight = source.PixelHeight;
            int stride = frameWidth * 4;

            byte[] pixels = new byte[stride * frameHeight];
            source.CopyPixels(pixels, stride, 0);

            for (int y = 0; y < frameHeight; y++)
            {
                int row = top + y;
                if (row < 0 || row >= height) continue;

                int line = y * stride;
                int target = row * width * 4;

                for (int x = 0; x < frameWidth; x++)
                {
                    int column = left + x;
                    if (column < 0 || column >= width) continue;

                    int from = line + x * 4;
                    int alpha = pixels[from + 3];
                    if (alpha == 0) continue;

                    int to = target + column * 4;
                    if (alpha == 255)
                    {
                        canvas[to] = pixels[from];
                        canvas[to + 1] = pixels[from + 1];
                        canvas[to + 2] = pixels[from + 2];
                        canvas[to + 3] = 255;
                        continue;
                    }

                    int keep = 255 - alpha;
                    canvas[to] = (byte)(pixels[from] + canvas[to] * keep / 255);
                    canvas[to + 1] = (byte)(pixels[from + 1] + canvas[to + 1] * keep / 255);
                    canvas[to + 2] = (byte)(pixels[from + 2] + canvas[to + 2] * keep / 255);
                    canvas[to + 3] = (byte)(alpha + canvas[to + 3] * keep / 255);
                }
            }
        }

        private static void ClearRect(byte[] canvas, int width, int height, int left, int top,
            int rectWidth, int rectHeight)
        {
            int x0 = Math.Max(0, left);
            int x1 = Math.Min(width, left + rectWidth);
            if (x1 <= x0) return;

            for (int y = 0; y < rectHeight; y++)
            {
                int row = top + y;
                if (row < 0 || row >= height) continue;
                Array.Clear(canvas, (row * width + x0) * 4, (x1 - x0) * 4);
            }
        }

        private static void Patch(Stream input, Stream output, int[] delays)
        {
            byte[] data = new byte[input.Length];
            input.Read(data, 0, data.Length);
            if (data.Length < 14) throw new InvalidDataException();

            output.Write(data, 0, 13);

            int pos = 13;
            int packed = data[10];
            if ((packed & 0x80) != 0)
            {
                int table = 3 << ((packed & 0x07) + 1);
                output.Write(data, pos, table);
                pos += table;
            }

            // Loop forever, like the app's own player.
            output.Write(new byte[]
            {
                0x21, 0xFF, 0x0B, (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C',
                (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0',
                0x03, 0x01, 0x00, 0x00, 0x00
            }, 0, 19);

            byte[] control = null;
            int frame = 0;

            while (pos < data.Length)
            {
                int marker = data[pos];

                if (marker == 0x3B)
                {
                    output.WriteByte(0x3B);
                    return;
                }

                if (marker == 0x21)
                {
                    int start = pos;
                    pos++;
                    int label = data[pos++];

                    if (label == 0xF9 && pos + 5 < data.Length && data[pos] == 4)
                    {
                        control = new byte[8];
                        control[0] = 0x21;
                        control[1] = 0xF9;
                        control[2] = 0x04;
                        control[3] = data[pos + 1];
                        control[4] = data[pos + 2];
                        control[5] = data[pos + 3];
                        control[6] = data[pos + 4];
                        control[7] = 0;
                        pos += 6;
                    }
                    else
                    {
                        pos = SkipExtension(data, start);
                        output.Write(data, start, pos - start);
                    }

                    continue;
                }

                if (marker == 0x2C)
                {
                    if (frame >= delays.Length) return;

                    byte[] write = control;
                    if (write == null)
                    {
                        write = new byte[8];
                        write[0] = 0x21;
                        write[1] = 0xF9;
                        write[2] = 0x04;
                        write[3] = 0x04;
                    }

                    write[3] = (byte)((write[3] & ~0x1C) | 0x04);

                    int delay = delays[frame];
                    if (delay < 2) delay = 10;
                    if (delay > 0xFFFF) delay = 0xFFFF;

                    write[4] = (byte)(delay & 0xFF);
                    write[5] = (byte)((delay >> 8) & 0xFF);
                    output.Write(write, 0, write.Length);

                    int start = pos;
                    if (pos + 10 > data.Length) return;

                    pos += 10;
                    int framePacked = data[start + 9];
                    if ((framePacked & 0x80) != 0)
                    {
                        int table = 3 << ((framePacked & 0x07) + 1);
                        pos += table;
                    }

                    pos++;
                    pos = SkipSubBlocks(data, pos);
                    output.Write(data, start, pos - start);

                    control = null;
                    frame++;
                    continue;
                }

                pos++;
            }
        }

        private static int SkipExtension(byte[] data, int start)
        {
            int pos = start + 2;
            return SkipSubBlocks(data, pos);
        }

        private static int SkipSubBlocks(byte[] data, int pos)
        {
            while (pos < data.Length)
            {
                int size = data[pos++];
                if (size == 0) return pos;
                pos += size;
            }

            return pos;
        }

        private static int Delay(BitmapFrame frame)
        {
            int hundredths = Query(frame.Metadata, "/grctlext/Delay", 10);
            if (hundredths < 2) return 10;
            return hundredths;
        }

        private static int Query(ImageMetadata metadata, string path, int fallback)
        {
            BitmapMetadata bitmap = metadata as BitmapMetadata;
            if (bitmap == null) return fallback;

            try
            {
                object value = bitmap.GetQuery(path);
                if (value == null) return fallback;
                return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
