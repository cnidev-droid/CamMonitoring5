using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class DlinkPtz : IDisposable
    {
        private readonly HttpClient client;
        public DlinkPtz(CameraConfig config)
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
        public Task PanLeft(int step)
        {
            return SendCommandAsync(
                "/cgi/ptdc.cgi?command=set_relative_pos&posX=-" +
                step + "&posY=0");
        }
        public Task PanRight(int step)
        {
            return SendCommandAsync(
                "/cgi/ptdc.cgi?command=set_relative_pos&posX=" +
                step + "&posY=0");
        }
        public Task TiltUp(int step)//+
        {
            return SendCommandAsync(
                "/cgi/ptdc.cgi?command=set_relative_pos&posX=0&posY=" +
                step);
        }

        public Task TiltDown(int step)//-
        {
            return SendCommandAsync(
                "/cgi/ptdc.cgi?command=set_relative_pos&posX=0&posY=-" +
                step);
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
