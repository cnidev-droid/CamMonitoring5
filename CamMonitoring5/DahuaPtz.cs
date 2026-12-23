using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Threading.Tasks;

    public class DahuaPtz : IDisposable
    {
        private readonly HttpClient client;

        public DahuaPtz(CameraConfig config)
        {
            var handler = new HttpClientHandler
            {
                Credentials = new NetworkCredential(
                    config.User,
                    config.Password)
            };

            client = new HttpClient(handler);
            client.BaseAddress = new Uri(
                "http://" + config.Host.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(5);
        }

        public Task PanRight(int step)
        {
            return MoveAsync("Right", step);
        }

        public Task PanLeft(int step)
        {
            return MoveAsync("Left", step);
        }

        public Task TiltUp(int step)
        {
            return MoveAsync("Up", step);
        }

        public Task TiltDown(int step)
        {
            return MoveAsync("Down", step);
        }

        private async Task MoveAsync(string direction, int step)
        {
            int duration = step < 10 ? 500 : 1000;

            string parameters =
                "channel=0&code=" + direction +
                "&arg1=0&arg2=1&arg3=0&arg4=0";

            string startCommand =
                "/cgi-bin/ptz.cgi?action=start&" + parameters;

            string stopCommand =
                "/cgi-bin/ptz.cgi?action=stop&" + parameters;

            try
            {
                using (var response = await client.GetAsync(startCommand))
                {
                    response.EnsureSuccessStatusCode();
                }

                await Task.Delay(duration);
            }
            finally
            {
                using (var response = await client.GetAsync(stopCommand))
                {
                    response.EnsureSuccessStatusCode();
                }
            }
        }

        public Task ZoomWide()
        {
            return ZoomAsync("ZoomWide");
        }

        public Task ZoomTele()
        {
            return ZoomAsync("ZoomTele");
        }

        private async Task ZoomAsync(string direction)
        {
            string parameters =
                "channel=0&code=" + direction +
                "&arg1=0&arg2=1&arg3=0&arg4=0";

            string startCommand =
                "/cgi-bin/ptz.cgi?action=start&" + parameters;

            string stopCommand =
                "/cgi-bin/ptz.cgi?action=stop&" + parameters;

            try
            {
                using (var response = await client.GetAsync(startCommand))
                {
                    response.EnsureSuccessStatusCode();
                }

                await Task.Delay(300);
            }
            finally
            {
                using (var response = await client.GetAsync(stopCommand))
                {
                    response.EnsureSuccessStatusCode();
                }
            }
        }
        public void Dispose()
        {
            client.Dispose();
        }
    }
}
