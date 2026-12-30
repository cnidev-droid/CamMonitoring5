#include "pch.h"
#include "OpenH264Wrapper.h"
#include "wels/codec_api.h"
#include <cstring>

#include <Windows.h>

struct DecoderHandle
{
    HMODULE module;
    ISVCDecoder* decoder;

    typedef long(__cdecl* CreateDecoderFunc)(ISVCDecoder**);
    typedef void(__cdecl* DestroyDecoderFunc)(ISVCDecoder*);

    DestroyDecoderFunc destroyDecoder;
};

void* OpenDecoder(const wchar_t* dllPath)
{
    if (dllPath == nullptr)
        return nullptr;

    DecoderHandle* handle = new DecoderHandle();

    handle->module = LoadLibraryW(dllPath);

    if (handle->module == nullptr)
    {
        delete handle;
        return nullptr;
    }

    auto createDecoder = reinterpret_cast<DecoderHandle::CreateDecoderFunc>(
        GetProcAddress(handle->module, "WelsCreateDecoder"));

    handle->destroyDecoder = reinterpret_cast<DecoderHandle::DestroyDecoderFunc>(
        GetProcAddress(handle->module, "WelsDestroyDecoder"));

    if (createDecoder == nullptr || handle->destroyDecoder == nullptr)
    {
        FreeLibrary(handle->module);
        delete handle;
        return nullptr;
    }

    handle->decoder = nullptr;

    if (createDecoder(&handle->decoder) != 0 || handle->decoder == nullptr)
    {
        FreeLibrary(handle->module);
        delete handle;
        return nullptr;
    }

    SDecodingParam parameters = {};

    parameters.sVideoProperty.eVideoBsType = VIDEO_BITSTREAM_AVC;

    if (handle->decoder->Initialize(&parameters) != 0)
    {
        handle->destroyDecoder(handle->decoder);
        FreeLibrary(handle->module);
        delete handle;
        return nullptr;
    }

    return handle;
}

/*
Return values
1  En komplett bild har avkodats
0  Ingen komplett bild tillgänglig ännu
-1 Ogiltiga parametrar
-2 Avkodnings- eller bilddatafel
-3 Output-bufferten är för liten
*/

int DecodeFrame(
    void* decoder,
    const unsigned char* h264Data,
    int h264Length,
    unsigned char* output,
    int outputCapacity,
    int* width,
    int* height)
{
    if (decoder == nullptr ||
        h264Data == nullptr ||
        h264Length <= 0 ||
        output == nullptr ||
        width == nullptr ||
        height == nullptr)
    {
        return -1;
    }

    *width = 0;
    *height = 0;

    DecoderHandle* handle =
        static_cast<DecoderHandle*>(decoder);

    unsigned char* planes[3] = { nullptr, nullptr, nullptr };

    SBufferInfo bufferInfo = {};

    DECODING_STATE state = handle->decoder->DecodeFrameNoDelay(
        h264Data,
        h264Length,
        planes,
        &bufferInfo);

    // No complete decoded frame is available yet.
    if (bufferInfo.iBufferStatus != 1)
        return 0;

    int w = bufferInfo.UsrData.sSystemBuffer.iWidth;
    int h = bufferInfo.UsrData.sSystemBuffer.iHeight;

    int strideY = bufferInfo.UsrData.sSystemBuffer.iStride[0];
    int strideUV = bufferInfo.UsrData.sSystemBuffer.iStride[1];

    *width = w;
    *height = h;

    if (w <= 0 || h <= 0 || (w & 1) || (h & 1))
        return -2;

    int requiredSize = w * h * 3 / 2;

    if (outputCapacity < requiredSize)
        return -3;

    if (planes[0] == nullptr ||
        planes[1] == nullptr ||
        planes[2] == nullptr)
    {
        return -2;
    }

    // Copy Y plane.
    for (int y = 0; y < h; y++)
    {
        memcpy(
            output + y * w,
            planes[0] + y * strideY,
            w);
    }

    int ySize = w * h;
    int chromaWidth = w / 2;
    int chromaHeight = h / 2;

    // Copy U plane.
    for (int y = 0; y < chromaHeight; y++)
    {
        memcpy(
            output + ySize + y * chromaWidth,
            planes[1] + y * strideUV,
            chromaWidth);
    }

    // Copy V plane.
    int uSize = chromaWidth * chromaHeight;

    for (int y = 0; y < chromaHeight; y++)
    {
        memcpy(
            output + ySize + uSize + y * chromaWidth,
            planes[2] + y * strideUV,
            chromaWidth);
    }

    return 1;
}

