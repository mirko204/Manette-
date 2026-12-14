using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace Manette8Bits;

public sealed record BridgeSnapshot(
    string? DriverError,
    bool VirtualConnected,
    int VirtualSlot,
    int SourceSlot,
    ushort SourceVid,
    ushort SourcePid,
    bool EightBit,
    XInputGamepad Input,
    XInputGamepad Output);

/// <summary>
/// Lit la manette physique via XInput (≈1000 fois par seconde), applique le mode 8 bits
/// aux deux sticks et recopie le résultat sur une manette Xbox 360 virtuelle (ViGEmBus).
/// Boutons et gâchettes sont transmis tels quels ; la vibration du jeu est renvoyée
/// vers la manette physique.
/// </summary>
public sealed class ControllerBridge : IDisposable
{
    public const ushort EightBitDoVid = 0x2DC8;
    const int ScanIntervalMs = 1000;
    const int UserIndexRetryMs = 250;

    ViGEmClient? _client;
    IXbox360Controller? _pad;
    Thread? _thread;
    volatile bool _running;
    volatile bool _eightBit;
    volatile bool _rescanRequested;
    volatile int _requestedSlot = -1;
    volatile int _sourceSlot = -1;
    volatile int _virtualSlot = -1;
    ushort _sourceVid, _sourcePid;
    string? _driverError;
    BridgeSnapshot? _snapshot;

    public bool EightBitMode
    {
        get => _eightBit;
        set => _eightBit = value;
    }

    /// <summary>-1 = choix automatique, sinon numéro de slot XInput (0 à 3).</summary>
    public int RequestedSlot
    {
        get => _requestedSlot;
        set
        {
            _requestedSlot = value;
            _rescanRequested = true;
        }
    }

    public BridgeSnapshot? Snapshot => Volatile.Read(ref _snapshot);

    public void Start()
    {
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "Pont manette", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    void Run()
    {
        NativeTimer.timeBeginPeriod(1);
        try
        {
            // On choisit la manette physique avant que la manette virtuelle n'occupe un slot XInput.
            Rescan();
            ConnectVirtual();

            long nextScan = Environment.TickCount64 + ScanIntervalMs;
            long nextUserIndexTry = 0;
            XInputGamepad lastSent = default;
            bool sentOnce = false;

            while (_running)
            {
                long now = Environment.TickCount64;

                if (_pad != null && _virtualSlot < 0 && now >= nextUserIndexTry)
                {
                    TryReadVirtualSlot();
                    nextUserIndexTry = now + UserIndexRetryMs;
                }

                if (_rescanRequested || (_sourceSlot < 0 && now >= nextScan))
                {
                    _rescanRequested = false;
                    Rescan();
                    nextScan = now + ScanIntervalMs;
                }

                XInputGamepad input = default;
                int slot = _sourceSlot;
                bool connected = slot >= 0 && XInput.TryGetState(slot, out input);
                if (slot >= 0 && !connected)
                {
                    _sourceSlot = -1; // manette débranchée : on recherche au prochain tour
                    nextScan = now;
                }

                bool eightBit = _eightBit;
                // Manette absente : on envoie une position neutre.
                XInputGamepad output = connected ? Transform(input, eightBit) : default;

                if (_pad != null && (!sentOnce || !output.SameAs(lastSent)))
                {
                    if (Send(output))
                    {
                        lastSent = output;
                        sentOnce = true;
                    }
                }

                Volatile.Write(ref _snapshot, new BridgeSnapshot(
                    _driverError, _pad != null, _virtualSlot, _sourceSlot,
                    _sourceVid, _sourcePid, eightBit, input, output));

                Thread.Sleep(1);
            }
        }
        finally
        {
            NativeTimer.timeEndPeriod(1);
        }
    }

    public static XInputGamepad Transform(XInputGamepad g, bool eightBit)
    {
        if (!eightBit) return g;
        g.ThumbLX = StickQuantizer.To8Bit(g.ThumbLX);
        g.ThumbLY = StickQuantizer.To8Bit(g.ThumbLY);
        g.ThumbRX = StickQuantizer.To8Bit(g.ThumbRX);
        g.ThumbRY = StickQuantizer.To8Bit(g.ThumbRY);
        return g;
    }

    void Rescan()
    {
        int requested = _requestedSlot;
        int virtualSlot = _virtualSlot;
        int best = -1, bestScore = 0;
        ushort bestVid = 0, bestPid = 0;

        for (int i = 0; i < XInput.MaxControllers; i++)
        {
            if (i == virtualSlot) continue;
            if (requested >= 0 && i != requested) continue;
            if (!XInput.TryGetState(i, out _)) continue;

            XInput.TryGetVidPid(i, out ushort vid, out ushort pid);
            int score = vid == EightBitDoVid ? 2 : 1; // une 8BitDo est prioritaire
            if (score > bestScore)
            {
                best = i;
                bestScore = score;
                bestVid = vid;
                bestPid = pid;
            }
        }

        _sourceVid = bestVid;
        _sourcePid = bestPid;
        _sourceSlot = best;
    }

    void ConnectVirtual()
    {
        try
        {
            _client = new ViGEmClient();
            _pad = _client.CreateXbox360Controller();
            _pad.AutoSubmitReport = false;
            _pad.FeedbackReceived += OnFeedback;
            _pad.Connect();
        }
        catch (VigemBusNotFoundException)
        {
            _driverError = "Pilote ViGEmBus introuvable. Installez-le (voir README) puis relancez l'application.";
            DisposeVirtual();
        }
        catch (Exception ex)
        {
            _driverError = "Impossible de créer la manette virtuelle : " + ex.Message;
            DisposeVirtual();
        }
    }

    void TryReadVirtualSlot()
    {
        try
        {
            _virtualSlot = _pad!.UserIndex;
            // Si la manette virtuelle avait été choisie comme source, on en change.
            if (_sourceSlot == _virtualSlot) _rescanRequested = true;
        }
        catch (Exception)
        {
            // Slot pas encore attribué par Windows, on réessaiera.
        }
    }

    bool Send(in XInputGamepad g)
    {
        try
        {
            var pad = _pad!;
            pad.SetButtonsFull(g.Buttons);
            pad.SetSliderValue(Xbox360Slider.LeftTrigger, g.LeftTrigger);
            pad.SetSliderValue(Xbox360Slider.RightTrigger, g.RightTrigger);
            pad.SetAxisValue(Xbox360Axis.LeftThumbX, g.ThumbLX);
            pad.SetAxisValue(Xbox360Axis.LeftThumbY, g.ThumbLY);
            pad.SetAxisValue(Xbox360Axis.RightThumbX, g.ThumbRX);
            pad.SetAxisValue(Xbox360Axis.RightThumbY, g.ThumbRY);
            pad.SubmitReport();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    void OnFeedback(object sender, Xbox360FeedbackReceivedEventArgs e)
    {
        int slot = _sourceSlot;
        if (slot >= 0)
            XInput.SetVibration(slot, (ushort)(e.LargeMotor * 257), (ushort)(e.SmallMotor * 257));
    }

    void DisposeVirtual()
    {
        try { _pad?.Disconnect(); } catch (Exception) { }
        _pad = null;
        _client?.Dispose();
        _client = null;
    }

    public void Dispose()
    {
        _running = false;
        _thread?.Join(1000);
        int slot = _sourceSlot;
        if (slot >= 0) XInput.SetVibration(slot, 0, 0);
        DisposeVirtual();
    }

    static class NativeTimer
    {
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    }
}
