using ClassLibraryCni;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CamMonitoring5
{
    /// <summary>
    /// Interaction logic for CameraWindow.xaml
    /// </summary>
    public partial class CameraWindow : Window
    {
        //private RTSPFFmpeg myRTSPClass;//Need some extra dll files

        private readonly object imageLock = new object();

        private byte[] latestRgb;
        private int latestWidth;
        private int latestHeight;

        private WriteableBitmap cameraBitmap;
        private DispatcherTimer imageTimer;
        DispatcherTimer timerDays = new DispatcherTimer();
        DispatcherTimer connectionTimer = new DispatcherTimer();
        CameraConfig cameraConfig;
        int myIndex=-1;
        private MainWindow mainWindow;

        Log myLog;
        string logDir = "LogHome";
        string mpLog = "Cam.log";

        private int maxImageChange;
        int actImageChange = 0;
        int prevActImageChange = 0;
        int usbConnectionCounter = 0;
        DispatcherTimer timerResizeEnd = new DispatcherTimer();

        private ICameraSource cameraSource;

        private readonly MotionDetector motionDetector = new MotionDetector();
        public event Action<List<int>, int, int, int> MotionCellsDetected;

        private string snapshotFolder = "Files";

        private TapoOnvifPtz tapoPtz;
        private AxisPtz axisPtz;
        private DlinkPtz dlinkPtz;
        private DahuaPtz dahuaPtz;

        private CameraProperties propertiesWindow;

        public CameraWindow(MainWindow main, CameraConfig camCof, int index)
        {
            InitializeComponent();

            this.PreviewKeyDown += CameraWindow_PreviewKeyDown;

            cameraConfig = camCof;
            myIndex = index;
            mainWindow = main;

            timerResizeEnd.Tick += new EventHandler(timerResizeEnd_Tick);
            timerResizeEnd.Interval = TimeSpan.FromMilliseconds(1000);

            timerDays.Tick += new EventHandler(timerDays_Tick);
            timerDays.Interval = new TimeSpan(0, 1, 0);
            timerDays.Start();

            DateTime time = DateTime.Now;
            theDay = time.Day;
            dayStr = time.ToString("yyyyMMdd");

        }

        //************************************
        //The interface is used here
        //************************************
        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Left = cameraConfig.Left;
            Top = cameraConfig.Top;
            Width = cameraConfig.Width;
            Height = cameraConfig.Height;

            snapshotFolder = cameraConfig.SaveDirectory + "\\" + dayStr + "\\" + cameraConfig.Id;
            if (!Directory.Exists(snapshotFolder))
            {
                Directory.CreateDirectory(snapshotFolder);
            }

            if(!Directory.Exists(logDir))
            {
                Directory.CreateDirectory(logDir);
            }
            mpLog = logDir + "\\" + cameraConfig.Id + ".log";
            if (File.Exists(mpLog))
            {
                File.Delete(mpLog);
            }
            myLog = new Log(mpLog);

            TxtBlNrMs.Text = cameraConfig.NrMsSave.ToString() + " ms";
            ProgressMark.Value = cameraConfig.Sensitivity;
            motionDetector.ActThreshold = cameraConfig.Sensitivity;
            motionDetector.scaleXY = 20;//the grid size
            ProgressDiff.ToolTip = "Motion detect level = " + motionDetector.ActThreshold.ToString();
            cameraConfig.Sensitivity = (int)ProgressMark.Value;
            if(!cameraConfig.MotionActive)
            {
                ChkBoMotion.IsChecked = false;
            }
            Title = cameraConfig.Name;
            if(cameraConfig.CameraType == 4)
            {
                TxtBlInfo.Text = cameraConfig.UsbId;
            }
            else
            {
                TxtBlInfo.Text = cameraConfig.Host;
            }

            try
            {
                cameraSource = CreateCameraSource(cameraConfig);
            }
            catch (Exception ex)
            {
                myLog.add("Create camera source: " + ex.Message, 0);
                MessageBox.Show("Could not create camera source:\n" + ex.Message);
                Close();
                return;
            }

            if (cameraSource == null)
            {
                MessageBox.Show("Unsupported camera type: " + cameraConfig.CameraType);
                Close();
                return;
            }

            cameraSource.ColorFrameReady += MyCameraSource_ColorFrameReady;
            motionDetector.MotionCellsDetected += MotionDetector_MotionCellsDetected;

            connectionTimer.Interval = TimeSpan.FromSeconds(2);
            connectionTimer.Tick += ConnectionTimer_Tick;
            connectionTimer.Start();

            if (cameraConfig.CameraType == 0)
            {
                axisPtz = new AxisPtz(cameraConfig);
            }
            else if (cameraConfig.CameraType == 2)
            {
                tapoPtz = new TapoOnvifPtz();

                try
                {
                    await tapoPtz.Connect(cameraConfig);
                }
                catch (Exception ex)
                {
                    myLog.add("Tapo ONVIF: " + ex.Message, 0);
                    tapoPtz = null;
                }
            }
            else if (cameraConfig.CameraType == 5)
            {
                dlinkPtz = new DlinkPtz(cameraConfig);
            }
            else if (cameraConfig.CameraType == 6)
            {
                dahuaPtz = new DahuaPtz(cameraConfig);
            }

            // Start timers before attempting the camera connection.
            StartImageTimer(cameraConfig.NrMsSave);

            try
            {
                await cameraSource.StartAsync(cameraConfig);
            }
            catch (Exception ex)
            {
                myLog.add("Initial camera connection failed: " + ex.Message, 0);

                cameraDisconnected = true;
                TxtBlStatus.Text = "Lost contact, reconnecting";

                reconnectTask = ReconnectCameraAsync();
            }
            StartImageTimer(cameraConfig.NrMsSave);
        }

        //************************************
        //Here the interface is used, and the type of camera to be used is determined
        //************************************
        private ICameraSource CreateCameraSource(CameraConfig config)
        {
            switch (config.CameraType)
            {
                case 0://Axis HTTP ptz
                    return new HttpCameraSource();
                case 1://D-link HTTP
                    return new HttpCameraSource();
                //case 2://Rtsp//Optional need some dll files, se RTSPFFmpeg.cs and RTSPCameraSource.cs
                //return new RTSPCameraSource();
                case 3://D-link HTTP pt
                    return new HttpCameraSource();
                case 4://Usb
                    return new UsbCameraSource();
                case 5://D-link HTTP pt
                    return new HttpCameraSource();
                case 6: // Dahua
                    return new HttpCameraSource();
                case 7://RaspberryPi
                    return new RaspberryPiCameraSource();

                // Add other types as you go along.
                // case 7:
                //     return new RaspberryPiCameraSource();

                default:
                    {
                        MessageBox.Show("Camera type " + cameraConfig.CameraType + " Not supported!");
                        return null;
                    }
            }
        }

        string dayStr = "";
        int theDay;
        private void timerDays_Tick(object sender, EventArgs e)
        {
            DateTime time = DateTime.Now;
            if (theDay != time.Day)
            {
                theDay = time.Day;
                dayStr = time.ToString("yyyyMMdd");
                snapshotFolder = cameraConfig.SaveDirectory + "\\" + dayStr + "\\" + cameraConfig.Id;
            }
        }

        //************************************
        //New camera source
        //************************************
        DateTime timeGetImage;
        bool firstImage = true;
        int firstCount = 0;
        //For checking connection
        private DateTime lastImageReceived = DateTime.MinValue;
        private readonly object connectionLock = new object();

        private bool reconnecting = false;
        private bool cameraDisconnected = false;
        private bool windowIsClosing = false;

        private void MyCameraSource_ColorFrameReady(
                   byte[] rgb, int width, int height)
        {
            //Debug.WriteLine($"ColorFrameReady: {DateTime.Now:HH:mm:ss.fff}");
            lock (imageLock)
            {
                latestRgb = rgb;
                latestWidth = width;
                latestHeight = height;
            }
            lock (connectionLock)
            {
                lastImageReceived = DateTime.Now;
            }

            if (cameraDisconnected)
            {
                cameraDisconnected = false;

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    TxtBlStatus.Text = "";
                }));
            }
            if (firstImage)
            {
                if (firstCount++ > 1)
                {
                    motionDetector.LoadExcludedCells(GetMaskFilePath());
                    RedrawExcludedCells();
                    TxtBlFrameSize.Text = width.ToString() + " * " + height.ToString();
                    if (!cameraConfig.MotionActive)
                    {
                        motionDetector.analysisWidth = Math.Max(1, (width + 5) / motionDetector.scaleXY);
                        motionDetector.analysisHeight = Math.Max(1, (height + 5) / motionDetector.scaleXY);
                    }
                    isUpAndRunning = true;
                    firstImage = false;
                }
            }
            if (!cameraConfig.MotionActive)
                return;

            List<int> cells =
                motionDetector.ProcessFrame(rgb, width, height);

            if (cells.Count > 0)
            {
                MotionCellsDetected?.Invoke(
                    cells,
                    motionDetector.analysisWidth,
                    motionDetector.analysisHeight,
                    motionDetector.MotionCellSize);
            }

        }

        private void ConnectionTimer_Tick(object sender, EventArgs e)
        {
            /*
            Debug.WriteLine(
                $"ConnectionTimer: firstImage={firstImage}, " +
                $"reconnecting={reconnecting}, " +
                $"closing={windowIsClosing}");
            */
            if (windowIsClosing || firstImage || reconnecting)
                return;

            DateTime lastImage;

            lock (connectionLock)
            {
                lastImage = lastImageReceived;
            }

            if(cameraConfig.CameraType == 4 && cameraConfig.MotionActive)//usb
            {
                if(prevActImageChange==actImageChange && !cameraDisconnected)
                {
                    usbConnectionCounter++;
                }
                else
                {
                    prevActImageChange = actImageChange;
                    usbConnectionCounter = 0;
                }
                if(usbConnectionCounter > 20)
                {
                    myLog.add("Usb kamera restarting!", 0);

                    prevActImageChange = actImageChange;
                    usbConnectionCounter = 0;
                    cameraDisconnected = true;
                    TxtBlStatus.Text = "Lost contact, reconnecting usb";
                    reconnectTask = ReconnectCameraAsync();
                }
            }
            if (lastImage == DateTime.MinValue)
            {
                Debug.WriteLine("Ingen bild har registrerats ännu.");
                return;
            }

            double seconds = (DateTime.Now - lastImage).TotalSeconds;

            Debug.WriteLine($"Sekunder sedan senaste bild: {seconds:F1}");

            if (seconds > 10)
            {
                myLog.add("Bildavbrott upptäckt!", 0);
                //Debug.WriteLine("Video interruption detected!");

                cameraDisconnected = true;

                TxtBlStatus.Text = "Lost contact, reconnecting 1";

                reconnectTask = ReconnectCameraAsync();
            }
        }

        private Task reconnectTask;
        private async Task ReconnectCameraAsync()
        {
            if (reconnecting || windowIsClosing)
                return;

            reconnecting = true;

            try
            {
                while (!windowIsClosing)
                {
                    ICameraSource oldSource = cameraSource;

                    // Stop the old source.
                    if (oldSource != null)
                    {
                        oldSource.ColorFrameReady -=
                            MyCameraSource_ColorFrameReady;

                        try
                        {
                            await oldSource.StopAsync();
                        }
                        catch (Exception ex)
                        {
                            myLog.add("Stoppa kamera: " + ex.Message, 0);
                            //Debug.WriteLine("Stop camera: " + ex.Message);
                        }
                    }

                    if (windowIsClosing)
                        break;

                    if (ReferenceEquals(cameraSource, oldSource))
                        cameraSource = null;

                    // Wait before the next connection attempt.
                    await Task.Delay(5000);

                    if (windowIsClosing)
                        break;

                    ICameraSource newSource = null;

                    try
                    {
                        newSource = CreateCameraSource(cameraConfig);

                        if(newSource==null)
                        {
                            return;
                        }

                        newSource.ColorFrameReady +=
                            MyCameraSource_ColorFrameReady;

                        cameraSource = newSource;

                        // Reset the timestamp before the trial.
                        lock (connectionLock)
                        {
                            lastImageReceived = DateTime.MinValue;
                        }

                        await newSource.StartAsync(cameraConfig);

                        // StartAsync does not necessarily mean
                        // that an image has actually arrived.
                        DateTime deadline =
                            DateTime.UtcNow.AddSeconds(10);

                        bool receivedFrame = false;

                        while (!windowIsClosing &&
                               DateTime.UtcNow < deadline)
                        {
                            lock (connectionLock)
                            {
                                receivedFrame =
                                    lastImageReceived != DateTime.MinValue;
                            }

                            if (receivedFrame)
                                break;

                            await Task.Delay(250);
                        }

                        if (windowIsClosing)
                            break;

                        if (receivedFrame)
                        {
                            cameraDisconnected = false;

                            Dispatcher.Invoke(new Action(() =>
                            {
                                TxtBlStatus.Text = "***";
                            }));

                            myLog.add("The camera is reconnected.", 0);
                            //Debug.WriteLine("The camera is reconnected.");
                            return;
                        }

                        myLog.add("The camera started but did not deliver an image.", 0);
                        //Debug.WriteLine("The camera started but did not deliver an image.");
                    }
                    catch (Exception ex)
                    {
                        myLog.add("Reconnection failed: " + ex.Message, 0);
                        //Debug.WriteLine("Reconnection failed: " + ex.Message);
                    }

                    // This attempt yielded no image. Close the source
                    // before the next attempt is made.
                    if (newSource != null)
                    {
                        newSource.ColorFrameReady -=
                            MyCameraSource_ColorFrameReady;

                        try
                        {
                            await newSource.StopAsync();
                        }
                        catch (Exception ex)
                        {
                            myLog.add("Stop failed connection: " + ex.Message, 0);
                            //Debug.WriteLine("Stop failed connection: " + ex.Message);
                        }
                    }

                    if (ReferenceEquals(cameraSource, newSource))
                        cameraSource = null;

                    if (!windowIsClosing)
                    {
                        TxtBlStatus.Text = "Lost contact, retrying";
                    }
                }
            }
            finally
            {
                reconnecting = false;
            }
        }
        private void RedrawExcludedCells()
        {
            if (motionDetector == null ||
        ExcludedCanvas.ActualWidth <= 0 ||
        ExcludedCanvas.ActualHeight <= 0)
                return;

            int width = motionDetector.analysisWidth;
            int height = motionDetector.analysisHeight;
            int cellSize = motionDetector.MotionCellSize;

            int cellsX = (width + cellSize - 1) / cellSize;

            ExcludedCanvas.Children.Clear();

            foreach (int index in motionDetector.GetExcludedCells())
            {
                int cellX = index % cellsX;
                int cellY = index / cellsX;

                DrawExcludedCell(cellX, cellY, true);
            }
        }

        //************************************
        //Start image timer
        //************************************
        private void StartImageTimer(int intervalMs)
        {
            imageTimer?.Stop();

            imageTimer = new DispatcherTimer();
            imageTimer.Interval = TimeSpan.FromMilliseconds(intervalMs);
            imageTimer.Tick += ImageTimer_Tick;
            imageTimer.Start();
        }

        //************************************
        //Timer resize
        //************************************
        private void timerResizeEnd_Tick(object sender, EventArgs e)
        {
            UpdateConfigFromWindow();
        }

        bool imgRollingActive = false;
        int nrRoll=0;
        //************************************
        //Timer tick
        //************************************
        private void ImageTimer_Tick(object sender, EventArgs e)
        {
            byte[] rgb;
            int width;
            int height;

            lock (imageLock)
            {
                if (latestRgb == null)
                    return;

                rgb = latestRgb;
                width = latestWidth;
                height = latestHeight;

                latestRgb = null;
            }

            if (cameraBitmap == null ||
                cameraBitmap.PixelWidth != width ||
                cameraBitmap.PixelHeight != height)
            {
                cameraBitmap = new WriteableBitmap(
                    width, height,
                    96, 96,
                    PixelFormats.Rgb24,
                    null);
                ImgStream.Source = cameraBitmap;

            }
            timeGetImage = DateTime.Now;
            TxtBlTimeStamp.Text = timeGetImage.ToString();

            actImageChange = motionDetector.MaxImageChange;
            if (motionDetector.MaxImageChange > maxImageChange)
            {
                maxImageChange = motionDetector.MaxImageChange;
            }
            TxtBlInfo2.Text = motionDetector.MaxImageChange.ToString() + " " + maxImageChange.ToString();
            ProgressDiff.Value = motionDetector.MaxImageChange;

            // Update the image content on every timer tick.
            cameraBitmap.WritePixels(
                new Int32Rect(0, 0, width, height),
                rgb,
                width * 3,
                0);

            if(imgRollingActive)
            {
                if(nrRoll-- >= 0)
                {
                    SaveCameraJpeg(rgb, width, height);
                }
                else
                {
                    nrRoll = 0;
                    imgRollingActive = false;
                }
            }
            else if (motionDetector.MaxImageChange >= motionDetector.ActThreshold)
            {
                if(nrRoll==0)
                {
                    nrRoll = cameraConfig.NrRoll;
                    imgRollingActive = true;
                }
                SaveCameraJpeg(rgb, width, height);
            }
            
        }

        int nrSavedImages = 0;
        private void SaveCameraJpeg(
              byte[] rgb, int width, int height)
        {
            /*
            string fileName = System.IO.Path.Combine(
                snapshotFolder,
                DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".jpg");
            */
            if (!Directory.Exists(snapshotFolder))
            {
                Directory.CreateDirectory(snapshotFolder);
            }

            string fileName = snapshotFolder + "\\" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".jpg";

            BitmapSource bitmap = BitmapSource.Create(
                width,
                height,
                96,
                96,
                PixelFormats.Rgb24,
                null,
                rgb,
                width * 3);

            JpegBitmapEncoder encoder = new JpegBitmapEncoder
            {
                QualityLevel = 85
            };

            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            using (FileStream stream = new FileStream(
                fileName, FileMode.Create, FileAccess.Write))
            {
                encoder.Save(stream);
                nrSavedImages++;
                TxtBlSavedImg.Text = "Nr saved: " + nrSavedImages.ToString();
            }
        }

        private int lastMotionWidth = -1;
        private int lastMotionHeight = -1;

        private HashSet<int> markedCells = new HashSet<int>();
        private void MotionDetector_MotionCellsDetected(
    List<int> cells,
    int width,
    int height,
    int cellSize)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (width != lastMotionWidth ||
                    height != lastMotionHeight)
                {
                    MotionCanvas.Children.Clear();
                    markedCells.Clear();

                    lastMotionWidth = width;
                    lastMotionHeight = height;
                }

                int cellsX = (width + cellSize - 1) / cellSize;

                foreach (int index in cells)
                {
                    if (!markedCells.Add(index))
                        continue;

                    int cellX = index % cellsX;
                    int cellY = index / cellsX;

                    int x = cellX * cellSize;
                    int y = cellY * cellSize;

                    int w = Math.Min(cellSize, width - x);
                    int h = Math.Min(cellSize, height - y);

                    MarkMotionCell(x, y, w, h, width, height);
                }
            }));
        }
        private void MarkMotionCell(
                int cellX,
                int cellY,
                int cellWidth,
                int cellHeight,
                int analysisWidth,
                int analysisHeight)
        {
            double scaleX =
                MotionCanvas.ActualWidth / analysisWidth;

            double scaleY =
                MotionCanvas.ActualHeight / analysisHeight;

            var rect = new System.Windows.Shapes.Rectangle
            {
                Width = cellWidth * scaleX,
                Height = cellHeight * scaleY,
                Fill = new SolidColorBrush(Color.FromArgb(50, 255, 0, 0)),
                Stroke = new SolidColorBrush(Color.FromArgb(50, 255, 0, 0)),
                StrokeThickness = 1
            };

            Canvas.SetLeft(rect, cellX * scaleX);
            Canvas.SetTop(rect, cellY * scaleY);

            MotionCanvas.Children.Add(rect);
        }
        private void RedrawMotionCells()
        {
            if (MotionCanvas.ActualWidth <= 0 ||
                MotionCanvas.ActualHeight <= 0)
                return;

            MotionCanvas.Children.Clear();

            int width = motionDetector.analysisWidth;
            int height = motionDetector.analysisHeight;
            int cellSize = motionDetector.MotionCellSize;

            int cellsX = (width + cellSize - 1) / cellSize;

            foreach (int index in markedCells)
            {
                int cellX = index % cellsX;
                int cellY = index / cellsX;

                int x = cellX * cellSize;
                int y = cellY * cellSize;

                int w = Math.Min(cellSize, width - x);
                int h = Math.Min(cellSize, height - y);

                MarkMotionCell(x, y, w, h, width, height);
            }
        }

        private void DrawExcludedCell(
            int cellX, int cellY, bool excluded)
        {
            int width = motionDetector.analysisWidth;
            int height = motionDetector.analysisHeight;
            int cellSize = motionDetector.MotionCellSize;

            int cellsX = (width + cellSize - 1) / cellSize;
            int cellsY = (height + cellSize - 1) / cellSize;

            int index = cellY * cellsX + cellX;

            // Ta bort eventuell tidigare markering för cellen.
            var oldRect = ExcludedCanvas.Children
                .OfType<Rectangle>()
                .FirstOrDefault(r => r.Tag is int &&
                                     (int)r.Tag == index);

            if (oldRect != null)
                ExcludedCanvas.Children.Remove(oldRect);

            if (!excluded)
                return;

            // Convert the analysis image's cell coordinates to Canvas.
            double scaleX =
                ExcludedCanvas.ActualWidth / width;

            double scaleY =
                ExcludedCanvas.ActualHeight / height;

            double left = cellX * cellSize * scaleX;
            double top = cellY * cellSize * scaleY;

            double right = Math.Min(
                (cellX + 1) * cellSize, width) * scaleX;

            double bottom = Math.Min(
                (cellY + 1) * cellSize, height) * scaleY;

            Rectangle rect = new Rectangle
            {
                Width = right - left,
                Height = bottom - top,
                Fill = new SolidColorBrush(
                    Color.FromArgb(100, 0, 100, 255)),
                Stroke = Brushes.DodgerBlue,
                StrokeThickness = 1,
                Tag = index,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);

            ExcludedCanvas.Children.Add(rect);
        }

        private bool isPaintingExcluded;
        private bool paintExcludedValue;
        private HashSet<int> paintedCellsDuringDrag = new HashSet<int>();
        //For block selection
        private int excludedStartCellX = -1;
        private int excludedStartCellY = -1;
        private int previousMinX = -1;
        private int previousMaxX = -1;
        private int previousMinY = -1;
        private int previousMaxY = -1;

        private void ExcludedCanvas_MouseLeftButtonDown(
            object sender, MouseButtonEventArgs e)
        {
            if (motionDetector == null)
                return;

            // Left button: exclude.
            // Shift + left button: reset.
            paintExcludedValue =
                (Keyboard.Modifiers & ModifierKeys.Shift) == 0;

            int cellX;
            int cellY;

            if (!GetExcludedCellAt(
                e.GetPosition(ExcludedCanvas),
                out cellX, out cellY))
                return;

            // Ctrl + left-click:
            // Select the rectangle starting from the start cell.
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 &&
                excludedStartCellX >= 0 &&
                excludedStartCellY >= 0)
            {
                PaintExcludedRectangle(cellX, cellY);

                e.Handled = true;
                return;
            }

            // Standard click:
            // New starting point for a potential range selection.
            excludedStartCellX = cellX;
            excludedStartCellY = cellY;

            // Existing drag painting.
            isPaintingExcluded = true;

            paintedCellsDuringDrag.Clear();

            ExcludedCanvas.CaptureMouse();

            PaintExcludedCellAt(e.GetPosition(ExcludedCanvas));

            e.Handled = true;
        }
        private void PaintExcludedCellAt(Point p)
        {
            int cellX;
            int cellY;

            if (!GetExcludedCellAt(p, out cellX, out cellY))
                return;

            int cellsX =
                (motionDetector.analysisWidth +
                 motionDetector.MotionCellSize - 1) /
                 motionDetector.MotionCellSize;

            int index = cellY * cellsX + cellX;

            if (!paintedCellsDuringDrag.Add(index))
                return;

            motionDetector.SetExcludedCell(
                cellX, cellY, paintExcludedValue);

            DrawExcludedCell(
                cellX, cellY, paintExcludedValue);
        }

        //For block selection
        private void PaintExcludedRectangle(int endX, int endY)
        {
            int width = motionDetector.analysisWidth;
            int height = motionDetector.analysisHeight;
            int cellSize = motionDetector.MotionCellSize;

            int cellsX = (width + cellSize - 1) / cellSize;
            int cellsY = (height + cellSize - 1) / cellSize;

            int minX = Math.Min(excludedStartCellX, endX);
            int maxX = Math.Max(excludedStartCellX, endX);

            int minY = Math.Min(excludedStartCellY, endY);
            int maxY = Math.Max(excludedStartCellY, endY);

            paintedCellsDuringDrag.Clear();

            // Restore the previous rectangle if it has been changed.
            if (previousMinX >= 0)
            {
                for (int y = previousMinY; y <= previousMaxY; y++)
                {
                    for (int x = previousMinX; x <= previousMaxX; x++)
                    {
                        // Cells that still lie within the new rectangle
                        // should not be restored.
                        if (x >= minX && x <= maxX &&
                            y >= minY && y <= maxY)
                            continue;

                        motionDetector.SetExcludedCell(
                            x, y, !paintExcludedValue);

                        DrawExcludedCell(
                            x, y, !paintExcludedValue);
                    }
                }
            }
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int index = y * cellsX + x;

                    if (!paintedCellsDuringDrag.Add(index))
                        continue;

                    motionDetector.SetExcludedCell(
                        x, y, paintExcludedValue);

                    DrawExcludedCell(x, y, paintExcludedValue);
                }
            }
            // Save the boundaries of the new rectangle.
            previousMinX = minX;
            previousMaxX = maxX;
            previousMinY = minY;
            previousMaxY = maxY;
        }

        //For block selection
        private bool GetExcludedCellAt(Point p, out int cellX, out int cellY)
        {
            cellX = 0;
            cellY = 0;

            if (motionDetector == null ||
                ExcludedCanvas.ActualWidth <= 0 ||
                ExcludedCanvas.ActualHeight <= 0)
                return false;

            int width = motionDetector.analysisWidth;
            int height = motionDetector.analysisHeight;
            int cellSize = motionDetector.MotionCellSize;

            int x = Math.Max(0, Math.Min(width - 1,
                (int)(p.X * width / ExcludedCanvas.ActualWidth)));

            int y = Math.Max(0, Math.Min(height - 1,
                (int)(p.Y * height / ExcludedCanvas.ActualHeight)));

            cellX = x / cellSize;
            cellY = y / cellSize;

            return true;
        }
        bool isUpAndRunning = false;
        //************************************
        //Location change
        //************************************
        private void Window_LocationChanged(object sender, EventArgs e)
        {
            if (isUpAndRunning)
            {
                timerResizeEnd.Stop();
                timerResizeEnd.Start();
            }

        }

        //************************************
        //Size change
        //************************************
        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (isUpAndRunning)
            {
                //RedrawExcludedCells();
                cameraConfig.Width = (int)Math.Round(Width);
                cameraConfig.Height = (int)Math.Round(Height);
                RedrawMotionCells();
                RedrawExcludedCells();

                timerResizeEnd.Stop();
                timerResizeEnd.Start();
            }

        }

        //************************************
        //Close from Main
        //************************************
        private bool closingApplication = false;
        public void CloseFromApplication()
        {
            closingApplication = true;
            Close();
        }        
        //************************************
        //Window closing
        //************************************
        private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            windowIsClosing = true;

            connectionTimer?.Stop();
            connectionTimer = null;

            axisPtz?.Dispose();
            axisPtz = null;

            dlinkPtz?.Dispose();
            dlinkPtz = null;

            dahuaPtz?.Dispose();
            dahuaPtz = null;

            tapoPtz = null;

            if (reconnectTask != null)
            {
                try
                {
                    await reconnectTask;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("End reconnection: " + ex.Message);
                }
            }
            imageTimer?.Stop();
            imageTimer = null;

            if (!closingApplication)
            {
                // The user closes the camera window
                cameraConfig.WasOpen = false;
            }
            mainWindow.UpdateConfig(cameraConfig, myIndex);
            if (motionDetector != null)
            {
                try
                {
                    motionDetector.SaveExcludedCells(GetMaskFilePath());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Kunde inte spara exkluderingsmasken:\n" +
                        ex.Message);
                }
            }

            if (cameraSource != null)
            {
                cameraSource.ColorFrameReady -=
                    MyCameraSource_ColorFrameReady;

                await cameraSource.StopAsync();
                cameraSource = null;
            }
            myLog.add("Window closing", 0);
        }
        private string GetMaskFilePath()
        {
            string folder = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "CameraMasks");

            Directory.CreateDirectory(folder);

            return System.IO.Path.Combine(
                folder, cameraConfig.Id + ".txt");
        }
        //************************************
        //Update config
        //************************************
        public void UpdateConfigFromWindow()
        {
            if (WindowState == WindowState.Normal)
            {
                cameraConfig.Left = (int)Math.Round(Left);
                cameraConfig.Top = (int)Math.Round(Top);
                cameraConfig.Width = (int)Math.Round(Width);
                cameraConfig.Height = (int)Math.Round(Height);
            }

            cameraConfig.WasOpen = true;
            mainWindow.UpdateConfig(cameraConfig, myIndex);
        }
        //************************************
        //Open image dir
        //************************************
        private void OpenImgDir_Click(object sender, RoutedEventArgs e)
        {
            if (Directory.Exists(snapshotFolder))
            {
                Process.Start(snapshotFolder);
            }
            else if(Directory.Exists(cameraConfig.SaveDirectory))
            {
                Process.Start(cameraConfig.SaveDirectory);
            }
            else
            {
                MessageBox.Show("Directory not exist: " + snapshotFolder);
            }

        }

        //************************************
        //Delete days images in all cams
        //************************************
        private void DelImgs_Click(object sender, RoutedEventArgs e)
        {
            DelImages();
        }
        public void DelImages()
        {
            string actDir = snapshotFolder;
            MotionCanvas.Children.Clear();
            markedCells.Clear();
            maxImageChange = 0;
            nrSavedImages = 0;
            TxtBlSavedImg.Text = "Nr saved: " + nrSavedImages.ToString();
            if (!Directory.Exists(actDir))
            {
                return;
            }
            DirectoryInfo dir = new DirectoryInfo(actDir);
            FileInfo[] files = dir.GetFiles("*.jpg", SearchOption.AllDirectories);
            if (files.Count() > 0)
            {
                try
                {
                    foreach (FileInfo file in files)
                    {
                        file.Delete();
                    }
                    //myCamInfo.NrSavedImg = 0;
                    Directory.Delete(actDir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.ToString());
                }
            }
        }

        //************************************
        //Reset?
        //************************************
        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            MotionCanvas.Children.Clear();
            markedCells.Clear();
            maxImageChange = 0;
        }

        //************************************
        //Set trechhold
        //************************************
        private void ProgressDiff_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            //Take the value from 'diff' and put it into 'mark'
            double MousePosition = e.GetPosition(ProgressDiff).X;
            ProgressMark.Value = SetProgressBarValue(MousePosition);
            motionDetector.ActThreshold = (int)ProgressMark.Value;
            ProgressDiff.ToolTip = "Motion detect level = " + motionDetector.ActThreshold.ToString();
            cameraConfig.Sensitivity = (int)ProgressMark.Value;
            UpdateConfigFromWindow();
        }
        private double SetProgressBarValue(double MousePosition)
        {
            double ratio = MousePosition / ProgressDiff.ActualWidth;
            double ProgressBarValue = ratio * ProgressDiff.Maximum;
            return ProgressBarValue;
        }


        //************************************
        //Use motion check
        //************************************
        private void ChkBoMotion_Checked(object sender, RoutedEventArgs e)
        {
            if (cameraConfig != null)
            {
                if (!cameraConfig.MotionActive)
                {
                    cameraConfig.MotionActive = true;
                }
            }
        }

        //************************************
        //Not use motion check
        //************************************
        private void ChkBoMotion_Unchecked(object sender, RoutedEventArgs e)
        {
            if (cameraConfig != null)
            {
                if (cameraConfig.MotionActive)
                {
                    cameraConfig.MotionActive = false;
                    ProgressDiff.Value = 0;
                }
            }
        }

        private void ExcludedCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            isPaintingExcluded = false;
            paintedCellsDuringDrag.Clear();

            ExcludedCanvas.ReleaseMouseCapture();

            e.Handled = true;

        }

        private void ExcludedCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isPaintingExcluded ||
        e.LeftButton != MouseButtonState.Pressed)
                return;

            PaintExcludedCellAt(e.GetPosition(ExcludedCanvas));

        }

        private void ClearMarkers_Click(object sender, RoutedEventArgs e)
        {
            if (cameraSource == null)
                return;

            // Finish any painting currently in progress.
            isPaintingExcluded = false;
            paintedCellsDuringDrag.Clear();
            ExcludedCanvas.ReleaseMouseCapture();

            // Clear excluded cells in the motion detector.
            motionDetector.ClearExcludedCells();

            // Remove all blue markings.
            ExcludedCanvas.Children.Clear();

        }

        private async void CameraWindow_PreviewKeyDown(
    object sender, KeyEventArgs e)
        {
            if (cameraConfig.CameraType == 0 && axisPtz != null)
            {
                int step = Keyboard.IsKeyDown(Key.LeftShift) ||
                           Keyboard.IsKeyDown(Key.RightShift)
                           ? 2
                           : 10;

                switch (e.Key)
                {
                    case Key.Right:
                        await axisPtz.PanRight(step);
                        e.Handled = true;
                        break;

                    case Key.Left:
                        await axisPtz.PanLeft(step);
                        e.Handled = true;
                        break;

                    case Key.Up:
                        await axisPtz.TiltUp(step);
                        e.Handled = true;
                        break;

                    case Key.Down:
                        await axisPtz.TiltDown(step);
                        e.Handled = true;
                        break;
                }
            }
            else if(cameraConfig.CameraType == 2 && tapoPtz != null)
            {
                switch (e.Key)
                {
                    case Key.Up:
                        await tapoPtz.Move(0, 1);
                        e.Handled = true;
                        break;

                    case Key.Down:
                        await tapoPtz.Move(0, -1);
                        e.Handled = true;
                        break;

                    case Key.Left:
                        await tapoPtz.Move(-1, 0);
                        e.Handled = true;
                        break;

                    case Key.Right:
                        await tapoPtz.Move(1, 0);
                        e.Handled = true;
                        break;
                }
            }
            else if (cameraConfig.CameraType == 5 && dlinkPtz != null)
            {
                int step = Keyboard.IsKeyDown(Key.LeftShift) ||
                           Keyboard.IsKeyDown(Key.RightShift)
                           ? 2
                           : 10;

                switch (e.Key)
                {
                    case Key.Right:
                        await dlinkPtz.PanRight(step);
                        e.Handled = true;
                        break;

                    case Key.Left:
                        await dlinkPtz.PanLeft(step);
                        e.Handled = true;
                        break;

                    case Key.Up:
                        await dlinkPtz.TiltUp(step);
                        e.Handled = true;
                        break;

                    case Key.Down:
                        await dlinkPtz.TiltDown(step);
                        e.Handled = true;
                        break;
                }

            }
            else if (cameraConfig.CameraType == 6 && dahuaPtz != null)
            {
                int step = Keyboard.IsKeyDown(Key.LeftShift) ||
                           Keyboard.IsKeyDown(Key.RightShift)
                           ? 2
                           : 10;

                switch (e.Key)
                {
                    case Key.Right:
                        await dahuaPtz.PanRight(step);
                        e.Handled = true;
                        break;

                    case Key.Left:
                        await dahuaPtz.PanLeft(step);
                        e.Handled = true;
                        break;

                    case Key.Up:
                        await dahuaPtz.TiltUp(step);
                        e.Handled = true;
                        break;

                    case Key.Down:
                        await dahuaPtz.TiltDown(step);
                        e.Handled = true;
                        break;
                }

            }
        }

        private async void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (cameraConfig.CameraType == 0 && axisPtz == null)
            {
                if (e.Delta < 0)
                    await axisPtz.Zoom(-1000);
                else if (e.Delta > 0)
                    await axisPtz.Zoom(1000);

                e.Handled = true;

            }
            else if (cameraConfig.CameraType == 6 && dahuaPtz != null)
            {
                if (e.Delta < 0)
                    await dahuaPtz.ZoomWide();
                else if (e.Delta > 0)
                    await dahuaPtz.ZoomTele();

                e.Handled = true;
            }
        }

        private void Properties_Click(object sender, RoutedEventArgs e)
        {
            OpenProperties();
        }

        private void OpenProperties()
        {
            if (propertiesWindow != null)
            {
                propertiesWindow.Activate();
                return;
            }

            propertiesWindow = new CameraProperties(cameraConfig);

            propertiesWindow.Owner = this;

            bool? result = propertiesWindow.ShowDialog();

            if (result == true && propertiesWindow.UpdatedConfig != null)
            {
                cameraConfig = propertiesWindow.UpdatedConfig;

                // Send the new configuration to MainWindow
                mainWindow.UpdateConfig(cameraConfig, myIndex);
                MessageBox.Show("You need to restart the Camera window to apply changes.");
            }

            propertiesWindow = null;
        }

    }
}
