
/*
 * Optional RTSP camera support.
 *
 * To use RTSP cameras, the following third-party DLL files
 * are required:
 *
 * Managed libraries:
 * - FFmpeg.AutoGen.Abstractions.dll
 * - FFmpeg.AutoGen.dll
 * - RtspClientSharp.dll
 *
 * Native FFmpeg libraries:
 * - avcodec-63.dll
 * - avutil-61.dll
 * - swresample-7.dll
 * - swscale-10.dll
 *
 * These files are not included in the standard CamMonitoring5
 * distribution. Users must obtain them separately.
 *
 * Please observe the respective licenses of these components.
 */


using FFmpeg.AutoGen;
using RtspClientSharp;
using RtspClientSharp.RawFrames;
using RtspClientSharp.RawFrames.Video;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    class RTSPFFmpeg
    {
        private unsafe AVCodecContext* codecContext;
        private unsafe AVPacket* packet;
        private unsafe AVFrame* decodedFrame;
        private CancellationTokenSource cancellationTokenSource;
        private Task receiveTask;
        private RtspClient rtspClient;

        private readonly object decodeLock = new object();
        private unsafe SwsContext* swsContext;

        //An event that sends image data along with dimensions
        public event Action<byte[], int, int> ColorFrameReady;

        //**********************************************
        //Load
        //**********************************************
        public void loadFFmpeg()
        {
            InitFFmpeg();
            string str = ffmpeg.av_version_info();
            InitH264Decoder();

        }

        //**********************************************
        //Init FFmpeg
        //**********************************************
        private void InitFFmpeg()
        {
            string ffmpegPath = AppDomain.CurrentDomain.BaseDirectory;
            ffmpeg.RootPath = ffmpegPath;
        }

        //**********************************************
        //Init decoder
        //**********************************************
        private unsafe void InitH264Decoder()
        {
            AVCodec* codec =
                ffmpeg.avcodec_find_decoder(
                    AVCodecID.AV_CODEC_ID_H264);

            if (codec == null)
                throw new Exception("H.264-decoder was not found.");

            codecContext = ffmpeg.avcodec_alloc_context3(codec);

            if (codecContext == null)
                throw new Exception("Could not create codecContext.");

            int result = ffmpeg.avcodec_open2(
                codecContext,
                codec,
                null);

            if (result < 0)
            {
                //ffmpeg.avcodec_free_context(&codecContext);
                AVCodecContext* ctx = codecContext;

                ffmpeg.avcodec_free_context(&ctx);

                codecContext = null;

                throw new Exception(
                    "Could not open the H.264 decoder. Error code: " + result);
            }
            packet = ffmpeg.av_packet_alloc();
            decodedFrame = ffmpeg.av_frame_alloc();

            if (packet == null || decodedFrame == null)
                throw new Exception("Could not create AVPacket or AVFrame.");
        }

        public async Task Start(
                string ip,
                string user,
                string password,
                string videoPath)
        {
            /*
            string ip = "192.168.2.111";
            string user = "admin123";
            string password = "kolhoosi69";
            */

            Uri serverUri = new Uri(
                $"rtsp://{ip}:554{videoPath}");

            NetworkCredential credentials =
                new NetworkCredential(user, password);

            ConnectionParameters connectionParameters =
                new ConnectionParameters(serverUri, credentials);

            // Viktigt: använd TCP till att börja med
            connectionParameters.RtpTransport =
                RtpTransportProtocol.TCP;

            cancellationTokenSource =
                new CancellationTokenSource();

            rtspClient =
                new RtspClient(connectionParameters);

            rtspClient.FrameReceived += RtspClient_FrameReceived;

            try
            {
                await rtspClient.ConnectAsync(
                    cancellationTokenSource.Token);

                receiveTask = rtspClient.ReceiveAsync(
                    cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.ToString());
            }

        }

        private const int MotionCellSize = 4;

        private int analysisWidth = 64;
        private int analysisHeight = 36;

        private int lastAnalysisWidth;
        private int lastAnalysisHeight;

        //**********************************************
        //Frame recieved
        //**********************************************
        private void RtspClient_FrameReceived(
    object sender,
    RawFrame frame)
        {
            if (frame is RawH264IFrame iFrame)
            {
                byte[] spsPps = new byte[iFrame.SpsPpsSegment.Count];

                Buffer.BlockCopy(
                    iFrame.SpsPpsSegment.Array,
                    iFrame.SpsPpsSegment.Offset,
                    spsPps,
                    0,
                    spsPps.Length);

                byte[] h264 = new byte[iFrame.FrameSegment.Count];

                Buffer.BlockCopy(
                    iFrame.FrameSegment.Array,
                    iFrame.FrameSegment.Offset,
                    h264,
                    0,
                    h264.Length);

                lock (decodeLock)
                {
                    byte[] combined = new byte[spsPps.Length + h264.Length];

                    Buffer.BlockCopy(
                        spsPps, 0,
                        combined, 0,
                        spsPps.Length);

                    Buffer.BlockCopy(
                        h264, 0,
                        combined, spsPps.Length,
                        h264.Length);

                    bool decoded = DecodeH264(combined);

                    /*
                    if (decoded)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            TxtBlOut.Text = "I-frame avkodad!";
                        }));
                    }
                    */
                }
            }
            else if (frame is RawH264PFrame pFrame)
            {
                byte[] h264 = new byte[pFrame.FrameSegment.Count];

                Buffer.BlockCopy(
                    pFrame.FrameSegment.Array,
                    pFrame.FrameSegment.Offset,
                    h264,
                    0,
                    h264.Length);

                lock (decodeLock)
                {
                    bool decoded = DecodeH264(h264);

                    /*
                    if (decoded)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            TxtBlOut2.Text = "P-frame avkodad!";
                        }));
                    }
                    */
                }
            }
        }

        public int ActThreshold { get; set; } = 50;

        //**********************************************
        //Decoder
        //**********************************************
        //public int changed = -1;
        private unsafe bool DecodeH264(byte[] data)
        {
            if (data == null || data.Length == 0)
                return false;

            lock (decodeLock)
            {
                ffmpeg.av_packet_unref(packet);

                int result = ffmpeg.av_new_packet(packet, data.Length);

                if (result < 0)
                    throw new Exception("av_new_packet failed: " + result);

                Marshal.Copy(data, 0, (IntPtr)packet->data, data.Length);

                result = ffmpeg.avcodec_send_packet(codecContext, packet);

                ffmpeg.av_packet_unref(packet);

                if (result < 0)
                    throw new Exception("avcodec_send_packet failed: " + result);

                result = ffmpeg.avcodec_receive_frame(codecContext, decodedFrame);

                if (result == 0)
                {
                    int width = decodedFrame->width;
                    int height = decodedFrame->height;
                    AVPixelFormat format = (AVPixelFormat)decodedFrame->format;

                    /*
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        string str = $"Decoded image: {width} × {height}, format: {format}";
                        TxtBlOut.Text = str;
                    }));
                    */

                    //byte[] gray = GetSmallGrayFrame(64, 36);
                    // The analysis image becomes approximately 1/10 of the original image.
                    int newAnalysisWidth = Math.Max(1, (width + 5) / 10);
                    int newAnalysisHeight = Math.Max(1, (height + 5) / 10);

                    // Reset the reference image if the analysis metrics change.
                    if (newAnalysisWidth != lastAnalysisWidth ||
                        newAnalysisHeight != lastAnalysisHeight)
                    {
                        analysisWidth = newAnalysisWidth;
                        analysisHeight = newAnalysisHeight;

                        lastAnalysisWidth = analysisWidth;
                        lastAnalysisHeight = analysisHeight;

                        previousGray = null;
                        MaxImageChange = 0;
                    }

                    byte[] gray = GetSmallGrayFrame(
                        analysisWidth, analysisHeight);
                    var cells = GetChangedCells(gray, analysisWidth, analysisHeight, MotionCellSize, ActThreshold);
                    if (cells.Count > 0)
                    {
                        MotionCellsDetected?.Invoke(cells, analysisWidth, analysisHeight, MotionCellSize);
                    }
                    //changed = CountChangedPixels(gray);
                    /*
                    if (changed > maxDiff)
                    {
                        maxDiff = changed;
                    }
                    TxtBlDiff.Text = changed.ToString() + ":" + maxDiff.ToString();
                    */

                    byte[] rgb = GetColorFrame();
                    OnColorFrameReady(rgb, width, height);

                    /*
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowColorImage(rgb, 640, 360);
                    }));
                    */

                    /*
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowGrayImage(gray, 64, 36);
                    }));
                    */

                    return true;
                }            //if (result == 0)
                             //  return true;

                if (result == ffmpeg.AVERROR(ffmpeg.EAGAIN) ||
                    result == ffmpeg.AVERROR_EOF)
                    return false;

                throw new Exception("avcodec_receive_frame misslyckades: " + result);
            }
        }

        public event Action<List<int>, int, int, int> MotionCellsDetected;

        //**********************************************
        //Called when an image is ready
        //**********************************************
        private void OnColorFrameReady(byte[] rgb, int width, int height)
        {
            ColorFrameReady?.Invoke(rgb, width, height);
        }

        //**********************************************
        //Small gray
        //**********************************************
        private unsafe byte[] GetSmallGrayFrame(
            int newWidth, int newHeight)
        {
            int width = decodedFrame->width;
            int height = decodedFrame->height;

            byte[] gray = new byte[newWidth * newHeight];

            byte* yPlane = decodedFrame->data[0];
            int yStride = decodedFrame->linesize[0];

            for (int y = 0; y < newHeight; y++)
            {
                int srcY = y * height / newHeight;
                byte* srcRow = yPlane + srcY * yStride;

                for (int x = 0; x < newWidth; x++)
                {
                    int srcX = x * width / newWidth;
                    gray[y * newWidth + x] = srcRow[srcX];
                }
            }

            return gray;
        }

        private byte[] previousGray;
        /*
        //**********************************************
        //Motion detector not in use !!!
        //**********************************************
        private int CountChangedPixels(byte[] currentGray, int threshold = 20)
        {
            if (previousGray == null ||
                previousGray.Length != currentGray.Length)
            {
                previousGray = (byte[])currentGray.Clone();
                return 0;
            }

            int changed = 0;

            for (int i = 0; i < currentGray.Length; i++)
            {
                if (Math.Abs(currentGray[i] - previousGray[i]) > threshold)
                    changed++;
            }

            Buffer.BlockCopy(currentGray, 0,
                             previousGray, 0,
                             currentGray.Length);

            return changed;
        }
        */

        // Returns the index of each box that contains
        // at least one pixel change above the threshold.
        private List<int> GetChangedCells(
            byte[] currentGray,
            int width = 64,
            int height = 36,
            int cellSize = 4,
            int threshold = 20)
        {
            if (previousGray == null ||
                previousGray.Length != currentGray.Length)
            {
                previousGray = (byte[])currentGray.Clone();
                MaxImageChange = 0;
                return new List<int>();
            }

            int cellsX = (width + cellSize - 1) / cellSize;
            int cellsY = (height + cellSize - 1) / cellSize;

            bool[] changedCells = new bool[cellsX * cellsY];
            int maxChange = 0;

            //int[] totalChange = new int[cellsX * cellsY];
            //int[] pixelCount = new int[cellsX * cellsY];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int cellX = x / cellSize;
                    int cellY = y / cellSize;
                    int cellIndex = cellY * cellsX + cellX;

                    // Skip masked cells.
                    if (excludedCells.Contains(cellIndex))
                        continue;

                    int i = y * width + x;

                    int diff = Math.Abs(
                        (int)currentGray[i] -
                        (int)previousGray[i]);

                    //totalChange[cellIndex] += diff;
                    //pixelCount[cellIndex]++;

                    if (diff > maxChange)
                        maxChange = diff;


                    if (diff > threshold)
                        changedCells[cellIndex] = true;

                }
            }

            /*
            //For an average of all 16 pixels
            for (int i = 0; i < totalChange.Length; i++)
            {
                if (pixelCount[i] == 0)
                    continue; // Hela cellen är maskerad

                double averageChange =
                    (double)totalChange[i] / pixelCount[i];

                if (averageChange > threshold)
                    changedCells[i] = true;
            }
            */

            MaxImageChange = maxChange;

            // Update the previous image, including for masked areas.
            // This prevents false motion from occurring if a cell is activated later.
            Buffer.BlockCopy(
                currentGray, 0,
                previousGray, 0,
                currentGray.Length);

            var result = new List<int>();

            for (int i = 0; i < changedCells.Length; i++)
            {
                if (changedCells[i])
                    result.Add(i);
            }

            return result;
        }
        private HashSet<int> excludedCells = new HashSet<int>();
        //**********************************************
        //Exclude/Include cells
        //**********************************************
        public bool ToggleExcludedCell(int cellX, int cellY)
        {
            lock (decodeLock)
            {
                int cellsX =
            (analysisWidth + MotionCellSize - 1) / MotionCellSize;

                int cellsY =
                    (analysisHeight + MotionCellSize - 1) / MotionCellSize;

                if (cellX < 0 || cellX >= cellsX ||
                    cellY < 0 || cellY >= cellsY)
                    return false;

                int index = cellY * cellsX + cellX;

                if (excludedCells.Remove(index))
                    return false;

                excludedCells.Add(index);
                return true;
            }
        }
        public List<int> GetExcludedCells()
        {
            lock (decodeLock)
            {
                return new List<int>(excludedCells);
            }
        }
        public bool SetExcludedCell(
    int cellX, int cellY, bool excluded)
        {
            lock (decodeLock)
            {
                int cellsX =
                    (analysisWidth + MotionCellSize - 1)
                    / MotionCellSize;

                int cellsY =
                    (analysisHeight + MotionCellSize - 1)
                    / MotionCellSize;

                if (cellX < 0 || cellX >= cellsX ||
                    cellY < 0 || cellY >= cellsY)
                    return false;

                int index = cellY * cellsX + cellX;

                if (excluded)
                    excludedCells.Add(index);
                else
                    excludedCells.Remove(index);

                return true;
            }
        }

        public void ClearExcludedCells()
        {
            lock (decodeLock)
            {
                excludedCells.Clear();
            }
        }

        public void SaveExcludedCells(string filePath)
        {
            lock (decodeLock)
            {
                int cellSize = MotionCellSize;
                int cellsX =
                    (analysisWidth + cellSize - 1) / cellSize;

                using (StreamWriter sw = new StreamWriter(filePath, false))
                {
                    // Save the grid dimensions.
                    sw.WriteLine($"{analysisWidth},{analysisHeight},{cellSize}");

                    // Save each excluded cell as X,Y.
                    foreach (int index in excludedCells.OrderBy(i => i))
                    {
                        int cellX = index % cellsX;
                        int cellY = index / cellsX;

                        sw.WriteLine($"{cellX},{cellY}");
                    }
                }
            }
        }

        public void LoadExcludedCells(string filePath)
        {
            if (!File.Exists(filePath))
                return;

            lock (decodeLock)
            {
                string[] lines = File.ReadAllLines(filePath);

                if (lines.Length == 0)
                    return;

                string[] header = lines[0].Split(',');

                if (header.Length != 3 ||
                    !int.TryParse(header[0], out int savedWidth) ||
                    !int.TryParse(header[1], out int savedHeight) ||
                    !int.TryParse(header[2], out int savedCellSize) ||
                    savedWidth <= 0 || savedHeight <= 0 ||
                    savedCellSize <= 0)
                    return;

                int savedCellsX =
                    (savedWidth + savedCellSize - 1) / savedCellSize;

                int savedCellsY =
                    (savedHeight + savedCellSize - 1) / savedCellSize;

                int currentCellsX =
                    (analysisWidth + MotionCellSize - 1) / MotionCellSize;

                int currentCellsY =
                    (analysisHeight + MotionCellSize - 1) / MotionCellSize;

                excludedCells.Clear();

                for (int i = 1; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split(',');

                    if (parts.Length != 2 ||
                        !int.TryParse(parts[0], out int savedX) ||
                        !int.TryParse(parts[1], out int savedY))
                        continue;

                    if (savedX < 0 || savedX >= savedCellsX ||
                        savedY < 0 || savedY >= savedCellsY)
                        continue;

                    // Transfer the cell's relative position to the current grid.
                    int cellX = Math.Min(
                        currentCellsX - 1,
                        (int)((savedX + 0.5) * currentCellsX / savedCellsX));

                    int cellY = Math.Min(
                        currentCellsY - 1,
                        (int)((savedY + 0.5) * currentCellsY / savedCellsY));

                    excludedCells.Add(cellY * currentCellsX + cellX);
                }
            }
        }

        public int MaxImageChange { get; private set; }
        public int AnalysisWidth
        {
            get
            {
                lock (decodeLock)
                    return analysisWidth;
            }
        }

        public int AnalysisHeight
        {
            get
            {
                lock (decodeLock)
                    return analysisHeight;
            }
        }

        public int MotionCellSizePixels
        {
            get { return MotionCellSize; }
        }

        //**********************************************
        //Get big color frame
        //**********************************************
        private unsafe byte[] GetColorFrame()
        {
            int width = decodedFrame->width;
            int height = decodedFrame->height;

            AVPixelFormat srcFormat =
                (AVPixelFormat)decodedFrame->format;

            if (swsContext == null)
            {
                swsContext = ffmpeg.sws_getContext(
                    width, height, srcFormat,
                    width, height, AVPixelFormat.AV_PIX_FMT_RGB24,
                    (int)SwsFlags.SWS_FAST_BILINEAR,
                    null, null, null);

                if (swsContext == null)
                    throw new Exception("Kunde inte skapa SwsContext.");
            }


            int stride = width * 3;
            byte[] rgb = new byte[stride * height];

            fixed (byte* dst = rgb)
            {
                byte_ptrArray4 dstData = new byte_ptrArray4();
                int_array4 dstLinesize = new int_array4();

                dstData[0] = dst;
                dstLinesize[0] = stride;

                int rows = ffmpeg.sws_scale(
                    swsContext,
                    decodedFrame->data,
                    decodedFrame->linesize,
                    0,
                    height,
                    dstData,
                    dstLinesize);

                if (rows != height)
                    throw new Exception("Färgkonverteringen gav fel bildhöjd.");
            }

            return rgb;
        }


        //**********************************************
        //Stop
        //**********************************************
        public async Task Stop()
        {
            cancellationTokenSource?.Cancel();

            try
            {
                if (receiveTask != null)
                {
                    try
                    {
                        await receiveTask;
                    }
                    catch (OperationCanceledException)
                    {
                        // Normal termination.
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            "RTSP ended with errors: " + ex.Message);
                    }
                }
            }
            finally
            {
                if (rtspClient != null)
                {
                    rtspClient.FrameReceived -= RtspClient_FrameReceived;
                    rtspClient.Dispose();
                    rtspClient = null;
                }

                CleanupFFmpeg();

                cancellationTokenSource?.Dispose();
                cancellationTokenSource = null;

                receiveTask = null;
            }

        }

        //**********************************************
        //Clean up
        //**********************************************
        private unsafe void CleanupFFmpeg()
        {
            lock (decodeLock)
            {
                if (swsContext != null)
                {
                    ffmpeg.sws_freeContext(swsContext);
                    swsContext = null;
                }

                if (decodedFrame != null)
                {
                    AVFrame* frame = decodedFrame;
                    ffmpeg.av_frame_free(&frame);
                    decodedFrame = null;
                }

                if (packet != null)
                {
                    AVPacket* pkt = packet;
                    ffmpeg.av_packet_free(&pkt);
                    packet = null;
                }

                if (codecContext != null)
                {
                    AVCodecContext* ctx = codecContext;
                    ffmpeg.avcodec_free_context(&ctx);
                    codecContext = null;
                }
            }
        }
    }
}
