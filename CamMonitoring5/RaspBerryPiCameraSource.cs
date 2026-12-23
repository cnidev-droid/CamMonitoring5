using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class RaspberryPiCameraSource : ICameraSource
    {
        private RaspberryPi raspberryPi;

        public event Action<byte[], int, int> ColorFrameReady;

        private const int MaxFps = 3;
        private long lastFrameTime;

        public async Task StartAsync(CameraConfig config)
        {
            await StopAsync();

            raspberryPi = new RaspberryPi();
            raspberryPi.ImageReady += RaspberryPi_ImageReady;

            try
            {
                await raspberryPi.StartStreamAsync(
                    config.Host, config.Port);
            }
            catch
            {
                raspberryPi.ImageReady -= RaspberryPi_ImageReady;
                raspberryPi = null;
                throw;
            }
        }

        private void RaspberryPi_ImageReady(
            object sender, RaspberryPi.ImageReadyEventArsgs e)
        {
            if (e.imgb == null || e.imgb.Length == 0)
                return;

            long now = Environment.TickCount;
            long minInterval = 1000 / MaxFps;

            if (unchecked(now - lastFrameTime) < minInterval)
                return;

            lastFrameTime = now;
            try
            {
                using (MemoryStream ms = new MemoryStream(e.imgb))
                using (Bitmap source = new Bitmap(ms))
                using (Bitmap rgbBitmap = new Bitmap(
                    source.Width, source.Height, PixelFormat.Format24bppRgb))
                {
                    int width = source.Width;
                    int height = source.Height;

                    using (Graphics g = Graphics.FromImage(rgbBitmap))
                    {
                        g.DrawImage(source, 0, 0, width, height);
                    }

                    Rectangle rect = new Rectangle(0, 0, width, height);

                    BitmapData data = rgbBitmap.LockBits(
                        rect,
                        ImageLockMode.ReadOnly,
                        PixelFormat.Format24bppRgb);

                    byte[] rgb = new byte[width * height * 3];

                    try
                    {
                        // Also handle any potential negative stride.
                        int stride = data.Stride;
                        int absStride = Math.Abs(stride);
                        byte[] rowData = new byte[absStride * height];

                        Marshal.Copy(data.Scan0, rowData, 0, rowData.Length);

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

                                // Bitmap Format24bppRgb stors B, G, R.
                                rgb[dst] = rowData[src + 2];
                                rgb[dst + 1] = rowData[src + 1];
                                rgb[dst + 2] = rowData[src];
                            }
                        }
                    }
                    finally
                    {
                        rgbBitmap.UnlockBits(data);
                    }

                    ColorFrameReady?.Invoke(rgb, width, height);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Raspberry Pi bildkonvertering: " + ex.Message);
            }
        }

        public async Task StopAsync()
        {
            RaspberryPi old = raspberryPi;
            raspberryPi = null;

            if (old == null)
                return;

            old.ImageReady -= RaspberryPi_ImageReady;
            await old.StopStreamAsync();
        }
    }
}