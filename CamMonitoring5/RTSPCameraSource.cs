using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class RTSPCameraSource : ICameraSource
    {
        private RTSPFFmpeg rtsp;

        public event Action<byte[], int, int> ColorFrameReady;

        public async Task StartAsync(CameraConfig config)
        {
            rtsp = new RTSPFFmpeg();

            rtsp.ColorFrameReady += Rtsp_ColorFrameReady;
            rtsp.loadFFmpeg();

            try
            {
                await rtsp.Start(
                    config.Host,
                    config.User,
                    config.Password,
                    config.VideoPath);
            }
            catch
            {
                rtsp.ColorFrameReady -= Rtsp_ColorFrameReady;
                await rtsp.Stop();
                rtsp = null;
                throw;
            }
        }

        private void Rtsp_ColorFrameReady(
            byte[] rgb, int width, int height)
        {
            ColorFrameReady?.Invoke(rgb, width, height);
        }

        public async Task StopAsync()
        {
            if (rtsp == null)
                return;

            rtsp.ColorFrameReady -= Rtsp_ColorFrameReady;

            await rtsp.Stop();
            rtsp = null;
        }
    }
}