void CloseDecoder(void* decoder)
{
    if (decoder == nullptr)
        return;

    DecoderHandle* handle = static_cast<DecoderHandle*>(decoder);

    handle->decoder->Uninitialize();
    handle->destroyDecoder(handle->decoder);

    FreeLibrary(handle->module);

    delete handle;
}

/*
int ConvertI420ToBgra(
    const unsigned char* yuvData,
    int width,
    int height,
    unsigned char* bgraData,
    int outputCapacity)
{
    if (yuvData == nullptr || bgraData == nullptr)
        return -1;

    if (width <= 0 || height <= 0 ||
        (width & 1) != 0 || (height & 1) != 0)
        return -1;

    int ySize = width * height;
    int uvSize = ySize / 4;
    int requiredSize = ySize * 4;

    if (outputCapacity < requiredSize)
        return -2;

    const unsigned char* yPlane = yuvData;
    const unsigned char* uPlane = yuvData + ySize;
    const unsigned char* vPlane = yuvData + ySize + uvSize;

    for (int y = 0; y < height; y++)
    {
        const unsigned char* yRow = yPlane + y * width;
        const unsigned char* uRow = uPlane + (y / 2) * (width / 2);
        const unsigned char* vRow = vPlane + (y / 2) * (width / 2);

        unsigned char* dst = bgraData + y * width * 4;

        for (int x = 0; x < width; x++)
        {
            int Y = yRow[x] - 16;
            int U = uRow[x / 2] - 128;
            int V = vRow[x / 2] - 128;

            if (Y < 0)
                Y = 0;

            int r = (298 * Y + 409 * V + 128) >> 8;
            int g = (298 * Y - 100 * U - 208 * V + 128) >> 8;
            int b = (298 * Y + 516 * U + 128) >> 8;

            if (r < 0) r = 0;
            if (r > 255) r = 255;

            if (g < 0) g = 0;
            if (g > 255) g = 255;

            if (b < 0) b = 0;
            if (b > 255) b = 255;

            dst[x * 4] = (unsigned char)b;
            dst[x * 4 + 1] = (unsigned char)g;
            dst[x * 4 + 2] = (unsigned char)r;
            dst[x * 4 + 3] = 255;
        }
    }

    return 1;
}
*/

