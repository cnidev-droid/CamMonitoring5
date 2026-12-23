using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace CamMonitoring5
{
    public class UsbCamera
    {
        private IGraphBuilder graphBuilder;
        private IMediaControl mediaControl;

        private IBaseFilter cameraFilter;
        private IBaseFilter nullRenderer;

        private IBaseFilter sampleGrabberFilter;
        private ISampleGrabber sampleGrabber;

        private int frameWidth = 0;
        private int frameHeight = 0;
        private int frameSize = 0;
        public bool Start(string cameraName)
        {
            try
            {
                // Create filter graph
                graphBuilder = (IGraphBuilder)new FilterGraph();

                // Media Control
                mediaControl = (IMediaControl)graphBuilder;

                // Find the camera
                cameraFilter = FindCamera(cameraName);

                if (cameraFilter == null)
                    return false;

                // Place the camera in the graph.
                int hr = graphBuilder.AddFilter(
                    cameraFilter,
                    cameraName);

                if (hr != 0)
                    return false;

                // Create Sample Grabber
                sampleGrabberFilter =
                    (IBaseFilter)new SampleGrabber();

                sampleGrabber =
                    (ISampleGrabber)sampleGrabberFilter;

                // Enable buffering
                hr = sampleGrabber.SetOneShot(false);
                if (hr != 0)
                    return false;

                hr = sampleGrabber.SetBufferSamples(true);
                if (hr != 0)
                    return false;

                // Add the Sample Grabber to the graph
                hr = graphBuilder.AddFilter(
                    sampleGrabberFilter,
                    "Sample Grabber");

                if (hr != 0)
                    return false;

                // Create Null Renderer
                nullRenderer =
                    (IBaseFilter)new NullRenderer();

                hr = graphBuilder.AddFilter(
                    nullRenderer,
                    "Null Renderer");

                if (hr != 0)
                    return false;

                // Build the graph
                ICaptureGraphBuilder2 captureBuilder =
                    (ICaptureGraphBuilder2)new CaptureGraphBuilder2();

                hr = captureBuilder.SetFiltergraph(graphBuilder);

                if (hr != 0)
                    return false;

                Guid category =
                    new Guid("FB6C4281-0353-11D1-905F-0000C0CC16BA");

                Guid mediaType =
                    new Guid("73646976-0000-0010-8000-00AA00389B71");

                hr = captureBuilder.RenderStream(
                    ref category,
                    ref mediaType,
                    cameraFilter,
                    sampleGrabberFilter,
                    nullRenderer);

                if (hr != 0)
                {
                    System.Diagnostics.Debug.WriteLine(
                        "RenderStream = 0x" + hr.ToString("X8"));

                    Marshal.ReleaseComObject(captureBuilder);
                    return false;
                }

                System.Diagnostics.Debug.WriteLine(
                    "RenderStream = 0x" + hr.ToString("X8"));

                hr = mediaControl.Run();

                System.Diagnostics.Debug.WriteLine(
                    "Run = 0x" + hr.ToString("X8"));

                Marshal.ReleaseComObject(captureBuilder);

                return hr >= 0;
            }
            catch (Exception ex)
            {
                string str = ex.Message;
                Stop();
                return false;
            }
        }

        public int GetCurrentBufferSize()
        {
            if (sampleGrabber == null)
                return -1;

            int bufferSize = 0;

            int hr = sampleGrabber.GetCurrentBuffer(
                ref bufferSize,
                IntPtr.Zero);

            System.Diagnostics.Debug.WriteLine(
                "GetCurrentBuffer = 0x" + hr.ToString("X8") +
                ", Size = " + bufferSize);

            if (hr != 0)
                return -1;

            return bufferSize;
        }

        public byte[] GetCurrentBuffer()
        {
            if (sampleGrabber == null)
                return null;

            int bufferSize = 0;

            int hr = sampleGrabber.GetCurrentBuffer(
                ref bufferSize,
                IntPtr.Zero);

            if (hr != 0 || bufferSize <= 0)
                return null;

            byte[] buffer = new byte[bufferSize];

            IntPtr pBuffer = Marshal.AllocCoTaskMem(bufferSize);

            try
            {
                hr = sampleGrabber.GetCurrentBuffer(
                    ref bufferSize,
                    pBuffer);

                if (hr != 0)
                    return null;

                Marshal.Copy(
                    pBuffer,
                    buffer,
                    0,
                    bufferSize);

                return buffer;
            }
            finally
            {
                Marshal.FreeCoTaskMem(pBuffer);
            }
        }
        public void Stop()
        {
            if (mediaControl != null)
            {
                try
                {
                    int hr = mediaControl.Stop();

                    System.Diagnostics.Debug.WriteLine(
                        "mediaControl.Stop() = 0x" + hr.ToString("X8"));
                }
                catch
                {
                }
            }

            if (graphBuilder != null && cameraFilter != null)
            {
                try
                {
                    int hr = graphBuilder.RemoveFilter(cameraFilter);

                    System.Diagnostics.Debug.WriteLine(
                        "RemoveFilter() = 0x" + hr.ToString("X8"));
                }
                catch
                {
                }
            }

            if (mediaControl != null)
            {
                Marshal.ReleaseComObject(mediaControl);
                mediaControl = null;
            }

            if (cameraFilter != null)
            {
                Marshal.ReleaseComObject(cameraFilter);
                cameraFilter = null;
            }

            if (nullRenderer != null)
            {
                Marshal.ReleaseComObject(nullRenderer);
                nullRenderer = null;
            }

            if (graphBuilder != null)
            {
                Marshal.ReleaseComObject(graphBuilder);
                graphBuilder = null;
            }
        }

        private IBaseFilter FindCamera(string cameraName)
        {
            ICreateDevEnum devEnum =
                (ICreateDevEnum)new CreateDevEnum();

            IEnumMoniker enumMoniker = null;

            try
            {
                Guid category =
                    CLSID_VideoInputDeviceCategory;

                int hr = devEnum.CreateClassEnumerator(
                    ref category,
                    out enumMoniker,
                    0);

                if (hr != 0 || enumMoniker == null)
                    return null;

                IMoniker[] monikers = new IMoniker[1];

                while (enumMoniker.Next(
                    1,
                    monikers,
                    IntPtr.Zero) == 0)
                {
                    IMoniker moniker = monikers[0];

                    string name = GetFriendlyName(moniker);

                    if (string.Equals(
                        name,
                        cameraName,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        object obj;
                        Guid iid = typeof(IBaseFilter).GUID;

                        moniker.BindToObject(
                            null,
                            null,
                            ref iid,
                            out obj);

                        Marshal.ReleaseComObject(moniker);

                        return (IBaseFilter)obj;
                    }

                    Marshal.ReleaseComObject(moniker);
                    monikers[0] = null;
                }

                return null;
            }
            finally
            {
                if (enumMoniker != null)
                    Marshal.ReleaseComObject(enumMoniker);

                Marshal.ReleaseComObject(devEnum);
            }
        }

        private string GetFriendlyName(IMoniker moniker)
        {
            IPropertyBag propertyBag = null;

            try
            {
                object bagObject;
                Guid iid =
                    new Guid("55272A00-42CB-11CE-8135-00AA004BB851");

                moniker.BindToStorage(
                    null,
                    null,
                    ref iid,
                    out bagObject);

                propertyBag = (IPropertyBag)bagObject;

                object value;

                propertyBag.Read(
                    "FriendlyName",
                    out value,
                    IntPtr.Zero);

                return value as string;
            }
            finally
            {
                if (propertyBag != null)
                    Marshal.ReleaseComObject(propertyBag);
            }
        }

        public object CameraFilter
        {
            get { return cameraFilter; }
        }

        public void TestMediaType()
        {
            if (sampleGrabber == null)
            {
                System.Diagnostics.Debug.WriteLine("sampleGrabber is null.");
                return;
            }

            int size = Marshal.SizeOf(typeof(AMMediaType));
            IntPtr pMediaType = Marshal.AllocCoTaskMem(size);

            try
            {
                int hr = sampleGrabber.GetConnectedMediaType(pMediaType);

                System.Diagnostics.Debug.WriteLine(
                    "GetConnectedMediaType = 0x" + hr.ToString("X8"));

                if (hr != 0)
                    return;

                AMMediaType mt =
                    (AMMediaType)Marshal.PtrToStructure(
                        pMediaType,
                        typeof(AMMediaType));

                System.Diagnostics.Debug.WriteLine(
                    "MajorType = " + mt.majorType);

                System.Diagnostics.Debug.WriteLine(
                    "SubType  = " + mt.subType);

                System.Diagnostics.Debug.WriteLine(
                    "FormatType = " + mt.formatType);

                System.Diagnostics.Debug.WriteLine(
                    "FormatSize = " + mt.formatSize);

                if (mt.formatPtr != IntPtr.Zero &&
    mt.formatSize >= Marshal.SizeOf(typeof(VIDEOINFOHEADER)))
                {
                    VIDEOINFOHEADER vih =
                        (VIDEOINFOHEADER)Marshal.PtrToStructure(
                            mt.formatPtr,
                            typeof(VIDEOINFOHEADER));

                    System.Diagnostics.Debug.WriteLine(
                        "Width  = " + vih.bmiHeader.biWidth);

                    System.Diagnostics.Debug.WriteLine(
                        "Height = " + vih.bmiHeader.biHeight);

                    System.Diagnostics.Debug.WriteLine(
                        "BitCount = " + vih.bmiHeader.biBitCount);

                    System.Diagnostics.Debug.WriteLine(
                        "Compression = 0x" +
                        vih.bmiHeader.biCompression.ToString("X8"));

                    System.Diagnostics.Debug.WriteLine(
                        "SizeImage = " + vih.bmiHeader.biSizeImage);

                    System.Diagnostics.Debug.WriteLine(
                        "AvgTimePerFrame = " + vih.AvgTimePerFrame);

                    frameWidth = vih.bmiHeader.biWidth;
                    frameHeight = Math.Abs(vih.bmiHeader.biHeight);
                    frameSize = vih.bmiHeader.biSizeImage;
                }

            }
            finally
            {
                Marshal.FreeCoTaskMem(pMediaType);
            }
        }

        public Bitmap GetCurrentBitmap()
        {
            byte[] yuy2 = GetCurrentBuffer();

            if (yuy2 == null)
                return null;

            if (frameWidth <= 0 || frameHeight <= 0)
                return null;

            Bitmap bmp = new Bitmap(
                frameWidth,
                frameHeight,
                System.Drawing.Imaging.PixelFormat.Format24bppRgb);

            BitmapData data = bmp.LockBits(
                new Rectangle(0, 0, frameWidth, frameHeight),
                ImageLockMode.WriteOnly,
                System.Drawing.Imaging.PixelFormat.Format24bppRgb);

            try
            {
                int stride = data.Stride;

                for (int y = 0; y < frameHeight; y++)
                {
                    int src = y * frameWidth * 2;
                    int dst = y * stride;

                    for (int x = 0; x < frameWidth; x += 2)
                    {
                        int y0 = yuy2[src++];
                        int u = yuy2[src++];
                        int y1 = yuy2[src++];
                        int v = yuy2[src++];

                        int c0 = y0 - 16;
                        int c1 = y1 - 16;
                        int d = u - 128;
                        int e = v - 128;

                        int r0 = (298 * c0 + 409 * e + 128) >> 8;
                        int g0 = (298 * c0 - 100 * d - 208 * e + 128) >> 8;
                        int b0 = (298 * c0 + 516 * d + 128) >> 8;

                        int r1 = (298 * c1 + 409 * e + 128) >> 8;
                        int g1 = (298 * c1 - 100 * d - 208 * e + 128) >> 8;
                        int b1 = (298 * c1 + 516 * d + 128) >> 8;

                        int p0 = dst + x * 3;
                        int p1 = p0 + 3;

                        Marshal.WriteByte(data.Scan0, p0, (byte)Math.Max(0, Math.Min(255, b0)));
                        Marshal.WriteByte(data.Scan0, p0 + 1, (byte)Math.Max(0, Math.Min(255, g0)));
                        Marshal.WriteByte(data.Scan0, p0 + 2, (byte)Math.Max(0, Math.Min(255, r0)));

                        Marshal.WriteByte(data.Scan0, p1, (byte)Math.Max(0, Math.Min(255, b1)));
                        Marshal.WriteByte(data.Scan0, p1 + 1, (byte)Math.Max(0, Math.Min(255, g1)));
                        Marshal.WriteByte(data.Scan0, p1 + 2, (byte)Math.Max(0, Math.Min(255, r1)));
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            return bmp;
        }
        // ---------------------------------------------------------
        // DirectShow GUID
        // ---------------------------------------------------------

        private static readonly Guid
            CLSID_VideoInputDeviceCategory =
            new Guid(
                "860BB310-5D01-11D0-BD3B-00A0C911CE86");

        private static readonly Guid PinCategory_Capture =
    new Guid("FB6C4281-0353-11D1-905F-0000C0CC16BA");

        private static readonly Guid MediaType_Video =
            new Guid("73646976-0000-0010-8000-00AA00389B71");
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AMMediaType
    {
        public Guid majorType;
        public Guid subType;

        [MarshalAs(UnmanagedType.Bool)]
        public bool fixedSizeSamples;

        [MarshalAs(UnmanagedType.Bool)]
        public bool temporalCompression;

        public int sampleSize;

        public Guid formatType;

        public IntPtr unkPtr;

        public int formatSize;

        public IntPtr formatPtr;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VIDEOINFOHEADER
    {
        public RECT rcSource;
        public RECT rcTarget;
        public int dwBitRate;
        public int dwBitErrorRate;
        public long AvgTimePerFrame;
        public BITMAPINFOHEADER bmiHeader;
    }
    // =============================================================
    // DirectShow COM interfaces
    // =============================================================

    [ComImport]
    [Guid("E436EBB3-524F-11CE-9F53-0020AF0BA770")]
    internal class FilterGraph
    {
    }

    [ComImport]
    [Guid("6B652FFF-11FE-4FCE-92AD-0266B5D7C78F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISampleGrabber
    {
        int SetOneShot(bool OneShot);

        int SetMediaType(IntPtr pType);

        int GetConnectedMediaType(IntPtr pType);

        int SetBufferSamples(bool BufferThem);

        int GetCurrentBuffer(ref int pBufferSize, IntPtr pBuffer);

        int GetCurrentSample(IntPtr ppSample);

        int SetCallback(IntPtr pCallback, int WhichMethodToCallback);
    }

    [ComImport]
    [Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IGraphBuilder
    {
        int AddFilter(
            [MarshalAs(UnmanagedType.Interface)]
            IBaseFilter pFilter,
            [MarshalAs(UnmanagedType.LPWStr)]
            string pName);

        int RemoveFilter(
            [MarshalAs(UnmanagedType.Interface)]
            IBaseFilter pFilter);
    }


    [ComImport]
    [Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMediaControl
    {
        // IDispatch
        int GetTypeInfoCount(
            out int pctinfo);

        int GetTypeInfo(
            int iTInfo,
            int lcid,
            out IntPtr ppTInfo);

        int GetIDsOfNames(
            ref Guid riid,
            [MarshalAs(UnmanagedType.LPWStr)]
        string[] rgszNames,
            int cNames,
            int lcid,
            IntPtr rgDispId);

        int Invoke(
            int dispIdMember,
            ref Guid riid,
            int lcid,
            short wFlags,
            IntPtr pDispParams,
            IntPtr pVarResult,
            IntPtr pExcepInfo,
            IntPtr puArgErr);

        // IMediaControl
        int Run();

        int Pause();

        int Stop();

        int GetState(
            int msTimeout,
            out int state);

        int RenderFile(
            [MarshalAs(UnmanagedType.BStr)]
        string strFilename);

        int AddSourceFilter(
            [MarshalAs(UnmanagedType.BStr)]
        string strFilename,
            [MarshalAs(UnmanagedType.BStr)]
        string strFilterName,
            out IBaseFilter ppFilter);

        int get_FilterCollection(
            out IntPtr ppUnk);

        int get_RegFilterCollection(
            out IntPtr ppUnk);

        int StopWhenReady();
    }

    [ComImport]
    [Guid("93E5A4E0-2D50-11D2-ABFA-00A0C9C6E38D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICaptureGraphBuilder2
    {
        int SetFiltergraph(
            [MarshalAs(UnmanagedType.Interface)]
        IGraphBuilder pfg);

        int GetFiltergraph(
            [MarshalAs(UnmanagedType.Interface)]
        out IGraphBuilder ppfg);

        int SetOutputFileName(
            ref Guid pType,
            [MarshalAs(UnmanagedType.LPWStr)] string lpstrFile,
            out IBaseFilter ppbf,
            out IntPtr ppSink);

        int FindInterface(
            IntPtr pCategory,
            IntPtr pType,
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pf,
            ref Guid riid,
            out IntPtr ppint);

        int RenderStream(
            ref Guid pCategory,
            ref Guid pType,
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pSource,
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pfCompressor,
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pfRenderer);

        int ControlStream(
            ref Guid pCategory,
            ref Guid pType,
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pFilter,
            IntPtr pstart,
            IntPtr pstop,
            short wStartCookie,
            short wStopCookie,
            int dwFlags);

        int AllocCapFile(
            [MarshalAs(UnmanagedType.LPWStr)] string lpstrFile,
            long dwlSize);

        int CopyCaptureFile(
            [MarshalAs(UnmanagedType.LPWStr)] string lpwstrOld,
            [MarshalAs(UnmanagedType.LPWStr)] string lpwstrNew,
            int fAllowEscaping,
            IntPtr pCallback);

        int FindPin(
            [MarshalAs(UnmanagedType.Interface)] IBaseFilter pf,
            int pindir,
            IntPtr pCategory,
            IntPtr pType,
            bool fUnconnected,
            int zero,
            out IntPtr ppPin);
    }
    [ComImport]
    [Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IBaseFilter
    {
    }


    [ComImport]
    [Guid("29840822-5B84-11D0-BD3B-00A0C911CE86")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICreateDevEnum
    {
        int CreateClassEnumerator(
            ref Guid pType,
            out IEnumMoniker ppEnumMoniker,
            int dwFlags);
    }


    [ComImport]
    [Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86")]
    internal class CreateDevEnum
    {
    }


    [ComImport]
    [Guid("55272A00-42CB-11CE-8135-00AA004BB851")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyBag
    {
        int Read(
            [MarshalAs(UnmanagedType.LPWStr)]
            string propName,

            [MarshalAs(UnmanagedType.Struct)]
            out object value,

            IntPtr errorLog);

        int Write(
            [MarshalAs(UnmanagedType.LPWStr)]
            string propName,

            [MarshalAs(UnmanagedType.Struct)]
            ref object value);
    }

    [ComImport]
    [Guid("C1F400A4-3F08-11D3-9F0B-006008039E37")]
    internal class NullRenderer
    {
    }

    [ComImport]
    [Guid("BF87B6E1-8C27-11D0-B3F0-00AA003761C5")]
    internal class CaptureGraphBuilder2
    {
    }

    [ComImport]
    [Guid("C1F400A0-3F08-11D3-9F0B-006008039E37")]
    [ClassInterface(ClassInterfaceType.None)]
    internal class SampleGrabber
    {
    }
}
