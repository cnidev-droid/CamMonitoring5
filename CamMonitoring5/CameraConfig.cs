using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class CameraConfig
    {
        // Identifiering
        public string Name { get; set; }///NAME
        public string Id { get; set; }///ID
        public int CameraType { get; set; }///CAMTYPE

        // Anslutning
        public string Host { get; set; }///URL
        public int Port { get; set; }///URL
        public string User { get; set; }///USER
        public string Password { get; set; }///PASS
        public string VideoPath { get; set; }///VIDEO
        public string UsbId { get; set; }///USBID

        // Fönsterposition
        public int Left { get; set; }///LTWH
        public int Top { get; set; }///LTWH
        public int Width { get; set; }///LTWH
        public int Height { get; set; }///LTWH
        public bool WasOpen { get; set; }///LTWH

        // Bild och rörelsedetektering
        public int JpgQuality { get; set; }///JPGQ
        public bool MotionActive { get; set; }///MOTIONACTIVE
        public int Sensitivity { get; set; }///SENSITIVITY

        // Lagring
        public string SaveDirectory { get; set; }///SAVEDIR
        public int NrMsSave { get; set; }///NRMSSAVE
        public int NrRoll { get; set; }///NRROLL
        public int RtspQuality { get; set; } = 2; // 0=Full, 1=HD, 2=Low

        // Hela ursprungliga raden från init-filen.
        public string OriginalLine { get; set; }



        public static CameraConfig FromLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                throw new ArgumentException("Empty line in camera config file .cni.");

            if (line.StartsWith("//"))
                throw new ArgumentException("The line is comment.");

            string[] tokens = line.Split(
                new[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries);

            Dictionary<string, string> values =
                new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < tokens.Length - 1; i++)
            {
                if (tokens[i].StartsWith("/"))
                    values[tokens[i]] = tokens[i + 1];
            }

            string Get(string key)
            {
                return values.TryGetValue(key, out string value)
                    ? value : null;
            }

            CameraConfig config = new CameraConfig();

            config.OriginalLine = line;
            for (int i = 0; i < tokens.Length - 4; i++)
            {
                if (tokens[i] == "/LTWH")
                {
                    config.Left = int.Parse(tokens[i + 1]);
                    config.Top = int.Parse(tokens[i + 2]);
                    config.Width = int.Parse(tokens[i + 3]);
                    config.Height = int.Parse(tokens[i + 4]);
                    break;
                }
            }
            ///USBID kan innehålla space, måste följas av /Bokstav
            Match m = Regex.Match(line,
                @"(?:^|\s)/USBID\s+(.*?)(?=\s+/[A-Z]|\s*$)",
                RegexOptions.IgnoreCase);

            if (m.Success)
                config.UsbId = m.Groups[1].Value.Trim();

            config.Name = Get("/NAME");
            config.Id = Get("/ID");
            config.User = Get("/USER");
            config.Password = Get("/PASS");
            config.VideoPath = Get("/VIDEO") ?? "/stream2";
            if (int.TryParse(Get("/RTSPQUALITY"), out int quality))
            {
                if (quality >= 0 && quality <= 2)
                    config.RtspQuality = quality;
            }
            config.SaveDirectory = Get("/SAVEDIR");
            config.WasOpen = bool.Parse(Get("/WASOPEN"));
            if (int.TryParse(Get("/JPGQ"), out int jpegQ))
                config.JpgQuality = jpegQ;
            config.MotionActive = bool.Parse(Get("/MOTIONACTIVE"));
            if (int.TryParse(Get("/NRMSSAVE"), out int nrms))
                config.NrMsSave = nrms;
            if (int.TryParse(Get("/NRROLL"), out int nrroll))
                config.NrRoll = nrroll;
            if (int.TryParse(Get("/SENSITIVITY"), out int sens))
                config.Sensitivity = sens;

            if (int.TryParse(Get("/CAMTYPE"), out int cameraType))
                config.CameraType = cameraType;

            string url = Get("/URL");

            if (!string.IsNullOrWhiteSpace(url))
            {
                // Acceptera både host och host:port.
                if (!url.Contains("://"))
                    url = "rtsp://" + url;

                Uri uri = new Uri(url);

                config.Host = uri.Host;
                config.Port = uri.IsDefaultPort ? 554 : uri.Port;
            }

            if (string.IsNullOrWhiteSpace(config.Name))
                throw new FormatException("Camera is missing a /NAME.");

            if (string.IsNullOrWhiteSpace(config.Host))
                throw new FormatException("Camera is missing valid /URL.");

            return config;
        }
        public string ToLine(CameraConfig conf)
        {
            string line = "";

            line = "/LTWH " + (int)Left + " " + (int)Top + " " + (int)Width + " " + (int)Height +
                    " /NAME " + conf.Name +
                    " /ID " + conf.Id +
                    " /USBID " + conf.UsbId +
                    " /USER " + conf.User +
                    " /PASS " + conf.Password +
                    " /URL " + conf.Host + ":" + conf.Port +
                    " /VIDEO " + conf.VideoPath +
                    " /RTSPQUALITY " + conf.RtspQuality.ToString() +
                    " /CAMTYPE " + conf.CameraType +
                    " /WASOPEN " + conf.WasOpen.ToString() +
                    " /JPGQ " + conf.JpgQuality.ToString() +
                    " /MOTIONACTIVE " + conf.MotionActive.ToString() +
                    " /SENSITIVITY " + conf.Sensitivity.ToString() +
                    " /SAVEDIR " + conf.SaveDirectory +
                    " /NRMSSAVE " + conf.NrMsSave.ToString() +
                    " /NRROLL " + conf.NrRoll.ToString();
            return line;
        }
    }
}
