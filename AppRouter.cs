using System.Diagnostics;
using System.IO;
using NAudio.CoreAudioApi;
namespace InterpreterAudio;

public class AppRow
{
    public string ProcessName { get; set; } = "";
    public DeviceInfo? Selected { get; set; }
    public string? AppliedId { get; set; }
}

public static class AppRouter
{
    static string SvvPath => Path.Combine(AppContext.BaseDirectory, "SoundVolumeView.exe");
    public static bool HasHelper => File.Exists(SvvPath);

    /// Lists apps that currently have an audio session, with the device they are playing on.
    public static List<(string Process, string DeviceId)> GetAudioApps()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int me = Environment.ProcessId;
        using var en = new MMDeviceEnumerator();
        foreach (var dev in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            try
            {
                var sm = dev.AudioSessionManager;
                sm.RefreshSessions();
                for (int i = 0; i < sm.Sessions.Count; i++)
                {
                    var s = sm.Sessions[i];
                    if (s.IsSystemSoundsSession || s.State == AudioSessionState.AudioSessionStateExpired) continue;
                    int pid = (int)s.GetProcessID;
                    if (pid == 0 || pid == me) continue;
                    try { result.TryAdd(Process.GetProcessById(pid).ProcessName, dev.ID); } catch { }
                }
            }
            catch { }
        }
        return result.Select(kv => (kv.Key, kv.Value)).OrderBy(x => x.Key).ToList();
    }

    public static (bool ok, string message) SetAppDevice(string processName, DeviceInfo device)
    {
        if (!HasHelper) return (false, "SoundVolumeView.exe not found next to the program (see README).");
        var psi = new ProcessStartInfo(SvvPath)
        {
            CreateNoWindow = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("/SetAppDefault");
        psi.ArgumentList.Add(device.CliId);
        psi.ArgumentList.Add("all");
        psi.ArgumentList.Add(processName + ".exe");
        try
        {
            using var p = Process.Start(psi)!;
            if (!p.WaitForExit(8000)) return (false, "Timed out.");
            return p.ExitCode == 0 ? (true, "") : (false, $"Helper returned code {p.ExitCode}.");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }
}
