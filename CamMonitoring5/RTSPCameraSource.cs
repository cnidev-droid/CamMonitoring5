
using RtspClientSharp;
using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public class RTSPCameraSource : ICameraSource
    {
        private IntPtr h264Decoder = IntPtr.Zero;
        private int targetWidth = 640;
        private int targetHeight = 360;
        private CancellationTokenSource cancellationTokenSource;
        private Task receiveTask;

        private RtspClient rtspClient;

        private byte[] decodedBuffer = new byte[16 * 1024 * 1024];

        public event Action<byte[], int, int> ColorFrameReady;

        public async Task StartAsync(CameraConfig config)
        {
            string dllPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "openh264.dll");

            h264Decoder = OpenH264Native.OpenDecoder(dllPath);

            if (h264Decoder == IntPtr.Zero)
                throw new Exception("OpenH264 decoder initialization failed.");

            string rtspAddress =
                "rtsp://" + config.Host + config.VideoPath;

            switch (config.RtspQuality)
            {
                case 0:
                    targetWidth = 2560;
                    targetHeight = 1440;
                    break;

                case 1:
                    targetWidth = 1280;
                    targetHeight = 720;
                    break;

                default:
                    targetWidth = 640;
                    targetHeight = 360;
                    break;
            }

            var connectionParameters = new ConnectionParameters(
                new Uri(rtspAddress),
                new NetworkCredential(config.User, config.Password));

            connectionParameters.RtpTransport = RtpTransportProtocol.TCP;

            cancellationTokenSource = new CancellationTokenSource();

            rtspClient = new RtspClient(connectionParameters);

            rtspClient.FrameReceived += RtspClient_FrameReceived;

            try
            {
                await rtspClient.ConnectAsync(
                    cancellationTokenSource.Token);

                receiveTask = rtspClient.ReceiveAsync(
                    cancellationTokenSource.Token);
            }
            catch
            {
                rtspClient.FrameReceived -= RtspClient_FrameReceived;
                rtspClient.Dispose();
                rtspClient = null;

                cancellationTokenSource.Dispose();
                cancellationTokenSource = null;

                OpenH264Native.CloseDecoder(h264Decoder);
                h264Decoder = IntPtr.Zero;

                throw;
            }
        }


        private void RtspClient_FrameReceived(
            object sender,
            RtspClientSharp.RawFrames.RawFrame frame)
        {
            ArraySegment<byte> frameSegment;
            ArraySegment<byte> spsPpsSegment = default;

            if (frame is RtspClientSharp.RawFrames.Video.RawH264IFrame iFrame)
            {
                frameSegment = iFrame.FrameSegment;
                spsPpsSegment = iFrame.SpsPpsSegment;
            }
            else if (frame is RtspClientSharp.RawFrames.Video.RawH264PFrame pFrame)
            {
                frameSegment = pFrame.FrameSegment;
            }
            else
            {
                return;
            }

            // Combine SPS/PPS and I-frame data.
            int spsLength = spsPpsSegment.Count;
            int frameLength = frameSegment.Count;

            byte[] h264Data = new byte[spsLength + frameLength];

            if (spsLength > 0)
            {
                Buffer.BlockCopy(
                    spsPpsSegment.Array,
                    spsPpsSegment.Offset,
                    h264Data,
                    0,
                    spsLength);
            }

            Buffer.BlockCopy(
                frameSegment.Array,
                frameSegment.Offset,
                h264Data,
                spsLength,
                frameLength);

            int result = OpenH264Native.DecodeFrame(
                h264Decoder,
                h264Data,
                h264Data.Length,
                decodedBuffer,
                decodedBuffer.Length,
                out int width,
                out int height);

            if (result != 1)
                return;

            // Limit output size to the selected quality.
            int outputWidth = Math.Min(targetWidth, width);
            int outputHeight = Math.Min(targetHeight, height);

            // Convert I420 to RGB24.
            byte[] rgb = YuvConverter.ToRgb24(
                decodedBuffer,
                width,
                height,
                outputWidth,
                outputHeight);

            // Send the frame to CamMonitoring5.
            ColorFrameReady?.Invoke(rgb, outputWidth, outputHeight);
        }


        public async Task StopAsync()
        {
            if (cancellationTokenSource != null)
            {
                cancellationTokenSource.Cancel();

                if (receiveTask != null)
                {
                    try
                    {
                        await receiveTask;
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }

                cancellationTokenSource.Dispose();
                cancellationTokenSource = null;
            }

            if (rtspClient != null)
            {
                rtspClient.FrameReceived -= RtspClient_FrameReceived;
                rtspClient.Dispose();
                rtspClient = null;
            }

            if (h264Decoder != IntPtr.Zero)
            {
                OpenH264Native.CloseDecoder(h264Decoder);
                h264Decoder = IntPtr.Zero;
            }

            receiveTask = null;
        }
    }
}
