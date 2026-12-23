# CamMonitoring5

**CamMonitoring5** is a Windows-based camera monitoring application developed in C# using WPF.

The application supports multiple cameras, with each camera displayed in its own independent window. Camera settings, window positions and sizes are saved between sessions.

The application provides motion detection, automatic snapshot saving, camera connection monitoring and support for different camera types, including network cameras and USB cameras.

## Features

- Multiple cameras running simultaneously.
- Separate window for each camera.
- Independent window size and position for each camera.
- Support for HTTP and USB cameras.
- PTZ control for supported network cameras.
- Motion detection with adjustable sensitivity.
- Selectable exclusion areas for motion detection.
- Automatic snapshot saving when motion is detected.
- Configurable JPEG quality.
- Configurable snapshot intervals and rolling storage.
- Camera connection monitoring and automatic reconnection.
- Individual log files for each camera.
- Camera settings saved between sessions.

## Performance

CamMonitoring5 has no built-in limit on the number of cameras. The practical limit depends on the computer's available resources.

The application is designed to use as little CPU as reasonably possible. Motion analysis is performed at configurable intervals, allowing the user to balance detection frequency and CPU usage.

For normal surveillance purposes, an analysis interval of 300 ms has proven sufficient in practice. Shorter intervals increase CPU usage.

## Supported Cameras

CamMonitoring5 includes support for the following camera types:

| Camera type | Video connection | PTZ support |
|---|---|---|
| Axis | HTTP | Pan, tilt and zoom |
| D-Link | HTTP | — |
| USB | USB | — |
| D-Link PT | HTTP | Pan and tilt |
| Dahua | HTTP | Pan, tilt and zoom |

Zoom for Axis and Dahua cameras is controlled using the mouse wheel.

### Support for Other Cameras

The application can be adapted to support additional camera types.

Video paths and CGI commands for PTZ control can be modified in the source code. ONVIF is also supported and can be used with compatible cameras.

Users familiar with their camera's video stream and control interface can therefore adapt the application to other camera models.

### Optional RTSP Camera Support

RTSP camera support is not included in the standard application build, but the source code is included in the repository.

To enable RTSP support:

1. Obtain the required third-party DLL files listed in `RTSPFFmpeg.cs`.
2. Add references to the required managed DLL files in the Visual Studio project.
3. Include `RTSPFFmpeg.cs` and `RTSPCameraSource.cs` in the project.
4. Enable the RTSP camera type in `CameraWindow.cs`.

The optional RTSP components are subject to their respective third-party licenses.

### Tapo Camera Requirements

Some Tapo cameras require additional configuration or modifications before RTSP streaming can be used.

The required steps may vary depending on the camera model and firmware version. Users should check the available options and instructions for their particular camera before configuring it.

The camera must provide an accessible RTSP video stream. The RTSP address, video path and login credentials must be entered in the camera configuration.

## Configuration Files

CamMonitoring5 uses a machine-specific memory file named:

`memoryfile_CM5_HOSTNAME.txt`

`HOSTNAME` is replaced by the computer's actual hostname. This allows different computers to maintain their own settings.

If the memory file does not exist when the application starts, it is created automatically with the following default contents:

```text
[MAINWINLT] =1805 1248
[CAMERADATA] =Cams.example.cni
```

The default camera configuration is therefore `Cams.example.cni`.

If `Cams.example.cni` does not exist, it is also created automatically with example camera configurations.

To use another camera configuration, edit the `[CAMERADATA]` entry in the memory file and specify the desired `.cni` filename.

This also makes it possible to maintain several camera configuration files and switch between them when needed.

**Important:** `Cams.example.cni` is a template containing fictitious camera addresses and credentials. The USB example intentionally refers to a non-existing device.

There are two ways to configure your own cameras:

1. **Using the application:** Start CamMonitoring5, open an example camera window, right-click it and select **Properties**. Change the settings to match your own camera and click **Save**. Close the camera window and open it again to use the new settings.

2. **Editing the configuration file:** Open `Cams.example.cni` in a text editor and replace the example entries with your own camera configurations. Alternatively, create a new `.cni` file and change the `[CAMERADATA]` entry in the memory file to point to it.

## Requirements

- Windows
- .NET Framework 4.7.2

For building the application:

- Visual Studio 2019
- .NET Framework 4.7.2 Developer Pack

### External Dependencies

The standard application requires:

- `ClassLibraryCni.dll`

This DLL is included in the `External` directory. It may be freely used, copied, redistributed and included in other applications, including commercial software. Its source code is not included in this repository.

No additional third-party DLL files are required to build or run the standard application.

## Building the Application

1. Clone or download the repository.
2. Open `CamMonitoring5.sln` in Visual Studio 2019.
3. Make sure the .NET Framework 4.7.2 Developer Pack is installed.
4. Build the solution using the desired configuration (Debug or Release).

The project references `ClassLibraryCni.dll` from the `External` directory.

## Image Browsing

Images saved by CamMonitoring5 can be browsed using **ImageViewerCni**, another WPF application by the same author.

ImageViewerCni is particularly useful for reviewing the daily image folders generated by CamMonitoring5.

Project: https://github.com/cnidev-droid/ImageViewerCni
