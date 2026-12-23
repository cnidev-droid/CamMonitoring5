using ClassLibraryCni;
using System;
using System.Collections.Generic;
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
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace CamMonitoring5
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly Dictionary<string, CameraWindow> openCameras = new Dictionary<string, CameraWindow>();

        //private Dictionary<string, int> cameraInfoIndex = new Dictionary<string, int>();

        static string cameraInfoFile = "";
        static List<CameraConfig> allCamConfig = new List<CameraConfig>();
        string myHostName = "";
        string myMemoryFile = "", memHome = "";

        List<string> commentlines = new List<string>();

        public MainWindow()
        {
            InitializeComponent();

            //alvays  use decimal .
            System.Globalization.CultureInfo customCulture = (System.Globalization.CultureInfo)System.Threading.Thread.CurrentThread.CurrentCulture.Clone();
            customCulture.NumberFormat.NumberDecimalSeparator = ".";
            System.Threading.Thread.CurrentThread.CurrentCulture = customCulture;

            myHostName = Environment.MachineName;

            memHome = Directory.GetCurrentDirectory();
            myMemoryFile = memHome + "\\memoryfile_CM5_" + myHostName + ".txt";

            if (File.Exists(myMemoryFile))
            {
                MemoryFile mem = new MemoryFile(myMemoryFile);
                string answer = "";

                if (mem.getItem("[MAINWINLT]", ref answer) > 0)
                {
                    string[] delim = answer.Split(' ');
                    if (delim.Length == 2)
                    {
                        Left = int.Parse(delim[0]);
                        Top = int.Parse(delim[1]);
                    }
                }
                if (mem.getItem("[CAMERADATA]", ref answer) > 0)
                {
                    cameraInfoFile = answer;
                }

            }
            else //Create it
            {
                MemoryFile mem = new MemoryFile(myMemoryFile);
                string str = (int)Left + " " + (int)Top + " " + (int)Width + " " + (int)Height;
                mem.setItem("[MAINWIN]", str);

                cameraInfoFile = "Cams.example.cni";
                mem.setItem("[CAMERADATA]", cameraInfoFile);
            }

            try
            {
                if(!File.Exists(cameraInfoFile))
                {
                    string str = "// CamMonitoring5 - Example camera configuration" + Environment.NewLine +
                                "// All addresses and credentials are fictitious." + Environment.NewLine +
                                "// The USB example uses a non-existing device name intentionally." + Environment.NewLine +
                                "//Tapo use RTSP and need some dll files to work." + Environment.NewLine + Environment.NewLine +
                                "//LTWH 100 100 711 481 /NAME ExampleTapo /ID CAM01 /USBID NaN /USER username /PASS password /URL 192.0.2.10:554 /VIDEO /stream2 /CAMTYPE 2 /WASOPEN False /JPGQ 80 /MOTIONACTIVE False /SENSITIVITY 30 /SAVEDIR Files /NRMSSAVE 300 /NRROLL 5" + Environment.NewLine +
                                "/LTWH 150 150 855 563 /NAME ExampleHTTP /ID CAM02 /USBID NaN /USER username /PASS password /URL 192.0.2.11:80 /VIDEO image /jpeg.cgi /CAMTYPE 1 /WASOPEN False /JPGQ 80 /MOTIONACTIVE False /SENSITIVITY 35 /SAVEDIR Files /NRMSSAVE 500 /NRROLL 5" + Environment.NewLine +
                                "/LTWH 200 200 700 611 /NAME ExampleUSB /ID CAM03 /USBID USB Video Not Found /USER NaN /PASS NaN /URL nan: 554 /VIDEO NaN /CAMTYPE 4 /WASOPEN False /JPGQ 80 /MOTIONACTIVE False /SENSITIVITY 29 /SAVEDIR Files /NRMSSAVE 300 /NRROLL 5" + Environment.NewLine;
                    File.WriteAllText(cameraInfoFile, str);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }

            if (File.Exists(cameraInfoFile))
            {
                string[] allStrCamInfo = File.ReadAllLines(cameraInfoFile);
                for (int i = 0; i < allStrCamInfo.Length; i++)
                {
                    if(!allStrCamInfo[i].StartsWith("//") && !string.IsNullOrWhiteSpace(allStrCamInfo[i]))
                    {
                        CameraConfig config = CameraConfig.FromLine(allStrCamInfo[i]);
                        allCamConfig.Add(config);
                    }
                    else
                    {
                        commentlines.Add(allStrCamInfo[i]);
                    }
                }
            }

        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //get /WASOPEN, /CAMTYP och /NAME
            for (int i = 0; i < allCamConfig.Count; i++)
            {
                CoBoCam.Items.Add(allCamConfig[i].Name);
                if(allCamConfig[i].WasOpen)
                {
                    OpenCamera(allCamConfig[i], i);
                    /*
                    CameraWindow window = new CameraWindow(allCamConfig[i]);
                    window.Owner = this;
                    window.Show();
                    */
                }
            }
        }
        private void OpenCamera(CameraConfig config, int index)
        {
            // Is the camera already open?
            if (openCameras.TryGetValue(config.Id, out CameraWindow existingWindow))
            {
                if (existingWindow.WindowState == WindowState.Minimized)
                    existingWindow.WindowState = WindowState.Normal;

                existingWindow.Activate();
                existingWindow.Topmost = true;
                existingWindow.Topmost = false;
                return;
            }
            config.WasOpen = true;
            // Create a new window.
            CameraWindow window = new CameraWindow(this, config, index);
            window.Owner = this;

            // Register the window before it is displayed.
            openCameras[config.Id] = window;

            // Remove it from the list when it closes.
            window.Closed += (s, e) =>
            {
                openCameras.Remove(config.Id);
            };

            window.Show();
        }
        public void UpdateConfig(CameraConfig conf, int index)
        {
            allCamConfig[index] = conf;
            SaveConfigFile();
        }
        private void BtnOpenCam_Click(object sender, RoutedEventArgs e)
        {
            if(CoBoCam.SelectedIndex!=-1)
            {
                OpenCamera(allCamConfig[CoBoCam.SelectedIndex], CoBoCam.SelectedIndex);
            }
        }

        private void BtnDelAllImg_Click(object sender, RoutedEventArgs e)
        {
            foreach (var window in openCameras.Values.ToList())
            {
                window.DelImages();
            }
        }


        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            SaveConfigFile();
            foreach (var window in openCameras.Values.ToList())
            {
                window.CloseFromApplication();
            }
            MemoryFile mem = new MemoryFile(myMemoryFile);
            string pos = (int)Left + " " + (int)Top;
            mem.setItem("[MAINWINLT]", pos);

        }

        private void BtnAddCamera_Click(object sender, RoutedEventArgs e)
        {
            CameraProperties dlg = new CameraProperties();
            dlg.Owner = this;

            //Check whether the camera ID is already in use.
            dlg.IsCameraIdInUse = delegate (string id)
            {
                foreach (CameraConfig cam in allCamConfig)
                {
                    if (string.Equals(cam.Id, id,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                return false;
            };

            if (dlg.ShowDialog() != true)
                return;

            CameraConfig newConfig = dlg.UpdatedConfig;

            // Check that an ID has been specified.
            if (string.IsNullOrWhiteSpace(newConfig.Id))
            {
                MessageBox.Show("Camera ID får inte vara tomt.");
                return;
            }

            // Check that the ID is unique.
            foreach (CameraConfig cam in allCamConfig)
            {
                if (string.Equals(cam.Id, newConfig.Id,
                    StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Det finns redan en kamera med detta ID.");
                    return;
                }
            }

            newConfig.WasOpen = false;

            allCamConfig.Add(newConfig);

            SaveConfigFile();

            CoBoCam.Items.Add(newConfig.Name);
            CoBoCam.SelectedIndex = allCamConfig.Count - 1;

            MessageBox.Show("Camera added.");
        }

        void SaveConfigFile()
        {
            List<string> allCamInfo = new List<string>();
            for (int i = 0; i < allCamConfig.Count; i++)
            {
                allCamInfo.Add(allCamConfig[i].ToLine(allCamConfig[i]));
            }
            string allLines = "";
            if(commentlines.Count > 0)
            {
                for(int i=0;i<commentlines.Count;i++)
                {
                    allLines += commentlines[i] + "\n";
                }
                //commentlines.Clear();
            }
            for (int i = 0; i < allCamInfo.Count; i++)
            {
                if(!allCamInfo[i].StartsWith("/"))
                {
                    return;//Something is wrong; leave the old one as is. It seems there is a "\0" [null character] following a power outage
                }
                    
                allLines += allCamInfo[i] + "\n";
            }
            File.WriteAllText(cameraInfoFile, allLines);
        }
    }
}
