using System.Management;
using System.Text.RegularExpressions;

namespace Manette8Bits;

public sealed record UsbDevice(string Name, string DeviceId, string? Vid, string? Pid);

/// <summary>Recherche les périphériques USB 8BitDo (VID 2DC8 ou nom contenant « 8BitDo »).</summary>
static partial class UsbDetector
{
    const string Query =
        @"SELECT Name, DeviceID FROM Win32_PnPEntity " +
        @"WHERE DeviceID LIKE 'USB\\%' AND (DeviceID LIKE '%VID[_]2DC8%' OR Name LIKE '%8BitDo%')";

    [GeneratedRegex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex VidPidRegex();

    public static List<UsbDevice> Find8BitDo()
    {
        var result = new List<UsbDevice>();
        try
        {
            using var searcher = new ManagementObjectSearcher(Query);
            foreach (ManagementObject o in searcher.Get())
            {
                using (o)
                {
                    string id = o["DeviceID"] as string ?? "";
                    var m = VidPidRegex().Match(id);
                    result.Add(new UsbDevice(
                        o["Name"] as string ?? "Périphérique 8BitDo",
                        id,
                        m.Success ? m.Groups[1].Value.ToUpperInvariant() : null,
                        m.Success ? m.Groups[2].Value.ToUpperInvariant() : null));
                }
            }
        }
        catch (ManagementException)
        {
            // WMI indisponible : on se contente de la détection XInput.
        }

        // Le périphérique composite parent (sans &MI_ / &IG_) en premier.
        return result
            .OrderBy(d => d.DeviceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase) ||
                          d.DeviceId.Contains("&IG_", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
