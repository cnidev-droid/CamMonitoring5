using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CamMonitoring5
{

    //Koppla det mot C++

    //med skalering
    public static class YuvConverter
    {
        private static byte[] bgraBuffer;

        public static BitmapSource ToBitmapSource(
            byte[] yuvData,
            int sourceWidth,
            int sourceHeight,
            int targetWidth,
            int targetHeight)
        {
            if (yuvData == null)
                throw new ArgumentNullException(nameof(yuvData));

            if (targetWidth <= 0 || targetHeight <= 0)
                throw new ArgumentException("Invalid target dimensions.");

            int outputStride = targetWidth * 4;
            int outputSize = outputStride * targetHeight;

            if (bgraBuffer == null || bgraBuffer.Length < outputSize)
                bgraBuffer = new byte[outputSize];

            int result = OpenH264Native.ConvertI420ToBgraScaled(
                yuvData,
                sourceWidth,
                sourceHeight,
                bgraBuffer,
                bgraBuffer.Length,
                targetWidth,
                targetHeight);

            if (result != 1)
            {
                //throw new Exception("YUV conversion failed: " + result);
                throw new Exception(
                        "YUV conversion failed: " + result +
                        " Source: " + sourceWidth + "x" + sourceHeight +
                        " Target: " + targetWidth + "x" + targetHeight);
            }

            BitmapSource bitmap = BitmapSource.Create(
                targetWidth,
                targetHeight,
                96,
                96,
                PixelFormats.Bgra32,
                null,
                bgraBuffer,
                outputStride);

            bitmap.Freeze();

            return bitmap;
        }

        public static byte[] ToRgb24(
    byte[] yuvData,
    int sourceWidth,
    int sourceHeight,
    int targetWidth,
    int targetHeight)
        {
            if (yuvData == null)
                throw new ArgumentNullException(nameof(yuvData));

            if (targetWidth <= 0 || targetHeight <= 0)
                throw new ArgumentException("Invalid target dimensions.");

            int outputStride = targetWidth * 3;
            int outputSize = outputStride * targetHeight;

            // Create a new buffer for every frame.
            byte[] rgbBuffer = new byte[outputSize];

            int result = OpenH264Native.ConvertI420ToRgbScaled(
                yuvData,
                sourceWidth,
                sourceHeight,
                rgbBuffer,
                rgbBuffer.Length,
                targetWidth,
                targetHeight);

            if (result != 1)
            {
                throw new Exception(
                    "RGB conversion failed: " + result +
                    " Source: " + sourceWidth + "x" + sourceHeight +
                    " Target: " + targetWidth + "x" + targetHeight);
            }

            return rgbBuffer;
        }
    }

}