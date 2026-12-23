using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Windows;
using System.Xml.Linq;
using ClassLibraryCni;

namespace CamMonitoring5
{
    class TapoOnvifPtz
    {
        private string cameraIp;
        private string onvifUser;
        private string onvifPassword;
        CameraConfig cameraConfig;
        private string deviceUrl;
        private string mediaUrl;
        private string ptzUrl;
        private string profileToken;

        private Log myLog;
        string logDir = "LogHome";
        string mpLog = "Cam.log";

        public async Task Connect(CameraConfig config)
        {

            cameraConfig = config;

            mpLog = logDir + "\\" + cameraConfig.Id + ".log";
            if (File.Exists(mpLog))
            {
                File.Delete(mpLog);
            }
            myLog = new Log(mpLog);

            try
            {
                cameraIp = cameraConfig.Host;
                onvifUser = cameraConfig.User;
                onvifPassword = cameraConfig.Password;

                deviceUrl = "http://" + cameraIp + ":2020/onvif/device_service";

                //MessageBox.Show("Connecting to ONVIF...");

                // 1. Retrieve capabilities
                XDocument capabilities = await SoapRequest(
                    deviceUrl,
                    @"<tds:GetCapabilities>
                <tds:Category>All</tds:Category>
              </tds:GetCapabilities>");

                // Look for Media XAddr
                XElement mediaElement = capabilities
                    .Descendants()
                    .FirstOrDefault(x => x.Name.LocalName == "Media");

                if (mediaElement != null)
                {
                    mediaUrl = mediaElement
                        .Elements()
                        .FirstOrDefault(x => x.Name.LocalName == "XAddr")
                        ?.Value;
                }

                // Look for PTZ XAddr
                XElement ptzElement = capabilities
                    .Descendants()
                    .FirstOrDefault(x => x.Name.LocalName == "PTZ");

                if (ptzElement != null)
                {
                    ptzUrl = ptzElement
                        .Elements()
                        .FirstOrDefault(x => x.Name.LocalName == "XAddr")
                        ?.Value;
                }

                // Tapo may sometimes be unable to send a separate PTZ address
                if (string.IsNullOrEmpty(ptzUrl))
                    ptzUrl = deviceUrl;

                if (string.IsNullOrEmpty(mediaUrl))
                    throw new Exception("Hittade ingen Media XAddr.");

                // 2. Retrieve profiles
                XDocument profiles = await SoapRequest(
                    mediaUrl,
                    @"<trt:GetProfiles/>");

                // Look for a profile that has PTZConfiguration
                XElement profile = profiles
                    .Descendants()
                    .Where(x => x.Name.LocalName == "Profiles")
                    .FirstOrDefault(x =>
                        x.Descendants().Any(y =>
                            y.Name.LocalName == "PTZConfiguration"));

                if (profile == null)
                {
                    // For troubleshooting: show all profiles
                    var allProfiles = profiles
                        .Descendants()
                        .Where(x => x.Name.LocalName == "Profiles")
                        .ToList();

                    string info = "Found profiles:\r\n";

                    foreach (XElement p in allProfiles)
                    {
                        info += "Token: " +
                                (string)p.Attribute("token") +
                                "\r\n";

                        info += p.ToString() + "\r\n";
                    }

                    throw new Exception(
                        "Found no profile with PTZConfiguration.\r\n\r\n" +
                        info);
                }

                profileToken = (string)profile.Attribute("token");

                if (string.IsNullOrEmpty(profileToken))
                    throw new Exception("The profile is missing a token.");

                /*
                MessageBox.Show(
                    "ONVIF conected!\r\n\r\n" +
                    "Media: " + mediaUrl + "\r\n" +
                    "PTZ: " + ptzUrl + "\r\n" +
                    "Profile token: " + profileToken);
                */
            }
            catch (Exception ex)
            {
                throw;
                /*
                MessageBox.Show(
                    "ONVIF-error:\r\n\r\n" + ex.Message);
                */
            }


        }

        // ------------------------------------------------------------
        // SOAP REQUEST
        // ------------------------------------------------------------

        private async Task<XDocument> SoapRequest(
            string url,
            string body)
        {
            return await Task.Run(() =>
            {
                byte[] nonceBytes = new byte[16];

                using (var rng = RandomNumberGenerator.Create())
                {
                    rng.GetBytes(nonceBytes);
                }

                string nonceBase64 =
                    Convert.ToBase64String(nonceBytes);

                string created =
                    DateTime.UtcNow.ToString(
                        "yyyy-MM-ddTHH:mm:ss.fffZ");

                // WS-Security PasswordDigest
                byte[] createdBytes =
                    Encoding.UTF8.GetBytes(created);

                byte[] passwordBytes =
                    Encoding.UTF8.GetBytes(onvifPassword);

                byte[] digestInput =
                    new byte[
                        nonceBytes.Length +
                        createdBytes.Length +
                        passwordBytes.Length];

                Buffer.BlockCopy(
                    nonceBytes, 0,
                    digestInput, 0,
                    nonceBytes.Length);

                Buffer.BlockCopy(
                    createdBytes, 0,
                    digestInput,
                    nonceBytes.Length,
                    createdBytes.Length);

                Buffer.BlockCopy(
                    passwordBytes, 0,
                    digestInput,
                    nonceBytes.Length +
                    createdBytes.Length,
                    passwordBytes.Length);

                byte[] digest;

                using (SHA1 sha1 = SHA1.Create())
                {
                    digest = sha1.ComputeHash(digestInput);
                }

                string passwordDigest =
                    Convert.ToBase64String(digest);

                string envelope =
                    @"<?xml version=""1.0"" encoding=""utf-8""?>
<s:Envelope
    xmlns:s=""http://www.w3.org/2003/05/soap-envelope""
    xmlns:tds=""http://www.onvif.org/ver10/device/wsdl""
    xmlns:trt=""http://www.onvif.org/ver10/media/wsdl""
    xmlns:tptz=""http://www.onvif.org/ver20/ptz/wsdl""
    xmlns:tt=""http://www.onvif.org/ver10/schema""
    xmlns:wsse=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd""
    xmlns:wsu=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd"">

    <s:Header>

        <wsse:Security s:mustUnderstand=""true"">

            <wsse:UsernameToken>

                <wsse:Username>" +
                        XmlEscape(onvifUser) +
                        @"</wsse:Username>

                <wsse:Password
                    Type=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest"">" +
                        passwordDigest +
                        @"</wsse:Password>

                <wsse:Nonce
                    EncodingType=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary"">" +
                        nonceBase64 +
                        @"</wsse:Nonce>

                <wsu:Created>" +
                        created +
                        @"</wsu:Created>

            </wsse:UsernameToken>

        </wsse:Security>

    </s:Header>

    <s:Body>" +
                body +
            @"</s:Body>

</s:Envelope>";

                byte[] data =
                    Encoding.UTF8.GetBytes(envelope);

                try
                {
                    HttpWebRequest request =
                        (HttpWebRequest)WebRequest.Create(url);

                    request.Method = "POST";
                    request.ContentType =
                        "application/soap+xml; charset=utf-8";
                    request.Accept =
                        "application/soap+xml, text/xml";

                    request.ContentLength = data.Length;
                    request.Timeout = 10000;
                    request.ReadWriteTimeout = 10000;

                    using (Stream stream = request.GetRequestStream())
                    {
                        stream.Write(data, 0, data.Length);
                    }

                    using (HttpWebResponse response =
                        (HttpWebResponse)request.GetResponse())
                    {
                        using (StreamReader reader =
                            new StreamReader(response.GetResponseStream()))
                        {
                            string xml = reader.ReadToEnd();
                            return XDocument.Parse(xml);
                        }
                    }
                }
                catch (WebException ex)
                {
                    string errorText = "";

                    if (ex.Response != null)
                    {
                        using (Stream responseStream =
                            ex.Response.GetResponseStream())
                        {
                            if (responseStream != null)
                            {
                                using (StreamReader reader =
                                    new StreamReader(responseStream))
                                {
                                    errorText = reader.ReadToEnd();
                                }
                            }
                        }
                    }

                    throw new Exception(
                        "HTTP/ONVIF error: " +
                        ex.Message +
                        (string.IsNullOrEmpty(errorText)
                            ? ""
                            : "\r\n\r\n" + errorText),
                        ex);
                }
            });
        }
        // ------------------------------------------------------------
        // XML ESCAPE
        // ------------------------------------------------------------

        private string XmlEscape(string value)
        {
            return System.Security.SecurityElement
                .Escape(value) ?? "";
        }

        // ------------------------------------------------------------
        // PTZ MOVE
        // ------------------------------------------------------------

        public async Task Move(double x, double y)
        {
            if (string.IsNullOrEmpty(profileToken))
                return;

            try
            {
                int moveTime = 300;

                string request =
                    @"<tptz:ContinuousMove>
                <tptz:ProfileToken>" +
                            XmlEscape(profileToken) +
                            @"</tptz:ProfileToken>
                <tptz:Velocity>
                    <tt:PanTilt x=""" +
                            x.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                            @""" y=""" +
                            y.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                            @""" />
                </tptz:Velocity>
                <tptz:Timeout>PT1S</tptz:Timeout>
              </tptz:ContinuousMove>";

                await SoapRequest(ptzUrl, request);

                await Task.Delay(moveTime);

                await Stop();
            }
            catch (Exception ex)
            {
                // Log PTZ communication errors without interrupting the application.
                LogPtzError(ex);
            }
        }

        // ------------------------------------------------------------
        // STOP
        // ------------------------------------------------------------

        private async Task Stop()
        {
            if (string.IsNullOrEmpty(profileToken))
                return;

            try
            {
                string request =
                    @"<tptz:Stop>
                <tptz:ProfileToken>" +
                            XmlEscape(profileToken) +
                            @"</tptz:ProfileToken>
                <tptz:PanTilt>true</tptz:PanTilt>
                <tptz:Zoom>false</tptz:Zoom>
              </tptz:Stop>";

                await SoapRequest(ptzUrl, request);
            }
            catch (Exception ex)
            {
                LogPtzError(ex);
            }
        }

        private void LogPtzError(Exception ex)
        {
            if (myLog != null)
                myLog.add("PTZ error: " + ex.Message, 0);
        }
    }
}
