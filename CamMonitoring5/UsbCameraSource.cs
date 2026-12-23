using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace CamMonitoring5
{
    public class UsbCameraSource : ICameraSource
    {
        private UsbCamera usbCamera;
        private DispatcherTimer frameTimer = new DispatcherTimer();
        private int gettingFrame;
        private bool running;

        public event Action<byte[], int, int> ColorFrameReady;

        public Task StartAsync(CameraConfig config)
        {
            // Retrieve approximately two images per second.
            frameTimer.Tick += new EventHandler(GetFrame);
            frameTimer.Interval = TimeSpan.FromMilliseconds(300);

            usbCamera = new UsbCamera();

            // USBID contains the camera's FriendlyName.
            if (usbCamera.Start(config.UsbId))
            {
                System.Threading.Thread.Sleep(1000);
                usbCamera.TestMediaType();
                frameTimer.Start();
            }

            running = true;


            return Task.CompletedTask;
        }

        private void GetFrame(object sender, EventArgs e)
        {
            // Prevent two image downloads from running simultaneously.
            if (Interlocked.Exchange(ref gettingFrame, 1) != 0)
                return;

            try
            {
                if (!running || usbCamera == null)
                    return;

                using (Bitmap bitmap = usbCamera.GetCurrentBitmap())
                {
                    if (bitmap == null)
                        return;

                    byte[] rgb = ConvertToRgb24(bitmap);

                    ColorFrameReady?.Invoke(
                        rgb,
                        bitmap.Width,
                        bitmap.Height);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("USB frame: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref gettingFrame, 0);
            }
        }

        private byte[] ConvertToRgb24(Bitmap bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            int rowBytes = width * 3;

            byte[] rgb = new byte[rowBytes * height];
            byte[] row = new byte[Math.Abs(
                ((width * 3 + 3) / 4) * 4)];

            Rectangle rect = new Rectangle(0, 0, width, height);

            BitmapData data = bitmap.LockBits(
                rect,
                ImageLockMode.ReadOnly,
                PixelFormat.Format24bppRgb);

            try
            {
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(
                        IntPtr.Add(data.Scan0, y * data.Stride),
                        row,
                        0,
                        rowBytes);

                    int dst = y * rowBytes;

                    for (int x = 0; x < rowBytes; x += 3)
                    {
                        // The bitmap is BGR; our receiver uses RGB.
                        rgb[dst + x] = row[x + 2];
                        rgb[dst + x + 1] = row[x + 1];
                        rgb[dst + x + 2] = row[x];
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            return rgb;
        }

        public Task StopAsync()
        {
            running = false;

            if (frameTimer.IsEnabled)
            {
                frameTimer.Stop();
                frameTimer = null;
            }

            // Wait until any image retrieval is complete.
            var spin = new SpinWait();
            while (Volatile.Read(ref gettingFrame) != 0)
                spin.SpinOnce();

            if (usbCamera != null)
            {
                usbCamera.Stop();
                usbCamera = null;
            }

            return Task.CompletedTask;
        }
    }
}
