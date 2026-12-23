using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class HttpCameraSource : ICameraSource
    {
        private WebCamImageReader reader;
        private CancellationTokenSource cts;
        private Task captureTask;

        private const int FrameIntervalMs = 333;

        public event Action<byte[], int, int> ColorFrameReady;

        public async Task StartAsync(CameraConfig config)
        {
            await StopAsync();

            reader = new WebCamImageReader
            {
                Url = BuildBaseUrl(config),
                UserName = config.User,
                Password = config.Password,
                VideoRelative = config.VideoPath,
                CameraTyp = config.CameraType
            };

            string error = reader.ConnectToCamera();

            if (error != "OK")
            {
                reader.Close();
                reader = null;
                throw new InvalidOperationException(
                    "Could not connect to the HTTP camera: " + error);
            }

            cts = new CancellationTokenSource();
            captureTask = CaptureLoopAsync(cts.Token);
        }

        private string BuildBaseUrl(CameraConfig config)
        {
            string host = config.Host.Trim();

            if (!host.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                host = "http://" + host;
            }

            UriBuilder builder = new UriBuilder(host);

            // Använd bara config.Port om den innehåller
            // en uttryckligen angiven HTTP-port.
            if (config.Port > 0 && config.Port != 554)
            {
                builder.Port = config.Port;
            }
            else
            {
                builder.Port = 80;
            }

            return builder.Uri.ToString().TrimEnd('/');
        }

        private async Task CaptureLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                Stopwatch sw = Stopwatch.StartNew();

                try
                {
                    byte[] jpeg = await reader.GetImageBytesAsync();

                    if (jpeg != null && jpeg.Length > 0 &&
                        !token.IsCancellationRequested)
                    {
                        ConvertJpegToRgb(jpeg);
                    }
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested)
                    {
                        Debug.WriteLine(
                            "HTTP-camera: " + ex.Message);
                    }
                }

                int delay = FrameIntervalMs -
                    (int)sw.ElapsedMilliseconds;

                if (delay > 0)
                {
                    try
                    {
                        await Task.Delay(delay, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }

        private void ConvertJpegToRgb(byte[] jpeg)
        {
            using (MemoryStream ms = new MemoryStream(jpeg))
            using (Bitmap source = new Bitmap(ms))
            using (Bitmap rgbBitmap = new Bitmap(
                source.Width, source.Height, PixelFormat.Format24bppRgb))
            {
                int width = source.Width;
                int height = source.Height;

                using (Graphics g = Graphics.FromImage(rgbBitmap))
                    g.DrawImage(source, 0, 0, width, height);

                Rectangle rect = new Rectangle(0, 0, width, height);

                BitmapData data = rgbBitmap.LockBits(
                    rect, ImageLockMode.ReadOnly,
                    PixelFormat.Format24bppRgb);

                try
                {
                    int stride = data.Stride;
                    int absStride = Math.Abs(stride);
                    byte[] rowData = new byte[absStride * height];

                    Marshal.Copy(data.Scan0, rowData, 0, rowData.Length);

                    byte[] rgb = new byte[width * height * 3];

                    for (int y = 0; y < height; y++)
                    {
                        int srcRow = stride >= 0
                            ? y * stride
                            : (height - 1 - y) * absStride;

                        int dstRow = y * width * 3;

                        for (int x = 0; x < width; x++)
                        {
                            int src = srcRow + x * 3;
                            int dst = dstRow + x * 3;

                            rgb[dst] = rowData[src + 2];
                            rgb[dst + 1] = rowData[src + 1];
                            rgb[dst + 2] = rowData[src];
                        }
                    }

                    ColorFrameReady?.Invoke(rgb, width, height);
                }
                finally
                {
                    rgbBitmap.UnlockBits(data);
                }
            }
        }

        public async Task StopAsync()
        {
            CancellationTokenSource oldCts = cts;
            Task oldTask = captureTask;
            WebCamImageReader oldReader = reader;

            cts = null;
            captureTask = null;
            reader = null;

            if (oldCts != null)
                oldCts.Cancel();

            if (oldTask != null)
            {
                try
                {
                    await oldTask;
                }
                catch (OperationCanceledException)
                {
                    // Normal avstängning.
                }
            }

            if (oldReader != null)
                oldReader.Close();

            if (oldCts != null)
                oldCts.Dispose();
        }
    }
}
