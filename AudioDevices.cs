using NAudio.CoreAudioApi;
namespace InterpreterAudio;

public record DeviceInfo(string Id, string Name, string CliId);

public static class AudioDevices
{
    // Builds the "Command-Line Friendly ID" format that SoundVolumeView understands:
    //   <adapter name>\Device\<endpoint name>\Render
    static string CliId(MMDevice d, string dir)
    {
        string adapter = d.DeviceFriendlyName;
        string desc = "";
        try { desc = d.Properties[PropertyKeys.PKEY_Device_DeviceDesc].Value as string ?? ""; } catch { }
        if (desc == "")
        {
            string fn = d.FriendlyName;
            int i = fn.LastIndexOf(" (");
            desc = i > 0 ? fn[..i] : fn;
        }
        return $"{adapter}\\Device\\{desc}\\{dir}";
    }

    public static List<DeviceInfo> Get(DataFlow flow)
    {
        using var en = new MMDeviceEnumerator();
        string dir = flow == DataFlow.Render ? "Render" : "Capture";
        return en.EnumerateAudioEndPoints(flow, DeviceState.Active)
                 .Select(d => new DeviceInfo(d.ID, d.FriendlyName, CliId(d, dir)))
                 .ToList();
    }

    public static MMDevice Open(string id)
    {
        using var en = new MMDeviceEnumerator();
        return en.GetDevice(id);
    }
}
