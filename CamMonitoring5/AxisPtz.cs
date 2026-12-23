using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class AxisPtz : IDisposable
    {
        private readonly HttpClient client;
        private const int CameraNumber = 1;

        public AxisPtz(CameraConfig config)
        {
            var handler = new HttpClientHandler
            {
                Credentials = new NetworkCredential(
                    config.User,
                    config.Password)
            };

            client = new HttpClient(handler);
            client.BaseAddress = new Uri(
                "http://" + config.Host.TrimEnd('/') + ":" + config.Port + "/");
            client.Timeout = TimeSpan.FromSeconds(5);
        }

        public Task PanRight(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?rpan=" +
                step + "&camera=" + CameraNumber);
        }

        public Task PanLeft(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?rpan=-" +
                step + "&camera=" + CameraNumber);
        }

        public Task TiltUp(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?tilt=" +
                step + "&camera=" + CameraNumber);
        }

        public Task TiltDown(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?tilt=-" +
                step + "&camera=" + CameraNumber);
        }

        public Task ZoomIn(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?rzoom=" +
                step + "&camera=" + CameraNumber);
        }

        public Task ZoomOut(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?rzoom=-" +
                step + "&camera=" + CameraNumber);
        }
        public Task Zoom(int step)
        {
            return SendCommandAsync(
                "/axis-cgi/com/ptz.cgi?rzoom=" +
                step + "&camera=1");
        }

        private async Task SendCommandAsync(string command)
        {
            using (HttpResponseMessage response =
                await client.GetAsync(command))
            {
                response.EnsureSuccessStatusCode();
            }
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }

}
