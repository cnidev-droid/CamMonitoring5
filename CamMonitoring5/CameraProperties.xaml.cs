using System;
using System.Windows;
using System.Windows.Controls;

namespace CamMonitoring5
{
    public partial class CameraProperties : Window
    {
        private readonly CameraConfig editedConfig;
        //For add camera
        private bool initializing = true;

        //To see and edit camera values
        public CameraProperties(CameraConfig config)
        {
            InitializeComponent();


            // Work with a copy so that the original is not changed before saving.
            editedConfig = CopyConfig(config);
        }

        //To add new camera
        public CameraProperties()
        {
            InitializeComponent();

            editedConfig = new CameraConfig
            {
                Name = "",
                Id = "",
                CameraType = 2,
                Host = "",
                Port = 554,
                User = "",
                Password = "",
                VideoPath = "/stream2",
                RtspQuality = 2,
                UsbId = "NaN",
                Left = 100,
                Top = 100,
                Width = 711,
                Height = 481,
                WasOpen = false,
                JpgQuality = 80,
                MotionActive = false,
                Sensitivity = 30,
                SaveDirectory = "Files",
                NrMsSave = 300,
                NrRoll = 5
            };
        }

        private static CameraConfig CopyConfig(CameraConfig c)
        {
            return new CameraConfig
            {
                Name = c.Name,
                Id = c.Id,
                CameraType = c.CameraType,
                Host = c.Host,
                Port = c.Port,
                User = c.User,
                Password = c.Password,
                VideoPath = c.VideoPath,
                RtspQuality = c.RtspQuality,
                UsbId = c.UsbId,
                Left = c.Left,
                Top = c.Top,
                Width = c.Width,
                Height = c.Height,
                WasOpen = c.WasOpen,
                JpgQuality = c.JpgQuality,
                MotionActive = c.MotionActive,
                Sensitivity = c.Sensitivity,
                SaveDirectory = c.SaveDirectory,
                NrMsSave = c.NrMsSave,
                NrRoll = c.NrRoll,
                OriginalLine = c.OriginalLine
            };
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            TxtName.Text = editedConfig.Name ?? "";
            TxtId.Text = editedConfig.Id ?? "";
            TxtHost.Text = editedConfig.Host ?? "";
            TxtPort.Text = editedConfig.Port.ToString();
            TxtVideoPath.Text = editedConfig.VideoPath ?? "";
            CmbRtspQuality.SelectedIndex = editedConfig.RtspQuality;
            TxtUsbId.Text = editedConfig.UsbId ?? "";
            TxtUser.Text = editedConfig.User ?? "";
            PwdPassword.Password = editedConfig.Password ?? "";
            TxtPassword.Text = editedConfig.Password ?? "";
            TxtJpgQuality.Text = editedConfig.JpgQuality.ToString();
            ChkMotionActive.IsChecked = editedConfig.MotionActive;
            TxtSensitivity.Text = editedConfig.Sensitivity.ToString();
            TxtSaveDirectory.Text = editedConfig.SaveDirectory ?? "";
            TxtNrMsSave.Text = editedConfig.NrMsSave.ToString();
            TxtNrRoll.Text = editedConfig.NrRoll.ToString();

            foreach (ComboBoxItem item in CmbCameraType.Items)
            {
                if (int.TryParse(item.Tag?.ToString(), out int type)
                    && type == editedConfig.CameraType)
                {
                    CmbCameraType.SelectedItem = item;
                    break;
                }
            }

            Visibility usbVisibility = editedConfig.CameraType == 4
                ? Visibility.Visible
                : Visibility.Collapsed;

            TxtUsbIdLabel.Visibility = usbVisibility;
            TxtUsbId.Visibility = usbVisibility;


            Visibility rtspVisibility = editedConfig.CameraType == 2
                ? Visibility.Visible
                : Visibility.Collapsed;

            TxtRtspQuality.Visibility = rtspVisibility;
            CmbRtspQuality.Visibility = rtspVisibility;
            TxtOpenH264Info.Visibility = rtspVisibility;

            initializing = false;
        }

