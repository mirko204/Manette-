using System.Runtime.InteropServices;

namespace Manette8Bits;

[StructLayout(LayoutKind.Sequential)]
public struct XInputGamepad
{
    public ushort Buttons;
    public byte LeftTrigger;
    public byte RightTrigger;
    public short ThumbLX;
    public short ThumbLY;
    public short ThumbRX;
    public short ThumbRY;

    public readonly bool SameAs(in XInputGamepad o) =>
        Buttons == o.Buttons && LeftTrigger == o.LeftTrigger && RightTrigger == o.RightTrigger &&
        ThumbLX == o.ThumbLX && ThumbLY == o.ThumbLY && ThumbRX == o.ThumbRX && ThumbRY == o.ThumbRY;
}

[StructLayout(LayoutKind.Sequential)]
struct XInputState
{
    public uint PacketNumber;
    public XInputGamepad Gamepad;
}

[StructLayout(LayoutKind.Sequential)]
struct XInputVibration
{
    public ushort LeftMotor;
    public ushort RightMotor;
}

[StructLayout(LayoutKind.Sequential)]
struct XInputCapabilitiesEx
{
    public byte Type;
    public byte SubType;
    public ushort Flags;
    public XInputGamepad Gamepad;
    public XInputVibration Vibration;
    public ushort VendorId;
    public ushort ProductId;
    public ushort ProductVersion;
    public ushort Unknown1;
    public uint Unknown2;
}

/// <summary>
/// Accès à xinput1_4.dll (Windows 10/11). Les fonctions « Ex » ne sont exportées que par
/// numéro : #100 renvoie aussi le bouton Guide, #108 renvoie le VID/PID USB de la manette.
/// </summary>
static class XInput
{
    public const int MaxControllers = 4;
    const uint ErrorSuccess = 0;

    [DllImport("xinput1_4.dll", EntryPoint = "#100")]
    static extern uint XInputGetStateEx(uint userIndex, out XInputState state);

    [DllImport("xinput1_4.dll", EntryPoint = "#108")]
    static extern uint XInputGetCapabilitiesEx(uint reserved, uint userIndex, uint flags, out XInputCapabilitiesEx caps);

    [DllImport("xinput1_4.dll")]
    static extern uint XInputSetState(uint userIndex, ref XInputVibration vibration);

    public static bool TryGetState(int slot, out XInputGamepad pad)
    {
        bool ok = XInputGetStateEx((uint)slot, out var state) == ErrorSuccess;
        pad = ok ? state.Gamepad : default;
        return ok;
    }

    public static bool TryGetVidPid(int slot, out ushort vid, out ushort pid)
    {
        vid = pid = 0;
        try
        {
            if (XInputGetCapabilitiesEx(1, (uint)slot, 0, out var caps) != ErrorSuccess) return false;
            vid = caps.VendorId;
            pid = caps.ProductId;
            return true;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public static void SetVibration(int slot, ushort left, ushort right)
    {
        var v = new XInputVibration { LeftMotor = left, RightMotor = right };
        XInputSetState((uint)slot, ref v);
    }
}
