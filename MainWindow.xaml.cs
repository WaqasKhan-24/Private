using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NAudio.CoreAudioApi;

namespace InterpreterAudio;

public partial class MainWindow : Window
{
    public List<DeviceInfo> MicDevices { get; }
    public List<DeviceInfo> RenderDevices { get; }
    public ObservableCollection<AppRow> Apps { get; } = new();

    readonly AppSettings _settings = AppSettings.Load();
    readonly DispatcherTimer _meter = new() { Interval = TimeSpan.FromMilliseconds(60) };
    MicProcessor? _proc;
    bool _ready;

    public MainWindow()
    {
        // Hide the cable's own "CABLE Output" mic so it can't be picked by mistake (would cause an echo loop).
        MicDevices = AudioDevices.Get(DataFlow.Capture).Where(d => !d.Name.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase)).ToList();
        RenderDevices = AudioDevices.Get(DataFlow.Render);
        InitializeComponent();

        MicBox.SelectedItem = MicDevices.FirstOrDefault(d => d.Id == _settings.MicId) ?? MicDevices.FirstOrDefault();
        OutBox.SelectedItem = RenderDevices.FirstOrDefault(d => d.Id == _settings.OutId)
                              ?? RenderDevices.FirstOrDefault(d => d.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
        NoiseCheck.IsChecked = _settings.Noise;
        BassSlider.Value = _settings.Bass;
        ClaritySlider.Value = _settings.Clarity;
        VolumeSlider.Value = _settings.Volume;

        if (OutBox.SelectedItem is null)
            MicStatus.Text = "Virtual cable not found. Install VB-Cable, restart this program, then choose 'CABLE Input' above.";

        _meter.Tick += (_, _) => { if (_proc != null) Meter.Value = Math.Min(1, _proc.ReadPeak()); };
        _meter.Start();
        _ready = true;
        RefreshApps();
        Closing += (_, _) => { SaveSettings(); _proc?.Dispose(); };
    }

    void PushSettings()
    {
        if (_proc == null) return;
        _proc.Noise = NoiseCheck.IsChecked == true;
        _proc.BassDb = (float)BassSlider.Value;
        _proc.ClarityDb = (float)ClaritySlider.Value;
        _proc.VolumeDb = (float)VolumeSlider.Value;
    }

    void SaveSettings()
    {
        _settings.MicId = (MicBox.SelectedItem as DeviceInfo)?.Id;
        _settings.OutId = (OutBox.SelectedItem as DeviceInfo)?.Id;
        _settings.Noise = NoiseCheck.IsChecked == true;
        _settings.Bass = BassSlider.Value;
        _settings.Clarity = ClaritySlider.Value;
        _settings.Volume = VolumeSlider.Value;
        _settings.Save();
    }

    void Setting_Changed(object sender, RoutedEventArgs e) { if (_ready) PushSettings(); }
    void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (_ready) PushSettings(); }

    void Start_Click(object sender, RoutedEventArgs e)
    {
        if (_proc != null)
        {
            _proc.Dispose(); _proc = null;
            StartBtn.Content = "Start"; MicBox.IsEnabled = OutBox.IsEnabled = true;
            Meter.Value = 0; MicStatus.Text = "Stopped.";
            return;
        }
        if (MicBox.SelectedItem is not DeviceInfo mic || OutBox.SelectedItem is not DeviceInfo outDev)
        {
            MicStatus.Text = "Choose a microphone and the virtual cable first."; return;
        }
        if (mic.Id == outDev.Id) { MicStatus.Text = "Microphone and output must be different devices."; return; }
        try
        {
            _proc = new MicProcessor(mic.Id, outDev.Id);
            PushSettings();
            _proc.Start();
            StartBtn.Content = "Stop"; MicBox.IsEnabled = OutBox.IsEnabled = false;
            MicStatus.Text = "Running. In your call app, choose 'CABLE Output' as the microphone.";
            SaveSettings();
        }
        catch (Exception ex)
        {
            _proc?.Dispose(); _proc = null;
            MicStatus.Text = "Could not start: " + ex.Message;
        }
    }

    void RefreshApps()
    {
        Apps.Clear();
        foreach (var (proc, devId) in AppRouter.GetAudioApps())
        {
            var dev = RenderDevices.FirstOrDefault(d => d.Id == devId);
            Apps.Add(new AppRow { ProcessName = proc, Selected = dev, AppliedId = dev?.Id });
        }
        RouteStatus.Text = AppRouter.HasHelper
            ? (Apps.Count == 0 ? "No apps are playing sound right now." : "")
            : "SoundVolumeView.exe is missing next to this program, so speaker switching is disabled (see README).";
    }

    void Refresh_Click(object sender, RoutedEventArgs e) => RefreshApps();

    void AppDevice_Closed(object? sender, EventArgs e)
    {
        if (sender is not ComboBox cb || cb.DataContext is not AppRow row || cb.SelectedItem is not DeviceInfo dev) return;
        if (dev.Id == row.AppliedId) return;
        var (ok, msg) = AppRouter.SetAppDevice(row.ProcessName, dev);
        if (ok) { row.AppliedId = dev.Id; RouteStatus.Text = $"{row.ProcessName} now plays on: {dev.Name}"; }
        else RouteStatus.Text = $"Could not switch {row.ProcessName}: {msg}";
    }
}
