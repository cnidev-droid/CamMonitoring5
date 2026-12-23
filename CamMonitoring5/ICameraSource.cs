using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CamMonitoring5
{
    public interface ICameraSource
    {
        event Action<byte[], int, int> ColorFrameReady;

        Task StartAsync(CameraConfig config);

        Task StopAsync();
    }
}