//Optimerig
//
int ConvertI420ToBgra(
    const unsigned char* yuvData,
    int width,
    int height,
    unsigned char* bgraData,
    int outputCapacity)
{
    if (yuvData == nullptr || bgraData == nullptr)
        return -1;

    if (width <= 0 || height <= 0 ||
        (width & 1) != 0 || (height & 1) != 0)
        return -1;

    size_t ySize = (size_t)width * height;
    size_t uvSize = ySize / 4;
    size_t requiredSize = ySize * 4;

    if (outputCapacity < 0 ||
        (size_t)outputCapacity < requiredSize)
        return -2;

    const unsigned char* yPlane = yuvData;
    const unsigned char* uPlane = yuvData + ySize;
    const unsigned char* vPlane = yuvData + ySize + uvSize;

    for (int y = 0; y < height; y++)
    {
        const unsigned char* yRow = yPlane + (size_t)y * width;

        const unsigned char* uRow =
            uPlane + (size_t)(y / 2) * (width / 2);

        const unsigned char* vRow =
            vPlane + (size_t)(y / 2) * (width / 2);

        unsigned char* dst =
            bgraData + (size_t)y * width * 4;

        for (int x = 0; x < width; x += 2)
        {
            int U = uRow[x / 2] - 128;
            int V = vRow[x / 2] - 128;

            int uvR = 409 * V;
            int uvG = -100 * U - 208 * V;
            int uvB = 516 * U;

            // First pixel
            int Y1 = yRow[x] - 16;
            if (Y1 < 0) Y1 = 0;

            int r1 = (298 * Y1 + uvR + 128) >> 8;
            int g1 = (298 * Y1 + uvG + 128) >> 8;
            int b1 = (298 * Y1 + uvB + 128) >> 8;

            // Second pixel
            int Y2 = yRow[x + 1] - 16;
            if (Y2 < 0) Y2 = 0;

            int r2 = (298 * Y2 + uvR + 128) >> 8;
            int g2 = (298 * Y2 + uvG + 128) >> 8;
            int b2 = (298 * Y2 + uvB + 128) >> 8;

            // Clamp and store first pixel
            if (r1 < 0) r1 = 0;
            if (r1 > 255) r1 = 255;
            if (g1 < 0) g1 = 0;
            if (g1 > 255) g1 = 255;
            if (b1 < 0) b1 = 0;
            if (b1 > 255) b1 = 255;

            dst[x * 4] = (unsigned char)b1;
            dst[x * 4 + 1] = (unsigned char)g1;
            dst[x * 4 + 2] = (unsigned char)r1;
            dst[x * 4 + 3] = 255;

            // Clamp and store second pixel
            if (r2 < 0) r2 = 0;
            if (r2 > 255) r2 = 255;
            if (g2 < 0) g2 = 0;
            if (g2 > 255) g2 = 255;
            if (b2 < 0) b2 = 0;
            if (b2 > 255) b2 = 255;

            dst[x * 4 + 4] = (unsigned char)b2;
            dst[x * 4 + 5] = (unsigned char)g2;
            dst[x * 4 + 6] = (unsigned char)r2;
            dst[x * 4 + 7] = 255;
        }
    }

    return 1;
}

//Scalering mellan Full upplösning (2560*1440 Tapo C 220) HD 1280*720 Låg 640*360
int ConvertI420ToBgraScaled(
    const unsigned char* yuvData,
    int sourceWidth,
    int sourceHeight,
    unsigned char* bgraData,
    int outputCapacity,
    int targetWidth,
    int targetHeight)
{
    if (yuvData == nullptr || bgraData == nullptr)
        return -1;

    if (sourceWidth <= 0 || sourceHeight <= 0 ||
        targetWidth <= 0 || targetHeight <= 0)
        return -1;

    if ((sourceWidth & 1) != 0 || (sourceHeight & 1) != 0 ||
        (targetWidth & 1) != 0 || (targetHeight & 1) != 0)
        return -1;

    if (targetWidth > sourceWidth || targetHeight > sourceHeight)
        return -1;

    size_t sourceYSize = (size_t)sourceWidth * sourceHeight;
    size_t sourceUvSize = sourceYSize / 4;
    size_t outputSize = (size_t)targetWidth * targetHeight * 4;

    if (outputCapacity < 0 || (size_t)outputCapacity < outputSize)
        return -2;

    const unsigned char* yPlane = yuvData;
    const unsigned char* uPlane = yuvData + sourceYSize;
    const unsigned char* vPlane = yuvData + sourceYSize + sourceUvSize;

    for (int y = 0; y < targetHeight; y++)
    {
        int sourceY = (int)((long long)y * sourceHeight / targetHeight);

        const unsigned char* yRow =
            yPlane + (size_t)sourceY * sourceWidth;

        const unsigned char* uRow =
            uPlane + (size_t)(sourceY / 2) * (sourceWidth / 2);

        const unsigned char* vRow =
            vPlane + (size_t)(sourceY / 2) * (sourceWidth / 2);

        unsigned char* dst =
            bgraData + (size_t)y * targetWidth * 4;

        for (int x = 0; x < targetWidth; x++)
        {
            int sourceX = (int)((long long)x * sourceWidth / targetWidth);

            int Y = yRow[sourceX] - 16;
            int U = uRow[sourceX / 2] - 128;
            int V = vRow[sourceX / 2] - 128;

            if (Y < 0) Y = 0;

            int r = (298 * Y + 409 * V + 128) >> 8;
            int g = (298 * Y - 100 * U - 208 * V + 128) >> 8;
            int b = (298 * Y + 516 * U + 128) >> 8;

            if (r < 0) r = 0;
            if (r > 255) r = 255;
            if (g < 0) g = 0;
            if (g > 255) g = 255;
            if (b < 0) b = 0;
            if (b > 255) b = 255;

            dst[x * 4] = (unsigned char)b;
            dst[x * 4 + 1] = (unsigned char)g;
            dst[x * 4 + 2] = (unsigned char)r;
            dst[x * 4 + 3] = 255;
        }
    }

    return 1;
}