        private void ChkShowPassword_Changed(
            object sender, RoutedEventArgs e)
        {
            if (ChkShowPassword.IsChecked == true)
            {
                TxtPassword.Text = PwdPassword.Password;
                PwdPassword.Visibility = Visibility.Collapsed;
                TxtPassword.Visibility = Visibility.Visible;
            }
            else
            {
                PwdPassword.Password = TxtPassword.Text;
                TxtPassword.Visibility = Visibility.Collapsed;
                PwdPassword.Visibility = Visibility.Visible;
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            ComboBoxItem selected = CmbCameraType.SelectedItem as ComboBoxItem;
            int cameraType;

            if (selected == null ||
                !int.TryParse(selected.Tag?.ToString(), out cameraType))
            {
                MessageBox.Show("Select a camera type.");
                return;
            }

            if (!int.TryParse(TxtPort.Text, out int port)
                || port < 1 || port > 65535)
            {
                MessageBox.Show("Enter a valid port between 1 and 65535.");
                TxtPort.Focus();
                return;
            }

            if (!int.TryParse(TxtJpgQuality.Text, out int jpgQuality)
                || jpgQuality < 1 || jpgQuality > 100)
            {
                MessageBox.Show("JPEG quality must be between 1 and 100.");
                TxtJpgQuality.Focus();
                return;
            }

            if (!int.TryParse(TxtSensitivity.Text, out int sensitivity))
            {
                MessageBox.Show("Enter a valid value for sensitivity.");
                TxtSensitivity.Focus();
                return;
            }

            if (!int.TryParse(TxtNrMsSave.Text, out int nrMsSave)
                || nrMsSave < 0)
            {
                MessageBox.Show("Save interval must be 0 or greater.");
                TxtNrMsSave.Focus();
                return;
            }

            if (!int.TryParse(TxtNrRoll.Text, out int nrRoll))
            {
                MessageBox.Show("Enter a valid value for Number of roll.");
                TxtNrRoll.Focus();
                return;
            }

            string password = ChkShowPassword.IsChecked == true
                ? TxtPassword.Text
                : PwdPassword.Password;

            editedConfig.Name = TxtName.Text.Trim();
            editedConfig.Id = TxtId.Text.Trim();
            // Check whether the camera ID is already in use.
            if (IsCameraIdInUse != null && IsCameraIdInUse(editedConfig.Id))
            {
                MessageBox.Show("A camera with this ID already exists.");
                TxtId.Focus();
                TxtId.SelectAll();
                return;
            }
            editedConfig.CameraType = cameraType;
            editedConfig.Host = TxtHost.Text.Trim();
            editedConfig.Port = port;
            editedConfig.VideoPath = TxtVideoPath.Text.Trim();
            editedConfig.RtspQuality = CmbRtspQuality.SelectedIndex;
            editedConfig.UsbId = TxtUsbId.Text.Trim();
            editedConfig.User = TxtUser.Text.Trim();
            editedConfig.Password = password;
            editedConfig.JpgQuality = jpgQuality;
            editedConfig.MotionActive = ChkMotionActive.IsChecked == true;
            editedConfig.Sensitivity = sensitivity;
            editedConfig.SaveDirectory = TxtSaveDirectory.Text.Trim();
            editedConfig.NrMsSave = nrMsSave;
            editedConfig.NrRoll = nrRoll;

            if (string.IsNullOrWhiteSpace(editedConfig.Name))
            {
                MessageBox.Show("Enter a camera name.");
                return;
            }

            if (cameraType == 4)
            {
                if (string.IsNullOrWhiteSpace(editedConfig.UsbId))
                {
                    MessageBox.Show("Enter the USB camera's device ID.");
                    TxtUsbId.Focus();
                    return;
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(editedConfig.Host))
                {
                    MessageBox.Show("Enter the camera's host/IP.");
                    TxtHost.Focus();
                    return;
                }
            }

            SetUnusedFields(cameraType);

            UpdatedConfig = editedConfig;
            DialogResult = true;

            Close();
        }

        private void SetUnusedFields(int cameraType)
        {
            switch (cameraType)
            {
                case 0: // Axis
                case 1: // D-Link utan PTZ
                case 2: // RTSP / Tapo
                case 5: // D-Link PT
                case 6: // Dahua
                    editedConfig.UsbId = "NaN";
                    break;

                case 4: // USB
                    editedConfig.User = "NaN";
                    editedConfig.Password = "NaN";
                    editedConfig.Host = "nan";
                    editedConfig.Port = 554;
                    editedConfig.VideoPath = "NaN";
                    break;
            }
        }

        private void CmbCameraType_SelectionChanged( object sender, SelectionChangedEventArgs e)
        {
            if (initializing)
                return;

            ComboBoxItem selected = CmbCameraType.SelectedItem as ComboBoxItem;

            if (selected == null)
                return;

            int cameraType;
            if (!int.TryParse(selected.Tag.ToString(), out cameraType))
                return;

            Visibility usbVisibility = cameraType == 4
                ? Visibility.Visible
                : Visibility.Collapsed;

            TxtUsbIdLabel.Visibility = usbVisibility;
            TxtUsbId.Visibility = usbVisibility;

            Visibility rtspVisibility = cameraType == 2
                ? Visibility.Visible
                : Visibility.Collapsed;

            TxtRtspQuality.Visibility = rtspVisibility;
            CmbRtspQuality.Visibility = rtspVisibility;

            TxtOpenH264Info.Visibility =
                cameraType == 2
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (cameraType == 4) // USB
            {
                TxtUsbId.Text = "";
                TxtUser.Text = "NaN";
                TxtPassword.Text = "NaN";
                PwdPassword.Password = "NaN";
                TxtHost.Text = "nan";
                TxtPort.Text = "554";
                TxtVideoPath.Text = "NaN";
            }
            else // Nätverkskamera
            {
                TxtUsbId.Text = "NaN";

                if (string.IsNullOrWhiteSpace(TxtUser.Text) ||
                    TxtUser.Text == "NaN")
                    TxtUser.Text = "";

                if (TxtPassword.Text == "NaN")
                {
                    TxtPassword.Text = "";
                    PwdPassword.Password = "";
                }

                if (TxtHost.Text == "nan")
                    TxtHost.Text = "";

                if (TxtVideoPath.Text == "NaN")
                    TxtVideoPath.Text = "";
            }
        }

        public CameraConfig UpdatedConfig { get; private set; }

        //Detect id name in use when Add Camera
        public Func<string, bool> IsCameraIdInUse { get; set; }

    }
}