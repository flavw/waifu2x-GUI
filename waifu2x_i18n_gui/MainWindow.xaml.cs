using System;
using System.Collections.Generic;
using System.ComponentModel; // CancelEventArgs
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace waifu2x_ncnn_vulkan_gui
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            System.Environment.CurrentDirectory = System.AppDomain.CurrentDomain.BaseDirectory;
            // Load settings from file

            if (Properties.Settings.Default.output_dir != "null")
            { txtDstPath.Text = Properties.Settings.Default.output_dir; }
            editableQualityText = Math.Min(100, Math.Max(0, Properties.Settings.Default.output_quality))
                .ToString(CultureInfo.InvariantCulture);
            qualityPicker.Text = editableQualityText;
            RestoreChoice(txtOutExt, Properties.Settings.Default.output_format, PngFormatTag);
            UpdateQualitySelection(IsPngOutput);


            txtBlocksize.Text = Properties.Settings.Default.block_size;
            txtScale_ratio.Text = Properties.Settings.Default.scale_ratio;
            txtOutput_width.Text = Properties.Settings.Default.Output_width;
            txtOutput_height.Text = Properties.Settings.Default.Output_heigh;
            txtOutput_width_height.Text = Properties.Settings.Default.Output_width_height;
            txtBlocksize.Text = Properties.Settings.Default.block_size;
            txtThread.Text = Properties.Settings.Default.thread;

            txtModel.SelectedValue = Properties.Settings.Default.model;
            if (txtModel.SelectedIndex < 0)
                txtModel.SelectedValue = "models-cunet";
            RestoreChoice(denoisePicker, Properties.Settings.Default.noise_level, "0");
            RestoreChoice(modePicker, Properties.Settings.Default.mode, "scale");
            RestoreChoice(scalePicker, Properties.Settings.Default.mag_mode, "Scale_ratio_mode");

            checkTTAmode.IsChecked = Properties.Settings.Default.TTAmode;
            checkSoundBeep.IsChecked = Properties.Settings.Default.SoundBeep;
            checkStore_output_dir.IsChecked = Properties.Settings.Default.store_output_dir;
            checkOutput_no_overwirit.IsChecked = Properties.Settings.Default.output_no_overwirit;
            checkPrecision_fp32.IsEnabled = File.Exists(Path.Combine(App.EnginesDirectory,
                "waifu2x-ncnn-vulkan", "waifu2x-ncnn-vulkan-fp32.exe"));
            checkPrecision_fp32.IsChecked = checkPrecision_fp32.IsEnabled && Properties.Settings.Default.Precision_fp32;
            if (!checkPrecision_fp32.IsEnabled)
            {
                checkPrecision_fp32.SetResourceReference(FrameworkElement.ToolTipProperty, "Prefs_Fp32Unavailable");
                ToolTipService.SetShowOnDisabled(checkPrecision_fp32, true);
            }
            checkAlphachannel_ImageMagick.IsChecked = Properties.Settings.Default.Alphachannel_ImageMagick;
            checkKeep_aspect_ratio.IsChecked = Properties.Settings.Default.Keep_aspect_ratio;
            txtScale_ratio.Text = Properties.Settings.Default.scale_ratio;
            UpdateModelControls();
            InitializeBatchUi();
            InitializeLanguagePicker();
            InitializeAppearance();
        }
        // public static StringBuilder param_src= new StringBuilder("");
        public static StringBuilder param_dst = new StringBuilder("");
        public static StringBuilder param_dst_suffix = new StringBuilder("");
        public static StringBuilder param_outformat = new StringBuilder("png");
        public static StringBuilder param_output_quality = new StringBuilder("-quality 100");
        public static StringBuilder param_mag_mode = new StringBuilder("Scale_ratio_mode");
        public static StringBuilder param_denoise = new StringBuilder("");
        public static StringBuilder param_denoise2 = new StringBuilder("");
        public static StringBuilder param_model = new StringBuilder("models-cunet");
        public static StringBuilder param_model2 = new StringBuilder("models-cunet");
        public static StringBuilder param_block = new StringBuilder("100");
        public static StringBuilder param_mode = new StringBuilder("noise_scale");
        public static StringBuilder param_mode2 = new StringBuilder("noise_scale");
        public static StringBuilder param_gpu_id = new StringBuilder("0");
        public static StringBuilder param_thread = new StringBuilder("2");
        public static StringBuilder param_tta = new StringBuilder("");
        public static StringBuilder binary_path = new StringBuilder("");
        public static StringBuilder binary_type = new StringBuilder("");
        // public static int scale_ratio;
        public static float scale_ratio_public;
        public static int output_width_public = 0;
        public static int output_height_public = 0;
        private static volatile bool Cancel = false;
        public static bool Output_no_overwirit;
        public static bool Keep_aspect_ratio = false;
        public static bool Alphachannel_ImageMagick;
        public static bool txtScale_ratio_exponent = false;

        void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (runningBatch)
            {
                RequestCancellation();
                e.Cancel = true;
                return;
            }

            // Save settings

            // Remember last output path
            if (checkStore_output_dir.IsChecked == true)
            {
                if (txtDstPath.Text.Trim() != "")
                {
                    Properties.Settings.Default.output_dir = txtDstPath.Text;
                }
                else
                {
                    Properties.Settings.Default.output_dir = "null";
                }

            }
            else
            {
                Properties.Settings.Default.output_dir = "null";
            }
            Properties.Settings.Default.output_format = txtOutExt.SelectedValue.ToString();
            Properties.Settings.Default.output_no_overwirit = Convert.ToBoolean(checkOutput_no_overwirit.IsChecked);
            Properties.Settings.Default.model = param_model.ToString().Replace("-m ", "").Replace("-n ", "");
            Properties.Settings.Default.TTAmode = Convert.ToBoolean(checkTTAmode.IsChecked);
            Properties.Settings.Default.SoundBeep = Convert.ToBoolean(checkSoundBeep.IsChecked);
            Properties.Settings.Default.store_output_dir = Convert.ToBoolean(checkStore_output_dir.IsChecked);
            Properties.Settings.Default.Precision_fp32 = Convert.ToBoolean(checkPrecision_fp32.IsChecked);
            Properties.Settings.Default.Alphachannel_ImageMagick = Convert.ToBoolean(checkAlphachannel_ImageMagick.IsChecked);
            Properties.Settings.Default.Keep_aspect_ratio = Convert.ToBoolean(checkKeep_aspect_ratio.IsChecked);
            Properties.Settings.Default.mode = param_mode.ToString();
            Properties.Settings.Default.noise_level = param_denoise.ToString();
            Properties.Settings.Default.mag_mode = param_mag_mode.ToString();

            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtScale_ratio.Text,
                @"^\d+(\.\d+)?$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.scale_ratio = txtScale_ratio.Text;
            }
            else
            {
                Properties.Settings.Default.scale_ratio = "2";
            }

            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_width.Text,
                @"^\d+$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.Output_width = txtOutput_width.Text;
            }
            else
            {
                Properties.Settings.Default.Output_width = "0";
            }


            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_height.Text,
                @"^\d+$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.Output_heigh = txtOutput_height.Text;
            }
            else
            {
                Properties.Settings.Default.Output_heigh = "0";
            }

            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_width_height.Text,
                @"^\d+x\d+$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.Output_width_height = txtOutput_width_height.Text;
            }
            else
            {
                Properties.Settings.Default.Output_width_height = "1920x1080";
            }

            int outputQuality;
            if (TryParseOutputQuality(qualityLockedForPng ? editableQualityText : qualityPicker.Text, out outputQuality))
                Properties.Settings.Default.output_quality = outputQuality;

            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtBlocksize.Text,
                @"^\d+$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.block_size = txtBlocksize.Text;
            }
            else
            {
                Properties.Settings.Default.block_size = "100";
            }

            string gpuId = SelectedGpuId();
            Properties.Settings.Default.gpu_id = Regex.IsMatch(gpuId, @"^\d+$") ? gpuId : "Unspecified";

            if (System.Text.RegularExpressions.Regex.IsMatch(
                txtThread.Text,
                @"^\d+$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                Properties.Settings.Default.thread = txtThread.Text;
            }
            else
            {
                Properties.Settings.Default.thread = "2";
            }

            SaveSettings();
        }

        private static void SaveSettings()
        {
            try
            {
                Properties.Settings.Default.Save();
            }
            catch (System.Configuration.ConfigurationErrorsException ex)
            {
                Trace.TraceWarning("Could not save waifu2x-GUI settings: " + ex.Message);
            }
        }

        private string UiPref(string name) => (string)FindResource("Prefs_" + name);

        private bool languagePickerReady;
        private bool themePickerReady;

        private void InitializeAppearance()
        {
            RestoreChoice(themePicker, Properties.Settings.Default.ui_theme, "light");
            SourceInitialized += (_, __) => ApplyTitleBarTheme();
            App.Instance.ThemeChanged += OnAppThemeChanged;
            Closed += (_, __) => App.Instance.ThemeChanged -= OnAppThemeChanged;
            themePickerReady = true;
        }

        private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            string theme = ChangedOption(e);
            if (!themePickerReady || theme == null)
                return;
            Properties.Settings.Default.ui_theme = theme;
            App.Instance.ApplyTheme();
            SaveSettings();
        }

        private void OnAppThemeChanged(object sender, EventArgs e) => ApplyTitleBarTheme();

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private void ApplyTitleBarTheme()
        {
            IntPtr window = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (window == IntPtr.Zero)
                return;

            const int immersiveDarkMode = 20;
            const int legacyImmersiveDarkMode = 19;
            const int captionColor = 35;
            const int captionTextColor = 36;
            int enabled = App.Instance.DarkThemeActive ? 1 : 0;
            if (DwmSetWindowAttribute(window, immersiveDarkMode, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(window, legacyImmersiveDarkMode, ref enabled, sizeof(int));
            // Windows 11 supports explicit caption colors even when the Windows theme differs.
            int background = TitleBarColor("Canvas");
            int foreground = TitleBarColor("Text");
            DwmSetWindowAttribute(window, captionColor, ref background, sizeof(int));
            DwmSetWindowAttribute(window, captionTextColor, ref foreground, sizeof(int));
        }

        private int TitleBarColor(string resource)
        {
            const int systemDefault = -1;
            if (!(TryFindResource(resource) is System.Windows.Media.SolidColorBrush brush))
                return systemDefault;

            var color = brush.Color;
            return color.R | (color.G << 8) | (color.B << 16);
        }

        private void InitializeLanguagePicker()
        {
            ApplyWindowLanguage();
            App.Instance.LangChangedEvent += (_, __) => ApplyWindowLanguage();
            foreach (CultureInfo language in App.Instance.AvailableLanguages)
                languagePicker.Items.Add(new ComboBoxItem { Tag = language.Name, Content = language.NativeName });

            RestoreChoice(languagePicker, Properties.Settings.Default.ui_language, App.AutomaticLanguage);
            languagePickerReady = true;
        }

        private void ApplyWindowLanguage()
        {
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(App.Instance.EffectiveLanguage);
            var version = (System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                typeof(MainWindow).Assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            aboutVersion.Text = string.Format(UiPref("Version"), version.InformationalVersion);
        }

        private void OnAboutRepositoryNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            e.Handled = true;
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Win32Exception ex)
            {
                MessageBox.Show(this, ex.Message, "GitHub", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            string choice = ChangedOption(e);
            if (!languagePickerReady || choice == null)
                return;
            App.Instance.SwitchLanguage(choice);
            Properties.Settings.Default.ui_language = choice;
            SaveSettings();
        }

        private void OnEngineVersions(object sender, RoutedEventArgs e)
        {
            string path = Path.Combine(App.EnginesDirectory, "versions.txt");
            string versions;
            try { versions = File.ReadAllText(path); }
            catch (IOException) { versions = UiPref("MissingVersions"); }
            catch (UnauthorizedAccessException) { versions = UiPref("MissingVersions"); }
            MessageBox.Show(this, versions, UiPref("EngineVersions"));
        }

        private async void OnBtnSrc(object sender, RoutedEventArgs e)
        {
            OpenFileDialog fdlg = new OpenFileDialog();
            fdlg.Multiselect = true;
            fdlg.Filter = "Graphic Files(*.png;*.jpg;*jpeg;*.gif;*.bmp;*.tif;*.tiff;*.webp)|*.png;*.jpg;*jpeg;*.gif;*.bmp;*.tif;*.tiff;*.webp|All Files(*.*)|*.*";
            if (fdlg.ShowDialog() == true)
                await AddImages(fdlg.FileNames);
        }

        private void OnSrcClear(object sender, RoutedEventArgs e)
        {
            images.Clear();
            SetBatchStatus(null);
        }

        private void OnBtnDst(object sender, RoutedEventArgs e)
        {
            var dlg = new Forms.FolderBrowserDialog();
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                this.txtDstPath.Text = dlg.SelectedPath;
            }
        }

        private void OnDstClear(object sender, RoutedEventArgs e)
        {
            this.txtDstPath.Clear();
        }

        private void On_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.All;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private async void On_SrcDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                await AddImages((string[])e.Data.GetData(DataFormats.FileDrop));
        }

        private void On_DstDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] fn = (string[])e.Data.GetData(DataFormats.FileDrop);
                this.txtDstPath.Text = fn[0];
            }
        }

        private static void RestoreChoice(ComboBox picker, string saved, string fallback)
        {
            picker.SelectedValue = saved;
            if (picker.SelectedIndex < 0)
                picker.SelectedValue = fallback;
        }

        private void OnModeChanged(object sender, SelectionChangedEventArgs e)
        {
            var mode = ChangedOption(e);
            if (mode == null)
                return;
            param_mode.Clear().Append(mode);
            UpdateModelControls();
        }

        private void OnScaleChanged(object sender, SelectionChangedEventArgs e)
        {
            var scale = ChangedOption(e);
            if (scale == null)
                return;
            param_mag_mode.Clear().Append(scale);
            txtScale_ratio.Visibility = VisibleWhen(scale == "Scale_ratio_mode");
            txtOutput_width.Visibility = VisibleWhen(scale == "Width_mode");
            txtOutput_height.Visibility = VisibleWhen(scale == "Height_mode");
            txtOutput_width_height.Visibility = VisibleWhen(scale == "Width_height_mode");
        }

        private void OnDenoiseChanged(object sender, SelectionChangedEventArgs e)
        {
            var level = ChangedOption(e);
            if (level != null)
                param_denoise.Clear().Append(level);
        }

        private static string ChangedOption(SelectionChangedEventArgs e)
        {
            // SelectedValue can still refer to the old item while WPF raises SelectionChanged.
            var item = e.AddedItems.Count == 0 ? null : e.AddedItems[0] as ComboBoxItem;
            return item?.Tag as string;
        }

        private static Visibility VisibleWhen(bool condition)
        {
            return condition ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnModelChecked(object sender, RoutedEventArgs e)
        {
            string model = (string)((ComboBoxItem)sender).Tag;
            param_model.Clear();
            param_model.Append(model.StartsWith("realesr", StringComparison.Ordinal) ? "-n " : "-m ");
            param_model.Append(model);
            UpdateModelControls(model);
            if (gpuPicker != null && imageQueue.ItemsSource != null)
                Dispatcher.BeginInvoke(new Action(RefreshGpuOptions));
        }

        private void UpdateModelControls(string model = null)
        {
            if (gpScale == null || denoiseLevel2 == null)
                return;
            model = model ?? (txtModel.SelectedValue as string ?? "");
            bool canDenoise = !model.StartsWith("realesr", StringComparison.Ordinal) &&
                              !model.StartsWith("models-DF2K", StringComparison.Ordinal);
            bool denoiseOnly = model == "models-cunet";
            string mode = param_mode.ToString();
            if ((!canDenoise && mode != "scale") || (!denoiseOnly && mode == "noise"))
            {
                modePicker.SelectedValue = "scale";
                mode = "scale";
            }
            modeNoise.Visibility = VisibleWhen(denoiseOnly);
            modeNoiseScale.Visibility = modeAutoScale.Visibility = VisibleWhen(canDenoise);
            gpMode.Visibility = VisibleWhen(canDenoise);
            gpDenoise.Visibility = VisibleWhen(canDenoise && mode != null && mode != "scale");
            gpScale.Visibility = VisibleWhen(mode != "noise");
            bool pro = model == "models-pro";
            string level = param_denoise.ToString();
            if (pro && (level == "1" || level == "2"))
                denoisePicker.SelectedValue = "0";
            denoiseLevel1.Visibility = denoiseLevel2.Visibility = VisibleWhen(!pro);
        }

        private void OnAbort(object sender, RoutedEventArgs e)
        {
            RequestCancellation();
        }

        private void RequestCancellation()
        {
            Cancel = true;
            btnAbort.IsEnabled = false;
            SetBatchStatus("Stopping");
        }

        private bool run_waifu2x(string input_image, string output_final, string mag_mode_local, string mode_local)
        {
            string temp = Path.Combine(Path.GetTempPath(), "waifu2x-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                using (var process = new Process())
                    return RunUpscaler(process, Path.Combine(temp, "image"), input_image, output_final, mag_mode_local, mode_local);
            }
            finally
            {
                // Upscaler and ImageMagick have both exited before their temporary images are removed.
                foreach (string file in Directory.EnumerateFiles(temp))
                    File.Delete(file);
                Directory.Delete(temp);
            }
        }

        private bool RunUpscaler(Process process, string temporaryPrefix, string input_image, string output_final,
            string mag_mode_local, string mode_local)
        {
            string others_param = String.Join(" ",
                param_model2,
                param_block,
                param_tta,
                param_gpu_id);

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardError = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.FileName = System.Environment.GetEnvironmentVariable("ComSpec");
            startInfo.WorkingDirectory = App.EnginesDirectory;

            string noise_level_temp = null;
            string noise_level_temp2 = null;
            string Magick_resize_option = "";
            string output_temp = null;
            string output_rgb_temp = null;
            string output_alpha_temp = null;
            string input_temp = null;
            string input_rgb_temp = null;
            string input_alpha_temp = null;
            for (int retryCount = 0; retryCount <= 5; retryCount++)
            {
                if (binary_type.ToString() == "waifu2x" || binary_type.ToString() == "realcugan")
                {
                    noise_level_temp2 = "-n -1";
                    if (!System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetExtension(input_image), @"\.jpe?g", RegexOptions.IgnoreCase) && param_mode2.ToString() == "auto_scale")
                    {
                        noise_level_temp = "-n -1";
                    }
                    else
                    {
                        noise_level_temp = param_denoise2.ToString();
                    }
                }

                bool AlphaHas = false;
                int Image_Width = 0;
                int Image_Height = 0;
                if (Alphachannel_ImageMagick == true) if (!System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetExtension(input_image), @"\.jpe?g", RegexOptions.IgnoreCase))
                    {
                        try
                        {
                            startInfo.Arguments = "/C .\\ImageMagick\\magick.exe identify -format %A \"" + input_image + "\"";
                            process.StartInfo = startInfo;
                            process.Start();
                            string IsAlphaPixelFormat = process.StandardOutput.ReadToEnd();
                            process.WaitForExit();
                            if (IsAlphaPixelFormat == "Blend")
                            {
                                AlphaHas = true;
                            }
                        }
                        catch
                        {
                            // 画像の情報を調べるのに失敗
                        }
                    }
                try
                {
                    startInfo.Arguments = "/C .\\ImageMagick\\magick.exe identify -format %Wx%H \"" + input_image + "\"";
                    process.StartInfo = startInfo;
                    process.Start();
                    string identify_WxH = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    if (System.Text.RegularExpressions.Regex.IsMatch(
                        identify_WxH,
                        @"^(\d+x\d+)$",
                        System.Text.RegularExpressions.RegexOptions.ECMAScript))
                    {
                        string[] width_height = identify_WxH.Split('x');
                        Image_Width = int.Parse(width_height[0]);
                        Image_Height = int.Parse(width_height[1]);
                    }
                    else
                    {
                        break;
                    }

                }
                catch
                {
                    // 画像の情報を調べるのに失敗
                }
                int scale_ratio_local = (int)Math.Round(scale_ratio_public);
                int output_width_local = output_width_public;
                int output_height_local = output_height_public;
                if (mode_local != "noise" && mag_mode_local == "Scale_ratio_mode" && txtScale_ratio_exponent == false)
                {
                    output_width_local = (int)Math.Round(Image_Width * scale_ratio_public, MidpointRounding.AwayFromZero);
                    output_height_local = (int)Math.Round(Image_Height * scale_ratio_public, MidpointRounding.AwayFromZero);
                    Magick_resize_option = " -resize " + output_width_local + "x" + output_height_local + "! ";
                }

                if (mode_local != "noise" && output_width_local + output_height_local != 0)
                {
                    scale_ratio_local = 2;
                    if (Keep_aspect_ratio == true && mag_mode_local == "Width_height_mode")
                    {
                        while (true)
                        {
                            if (output_width_local <= Image_Width * scale_ratio_local) break;
                            if (output_height_local <= Image_Height * scale_ratio_local) break;
                            scale_ratio_local = scale_ratio_local * 2;
                            if (Cancel) return false;
                        }
                    }
                    else
                    {
                        while (true)
                        {
                            if (output_width_local <= Image_Width * scale_ratio_local) break;
                            scale_ratio_local = scale_ratio_local * 2;
                            if (Cancel) return false;
                        }
                        while (true)
                        {
                            if (output_height_local <= Image_Height * scale_ratio_local) break;
                            scale_ratio_local = scale_ratio_local * 2;
                            if (Cancel) return false;
                        }
                    }
                }
                if (mag_mode_local == "Width_mode")
                { Magick_resize_option = " -resize " + output_width_local + "x "; }
                if (mag_mode_local == "Height_mode")
                { Magick_resize_option = " -resize " + "x" + output_height_local + " "; }
                if (mag_mode_local == "Width_height_mode")
                {
                    if (Keep_aspect_ratio == true)
                    {
                        Magick_resize_option = " -resize " + output_width_local + "x" + output_height_local + " ";
                    }
                    else
                    {
                        Magick_resize_option = " -resize " + output_width_local + "x" + output_height_local + "! ";
                    }
                }

                int r = 1;
                int r2 = 1;
                int run_times = 1;
                string mag_value = "2";

                if (binary_type.ToString() == "realsr")
                {
                    mag_value = "4";
                    r = r * 4;
                }
                else if (binary_type.ToString() == "realesrgan")
                {
                    if (param_model2.ToString().Replace("-n ", "") == "realesr-animevideov3" && r * 2 >= scale_ratio_local)
                    {
                        mag_value = "2";
                        r = r * 2;
                    }
                    else
                    {
                        mag_value = "4";
                        r = r * 4;
                    }
                }
                else if (binary_type.ToString() == "realcugan")
                {
                    if (param_model2.ToString().Replace("-m ", "") == "models-se" && noise_level_temp != "-n 1" && noise_level_temp != "-n 2" && r * 4 <= scale_ratio_local)
                    {
                        mag_value = "4";
                        r = r * 4;
                    }
                    else
                    {
                        mag_value = "2";
                        r = r * 2;
                    }
                }
                else
                {
                    mag_value = "2";
                    r = r * 2;
                }
                if (scale_ratio_public == 1 && mode_local == "noise")
                {
                    r = 1;
                    mag_value = "1";
                    scale_ratio_local = 1;
                }

                // debug code
                /*
                string debug_txt = System.IO.Path.ChangeExtension(output_final, "txt");
                Encoding enc_debug = Encoding.UTF8;
                StreamWriter writer_debug = new StreamWriter(debug_txt, false, enc_debug);
                writer_debug.WriteLine(input_image);
                writer_debug.WriteLine("mag_value " + mag_value.ToString());
                writer_debug.WriteLine("mag_mode_local " + mag_mode_local);
                writer_debug.WriteLine("Magick_resize_option " + Magick_resize_option);
                writer_debug.WriteLine("param_outformat " + param_outformat);
                writer_debug.WriteLine("param_output_quality " + param_output_quality);
                writer_debug.WriteLine("txtScale_ratio_exponent " + txtScale_ratio_exponent.ToString());
                writer_debug.WriteLine("scale_ratio_public " + scale_ratio_public.ToString());
                writer_debug.WriteLine("scale_ratio_local " + scale_ratio_local.ToString());
                writer_debug.WriteLine("Image_Width " + Image_Width);
                writer_debug.WriteLine("Image_Height " + Image_Height);
                writer_debug.WriteLine("output_width_public " + output_width_public.ToString());
                writer_debug.WriteLine("output_height_public " + output_height_public);
                writer_debug.WriteLine("output_width_local " + output_width_local.ToString());
                writer_debug.WriteLine("output_height_local " + output_height_local.ToString());
                writer_debug.WriteLine("binary_type " + binary_type.ToString());
                writer_debug.Close();

                */

                if (AlphaHas == true)
                {
                    startInfo.Arguments =
                       "/C .\\ImageMagick\\magick.exe convert \"" + input_image + "\" -channel RGB -separate -combine png24:\"" + temporaryPrefix + "-RGB" + r2 + "x.png" + "\" && " +
                          ".\\ImageMagick\\magick.exe convert \"" + input_image + "\" -channel matte -separate +matte png24:\"" + temporaryPrefix + "-Alpha" + r2 + "x.png" + "\""
                    ;
                    process.StartInfo = startInfo;
                    process.Start();
                    process.WaitForExit();
                }
                for (; run_times <= 10; run_times = run_times + 1)
                {
                    if (Cancel) return false;
                    output_temp = temporaryPrefix + "-" + r + "x.png";
                    output_rgb_temp = temporaryPrefix + "-RGB" + r + "x.png";
                    output_alpha_temp = temporaryPrefix + "-Alpha" + r + "x.png";
                    input_temp = temporaryPrefix + "-" + r2 + "x.png";
                    input_rgb_temp = temporaryPrefix + "-RGB" + r2 + "x.png";
                    input_alpha_temp = temporaryPrefix + "-Alpha" + r2 + "x.png";
                    if (run_times == 1)
                    {
                        if (AlphaHas == true)
                        {
                            if (scale_ratio_local == 1)
                            {
                                startInfo.Arguments = "/C " + binary_path + " -i \"" + input_rgb_temp + "\" -o \"" + output_rgb_temp + "\" -s " + mag_value + " " + noise_level_temp + " " + others_param;
                            }
                            else
                            {
                                startInfo.Arguments = "/C " + binary_path + " -i \"" + input_rgb_temp + "\" -o \"" + output_rgb_temp + "\" -s " + mag_value + " " + noise_level_temp + " " + others_param + "&& " +
                                                          binary_path + " -i \"" + input_alpha_temp + "\" -o \"" + output_alpha_temp + "\" -s " + mag_value + " " + noise_level_temp2 + " " + others_param;
                            }
                        }
                        else
                        {
                            startInfo.Arguments = "/C " + binary_path + " -i \"" + input_image + "\" -o \"" + output_temp + "\" -s " + mag_value + " " + noise_level_temp + " " + others_param;
                        }
                    }
                    else
                    {
                        if (AlphaHas == true)
                        {
                            startInfo.Arguments = "/C " + binary_path + " -i \"" + input_rgb_temp + "\" -o \"" + output_rgb_temp + "\"  -s " + mag_value + " " + noise_level_temp2 + " " + others_param + "&& " +
                                                          binary_path + " -i \"" + input_alpha_temp + "\" -o \"" + output_alpha_temp + "\" -s " + mag_value + " " + noise_level_temp2 + " " + others_param;
                        }
                        else
                        {
                            startInfo.Arguments = "/C " + binary_path + " -i \"" + input_temp + "\" -o \"" + output_temp + "\" -s " + mag_value + " " + noise_level_temp2 + " " + others_param;
                        }

                    }


                    process.StartInfo = startInfo;
                    process.Start();
                    var standardOutput = process.StandardOutput.ReadToEndAsync();
                    var standardError = process.StandardError.ReadToEndAsync();
                    process.WaitForExit();
                    string stdout = standardOutput.GetAwaiter().GetResult() + standardError.GetAwaiter().GetResult();
                    if (Cancel)
                        return false;
                    if (process.ExitCode != 0) if (Cancel == false)
                        {
                            System.Media.SystemSounds.Beep.Play();
                            CLIOutput.Dispatcher.Invoke(() => this.CLIOutput.AppendText("Error: The process failed and will be retried.\ncmd.exe " + startInfo.Arguments + "\n" + stdout + "\n"), DispatcherPriority.Background);
                            CLIOutput.Dispatcher.Invoke(() => CLIOutput.Select(CLIOutput.Text.Length, 0), DispatcherPriority.Background);
                        }
                    if (scale_ratio_local != 1)
                    {
                        new FileInfo(input_temp).Delete();
                        new FileInfo(input_rgb_temp).Delete();
                        new FileInfo(input_alpha_temp).Delete();
                    }
                    if (r >= scale_ratio_local) break;
                    if (mag_value == "4") r2 = r2 * 4;
                    if (mag_value == "2") r2 = r2 * 2;
                    if (binary_type.ToString() == "realsr")
                    {
                        mag_value = "4";
                        r = r * 4;
                    }
                    else if (binary_type.ToString() == "realesrgan")
                    {
                        if (param_model2.ToString().Replace("-n ", "") == "realesr-animevideov3" && r * 2 >= scale_ratio_local)
                        {
                            mag_value = "2";
                            r = r * 2;
                        }
                        else
                        {
                            mag_value = "4";
                            r = r * 4;
                        }
                    }
                    else if (binary_type.ToString() == "realcugan")
                    {
                        if (param_model2.ToString().Replace("-m ", "") == "models-se" && noise_level_temp != "-n 1" && noise_level_temp != "-n 2" && r * 4 <= scale_ratio_local)
                        {
                            mag_value = "4";
                            r = r * 4;
                        }
                        else
                        {
                            mag_value = "2";
                            r = r * 2;
                        }
                    }
                    else
                    {
                        mag_value = "2";
                        r = r * 2;
                    }
                }
                if (AlphaHas == true)
                {
                    startInfo.Arguments = "/C .\\ImageMagick\\magick.exe convert " + "\"" + output_rgb_temp + "\" " + "\"" + output_alpha_temp + "\" -compose CopyOpacity -composite " + param_output_quality + Magick_resize_option + "  \"" + output_final + "\"";
                    process.StartInfo = startInfo;
                    process.Start();
                    process.WaitForExit();
                    new FileInfo(output_rgb_temp).Delete();
                    new FileInfo(output_alpha_temp).Delete();
                }
                else
                {
                    if (Cancel) return false;
                    if (param_outformat.ToString() == "png" && Magick_resize_option.Trim() == "")
                    {
                        try
                        {
                            if (File.Exists(output_final))
                            {
                                File.Delete(output_final);
                            }
                            System.IO.File.Move(output_temp, output_final);
                        }
                        catch
                        { }
                    }
                    else
                    {
                        startInfo.Arguments = "/C .\\ImageMagick\\magick.exe convert " + "\"" + output_temp + "\" " + param_output_quality + Magick_resize_option + "  \"" + output_final + "\"";
                        process.StartInfo = startInfo;
                        process.Start();
                        process.WaitForExit();
                        new FileInfo(output_temp).Delete();
                    }

                }
                if (!File.Exists(output_final))
                {
                    if (retryCount == 5)
                    {
                        System.Media.SystemSounds.Beep.Play();
                        CLIOutput.Dispatcher.Invoke(() => this.CLIOutput.AppendText("Error: Output file could not be found.\ninput " + input_image + "\noutput " + output_final + "\n\n"), DispatcherPriority.Background);
                        CLIOutput.Dispatcher.Invoke(() => CLIOutput.Select(CLIOutput.Text.Length, 0), DispatcherPriority.Background);
                        try
                        {
                            Encoding enc = Encoding.UTF8;
                            StreamWriter writer = new StreamWriter(Path.Combine(App.ResourcesDirectory, "error_log.txt"), true, enc);
                            writer.WriteLine(System.DateTime.Now.ToString());
                            writer.WriteLine("Error: Output file could not be found.");
                            writer.WriteLine("input  " + input_image);
                            writer.WriteLine("output " + output_final + "\r\n");
                            writer.Close();
                        }
                        catch
                        { }
                    }
                }
                else
                {
                    return true;
                }
            }
            return false;
        }

        public void Errormessage(string x)
        {
            System.Media.SystemSounds.Beep.Play();
            MessageBox.Show(@x);
            btnAbort.IsEnabled = false;
            btnRun.IsEnabled = true;
            return;
        }

        private const string PngFormatTag = "0";
        private const int PngQuality = 100;
        private string editableQualityText;
        private bool qualityLockedForPng;

        private bool IsPngOutput => (txtOutExt.SelectedItem as ComboBoxItem)?.Tag as string == PngFormatTag;

        private void OnOutputFormatChanged(object sender, SelectionChangedEventArgs e)
        {
            string format = ChangedOption(e);
            if (editableQualityText != null && format != null)
                UpdateQualitySelection(format == PngFormatTag);
        }

        private void UpdateQualitySelection(bool isPng)
        {
            if (isPng == qualityLockedForPng)
                return;

            if (isPng)
            {
                int quality;
                if (TryReadOutputQuality(out quality))
                    editableQualityText = quality.ToString(CultureInfo.InvariantCulture);
                qualityPicker.Text = PngQuality.ToString(CultureInfo.InvariantCulture);
            }
            else
                qualityPicker.Text = editableQualityText;

            qualityLockedForPng = isPng;
            qualityPicker.IsEnabled = !isPng;
            string help = isPng ? "Batch_PngQualityFixed" : "Batch_QualityHelp";
            qualityPicker.SetResourceReference(FrameworkElement.ToolTipProperty, help);
            qualityPicker.SetResourceReference(System.Windows.Automation.AutomationProperties.HelpTextProperty, help);
        }

        private bool TryReadOutputQuality(out int quality)
        {
            return TryParseOutputQuality(qualityPicker.Text, out quality);
        }

        private static bool TryParseOutputQuality(string text, out int quality)
        {
            return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out quality)
                && quality >= 0 && quality <= 100;
        }

        async private void OnRun(object sender, RoutedEventArgs e)
        {
            Cancel = false;
            string engine = SelectedEngine();
            string engineType = engine.Substring(0, engine.IndexOf('-'));
            string executable = engine + (engineType == "waifu2x" && checkPrecision_fp32.IsChecked == true ? "-fp32" : "") + ".exe";
            string relativeBinary = Path.Combine(engine, executable);
            string missing = !File.Exists(Path.Combine(App.EnginesDirectory, relativeBinary))
                ? relativeBinary
                : !File.Exists(Path.Combine(App.EnginesDirectory, "ImageMagick", "magick.exe"))
                    ? Path.Combine("ImageMagick", "magick.exe") : null;
            if (missing != null)
            {
                MessageBox.Show(string.Format(Ui("MissingComponent"), missing));
                return;
            }
            binary_path.Clear().Append(Path.Combine(".", relativeBinary)).Append(' ');
            binary_type.Clear().Append(engineType);

            if (images.Count == 0)
            {
                MessageBox.Show(Ui("NoImages"));
                return;
            }

            int outputQuality = PngQuality;
            if (!IsPngOutput && !TryReadOutputQuality(out outputQuality))
            {
                MessageBox.Show(this, Ui("InvalidQuality"));
                jobConfigurationTab.IsSelected = true;
                await Dispatcher.InvokeAsync(new Action(() => qualityPicker.Focus()), DispatcherPriority.Input);
                return;
            }

            if (this.txtDstPath.Text.Trim() != "") if (!Directory.Exists(this.txtDstPath.Text))
                {
                    try
                    {
                        Directory.CreateDirectory(this.txtDstPath.Text);
                    }
                    catch
                    {
                        MessageBox.Show(Ui("CannotCreateOutput"));
                        return;
                    }
                }

            // Sets Source
            // The source must be a file or folder that exists

            param_tta.Clear();
            if (checkTTAmode.IsChecked == true)
            {
                param_tta.Append("-x");
            }

            string gpuId = SelectedGpuId();
            if (gpuId.Length != 0 && !Regex.IsMatch(gpuId, @"^\d+$"))
            {
                MessageBox.Show(Ui("InvalidGPU"));
                return;
            }
            param_gpu_id.Clear();
            if (gpuId.Length != 0)
                param_gpu_id.Append("-g ").Append(gpuId);

            param_block.Clear();
            if (!string.IsNullOrWhiteSpace(txtBlocksize.Text))
            {
                int blockSize;
                if (!int.TryParse(txtBlocksize.Text, out blockSize) ||
                    (blockSize != 0 && (blockSize < 32 || blockSize % 4 != 0)))
                {
                    MessageBox.Show(Ui("InvalidBlock"));
                    return;
                }
                param_block.Append("-t ").Append(blockSize.ToString(CultureInfo.InvariantCulture));
            }

            param_outformat.Clear();
            param_outformat.Append(txtOutExt.Text);

            param_output_quality.Clear();
            string qualityArgument = outputQuality.ToString(CultureInfo.InvariantCulture);
            if (param_outformat.ToString() == "webp")
            {
                if (outputQuality == 100)
                {
                    param_output_quality.Append("-define webp:lossless=true");
                }
                else
                {
                    param_output_quality.Append("-quality ").Append(qualityArgument);
                }
            }
            else if (param_outformat.ToString() == "jpg")
            {
                param_output_quality.Append("( +clone -alpha opaque -fill white -colorize 100% ) +swap -geometry +0+0 -compose Over -composite -alpha off -quality ")
                    .Append(qualityArgument);
            }
            else
            {
                param_output_quality.Append("-quality ").Append(qualityArgument);
            }

            /*
            if (((int.Parse(txtScale_ratio.Text) & int.Parse(txtScale_ratio.Text) - 1)) != 0)
            {
                MessageBox.Show(@"Magnification must be a power of two.");
                return;
            }
            */
            param_mode2.Clear();
            param_mode2.Append(param_mode.ToString());
            if (param_mode2.ToString() == "noise") if (param_model.ToString().Replace("-m ", "") != "models-cunet")
                {
                    MessageBox.Show(Ui("DenoiseOnlyCunet"));
                    return;
                }

            int workers;
            if (!int.TryParse(txtThread.Text, out workers) || workers < 1)
            {
                MessageBox.Show(Ui("InvalidWorkers"));
                return;
            }

            param_model2.Clear();
            param_model2.Append(param_model.ToString());

            param_denoise2.Clear();
            param_denoise2.Append("-n ");
            param_denoise2.Append(param_denoise.ToString());
            output_width_public = 0;
            output_height_public = 0;
            // Set mode

            if (param_mode2.ToString() == "scale")
            {
                param_denoise2.Clear();
                param_denoise2.Append("-n ");
                param_denoise2.Append("-1");
            }

            scale_ratio_public = 2;
            if (param_mode2.ToString() != "noise" && param_mag_mode.ToString() == "Scale_ratio_mode" &&
                (!float.TryParse(txtScale_ratio.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out scale_ratio_public) || scale_ratio_public < 1 || float.IsInfinity(scale_ratio_public)))
            {
                MessageBox.Show(Ui("InvalidScale"));
                return;
            }

            txtScale_ratio_exponent = false;
            if (binary_type.ToString() != "realesrgan" && System.Text.RegularExpressions.Regex.IsMatch(
                txtScale_ratio.Text,
                @"^(2|4|8|16|32|64|128|256|512|1024)$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                txtScale_ratio_exponent = true;
            }
            if (binary_type.ToString() == "realesrgan" && System.Text.RegularExpressions.Regex.IsMatch(
                txtScale_ratio.Text,
                @"^(4|16|64|128|512)$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
            {
                txtScale_ratio_exponent = true;
            }

            if (param_mode2.ToString() != "noise") if (param_mag_mode.ToString() == "Width_mode") if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_width.Text,
                @"^(\d+)$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
                    {
                        output_width_public = int.Parse(txtOutput_width.Text);
                    }
                    else
                    {
                        MessageBox.Show(Ui("InvalidWidth"));
                        return;
                    }

            if (param_mode2.ToString() != "noise") if (param_mag_mode.ToString() == "Height_mode") if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_height.Text,
                @"^(\d+)$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
                    {
                        output_height_public = int.Parse(txtOutput_height.Text);
                    }
                    else
                    {
                        MessageBox.Show(Ui("InvalidHeight"));
                        return;
                    }

            if (param_mode2.ToString() != "noise") if (param_mag_mode.ToString() == "Width_height_mode") if (System.Text.RegularExpressions.Regex.IsMatch(
                txtOutput_width_height.Text,
                @"^(\d+x\d+)$",
                System.Text.RegularExpressions.RegexOptions.ECMAScript))
                    {
                        string[] width_height = txtOutput_width_height.Text.Split('x');
                        output_width_public = int.Parse(width_height[0]);
                        output_height_public = int.Parse(width_height[1]);
                    }
                    else
                    {
                        MessageBox.Show(Ui("InvalidDimensions"));
                        return;
                    }

            param_dst.Clear();
            param_dst.Append(this.txtDstPath.Text);

            param_dst_suffix.Clear();
            if (this.txtDstPath.Text.Trim() == "")
            {
                if (param_model.ToString().Replace("-m ", "") == "models-cunet")
                { param_dst_suffix.Append("(CUnet)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-upconv_7_anime_style_art_rgb")
                { param_dst_suffix.Append("(UpRGB)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-upconv_7_photo")
                { param_dst_suffix.Append("(UpPhoto)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-se")
                { param_dst_suffix.Append("(Real-CUGAN-se)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-pro")
                { param_dst_suffix.Append("(Real-CUGAN-pro)"); }
                if (param_model.ToString().Replace("-n ", "") == "realesrgan-x4plus")
                { param_dst_suffix.Append("(realesrgan-x4plus)"); }
                if (param_model.ToString().Replace("-n ", "") == "realesrnet-x4plus")
                { param_dst_suffix.Append("(realesrnet-x4plus)"); }
                if (param_model.ToString().Replace("-n ", "") == "realesrgan-x4plus-anime")
                { param_dst_suffix.Append("(realesrgan-x4plus-anime)"); }
                if (param_model.ToString().Replace("-n ", "") == "realesr-animevideov3")
                { param_dst_suffix.Append("(realesr-animevideov3)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-DF2K")
                { param_dst_suffix.Append("(DF2K)"); }
                if (param_model.ToString().Replace("-m ", "") == "models-DF2K_JPEG")
                { param_dst_suffix.Append("(DF2K_JPEG)"); }
                param_dst_suffix.Append("(");
                param_dst_suffix.Append(param_mode2.ToString().Replace("-m ", ""));
                param_dst_suffix.Append(")");
                if (param_mode2.ToString() == "noise" || param_mode2.ToString() == "noise_scale" || param_mode2.ToString() == "auto_scale")
                {
                    param_dst_suffix.Append("(");
                    param_dst_suffix.Append("Level");
                    param_dst_suffix.Append(param_denoise.ToString());
                    param_dst_suffix.Append(")");
                }
                if (checkTTAmode.IsChecked == true)
                {
                    param_dst_suffix.Append("(tta)");
                }

                if (param_mode2.ToString() == "scale" || param_mode2.ToString() == "noise_scale" || param_mode2.ToString() == "auto_scale")
                {
                    if (param_mag_mode.ToString() == "Scale_ratio_mode")
                    {
                        param_dst_suffix.Append("(x");
                        param_dst_suffix.Append(txtScale_ratio.Text);
                        param_dst_suffix.Append(")");
                    }
                    if (param_mag_mode.ToString() == "Width_mode")
                    {
                        param_dst_suffix.Append("(width ");
                        param_dst_suffix.Append(output_width_public);
                        param_dst_suffix.Append(")");
                    }
                    if (param_mag_mode.ToString() == "Height_mode")
                    {
                        param_dst_suffix.Append("(height ");
                        param_dst_suffix.Append(output_height_public);
                        param_dst_suffix.Append(")");
                    }
                    if (param_mag_mode.ToString() == "Width_height_mode")
                    {
                        param_dst_suffix.Append("(");
                        if (checkKeep_aspect_ratio.IsChecked == true)
                        {
                            param_dst_suffix.Append("within ");
                        }
                        param_dst_suffix.Append(output_width_public);
                        param_dst_suffix.Append("x");
                        param_dst_suffix.Append(output_height_public);
                        param_dst_suffix.Append(")");
                    }

                }
                if (binary_type.ToString() == "waifu2x" && checkPrecision_fp32.IsChecked == true)
                {
                    param_dst_suffix.Append("(FP32)");
                }
            }
            Keep_aspect_ratio = checkKeep_aspect_ratio.IsChecked.Value;
            Output_no_overwirit = checkOutput_no_overwirit.IsChecked.Value;
            Alphachannel_ImageMagick = checkAlphachannel_ImageMagick.IsChecked.Value;
            if (param_mode2.ToString() == "noise")
            { scale_ratio_public = 1; }

            ShowBatchGpu(gpuId);
            await RunBatch(workers);
        }


    }
}