// Convert I420 to scaled RGB24.
int ConvertI420ToRgbScaled(
    const unsigned char* yuvData,
    int sourceWidth,
    int sourceHeight,
    unsigned char* rgbData,
    int outputCapacity,
    int targetWidth,
    int targetHeight)
{
    if (yuvData == nullptr || rgbData == nullptr)
        return -1;

    if (sourceWidth <= 0 || sourceHeight <= 0 ||
        targetWidth <= 0 || targetHeight <= 0)
        return -1;

    if ((sourceWidth & 1) != 0 || (sourceHeight & 1) != 0 ||
        (targetWidth & 1) != 0 || (targetHeight & 1) != 0)
        return -1;

    if (targetWidth > sourceWidth || targetHeight > sourceHeight)
        return -1;

    size_t sourceYSize = (size_t)sourceWidth * sourceHeight;
    size_t sourceUvSize = sourceYSize / 4;
    size_t outputSize = (size_t)targetWidth * targetHeight * 3;

    if (outputCapacity < 0 || (size_t)outputCapacity < outputSize)
        return -2;

    const unsigned char* yPlane = yuvData;
    const unsigned char* uPlane = yuvData + sourceYSize;
    const unsigned char* vPlane = yuvData + sourceYSize + sourceUvSize;

    for (int y = 0; y < targetHeight; y++)
    {
        int sourceY = (int)((long long)y * sourceHeight / targetHeight);

        const unsigned char* yRow =
            yPlane + (size_t)sourceY * sourceWidth;

        const unsigned char* uRow =
            uPlane + (size_t)(sourceY / 2) * (sourceWidth / 2);

        const unsigned char* vRow =
            vPlane + (size_t)(sourceY / 2) * (sourceWidth / 2);

        unsigned char* dst =
            rgbData + (size_t)y * targetWidth * 3;

        for (int x = 0; x < targetWidth; x++)
        {
            int sourceX = (int)((long long)x * sourceWidth / targetWidth);

            int Y = yRow[sourceX] - 16;
            int U = uRow[sourceX / 2] - 128;
            int V = vRow[sourceX / 2] - 128;

            if (Y < 0) Y = 0;

            int r = (298 * Y + 409 * V + 128) >> 8;
            int g = (298 * Y - 100 * U - 208 * V + 128) >> 8;
            int b = (298 * Y + 516 * U + 128) >> 8;

            if (r < 0) r = 0;
            if (r > 255) r = 255;
            if (g < 0) g = 0;
            if (g > 255) g = 255;
            if (b < 0) b = 0;
            if (b > 255) b = 255;

            dst[x * 3] = (unsigned char)r;
            dst[x * 3 + 1] = (unsigned char)g;
            dst[x * 3 + 2] = (unsigned char)b;
        }
    }

    return 1;
}