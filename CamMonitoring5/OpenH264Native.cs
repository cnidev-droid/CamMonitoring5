using System;
using System.Runtime.InteropServices;

namespace CamMonitoring5
{
    public static class OpenH264Native
    {
        [DllImport(
            "OpenH264Wrapper.dll",
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Unicode)]
        public static extern IntPtr OpenDecoder(string dllPath);

        [DllImport(
            "OpenH264Wrapper.dll",
            CallingConvention = CallingConvention.Cdecl)]
        public static extern void CloseDecoder(IntPtr decoder);

        [DllImport(
            "OpenH264Wrapper.dll",
            CallingConvention = CallingConvention.Cdecl)]
                    public static extern int DecodeFrame(
            IntPtr decoder,
            byte[] h264Data,
            int h264Length,
            byte[] output,
            int outputCapacity,
            out int width,
            out int height);

        [DllImport(
            "OpenH264Wrapper.dll",
            CallingConvention = CallingConvention.Cdecl)]
                public static extern int ConvertI420ToBgra(
            byte[] yuvData,
            int width,
            int height,
            byte[] bgraData,
            int outputCapacity);

        [DllImport(
    "OpenH264Wrapper.dll",
    CallingConvention = CallingConvention.Cdecl)]
        public static extern int ConvertI420ToBgraScaled(
            byte[] yuvData,
            int sourceWidth,
            int sourceHeight,
            byte[] bgraData,
            int outputCapacity,
            int targetWidth,
            int targetHeight);


        [DllImport("OpenH264Wrapper.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int ConvertI420ToRgbScaled(
            byte[] yuvData,
            int sourceWidth,
            int sourceHeight,
            byte[] rgbData,
            int outputCapacity,
            int targetWidth,
            int targetHeight);

    }
}