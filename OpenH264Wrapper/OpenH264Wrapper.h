#pragma once

#ifdef OPENH264WRAPPER_EXPORTS
#define OPENH264_API __declspec(dllexport)
#else
#define OPENH264_API __declspec(dllimport)
#endif

extern "C"
{
    OPENH264_API void* OpenDecoder(const wchar_t* dllPath);

    OPENH264_API void CloseDecoder(void* decoder);

    OPENH264_API int DecodeFrame(
        void* decoder,
        const unsigned char* h264Data,
        int h264Length,
        unsigned char* output,
        int outputCapacity,
        int* width,
        int* height);

    OPENH264_API int ConvertI420ToBgra(
        const unsigned char* yuvData,
        int width,
        int height,
        unsigned char* bgraData,
        int outputCapacity);

    OPENH264_API int ConvertI420ToBgraScaled(
        const unsigned char* yuvData,
        int sourceWidth,
        int sourceHeight,
        unsigned char* bgraData,
        int outputCapacity,
        int targetWidth,
        int targetHeight);

    OPENH264_API int ConvertI420ToRgbScaled(
        const unsigned char* yuvData,
        int sourceWidth,
        int sourceHeight,
        unsigned char* rgbData,
        int outputCapacity,
        int targetWidth,
        int targetHeight);

}