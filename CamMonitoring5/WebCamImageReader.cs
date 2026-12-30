using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    class WebCamImageReader
    {
        private HttpClient client;
        public string Url { get; set; } = "";
        public string UserName { get; set; } = "";
        public string Password { get; set; } = "";
        public string VideoRelative { get; set; } = "";
        public string CgiCommand { get; set; } = "";
        public int CameraTyp { get; set; } = -1;
        public string ConnectToCamera()
        {
            return ConnectToUrl();
        }
        public string ConnectToCamera(string url, string user, string password)
        {
            Url = url;
            UserName = user;
            Password = password;
            return ConnectToUrl();
        }


        string ConnectToUrl()
        {
            string retVal = "OK";

            if (!string.IsNullOrWhiteSpace(Url))
            {
                try
                {
                    //WebRequestHandler handler = new WebRequestHandler();
                    HttpClientHandler handler = new HttpClientHandler();
                    handler.Credentials =
                        new NetworkCredential(UserName, Password);

                    client = new HttpClient(handler);
                    client.Timeout = TimeSpan.FromSeconds(5);
                    client.BaseAddress = new Uri(Url);

                    if (CameraTyp == 6)
                    {
                        string uAuth = Convert.ToBase64String(
                            Encoding.UTF8.GetBytes(UserName + ":" + Password));

                        client.DefaultRequestHeaders.Authorization =
                            new AuthenticationHeaderValue("Basic", uAuth);
                    }
                }
                catch (Exception ex)
                {
                    retVal = ex.ToString();
                }
            }
            else
            {
                retVal = "Give camera url";
            }

            return retVal;
        }



        //BitmapImage bitmapImage;
        //int nrFramesPerSecond = 0;
        //I receive a byte array containing a JPEG file. I want to use it with as little modification as possible
        byte[] imgBytes;
        public async void GetImage()
        {
            if (VideoRelative != "")
            {
                try
                {
                    HttpResponseMessage result;
                    result = await client.GetAsync(VideoRelative);
                    imgBytes = await result.Content.ReadAsByteArrayAsync();
                    if (imgBytes != null && imgBytes.Length > 0)
                    {
                        OnImageReady();
                    }
                }
                catch (Exception ex)
                {
                    string str = ex.Message;
                }
            }
            else
            {
                return;
            }
        }
        //***************************************
        //New version.
        //***************************************
        public async Task<byte[]> GetImageBytesAsync()
        {
            if (client == null || string.IsNullOrWhiteSpace(VideoRelative))
                return null;

            try
            {
                using (HttpResponseMessage result =
                    await client.GetAsync(VideoRelative))
                {
                    result.EnsureSuccessStatusCode();

                    return await result.Content.ReadAsByteArrayAsync();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "HTTP-kamera: " + ex.Message);

                throw;
            }
        }

        protected virtual void OnImageReady()
        {
            if (ImageReady != null)
            {
                ImageReady(this, new ImageReadyEventArsgs() { imgb = imgBytes });
            }
        }

        public event EventHandler<ImageReadyEventArsgs> ImageReady;

        public async Task<string> SendCommand(string command)
        {
            // command = rpan=10 part
            // /axis-cgi/com/ptz.cgi?rpan=10&camera=1
            try
            {
                HttpResponseMessage result;
                result = await client.GetAsync(command);
                //result = await _client.GetAsync(string.Format(_panningRelativeUri, commandNumber));
                result.EnsureSuccessStatusCode();
                return result.ToString();
            }
            catch
            {
                return "Not OK!";
            }
        }

        public void Close()
        {
            if (client != null)
            {
                client.Dispose();
                client = null;
            }
        }
        public class ImageReadyEventArsgs : EventArgs
        {
            public byte[] imgb { get; set; }
            //public BitmapImage Image { get; set; }
            //public int NrBytes { get; set; }
        }
    }
}
