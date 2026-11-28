using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace waifu2x_ncnn_vulkan_gui
{
    public partial class MainWindow
    {
        private readonly ObservableCollection<QueuedImage> images = new ObservableCollection<QueuedImage>();
        private readonly Dictionary<string, Task<List<GpuOption>>> gpuProbes = new Dictionary<string, Task<List<GpuOption>>>();
        private bool loadingImages;
        private bool runningBatch;
        private int gpuProbeVersion;
        private string outputFolder;
        private string gpuOptionsEngine;
        private string batchGpuId;
        private string batchStatusKey;
        private object[] batchStatusArguments;

        private string Ui(string key)
        {
            return (string)FindResource("Batch_" + key);
        }

        private void InitializeBatchUi()
        {
            imageQueue.ItemsSource = images;
            gpuPicker.Text = Regex.IsMatch(Properties.Settings.Default.gpu_id, @"^\d+$")
                ? Properties.Settings.Default.gpu_id : "";
            App.Instance.LangChangedEvent += (_, __) =>
            {
                foreach (var image in images)
                    image.RefreshStatus();
                SetBatchStatus(batchStatusKey, batchStatusArguments);
                RefreshGpuOptions();
            };
            RefreshGpuOptions();
        }

        private void SetBatchStatus(string key, params object[] arguments)
        {
            batchStatusKey = key;
            batchStatusArguments = arguments;
            pLabel.Text = key == null ? "" : string.Format(Ui(key), arguments);
        }

        private sealed class QueuedImage : INotifyPropertyChanged
        {
            private readonly MainWindow owner;
            private bool thumbnailLoaded;
            private BitmapImage thumbnail;
            private string status = "Waiting";

            public QueuedImage(MainWindow owner, string path, string root)
            {
                this.owner = owner;
                Path = path;
                Root = root;
            }

            public string Path { get; private set; }
            public string Root { get; private set; }
            public string Name { get { return System.IO.Path.GetFileName(Path); } }
            public string Status { get { return owner.Ui(status); } }
            public BitmapImage Thumbnail
            {
                get
                {
                    if (thumbnailLoaded)
                        return thumbnail;
                    thumbnailLoaded = true;
                    try
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.DecodePixelWidth = 64;
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(Path, UriKind.Absolute);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        thumbnail = bitmap;
                    }
                    catch (Exception ex) when (ex is IOException || ex is NotSupportedException ||
                                               ex is ArgumentException || ex is FormatException)
                    {
                        // The engine may support formats for which WPF has no thumbnail codec.
                    }
                    return thumbnail;
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;

            public void SetStatus(string value)
            {
                status = value;
                RefreshStatus();
            }

            public void SetIfWaiting(string value)
            {
                if (status == "Waiting" || status == "Processing")
                    SetStatus(value);
            }

            public void RefreshStatus()
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
            }
        }

        private async Task AddImages(IEnumerable<string> paths)
        {
            if (loadingImages || runningBatch)
                return;
            loadingImages = true;
            jobSettings.IsEnabled = btnRun.IsEnabled = false;
            SetBatchStatus("Loading");
            try
            {
                var found = await Task.Run(() => paths.SelectMany(path => Directory.Exists(path)
                    ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                        .Where(file => Regex.IsMatch(file, @"\.(jpe?g|png|bmp|gif|tiff?|webp)$", RegexOptions.IgnoreCase))
                        .Select(file => new QueuedImage(this, Path.GetFullPath(file), Path.GetFullPath(path)))
                    : File.Exists(path) ? new[] { new QueuedImage(this, Path.GetFullPath(path), null) }
                    : Enumerable.Empty<QueuedImage>()).ToList());
                var existing = new HashSet<string>(images.Select(image => image.Path), StringComparer.OrdinalIgnoreCase);
                foreach (var image in found.Where(image => existing.Add(image.Path)))
                    images.Add(image);
                if (found.Count == 0)
                    SetBatchStatus("NoImages");
                else
                    SetBatchStatus("Queued", images.Count);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                RecordError(ex.Message);
                SetBatchStatus("ReadError");
            }
            finally
            {
                loadingImages = false;
                jobSettings.IsEnabled = btnRun.IsEnabled = true;
            }
        }

        private async void OnAddFolder(object sender, RoutedEventArgs e)
        {
            using (var dialog = new Forms.FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                    await AddImages(new[] { dialog.SelectedPath });
            }
        }

        private void OnPreset(object sender, RoutedEventArgs e)
        {
            txtModel.SelectedValue = ((Button)sender).Tag;
            modePicker.SelectedValue = "scale";
            scalePicker.SelectedValue = "Scale_ratio_mode";
            txtScale_ratio.Text = "2";
        }

        private void OnOpenOutput(object sender, RoutedEventArgs e)
        {
            if (outputFolder == null)
                return;
            try
            {
                if (Directory.Exists(outputFolder))
                    Process.Start(new ProcessStartInfo(outputFolder) { UseShellExecute = true });
            }
            catch (Win32Exception ex)
            {
                RecordError(ex.Message);
                logDetails.IsExpanded = true;
            }
        }

        private string OutputPath(QueuedImage image)
        {
            string destination = param_dst.ToString().Trim();
            if (destination.Length != 0)
                destination = Path.GetFullPath(destination);
            string filename = Path.GetFileNameWithoutExtension(image.Path);
            if (image.Root == null)
                return Path.Combine(destination.Length == 0 ? Path.GetDirectoryName(image.Path) : destination,
                    filename + param_dst_suffix + "." + param_outformat);

            string root = image.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string relative = Path.GetDirectoryName(image.Path).Substring(root.Length)
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Path.Combine(destination.Length == 0 ? root + param_dst_suffix : destination,
                relative, filename + "." + param_outformat);
        }

        private void RecordError(string message)
        {
            CLIOutput.AppendText(message + Environment.NewLine);
            CLIOutput.ScrollToEnd();
        }

        private string ProcessImage(QueuedImage image, string destination, string scaleMode, string mode)
        {
            if (Output_no_overwirit && File.Exists(destination))
                return "Skipped";

            string folder = Path.GetDirectoryName(destination);
            Directory.CreateDirectory(folder);
            string staged = Path.Combine(folder, ".waifu2x-" + Guid.NewGuid().ToString("N") + Path.GetExtension(destination));
            try
            {
                if (!run_waifu2x(image.Path, staged, scaleMode, mode))
                    return Cancel ? "Cancelled" : "Failed";
                if (Cancel)
                    return "Cancelled";
                if (File.Exists(destination))
                {
                    if (Output_no_overwirit)
                        return "Skipped";
                    File.Replace(staged, destination, null);
                }
                else
                    File.Move(staged, destination);
                return "Done";
            }
            finally
            {
                if (File.Exists(staged))
                    File.Delete(staged);
            }
        }

        private async Task RunBatch(int workers)
        {
            var batch = images.ToArray();
            var inputPaths = new HashSet<string>(batch.Select(image => image.Path), StringComparer.OrdinalIgnoreCase);
            string scaleMode = param_mag_mode.ToString();
            string mode = param_mode2.ToString();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            int completed = 0;
            int failed = 0;
            runningBatch = true;
            jobSettings.IsEnabled = btnRun.IsEnabled = btnOpenOutput.IsEnabled = false;
            btnAbort.IsEnabled = true;
            outputFolder = null;
            CLIOutput.Clear();
            prgbar.Maximum = batch.Length;
            prgbar.Value = 0;
            SetBatchStatus("Queued", batch.Length);
            foreach (var image in batch)
                image.SetStatus("Waiting");

            try
            {
                await Task.Run(() => Parallel.ForEach(batch.GroupBy(OutputPath, StringComparer.OrdinalIgnoreCase),
                    new ParallelOptions { MaxDegreeOfParallelism = workers }, group =>
                    {
                        foreach (var image in group)
                        {
                            if (Cancel)
                                break;
                            Dispatcher.Invoke(() => image.SetStatus("Processing"));
                            string status;
                            try
                            {
                                if (inputPaths.Contains(group.Key) && !Output_no_overwirit)
                                {
                                    Dispatcher.Invoke(() => RecordError(Ui("OutputIsInput") + " " + group.Key));
                                    status = "Failed";
                                }
                                else
                                    status = ProcessImage(image, group.Key, scaleMode, mode);
                            }
                            catch (Exception ex)
                            {
                                Dispatcher.Invoke(() => RecordError(image.Path + ": " + ex.Message));
                                status = "Failed";
                            }
                            Dispatcher.Invoke(() =>
                            {
                                image.SetStatus(status);
                                if (status == "Cancelled")
                                    return;
                                if (status == "Failed")
                                    failed++;
                                else if (outputFolder == null)
                                    outputFolder = param_dst.ToString().Trim().Length > 0 ? param_dst.ToString().Trim() : Path.GetDirectoryName(group.Key);
                                completed++;
                                prgbar.Value = completed;
                                var remaining = TimeSpan.FromSeconds(timer.Elapsed.TotalSeconds * (batch.Length - completed) / completed);
                                if (!Cancel)
                                    SetBatchStatus("Progress", completed, batch.Length, remaining.ToString(@"hh\:mm\:ss"));
                            });
                        }
                    }));
            }
            catch (Exception ex)
            {
                RecordError(ex.Message);
                failed++;
            }
            finally
            {
                foreach (var image in batch)
                    image.SetIfWaiting(Cancel ? "Cancelled" : "Failed");
                SetBatchStatus(Cancel ? "Stopped" : "Finished",
                    completed, batch.Length, failed, timer.Elapsed.ToString(@"hh\:mm\:ss"));
                if (failed > 0)
                    logDetails.IsExpanded = true;
                runningBatch = false;
                jobSettings.IsEnabled = btnRun.IsEnabled = true;
                btnAbort.IsEnabled = false;
                btnOpenOutput.IsEnabled = outputFolder != null && Directory.Exists(outputFolder);
                if (checkSoundBeep.IsChecked == true)
                    System.Media.SystemSounds.Beep.Play();
            }
        }

        private sealed class GpuOption
        {
            public string Id { get; set; }
            public string Label { get; set; }
            public bool Integrated { get; set; }
        }

        private void ShowBatchGpu(string id)
        {
            batchGpuId = id;
            var choices = gpuOptionsEngine == SelectedEngine() ? gpuPicker.ItemsSource as List<GpuOption> : null;
            var devices = choices == null ? new List<GpuOption>() : choices.Where(gpu => gpu.Id.Length != 0).ToList();
            var selected = id.Length == 0
                ? (devices.Count == 1 ? devices[0] : null)
                : devices.FirstOrDefault(gpu => gpu.Id == id);
            gpuStatus.Text = string.Format(Ui("UsingGPU"),
                selected != null ? selected.Label : id.Length == 0 ? Ui("DefaultGPU") : "#" + id);
        }

        private string SelectedGpuId()
        {
            var selected = gpuPicker.SelectedItem as GpuOption;
            return selected != null && gpuPicker.Text == selected.Label ? selected.Id : gpuPicker.Text.Trim();
        }

        private string SelectedEngine()
        {
            string model = txtModel.SelectedValue as string ?? "";
            if (model.StartsWith("realesr", StringComparison.Ordinal))
                return "realesrgan-ncnn-vulkan";
            if (model.StartsWith("models-DF2K", StringComparison.Ordinal))
                return "realsr-ncnn-vulkan";
            if (model == "models-se" || model == "models-pro")
                return "realcugan-ncnn-vulkan";
            return "waifu2x-ncnn-vulkan";
        }

        private void OnDetectGpu(object sender, RoutedEventArgs e)
        {
            gpuProbes.Remove(SelectedEngine());
            RefreshGpuOptions();
        }

        private async void RefreshGpuOptions()
        {
            int version = ++gpuProbeVersion;
            string stem = SelectedEngine();
            string previousId = SelectedGpuId();
            string previousText = gpuPicker.Text;
            Task<List<GpuOption>> probe;
            if (!gpuProbes.TryGetValue(stem, out probe))
                gpuProbes[stem] = probe = Task.Run(() => ProbeGpu(stem));
            if (!runningBatch)
                gpuStatus.Text = Ui("DetectingGPU");
            List<GpuOption> detected = await probe;
            if (version != gpuProbeVersion)
                return;

            string selectedId = gpuPicker.Text == previousText ? previousId : SelectedGpuId();
            var choices = new List<GpuOption> { new GpuOption { Id = "", Label = Ui("DefaultGPU") } };
            choices.AddRange(detected.Select(gpu =>
            {
                bool integrated = gpu.Integrated;
                return new GpuOption
                {
                    Id = gpu.Id,
                    Label = gpu.Id + " · " + gpu.Label + (integrated ? " (" + Ui("IntegratedGPU") + ")" : "")
                };
            }));
            gpuPicker.ItemsSource = choices;
            gpuOptionsEngine = stem;
            gpuPicker.SelectedItem = choices.FirstOrDefault(gpu => gpu.Id == selectedId);
            if (gpuPicker.SelectedItem == null)
                gpuPicker.Text = selectedId;
            if (runningBatch)
                ShowBatchGpu(batchGpuId);
            else
                gpuStatus.Text = detected.Count == 0 ? Ui("NoGPUDetected") : "";
        }

        private static List<GpuOption> ProbeGpu(string stem)
        {
            string engineDir = Path.Combine(App.EnginesDirectory, stem);
            string executable = Path.Combine(engineDir, stem + ".exe");
            var devices = new List<GpuOption>();
            if (!File.Exists(executable))
                return devices;
            string emptyDirectory = Path.Combine(Path.GetTempPath(), "waifu2x-gpu-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(emptyDirectory);
                using (var process = Process.Start(new ProcessStartInfo(executable)
                {
                    WorkingDirectory = engineDir,
                    Arguments = "-i \"" + emptyDirectory + "\" -o \"" + emptyDirectory + "\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    var stdout = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(8000))
                    {
                        process.Kill();
                        return devices;
                    }
                    string output = stdout.GetAwaiter().GetResult() + "\n" + stderr.GetAwaiter().GetResult();
                    var integrated = VulkanIntegratedNames();
                    foreach (Match device in Regex.Matches(output, @"^\[(\d+) ([^\]\r\n]+)\]\s+queueC=", RegexOptions.Multiline))
                    {
                        string id = device.Groups[1].Value;
                        string name = device.Groups[2].Value.Trim();
                        if (!devices.Any(gpu => gpu.Id == id))
                            devices.Add(new GpuOption { Id = id, Label = name, Integrated = integrated.Contains(name) });
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is Win32Exception || ex is InvalidOperationException)
            {
                // Manual GPU IDs and the engine default remain available.
            }
            finally
            {
                try { Directory.Delete(emptyDirectory); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return devices;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct VulkanInstanceInfo
        {
            public uint Type;
            public IntPtr Next;
            public uint Flags;
            public IntPtr ApplicationInfo;
            public uint LayerCount;
            public IntPtr Layers;
            public uint ExtensionCount;
            public IntPtr Extensions;
        }

        [DllImport("vulkan-1.dll")]
        private static extern int vkCreateInstance(ref VulkanInstanceInfo info, IntPtr allocator, out IntPtr instance);
        [DllImport("vulkan-1.dll")]
        private static extern void vkDestroyInstance(IntPtr instance, IntPtr allocator);
        [DllImport("vulkan-1.dll")]
        private static extern int vkEnumeratePhysicalDevices(IntPtr instance, ref uint count, [Out] IntPtr[] devices);
        [DllImport("vulkan-1.dll")]
        private static extern void vkGetPhysicalDeviceProperties(IntPtr device, IntPtr properties);

        private static HashSet<string> VulkanIntegratedNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            const int integratedDevice = 1;
            const int deviceTypeOffset = 4 * sizeof(uint);
            const int deviceNameOffset = 5 * sizeof(uint);
            try
            {
                var info = new VulkanInstanceInfo { Type = 1 }; // VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO
                IntPtr instance;
                if (vkCreateInstance(ref info, IntPtr.Zero, out instance) != 0)
                    return names;
                try
                {
                    uint count = 0;
                    if (vkEnumeratePhysicalDevices(instance, ref count, null) != 0 || count == 0)
                        return names;
                    var devices = new IntPtr[count];
                    if (vkEnumeratePhysicalDevices(instance, ref count, devices) != 0)
                        return names;
                    // The native call writes the full VkPhysicalDeviceProperties structure.
                    IntPtr properties = Marshal.AllocHGlobal(4096);
                    try
                    {
                        foreach (var device in devices.Take((int)count))
                        {
                            vkGetPhysicalDeviceProperties(device, properties);
                            if (Marshal.ReadInt32(properties, deviceTypeOffset) == integratedDevice)
                                names.Add(Marshal.PtrToStringAnsi(IntPtr.Add(properties, deviceNameOffset)));
                        }
                    }
                    finally { Marshal.FreeHGlobal(properties); }
                }
                finally { vkDestroyInstance(instance, IntPtr.Zero); }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (BadImageFormatException) { }
            return names;
        }
    }
}
