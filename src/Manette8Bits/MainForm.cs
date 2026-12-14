namespace Manette8Bits;

sealed class MainForm : Form
{
    static readonly (ushort Mask, string Name)[] ButtonNames =
    [
        (0x1000, "A"), (0x2000, "B"), (0x4000, "X"), (0x8000, "Y"),
        (0x0100, "LB"), (0x0200, "RB"), (0x0040, "L3"), (0x0080, "R3"),
        (0x0010, "Start"), (0x0020, "Back"), (0x0400, "Guide"),
        (0x0001, "Haut"), (0x0002, "Bas"), (0x0004, "Gauche"), (0x0008, "Droite"),
    ];

    static readonly string[] AxisNames =
    [
        "Stick gauche X (LX)", "Stick gauche Y (LY)",
        "Stick droit X (RX)", "Stick droit Y (RY)",
        "Gâchette gauche (LT)", "Gâchette droite (RT)",
    ];

    readonly ControllerBridge _bridge = new();
    readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 33 };
    readonly System.Windows.Forms.Timer _usbTimer = new() { Interval = 3000 };

    readonly CheckBox _toggle;
    readonly Label _lblDriver = StatusLabel();
    readonly Label _lblUsb = StatusLabel();
    readonly Label _lblSource = StatusLabel();
    readonly Label _lblVirtual = StatusLabel();
    readonly Label _lblHint = StatusLabel();
    readonly ComboBox _slotCombo;
    readonly Label[,] _cells = new Label[AxisNames.Length, 4];
    readonly StickView _leftStick = new();
    readonly StickView _rightStick = new();
    readonly Label _lblButtons = StatusLabel();

    List<UsbDevice> _usbDevices = [];
    bool _usbScanning;

    public MainForm()
    {
        Text = "Manette 8 bits";
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(820, 640);
        MinimumSize = new Size(760, 600);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        _toggle = new CheckBox
        {
            Appearance = Appearance.Button,
            Dock = DockStyle.Top,
            Height = 56,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
        };
        _toggle.CheckedChanged += (_, _) => ApplyToggle();

        _slotCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        _slotCombo.Items.AddRange(["Automatique (8BitDo en priorité)", "Slot XInput 1", "Slot XInput 2", "Slot XInput 3", "Slot XInput 4"]);
        _slotCombo.SelectedIndex = 0;
        _slotCombo.SelectedIndexChanged += (_, _) => _bridge.RequestedSlot = _slotCombo.SelectedIndex - 1;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildStatusPage());
        tabs.TabPages.Add(BuildTestPage());

        Controls.Add(tabs);
        Controls.Add(_toggle);

        ApplyToggle();
        _uiTimer.Tick += (_, _) => RefreshUi();
        _usbTimer.Tick += (_, _) => ScanUsb();

        Load += (_, _) =>
        {
            _bridge.Start();
            _uiTimer.Start();
            _usbTimer.Start();
            ScanUsb();
        };
        FormClosing += (_, _) =>
        {
            _uiTimer.Stop();
            _usbTimer.Stop();
            _bridge.Dispose();
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F8) _toggle.Checked = !_toggle.Checked;
        };
    }

    static Label StatusLabel() => new() { AutoSize = true, Margin = new Padding(3, 6, 3, 6) };

    TabPage BuildStatusPage()
    {
        var page = new TabPage("État") { Padding = new Padding(12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void Row(string title, Control value)
        {
            grid.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 6, 12, 6) });
            grid.Controls.Add(value);
        }

        Row("Pilote ViGEmBus :", _lblDriver);
        Row("8BitDo en USB :", _lblUsb);
        Row("Source :", _slotCombo);
        Row("Manette lue :", _lblSource);
        Row("Manette virtuelle :", _lblVirtual);

        _lblHint.MaximumSize = new Size(740, 0);
        _lblHint.ForeColor = Color.FromArgb(160, 80, 0);
        grid.Controls.Add(_lblHint);
        grid.SetColumnSpan(_lblHint, 2);

        var help = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(740, 0),
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 16, 3, 3),
            Text = "F8 ou le bouton du haut active/désactive le mode 8 bits.\n" +
                   "Mode 8 bits : chaque axe des deux sticks est limité à 256 niveaux (−128 à 127), " +
                   "le niveau 0 restant exactement au centre. Boutons et gâchettes sont transmis sans modification.",
        };
        grid.Controls.Add(help);
        grid.SetColumnSpan(help, 2);

        page.Controls.Add(grid);
        return page;
    }

    TabPage BuildTestPage()
    {
        var page = new TabPage("Écran de test") { Padding = new Padding(12) };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 5,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
        };
        string[] headers = ["Axe", "Entrée (manette)", "Niveau 8 bits", "Envoyé au jeu", "Écart"];
        foreach (var h in headers)
            table.Controls.Add(new Label { Text = h, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(6) });

        var mono = new Font("Consolas", 11f);
        for (int r = 0; r < AxisNames.Length; r++)
        {
            table.Controls.Add(new Label { Text = AxisNames[r], AutoSize = true, Margin = new Padding(6) });
            for (int c = 0; c < 4; c++)
            {
                var cell = new Label { AutoSize = false, Width = 130, Height = 24, Font = mono, TextAlign = ContentAlignment.MiddleRight, Margin = new Padding(6, 3, 6, 3) };
                _cells[r, c] = cell;
                table.Controls.Add(cell);
            }
        }

        var sticks = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 12, 0, 0) };
        sticks.Controls.Add(Captioned("Stick gauche", _leftStick));
        sticks.Controls.Add(Captioned("Stick droit", _rightStick));
        sticks.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(12, 40, 3, 3),
            Text = "Cercle gris : position lue sur la manette\nPoint bleu : position envoyée au jeu",
        });

        _lblButtons.Dock = DockStyle.Top;
        _lblButtons.Padding = new Padding(0, 8, 0, 0);

        page.Controls.Add(_lblButtons);
        page.Controls.Add(sticks);
        page.Controls.Add(table);
        return page;
    }

    static Control Captioned(string caption, Control inner)
    {
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        panel.Controls.Add(new Label { Text = caption, AutoSize = true });
        panel.Controls.Add(inner);
        return panel;
    }

    void ApplyToggle()
    {
        bool on = _toggle.Checked;
        _bridge.EightBitMode = on;
        _toggle.Text = on ? "Mode 8 bits : ACTIVÉ" : "Mode 8 bits : DÉSACTIVÉ";
        _toggle.BackColor = on ? Color.FromArgb(0, 150, 80) : Color.FromArgb(90, 90, 90);
        _toggle.ForeColor = Color.White;
    }

    void ScanUsb()
    {
        if (_usbScanning) return;
        _usbScanning = true;
        Task.Run(UsbDetector.Find8BitDo).ContinueWith(t =>
        {
            _usbScanning = false;
            if (t.IsCompletedSuccessfully) _usbDevices = t.Result;
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    void RefreshUi()
    {
        var s = _bridge.Snapshot;
        if (s == null) return;

        _lblDriver.Text = s.DriverError ?? (s.VirtualConnected ? "OK" : "Connexion…");
        _lblDriver.ForeColor = s.DriverError != null ? Color.Firebrick : Color.ForestGreen;

        if (_usbDevices.Count > 0)
        {
            var d = _usbDevices[0];
            _lblUsb.Text = d.Vid != null ? $"{d.Name}  (VID {d.Vid}, PID {d.Pid})" : d.Name;
            _lblUsb.ForeColor = Color.ForestGreen;
        }
        else
        {
            _lblUsb.Text = "Aucune manette 8BitDo détectée en USB";
            _lblUsb.ForeColor = Color.Firebrick;
        }

        if (s.SourceSlot >= 0)
        {
            string brand = s.SourceVid == ControllerBridge.EightBitDoVid ? "8BitDo" : "manette XInput";
            string ids = s.SourceVid != 0 ? $", VID {s.SourceVid:X4} PID {s.SourcePid:X4}" : "";
            _lblSource.Text = $"{brand}, slot {s.SourceSlot + 1}{ids}";
            _lblSource.ForeColor = Color.ForestGreen;
        }
        else
        {
            _lblSource.Text = "Aucune";
            _lblSource.ForeColor = Color.Firebrick;
        }

        _lblVirtual.Text = !s.VirtualConnected ? "Non créée"
            : s.VirtualSlot >= 0 ? $"Manette Xbox 360 virtuelle, slot {s.VirtualSlot + 1}"
            : "Manette Xbox 360 virtuelle (slot en attente)";

        _lblHint.Text = s.SourceSlot >= 0 ? ""
            : _usbDevices.Count > 0
                ? "La 8BitDo est branchée mais n'est pas lue en XInput. Passez-la en mode X-input, " +
                  "et si HidHide est actif, ajoutez Manette8Bits.exe à sa liste d'applications."
                : "Branchez la manette en USB, en mode X-input.";

        var i = s.Input;
        var o = s.Output;
        SetAxisRow(0, i.ThumbLX, o.ThumbLX, s.EightBit, true);
        SetAxisRow(1, i.ThumbLY, o.ThumbLY, s.EightBit, true);
        SetAxisRow(2, i.ThumbRX, o.ThumbRX, s.EightBit, true);
        SetAxisRow(3, i.ThumbRY, o.ThumbRY, s.EightBit, true);
        SetAxisRow(4, i.LeftTrigger, o.LeftTrigger, s.EightBit, false);
        SetAxisRow(5, i.RightTrigger, o.RightTrigger, s.EightBit, false);

        _leftStick.SetValues(i.ThumbLX, i.ThumbLY, o.ThumbLX, o.ThumbLY);
        _rightStick.SetValues(i.ThumbRX, i.ThumbRY, o.ThumbRX, o.ThumbRY);

        var pressed = ButtonNames.Where(b => (o.Buttons & b.Mask) != 0).Select(b => b.Name);
        _lblButtons.Text = "Boutons envoyés au jeu : " + (string.Join("  ", pressed) is { Length: > 0 } list ? list : "aucun");
    }

    void SetAxisRow(int row, int input, int output, bool eightBit, bool isStick)
    {
        SetText(_cells[row, 0], input.ToString());
        SetText(_cells[row, 1], isStick && eightBit ? StickQuantizer.Level((short)input).ToString() : "—");
        SetText(_cells[row, 2], output.ToString());
        SetText(_cells[row, 3], (output - input).ToString("+0;-0;0"));
    }

    static void SetText(Label label, string text)
    {
        if (label.Text != text) label.Text = text;
    }
}
