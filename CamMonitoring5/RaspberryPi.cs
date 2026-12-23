using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    class RaspberryPi
    {
        private TcpClient client;
        private CancellationTokenSource cts;
        private Task readTask;

        public event EventHandler<ImageReadyEventArsgs> ImageReady;

        public class ImageReadyEventArsgs : EventArgs
        {
            public byte[] imgb { get; set; }
        }

        public async Task StartStreamAsync(string pi_IP, int port)
        {
            await StopStreamAsync();

            cts = new CancellationTokenSource();
            client = new TcpClient();

            try
            {
                await client.ConnectAsync(pi_IP, port);

                NetworkStream stream = client.GetStream();
                readTask = ReadStreamAsync(stream, cts.Token);
            }
            catch
            {
                client.Close();
                client = null;

                cts.Dispose();
                cts = null;

                throw;
            }
        }

        private async Task ReadStreamAsync(
            NetworkStream stream, CancellationToken token)
        {
            byte[] buffer = new byte[8192];

            using (MemoryStream jpgBuffer = new MemoryStream())
            {
                bool findStart = false;
                int prev = -1;

                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        int bytesRead = await stream.ReadAsync(
                            buffer, 0, buffer.Length, token);

                        if (bytesRead == 0)
                            break;

                        for (int i = 0; i < bytesRead; i++)
                        {
                            int cur = buffer[i];

                            // JPEG start: FF D8
                            if (prev == 0xFF && cur == 0xD8)
                            {
                                jpgBuffer.SetLength(0);
                                jpgBuffer.WriteByte(0xFF);
                                jpgBuffer.WriteByte(0xD8);
                                findStart = true;
                            }
                            else if (findStart)
                            {
                                jpgBuffer.WriteByte((byte)cur);
                            }

                            // JPEG end: FF D9
                            if (findStart && prev == 0xFF && cur == 0xD9)
                            {
                                findStart = false;

                                byte[] jpeg = jpgBuffer.ToArray();

                                ImageReady?.Invoke(
                                    this,
                                    new ImageReadyEventArsgs { imgb = jpeg });
                            }

                            prev = cur;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Normal stop.
                }
                catch (ObjectDisposedException)
                {
                    // The connection was closed.
                }
                catch (IOException)
                {
                    if (!token.IsCancellationRequested)
                        throw;
                }
            }
        }

        public async Task StopStreamAsync()
        {
            CancellationTokenSource oldCts = cts;
            TcpClient oldClient = client;
            Task oldTask = readTask;

            cts = null;
            client = null;
            readTask = null;

            if (oldCts != null)
                oldCts.Cancel();

            // Also closes a read operation that is waiting for TCP data.
            if (oldClient != null)
                oldClient.Close();

            if (oldTask != null)
            {
                try
                {
                    await oldTask;
                }
                catch (OperationCanceledException)
                {
                    // Normal shutdown.
                }
                catch (IOException)
                {
                    // The connection was closed during the read operation.
                }
                catch (ObjectDisposedException)
                {
                    // The connection was closed.
                }
            }

            if (oldCts != null)
                oldCts.Dispose();
        }
    }
}