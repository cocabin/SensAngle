// Sensör Açısı Testi: measures mouse sensor angle in its own window and writes Rotation to RawAccel.
// Usage:  SensAngle.exe              open the test window
//         SensAngle.exe --apply      silently re-apply the saved RawAccel settings and exit (used at Windows startup)
//         SensAngle.exe --selftest   check the math, exit code 0 = ok
//         --dir <folder>               RawAccel folder (default: the exe's own folder)
//         --lang tr|en                 interface language for this run (default: saved choice, else Windows language)
// Written for the C# 5 compiler that ships with Windows (.NET Framework 4).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

// Interface language: Turkish or English. Every user-facing string goes through T(tr, en).
static class I18n
{
    const string Key = @"Software\SensAngle";
    public static bool En;
    public static string T(string tr, string en) { return En ? en : tr; }
    public static string Title { get { return "SensAngle"; } }

    public static void Load(string forced)
    {
        string saved = forced;
        if (saved == null) using (var k = Registry.CurrentUser.OpenSubKey(Key)) saved = k == null ? null : k.GetValue("Lang") as string;
        En = saved != null ? saved == "en" : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "tr";
    }
    public static void Save() { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue("Lang", En ? "en" : "tr"); }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        int di = Array.IndexOf(args, "--dir");
        if (di >= 0 && di + 1 < args.Length) RawAccel.Dir = Path.GetFullPath(args[di + 1]);
        if (args.Contains("--selftest")) return Calc.SelfTest() ? 0 : 1;
        int li = Array.IndexOf(args, "--lang");
        I18n.Load(li >= 0 && li + 1 < args.Length ? args[li + 1] : null);

        SetProcessDPIAware();   // sharp text on scaled displays instead of Windows' blurry bitmap stretch
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Contains("--apply"))
        {
            // Startup mode: no window when all is well; speak up only on failure, or a lost setting goes unnoticed.
            string err;
            try
            {
                err = RawAccel.Driver() != DriverState.Running ? I18n.T("RawAccel sürücüsü çalışmıyor.", "The Raw Accel driver is not running.")
                    : !File.Exists(RawAccel.Settings) ? I18n.T("Kayıtlı ayar bulunamadı:\n", "No saved settings found:\n") + RawAccel.Settings
                    : RawAccel.Apply() != 0 ? I18n.T("writer.exe hata verdi.", "writer.exe reported an error.") : null;
            }
            catch (Exception ex) { err = ex.Message; }
            if (err == null) return 0;
            MessageBox.Show(I18n.T("Açılışta RawAccel ayarı uygulanamadı.\n", "Could not apply the Raw Accel setting at start-up.\n") + err +
                I18n.T("\n\nKontrol için SensAngle.exe'yi aç.", "\n\nOpen SensAngle.exe to check."), I18n.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }

        string error = RawAccel.Prepare();
        if (error != null)
        {
            if (error.Length > 0) MessageBox.Show(error, I18n.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
        MainForm form;
        do { form = new MainForm(); Application.Run(form); } while (form.SwitchLanguage);   // language switch rebuilds the window
        return 0;
    }
}

enum DriverState { Missing, NotRunning, Running }

static class RawAccel
{
    static readonly Regex RotRegex = new Regex("(\"Degrees of rotation\"\\s*:\\s*)(-?[0-9.eE+-]+)");
    // RawAccel's vertical/horizontal sensitivity ("Y/X ... ratio ..."); the exact key varies by version, so match by meaning, never invent it.
    static readonly Regex YXRegex = new Regex("(\"Y/X[^\"]*ratio[^\"]*\"\\s*:\\s*)(-?[0-9.eE+-]+)", RegexOptions.IgnoreCase);
    public static string Dir = AppDomain.CurrentDomain.BaseDirectory;
    public static string Settings { get { return Path.Combine(Dir, "settings.json"); } }
    static string Writer { get { return Path.Combine(Dir, "writer.exe"); } }

    public static DriverState Driver()
    {
        var d = Array.Find(ServiceController.GetDevices(), s => s.ServiceName.Equals("rawaccel", StringComparison.OrdinalIgnoreCase));
        return d == null ? DriverState.Missing : d.Status == ServiceControllerStatus.Running ? DriverState.Running : DriverState.NotRunning;
    }

    // Makes sure the driver and settings are ready. Returns null when ready, otherwise a message ("" = already shown).
    public static string Prepare()
    {
        if (!File.Exists(Writer)) return I18n.T("writer.exe bulunamadı. Bu programı RawAccel klasöründe çalıştır:\n", "writer.exe not found. Run this program from the Raw Accel folder:\n") + Dir;
        switch (Driver())
        {
            case DriverState.Missing: return Install();
            case DriverState.NotRunning: return I18n.T("RawAccel kurulu ama sürücü henüz çalışmıyor.\nBilgisayarı yeniden başlat, sonra programı tekrar aç.",
                "Raw Accel is installed but its driver is not running yet.\nRestart the PC, then open this program again.");
        }
        if (!File.Exists(Settings))
        {
            // Generating defaults also applies them, which wipes whatever the driver currently runs with: ask first.
            var go = MessageBox.Show(I18n.T(
                "Bu klasörde kayıtlı RawAccel ayarı (settings.json) yok.\n\n" +
                "Devam edersen RawAccel varsayılan ayarlarla başlar: sürücüdeki mevcut Rotation, hız ve ivme ayarları sıfırlanır.\n\n" +
                "Başka bir klasörde ayarın varsa Hayır de, o klasördeki settings.json'ı buraya kopyala:\n" + Dir + "\n\nVarsayılan ayarla devam edilsin mi?",
                "There is no saved Raw Accel setting (settings.json) in this folder.\n\n" +
                "If you continue, Raw Accel starts with default settings: the driver's current rotation, sensitivity and acceleration are reset.\n\n" +
                "If your settings are in another folder, choose No and copy that folder's settings.json here:\n" + Dir + "\n\nContinue with default settings?"),
                I18n.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (go != DialogResult.Yes) return "";
            // writer.exe with no arguments writes a default settings.json into its working folder.
            Run(new ProcessStartInfo(Writer) { WorkingDirectory = Dir, UseShellExecute = false });
            if (!File.Exists(Settings)) return I18n.T("settings.json oluşturulamadı. RawAccel arayüzünü (rawaccel.exe) bir kez açıp Apply'a bas.",
                "Could not create settings.json. Open the Raw Accel interface (rawaccel.exe) once and press Apply.");
        }
        if (!RotRegex.IsMatch(File.ReadAllText(Settings))) return I18n.T("settings.json içinde 'Degrees of rotation' alanı yok. RawAccel sürümün farklı olabilir.",
            "settings.json has no 'Degrees of rotation' field. Your Raw Accel version may be different.");
        // The driver forgets its settings on reboot; re-apply the saved ones every time we start.
        if (Apply() != 0) return I18n.T("Kayıtlı RawAccel ayarı uygulanamadı (writer.exe hata verdi).", "Could not apply the saved Raw Accel setting (writer.exe reported an error).");
        return null;
    }

    static string Install()
    {
        var answer = MessageBox.Show(I18n.T("RawAccel sürücüsü bu bilgisayarda kurulu değil.\nŞimdi kurulsun mu? Windows yönetici izni isteyecek.",
            "The Raw Accel driver is not installed on this PC.\nInstall it now? Windows will ask for administrator permission."),
            I18n.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return I18n.T("Kurulum yapılmadı.", "Nothing was installed.");
        try
        {
            int code = Run(new ProcessStartInfo(Path.Combine(Dir, "installer.exe")) { WorkingDirectory = Dir, UseShellExecute = true, Verb = "runas" });
            if (code != 0) return I18n.T("Kurulum hata verdi (kod ", "The installer failed (code ") + code + ").";
        }
        catch (Win32Exception) { return I18n.T("Yönetici izni verilmedi, kurulum yapılmadı.", "Administrator permission was not given; nothing was installed."); }
        return I18n.T("Kurulum bitti. Bilgisayarı yeniden başlat, sonra programı tekrar aç.", "Installed. Restart the PC, then open this program again.");
    }

    public static double GetRotation()
    {
        return double.Parse(RotRegex.Match(File.ReadAllText(Settings)).Groups[2].Value, CultureInfo.InvariantCulture);
    }

    // shortcut: only the first (default) profile changes; per-device profiles are left alone.
    public static string WithRotation(string json, double deg)
    {
        return RotRegex.Replace(json, m => m.Groups[1].Value + deg.ToString("R", CultureInfo.InvariantCulture), 1);
    }

    public static void SetRotation(double deg)
    {
        if (double.IsNaN(deg) || Math.Abs(deg) > 45) throw new ArgumentOutOfRangeException("deg", I18n.T("Rotation -45 ile 45 arası olmalı", "Rotation must be between -45 and 45"));
        string bak = Settings + ".bak";
        if (!File.Exists(bak)) File.Copy(Settings, bak);   // one-time backup of the original
        Save(WithRotation(File.ReadAllText(Settings), deg));
        int code = Apply();
        if (code != 0) throw new Exception(I18n.T("writer.exe hata verdi (kod ", "writer.exe reported an error (code ") + code + ")");
    }

    // The rotation saved in the one-time backup, i.e. before SensAngle first changed it. null = never changed (no backup).
    public static double? OriginalRotation()
    {
        string bak = Settings + ".bak";
        if (!File.Exists(bak)) return null;
        var m = RotRegex.Match(File.ReadAllText(bak));
        return m.Success ? (double?)double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : null;
    }

    // Puts the whole original settings.json back (not just rotation). Returns null on success, else a message.
    public static string RestoreBackup()
    {
        string bak = Settings + ".bak";
        if (!File.Exists(bak)) return I18n.T("Yedek bulunamadı.", "No backup found.");
        Save(File.ReadAllText(bak));
        int code = Apply();
        if (code != 0) throw new Exception(I18n.T("writer.exe hata verdi (kod ", "writer.exe reported an error (code ") + code + ")");
        return null;
    }

    public static bool HasYX { get { return File.Exists(Settings) && YXRegex.IsMatch(File.ReadAllText(Settings)); } }

    // shortcut: like rotation, only the first (default) profile changes.
    public static string WithYX(string json, double r) { return YXRegex.Replace(json, m => m.Groups[1].Value + r.ToString("R", CultureInfo.InvariantCulture), 1); }
    public static double GetYX() { return double.Parse(YXRegex.Match(File.ReadAllText(Settings)).Groups[2].Value, CultureInfo.InvariantCulture); }

    // Writes the Y/X ratio only if the field already exists; returns null on success, else a message. Never adds the key.
    public static string SetYXRatio(double r)
    {
        if (double.IsNaN(r) || r <= 0 || r > 5) throw new ArgumentOutOfRangeException("r", I18n.T("Y/X oranı 0 ile 5 arası olmalı", "Y/X ratio must be between 0 and 5"));
        string json = File.ReadAllText(Settings);
        if (!YXRegex.IsMatch(json)) return I18n.T("Bu RawAccel sürümünün settings.json'ında Y/X oranı alanı yok; yazılmadı.",
            "This Raw Accel version's settings.json has no Y/X ratio field; nothing was written.");
        string bak = Settings + ".bak";
        if (!File.Exists(bak)) File.Copy(Settings, bak);
        Save(WithYX(json, r));
        int code = Apply();
        if (code != 0) throw new Exception(I18n.T("writer.exe hata verdi (kod ", "writer.exe reported an error (code ") + code + ")");
        return null;
    }

    // Write beside, then swap: a crash mid-write must not leave half a settings.json.
    static void Save(string json)
    {
        string tmp = Settings + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(false));
        File.Replace(tmp, Settings, null);
    }

    public static int Apply()
    {
        return Run(new ProcessStartInfo(Writer, "\"" + Settings + "\"") { WorkingDirectory = Dir, UseShellExecute = false, CreateNoWindow = true });
    }

    static int Run(ProcessStartInfo psi)
    {
        using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; }
    }
}

static class Autostart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "SensAngle";
    static string Command
    {
        get
        {
            string cmd = "\"" + Application.ExecutablePath + "\" --apply";
            string exeDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
            if (!string.Equals(Path.GetFullPath(RawAccel.Dir), exeDir, StringComparison.OrdinalIgnoreCase))
                cmd += " --dir \"" + RawAccel.Dir.TrimEnd('\\') + "\"";
            return cmd;
        }
    }
    public static bool Enabled
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && Command.Equals(k.GetValue(Name) as string); }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (value) k.SetValue(Name, Command); else k.DeleteValue(Name, false);
            }
        }
    }
}

class Game
{
    public string Name, NoteTr, NoteEn; public double Yaw; public int Decimals;
    public Game(string name, double yaw, int decimals, string noteTr, string noteEn) { Name = name; Yaw = yaw; Decimals = decimals; NoteTr = noteTr; NoteEn = noteEn; }
}

static class Calc
{
    // Degrees turned per count = sens * yaw. The CoD value is a community figure, not official.
    public static readonly Game[] Games =
    {
        new Game("CS2", 0.022, 3, "", ""),
        new Game("Valorant", 0.07, 3, "", ""),
        new Game("CoD", 0.0066, 2, "topluluk değeri, oyunda doğrula", "community value, check in game"),
    };

    // Principal-axis angle (degrees) of a point cloud; positive = right side lower on screen.
    public static double AxisAngle(IList<PointF> pts)
    {
        double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y), sxx = 0, syy = 0, sxy = 0;
        foreach (var p in pts) { double dx = p.X - mx, dy = p.Y - my; sxx += dx * dx; syy += dy * dy; sxy += dx * dy; }
        return 0.5 * Math.Atan2(2 * sxy, sxx - syy) * 180 / Math.PI;
    }
    // Slope angle of a movement vector, same sign convention (left or right flick gives the same skew).
    public static double SlopeAngle(double dx, double dy) { return Math.Atan(dy / dx) * 180 / Math.PI; }
    public static double Median(IEnumerable<double> a)
    {
        var s = a.OrderBy(v => v).ToArray(); int m = s.Length / 2;
        return s.Length % 2 == 1 ? s[m] : (s[m - 1] + s[m]) / 2;
    }
    // The measured counts already include the current Y/X ratio, so the correction multiplies it.
    public static double NewRatio(double current, double h, double v) { return Math.Round(current * h / v, 3); }
    public static double CmPer360(double sens, double yaw, double dpi) { return 360 / (sens * yaw) / dpi * 2.54; }
    public static double SensFor(double cm, double yaw, double dpi) { return 360 / (yaw * dpi * cm / 2.54); }

    // |a| <= 1° is green; above that, orange → deep red, saturating at 10°.
    public static Color AngleColor(double a)
    {
        double d = Math.Abs(a);
        if (d <= 1) return Hsl(130, 0.70, 0.55);
        double t = Math.Min((d - 1) / 9, 1);
        return Hsl(35 - 35 * t, 0.75 + 0.25 * t, 0.60 - 0.15 * t);
    }
    public static Color Hsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2, r, g, b;
        if (h < 60) { r = c; g = x; b = 0; } else if (h < 120) { r = x; g = c; b = 0; } else { r = 0; g = c; b = x; }
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }

    public static bool TryNum(string s, out double v)
    {
        return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
    public static string Fmt(double v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }

    public static bool SelfTest()
    {
        double r = 10 * Math.PI / 180; var p = new List<PointF>();
        for (int t = -50; t <= 50; t++) p.Add(new PointF((float)(t * Math.Cos(r)), (float)(t * Math.Sin(r) + ((t % 3) + 3) % 3)));
        bool ok = Math.Abs(AxisAngle(p) - 10) < 1;
        ok &= Math.Abs(SlopeAngle(-100, -17.6) - 10) < 0.1 && Math.Abs(SlopeAngle(100, 17.6) - 10) < 0.1;
        ok &= Math.Abs(CmPer360(1, 0.022, 800) - 51.95) < 0.01 && Math.Abs(SensFor(51.95, 0.07, 800) - 0.3143) < 0.001;
        ok &= Math.Abs(SensFor(26, 0.0066, 1600) - 3.33) < 0.01;
        ok &= Median(new double[] { 3, 1, 2 }) == 2 && Median(new double[] { 4, 1, 2, 3 }) == 2.5;
        double v; ok &= TryNum("0,35", out v) && v == 0.35 && TryNum(" -9.5 ", out v) && v == -9.5;
        // The only code that edits the user's file: first profile only, whole number replaced (exponent included).
        string json = "{\"profiles\":[{\"Degrees of rotation\": 1E-05, \"x\": 1},{\"Degrees of rotation\":7}]}";
        ok &= RawAccel.WithRotation(json, -3.4) == "{\"profiles\":[{\"Degrees of rotation\": -3.4, \"x\": 1},{\"Degrees of rotation\":7}]}";
        ok &= RawAccel.WithRotation("{}", 5) == "{}";
        // Y/X ratio: match the field whatever its exact name, replace every occurrence, never add it.
        string yx = "{\"Y/X sensitivity ratio (vertical sens multiplier)\": 1.0, \"a\":1, \"Y/X sensitivity ratio (vertical sens multiplier)\": 1}";
        ok &= RawAccel.WithYX(yx, 0.9) == "{\"Y/X sensitivity ratio (vertical sens multiplier)\": 0.9, \"a\":1, \"Y/X sensitivity ratio (vertical sens multiplier)\": 1}";
        // Already corrected setup measuring equal slides must keep its ratio, not fall back to 1.
        ok &= Calc.NewRatio(1.05, 6000, 6000) == 1.05 && Calc.NewRatio(1.05, 6120, 6000) == 1.071;
        ok &= RawAccel.WithYX("{\"Degrees of rotation\":0}", 0.8) == "{\"Degrees of rotation\":0}";
        I18n.En = true; ok &= I18n.T("a", "b") == "b"; I18n.En = false; ok &= I18n.T("a", "b") == "a";
        return ok;
    }
}

// Look of the window: black, one lime accent, sizes scaled for the display's DPI.
static class Ui
{
    public static readonly float Sc = ScreenScale();
    public static readonly Color Bg = Color.FromArgb(7, 7, 7), Panel = Color.FromArgb(16, 16, 16), Line = Color.FromArgb(34, 34, 34),
        Hover = Color.FromArgb(28, 28, 28), Fg = Color.FromArgb(242, 242, 242), Dim = Color.FromArgb(138, 138, 138),
        Accent = Color.FromArgb(217, 242, 107), Warn = Color.FromArgb(224, 168, 74);
    static float ScreenScale() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
    public static int S(float v) { return (int)Math.Round(v * Sc); }
    public static Font F(float pt, bool bold = false) { return new Font("Segoe UI", pt, bold ? FontStyle.Bold : FontStyle.Regular); }
}

class Canvas : Panel
{
    public Canvas() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ui.Bg; Cursor = Cursors.Cross; }
}

class MainForm : Form
{
    enum Mode { Line, Flick, Axis, Conv }

    const int W = 960, H = 420, T = 18;   // test area and target half-size in logical px; scaled to fill the window
    const int SwipesPerRound = 5, FlicksPerRound = 20;
    static string L(string tr, string en) { return I18n.T(tr, en); }
    static bool wasMaximized;             // kept across the window rebuild of a language switch

    public bool SwitchLanguage;
    Mode mode = Mode.Line;
    readonly List<double> angles = new List<double>();
    bool locked;
    readonly Random rnd = new Random();
    readonly Stopwatch clock = Stopwatch.StartNew();
    double rotation;

    // line test
    List<PointF> pts, lastPts; float px, py;
    // flick test
    bool flOn, flDone; double flCx, flCy, flTx, flTy, flSx, flSy, flDist;
    double flFlashUntil, flHitX, flHitY;   // pop at the last hit target
    // axis (Y/X) balance: counts of one horizontal and one vertical slide over the same distance
    bool axOn; double axX, axY; double? hCounts, vCounts;
    string note = "";                     // warning drawn on the test area: the bar is hidden while measuring

    readonly Canvas canvas = new Canvas { Dock = DockStyle.Fill };
    readonly Panel conv = new Panel { Dock = DockStyle.Fill, Visible = false };
    readonly Panel top = new Panel { Dock = DockStyle.Top, Height = Ui.S(52) };
    readonly Panel bar = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(84) };
    readonly FlowLayoutPanel drawer = new FlowLayoutPanel { Dock = DockStyle.Right, Width = Ui.S(320), FlowDirection = FlowDirection.TopDown,
        WrapContents = false, AutoScroll = true, BackColor = Ui.Panel, Padding = new Padding(Ui.S(18), Ui.S(12), Ui.S(12), Ui.S(12)), Visible = false };
    FlowLayoutPanel barLeft, barRight, tabs, tabsRight;
    readonly Button[] tab = new Button[4];

    readonly Label big = Lbl("", 26), info = Lbl("", 10), sep = Lbl("→", 12), countH = Lbl("", 11), countV = Lbl("", 11);
    Control nowWrap, nextWrap, speedWrap;
    readonly Label now = Lbl("", 12);
    readonly TextBox next = Box("", 56), speed = Box("1", 44), cvSens = Box("1", 56), cvDpi = Box("1600", 64);
    readonly Button apply = Btn(L("Uygula  ⏎", "Apply  ⏎"), true), reset = Btn(L("Sıfırla  R", "Reset  R"), false), applyYX = Btn(L("Y/X oranını uygula", "Apply Y/X ratio"), true);
    Button autoBtn, restoreBtn;
    readonly ComboBox game = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Ui.Hover, ForeColor = Ui.Fg, Width = Ui.S(120) };
    readonly Label cvCm = Lbl("", 36);
    readonly Label[] cvOut = new Label[Calc.Games.Length];

    public MainForm()
    {
        Text = I18n.Title; Icon = MakeIcon();
        BackColor = Ui.Bg; ForeColor = Ui.Fg; Font = Ui.F(10);
        KeyPreview = true; StartPosition = FormStartPosition.CenterScreen;

        BuildTop(); BuildBar(); BuildConverter(); BuildDrawer();
        // Docking order: the last one added takes its edge first.
        Controls.Add(canvas); Controls.Add(conv); Controls.Add(bar); Controls.Add(top); Controls.Add(drawer);

        // Not MouseClick: that arrives after the raw button-up which ends a round, and would lock again at once.
        canvas.MouseDown += (s, e) => { if (drawer.Visible) drawer.Visible = false; else Lock(); };
        canvas.Paint += (s, e) => Draw(e.Graphics);
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) { if (locked) Unlock(); else drawer.Visible = false; }
            if (e.KeyCode == Keys.R && !locked && !(ActiveControl is TextBox)) Reset();
        };
        Deactivate += (s, e) => Unlock();
        Activated += (s, e) => { double old = rotation; SyncRotation(); if (old != rotation && !locked) UpdateResult(); };
        AcceptButton = apply;
        reset.Click += (s, e) => Reset();
        apply.Click += (s, e) => ApplyRotation();
        applyYX.Click += (s, e) => ApplyAxis();
        next.TextChanged += (s, e) => CanApply();

        var timer = new Timer { Interval = 15 };
        timer.Tick += (s, e) => { if (clock.Elapsed.TotalMilliseconds < flFlashUntil + 30) canvas.Invalidate(); };
        timer.Start();
        FormClosed += (s, e) => { timer.Dispose(); wasMaximized = WindowState == FormWindowState.Maximized; };   // a language switch opens a new window

        rotation = RawAccel.GetRotation();
        SetMode(Mode.Line);
        RenderConv();

        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize = new Size(Math.Min(Ui.S(900), area.Width), Math.Min(Ui.S(560), area.Height));
        ClientSize = new Size(Math.Min(Ui.S(1040), area.Width), Math.Min(Ui.S(660), area.Height - Ui.S(60)));
        if (wasMaximized) WindowState = FormWindowState.Maximized;
    }

    // ---------- building ----------
    static Label Lbl(string t, float pt) { return new Label { Text = t, AutoSize = true, Font = Ui.F(pt), ForeColor = Ui.Dim, Margin = new Padding(0, 0, Ui.S(8), 0), Anchor = AnchorStyles.Left }; }
    static TextBox Box(string t, int w) { return new TextBox { Text = t, Width = Ui.S(w), BorderStyle = BorderStyle.FixedSingle, BackColor = Ui.Hover, ForeColor = Ui.Fg, Font = Ui.F(11), Anchor = AnchorStyles.Left }; }
    static Button Btn(string t, bool primary)
    {
        var b = new Button { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = primary ? Ui.Accent : Ui.Bg, ForeColor = primary ? Ui.Bg : Ui.Dim,
            Cursor = Cursors.Hand, Padding = new Padding(Ui.S(12), Ui.S(5), Ui.S(12), Ui.S(5)), Margin = new Padding(Ui.S(8), 0, 0, 0), Anchor = AnchorStyles.Left };
        b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = primary ? Ui.Fg : Ui.Hover;
        return b;
    }
    static FlowLayoutPanel Flow() { return new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) }; }
    static Control Pair(string label, Control c)
    {
        var f = Flow(); f.Anchor = AnchorStyles.Left; f.Margin = new Padding(0, 0, Ui.S(18), 0);
        f.Controls.Add(Lbl(label, 10)); f.Controls.Add(c); return f;
    }

    // A tab is a flat button with a lime underline when it is the open page.
    Button Tab(string text)
    {
        var b = Btn(text, false); b.Margin = new Padding(0, 0, Ui.S(4), 0);
        b.Paint += (s, e) => { if (b.ForeColor == Ui.Fg) using (var br = new SolidBrush(Ui.Accent)) e.Graphics.FillRectangle(br, Ui.S(12), b.Height - Ui.S(3), b.Width - Ui.S(24), Ui.S(2)); };
        return b;
    }

    void BuildTop()
    {
        tabs = Flow(); tabs.Dock = DockStyle.Left; tabs.Padding = new Padding(Ui.S(8), Ui.S(10), 0, 0);
        string[] names = { L("Çizgi testi", "Line test"), L("Flick testi", "Flick test"), L("Eksen dengesi", "Axis balance"), L("Sens çevirici", "Converter") };
        for (int i = 0; i < names.Length; i++)
        {
            var m = (Mode)i;
            tab[i] = Tab(names[i]); tab[i].Click += (s, e) => SetMode(m); tabs.Controls.Add(tab[i]);
        }
        tabsRight = Flow(); tabsRight.Dock = DockStyle.Right; tabsRight.Padding = new Padding(0, Ui.S(10), Ui.S(12), 0);
        var lang = Btn(L("English", "Türkçe"), false);
        lang.Click += (s, e) =>
        {
            I18n.En = !I18n.En;
            try { I18n.Save(); } catch (Exception) { }   // not remembered next time if the registry refuses; this run still switches
            SwitchLanguage = true; Close();
        };
        var settings = Btn(L("Ayarlar", "Settings"), false);
        settings.Click += (s, e) => { Unlock(); drawer.Visible = !drawer.Visible; };
        tabsRight.Controls.Add(lang); tabsRight.Controls.Add(settings);
        top.Controls.Add(tabs); top.Controls.Add(tabsRight);
    }

    void BuildBar()
    {
        big.ForeColor = Ui.Fg; big.Margin = new Padding(0, 0, Ui.S(18), 0); info.Margin = new Padding(0, 0, Ui.S(24), 0);
        now.ForeColor = Ui.Fg;
        nowWrap = Pair("Rotation", now);
        nextWrap = Pair("→", next); nextWrap.Margin = new Padding(0, 0, Ui.S(18), 0);
        speedWrap = Pair(L("Hız", "Speed"), speed);
        barLeft = Flow(); barLeft.Dock = DockStyle.Fill; barLeft.Padding = new Padding(Ui.S(20), 0, 0, 0);
        barLeft.Controls.AddRange(new Control[] { big, info, nowWrap, nextWrap, speedWrap, countH, countV });
        barRight = Flow(); barRight.Dock = DockStyle.Right; barRight.Padding = new Padding(0, 0, Ui.S(20), 0);
        barRight.Controls.AddRange(new Control[] { reset, apply, applyYX });
        // vertically centre both rows in the bar
        barLeft.Layout += (s, e) => Middle(barLeft); barRight.Layout += (s, e) => Middle(barRight);
        bar.Controls.Add(barLeft); bar.Controls.Add(barRight);
        bar.Paint += (s, e) => { using (var p = new Pen(Ui.Line)) e.Graphics.DrawLine(p, 0, 0, bar.Width, 0); };
        bar.Resize += (s, e) => bar.Invalidate();
    }
    static void Middle(FlowLayoutPanel f)
    {
        int tallest = 0; foreach (Control c in f.Controls) if (c.Visible) tallest = Math.Max(tallest, c.Height);
        int t = Math.Max(0, (f.Height - tallest) / 2);
        if (f.Padding.Top != t) f.Padding = new Padding(f.Padding.Left, t, f.Padding.Right, 0);
    }

    void BuildConverter()
    {
        var col = Flow(); col.FlowDirection = FlowDirection.TopDown;
        var head = Flow();
        game.Font = Ui.F(11); game.Anchor = AnchorStyles.Left; game.Margin = new Padding(0, 0, Ui.S(16), 0);
        foreach (var g in Calc.Games) game.Items.Add(g.Name);
        game.SelectedIndex = 0;
        head.Controls.Add(Pair(L("Oyunum", "My game"), game)); head.Controls.Add(Pair("sens", cvSens)); head.Controls.Add(Pair("DPI", cvDpi));
        col.Controls.Add(head);
        var cmRow = Flow(); cmRow.Margin = new Padding(0, Ui.S(18), 0, Ui.S(12));
        cvCm.ForeColor = Ui.Fg; var unit = Lbl("cm / 360°", 12); unit.Anchor = AnchorStyles.Bottom; unit.Margin = new Padding(0, 0, 0, Ui.S(12));
        cmRow.Controls.Add(cvCm); cmRow.Controls.Add(unit);
        col.Controls.Add(cmRow);
        var table = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Margin = new Padding(0) };
        for (int i = 0; i < Calc.Games.Length; i++)
        {
            var name = Lbl(Calc.Games[i].Name, 12); name.ForeColor = Ui.Fg; name.Margin = new Padding(0, Ui.S(6), Ui.S(40), Ui.S(6));
            cvOut[i] = Lbl("–", 14); cvOut[i].ForeColor = Ui.Fg; cvOut[i].Margin = new Padding(0, Ui.S(4), Ui.S(24), Ui.S(4));
            var note = Lbl(L(Calc.Games[i].NoteTr, Calc.Games[i].NoteEn), 9);
            table.Controls.Add(name, 0, i); table.Controls.Add(cvOut[i], 1, i); table.Controls.Add(note, 2, i);
        }
        col.Controls.Add(table);
        var foot = Lbl(L("Hipfire sens'i içindir; ADS/dürbün çarpanları ayrı.", "Hipfire values; ADS/scope multipliers are separate."), 9);
        foot.Margin = new Padding(0, Ui.S(14), 0, 0); col.Controls.Add(foot);
        conv.Controls.Add(col);
        EventHandler centre = (s, e) => col.Location = new Point(Math.Max(Ui.S(20), (conv.ClientSize.Width - col.Width) / 2), Math.Max(Ui.S(20), (conv.ClientSize.Height - col.Height) / 3));
        conv.Resize += centre; col.SizeChanged += centre; conv.VisibleChanged += centre;
        game.SelectedIndexChanged += (s, e) => RenderConv();
        cvSens.TextChanged += (s, e) => RenderConv();
        cvDpi.TextChanged += (s, e) => RenderConv();
    }

    Button Item(string text, EventHandler click)
    {
        var b = Btn(text, false); b.AutoSize = false; b.Size = new Size(Ui.S(286), Ui.S(40)); b.BackColor = Ui.Panel; b.ForeColor = Ui.Fg;
        b.TextAlign = ContentAlignment.MiddleLeft; b.Margin = new Padding(0, 0, 0, Ui.S(2)); b.Padding = new Padding(Ui.S(4), 0, 0, 0);
        b.Click += click; drawer.Controls.Add(b); return b;
    }
    void BuildDrawer()
    {
        var head = Lbl(L("Ayarlar", "Settings"), 13); head.ForeColor = Ui.Fg; head.Margin = new Padding(Ui.S(4), 0, 0, Ui.S(12)); drawer.Controls.Add(head);
        autoBtn = Item("", (s, e) =>
        {
            try { Autostart.Enabled = !Autostart.Enabled; }
            catch (Exception ex) { MessageBox.Show(L("Ayar kaydedilemedi: ", "Could not save the setting: ") + ex.Message, I18n.Title); }
            RefreshDrawer();
        });
        Item(L("Raw Accel'i aç  ↗", "Open Raw Accel  ↗"), (s, e) => OpenRawAccel());
        restoreBtn = Item("", (s, e) => RestoreOriginal());
        var all = Item(L("Tüm ayarları geri yükle", "Restore all settings"), (s, e) => RestoreAll());
        all.ForeColor = Color.FromArgb(255, 138, 128);
        var note = Lbl(L("Açılışta uygulama: bilgisayar açılınca pencere açmadan kayıtlı ayarı Raw Accel'e verir (sürücü yeniden başlatınca unutur).\n\nRaw Accel bağlı.",
            "Apply at start-up: hands the saved setting to Raw Accel when the PC starts, without a window (the driver forgets it on reboot).\n\nRaw Accel connected."), 9);
        note.MaximumSize = new Size(Ui.S(280), 0); note.Margin = new Padding(Ui.S(4), Ui.S(14), 0, 0); drawer.Controls.Add(note);
        drawer.VisibleChanged += (s, e) => { if (drawer.Visible) RefreshDrawer(); };
    }
    void RefreshDrawer()
    {
        autoBtn.Text = L("Açılışta otomatik uygula:  ", "Apply when Windows starts:  ") + (Autostart.Enabled ? L("Açık", "On") : L("Kapalı", "Off"));
        double? orig = RawAccel.OriginalRotation();
        restoreBtn.Visible = orig.HasValue && orig.Value != rotation;
        restoreBtn.Text = L("Orijinal Rotation'a dön", "Restore original rotation") + (orig.HasValue ? "  (" + Calc.Fmt(orig.Value, "0.##") + ")" : "");
    }

    static Icon MakeIcon()
    {
        using (var bmp = new Bitmap(64, 64)) using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // angle gauge: a tilt line corrected to a level one
            g.Clear(Ui.Bg);
            using (var faint = new Pen(Color.FromArgb(90, 255, 255, 255), 3)) g.DrawLine(faint, 14, 48, 50, 48);
            using (var accent = new Pen(Ui.Accent, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(accent, -20, -20, 68, 68, 90, -90);
            using (var red = new Pen(Color.FromArgb(255, 90, 79), 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(red, 14, 48, 44, 26);
            using (var w = new SolidBrush(Color.White)) g.FillEllipse(w, 9, 43, 10, 10);
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    // Dark title bar and scrollbars (Windows 10 1809+ / 11; ignored on older systems).
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

    // ---------- modes ----------
    void SetMode(Mode m)
    {
        Unlock();
        mode = m;
        for (int i = 0; i < tab.Length; i++) { tab[i].ForeColor = i == (int)m ? Ui.Fg : Ui.Dim; tab[i].Invalidate(); }
        bool isConv = m == Mode.Conv;
        drawer.Visible = false;
        canvas.Visible = !isConv; bar.Visible = !isConv; conv.Visible = isConv;
        if (!isConv) Reset();
    }

    void Reset()
    {
        angles.Clear(); pts = null; lastPts = null; flOn = false; axOn = false; hCounts = vCounts = null; flFlashUntil = 0; note = "";
        next.Text = "";
        if (locked && mode == Mode.Flick) NewTarget();
        UpdateResult(); canvas.Invalidate();
    }

    // ---------- mouse lock + raw input ----------
    // While measuring, the menus and results disappear: only the test is on screen.
    void Chrome(bool on) { tabs.Visible = tabsRight.Visible = barLeft.Visible = barRight.Visible = on; }
    void Lock()
    {
        if (locked) return;
        locked = true; Chrome(false); ActiveControl = null; Cursor.Hide();
        Cursor.Clip = canvas.RectangleToScreen(canvas.ClientRectangle);
        if (mode == Mode.Flick && !flOn) NewTarget();
        canvas.Invalidate();
    }
    void Unlock()
    {
        if (!locked) return;
        locked = false; Chrome(true); Cursor.Clip = Rectangle.Empty; Cursor.Show();
        pts = null; axOn = false;
        canvas.Invalidate();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr hRawInput, uint command, byte[] data, ref uint size, uint headerSize);
    const int WM_INPUT = 0x00FF; const uint RID_INPUT = 0x10000003;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1, caption = Ui.Bg.R | Ui.Bg.G << 8 | Ui.Bg.B << 16;
        DwmSetWindowAttribute(Handle, 20, ref on, 4);        // DWMWA_USE_IMMERSIVE_DARK_MODE
        DwmSetWindowAttribute(Handle, 35, ref caption, 4);   // DWMWA_CAPTION_COLOR (Windows 11)
        SetWindowTheme(Handle, "DarkMode_Explorer", null);
        // Raw mouse counts, like games read them: no Windows pointer acceleration, but RawAccel's rotation is included.
        var dev = new[] { new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = 0, Target = Handle } };
        if (!RegisterRawInputDevices(dev, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
            MessageBox.Show(L("Ham fare girişi açılamadı (hata ", "Could not open raw mouse input (error ") + Marshal.GetLastWin32Error() + ").", I18n.Title);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT && locked)
        {
            int header = 8 + 2 * IntPtr.Size;   // RAWINPUTHEADER
            uint size = 0;
            GetRawInputData(m.LParam, RID_INPUT, null, ref size, (uint)header);
            var buf = new byte[size];
            if (size > 0 && GetRawInputData(m.LParam, RID_INPUT, buf, ref size, (uint)header) == size && BitConverter.ToUInt32(buf, 0) == 0 /* mouse */)
            {
                ushort flags = BitConverter.ToUInt16(buf, header), buttons = BitConverter.ToUInt16(buf, header + 4);
                int dx = BitConverter.ToInt32(buf, header + 12), dy = BitConverter.ToInt32(buf, header + 16);
                if ((flags & 1) == 0) OnRaw(dx, dy, buttons);   // skip absolute devices (tablets)
            }
        }
        base.WndProc(ref m);
    }

    void OnRaw(int dx, int dy, ushort buttons)
    {
        if ((buttons & 0x1) != 0) Down();
        if (dx != 0 || dy != 0) Delta(dx, dy);
        if ((buttons & 0x2) != 0) Up();
    }

    void Down()
    {
        note = "";
        if (mode == Mode.Line) { pts = new List<PointF> { new PointF(0, 0) }; px = py = 0; }
        if (mode == Mode.Axis) { axOn = true; axX = axY = 0; }
        canvas.Invalidate();
    }

    void Delta(int dx, int dy)
    {
        switch (mode)
        {
            case Mode.Line:
                if (pts == null) return;
                px += dx; py += dy; pts.Add(new PointF(px, py)); lastPts = pts; break;
            case Mode.Flick: if (flOn) FlickMove(dx, dy); break;
            case Mode.Axis: if (axOn) { axX += dx; axY += dy; } break;
        }
        canvas.Invalidate();
    }

    void Up()
    {
        if (mode == Mode.Line && pts != null)
        {
            float span = pts.Max(p => p.X) - pts.Min(p => p.X);
            bool good = pts.Count > 20 && span > 200;
            if (good) angles.Add(Calc.AxisAngle(pts));
            pts = null;
            if (good) { UpdateResult(); if (angles.Count % SwipesPerRound == 0) Unlock(); }
            else note = L("Tur çok kısa: daha geniş git", "Swipe too short: go wider");
        }
        if (mode == Mode.Axis && axOn)
        {
            axOn = false;
            if (Math.Sqrt(axX * axX + axY * axY) <= 100) { note = L("Hareket çok kısa", "Movement too short"); canvas.Invalidate(); return; }
            // The dominant direction of the slide says which axis it was.
            if (Math.Abs(axX) >= Math.Abs(axY)) hCounts = Math.Abs(axX); else vCounts = Math.Abs(axY);
            UpdateResult();
            if (hCounts.HasValue && vCounts.HasValue) Unlock();
        }
        canvas.Invalidate();
    }

    // ---------- flick test ----------
    void NewTarget()
    {
        int side = rnd.Next(2) == 0 ? -1 : 1;
        flDist = 250 + rnd.NextDouble() * 150;
        flCx = flSx = W / 2.0; flCy = flSy = H / 2.0; flTx = flCx + side * flDist; flTy = flCy; flDone = false; flOn = true;
    }
    void FlickMove(int mx, int my)
    {
        double s; if (!Calc.TryNum(speed.Text, out s) || s <= 0) s = 1;
        flCx = Clamp(flCx + mx * s, 0, W); flCy = Clamp(flCy + my * s, 0, H);
        double dx = flCx - flSx, dy = flCy - flSy;
        // Ballistic phase: first 40% of the distance, before visual correction kicks in.
        if (!flDone && Math.Abs(dx) >= 0.4 * flDist)
        {
            flDone = true;
            if (Math.Sign(dx) == Math.Sign(flTx - flSx))
            {
                angles.Add(Calc.SlopeAngle(dx, dy)); UpdateResult();
                if (angles.Count % FlicksPerRound == 0) Unlock();
            }
        }
        if (Math.Abs(flCx - flTx) <= T && Math.Abs(flCy - flTy) <= T)
        {
            flHitX = flTx; flHitY = flTy; flFlashUntil = clock.Elapsed.TotalMilliseconds + 180;
            NewTarget();
        }
    }

    // ---------- results ----------
    void Say(string text, Color color) { info.Text = text; info.ForeColor = color; canvas.Invalidate(); }

    void SyncRotation()
    {
        try { rotation = RawAccel.GetRotation(); }
        catch (Exception) { }   // file busy (Raw Accel is writing it): keep the last value
    }

    void UpdateResult()
    {
        SyncRotation();
        bool axis = mode == Mode.Axis, has = angles.Count > 0, both = hCounts.HasValue && vCounts.HasValue;
        nowWrap.Visible = nextWrap.Visible = !axis;
        speedWrap.Visible = mode == Mode.Flick;
        countH.Visible = countV.Visible = axis;
        apply.Visible = false; applyYX.Visible = false;
        now.Text = Calc.Fmt(rotation, "0.##");
        info.ForeColor = Ui.Dim;
        if (axis)
        {
            countH.Text = L("yatay ", "horizontal ") + (hCounts.HasValue ? Math.Round(hCounts.Value) + " count" : "—");
            countV.Text = L("dikey ", "vertical ") + (vCounts.HasValue ? Math.Round(vCounts.Value) + " count" : "—");
            bool differ = false;
            if (both && RawAccel.HasYX)
            {
                double off = (vCounts.Value - hCounts.Value) / hCounts.Value * 100;
                differ = Math.Abs(off) > 3;
                double cur = RawAccel.GetYX();
                big.Text = Calc.Fmt(differ ? Calc.NewRatio(cur, hCounts.Value, vCounts.Value) : cur, "0.000"); big.ForeColor = differ ? Ui.Warn : Ui.Accent;
                info.Text = L("Y/X oranı\n", "Y/X ratio\n") + (differ ? (off > 0 ? "+" : "") + Calc.Fmt(off, "0.0") + L("% fark", "% off") : L("eşit sayılır, dokunma", "close enough, leave it"));
            }
            else { big.Text = "–"; big.ForeColor = Ui.Dim; info.Text = both ? L("Y/X alanı\nsettings.json'da yok", "No Y/X field\nin settings.json") : L("Y/X oranı", "Y/X ratio"); }
            applyYX.Visible = applyYX.Enabled = differ;
            return;
        }
        string unit = mode == Mode.Line ? L(" tur", " swipes") : " flick";
        if (!has) { big.Text = "–"; big.ForeColor = Ui.Dim; info.Text = "0" + unit; CanApply(); return; }
        double m = Calc.Median(angles), spread = Calc.Median(angles.Select(a => Math.Abs(a - m)));
        // Sign from the video: at 0 the right side drooped, more negative rotation lifted it. So new = current - measured.
        next.Text = Calc.Fmt(Math.Round(rotation - m, 1), "0.#");
        string dir = Math.Abs(m) < 1 ? L("neredeyse düz", "nearly level") : m > 0 ? L("sağ taraf aşağıda", "right side low") : L("sağ taraf yukarıda", "right side high");
        big.Text = Calc.Fmt(m, "0.0") + "°"; big.ForeColor = Calc.AngleColor(m);
        info.Text = dir + "\n" + angles.Count + unit + L(", sapma ±", ", spread ±") + Calc.Fmt(spread, "0.0") + "°";
        CanApply();
    }

    void ApplyAxis()
    {
        if (!applyYX.Enabled) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            double ratio = Calc.NewRatio(RawAccel.GetYX(), hCounts.Value, vCounts.Value);
            string msg = RawAccel.SetYXRatio(ratio);
            if (msg != null) Say(msg, Ui.Warn);
            else
            {
                string done = L("Uygulandı: ", "Applied: ") + Calc.Fmt(ratio, "0.000") + L("\nTekrar ölç", "\nMeasure again");
                Reset(); Say(done, Ui.Accent);
            }
        }
        catch (Exception ex) { Say(L("Hata: ", "Error: ") + ex.Message, Ui.Warn); }
        finally { Cursor = Cursors.Default; }
    }

    // ---------- RawAccel apply ----------
    void CanApply()
    {
        double v; apply.Enabled = Calc.TryNum(next.Text, out v) && Math.Abs(v) <= 45 && v != rotation;
        apply.Visible = mode != Mode.Axis && apply.Enabled;
    }
    void ApplyRotation()
    {
        double v; if (!apply.Enabled || mode == Mode.Axis || !Calc.TryNum(next.Text, out v)) return;
        if (Write(v)) Say(L("Uygulandı\nTesti tekrarla", "Applied\nTest again"), Ui.Accent);
    }
    void RestoreOriginal()
    {
        double? orig = RawAccel.OriginalRotation();
        if (orig == null || !Write(orig.Value)) return;
        drawer.Visible = false;
        Say(L("Orijinal Rotation\ngeri yüklendi", "Original rotation\nrestored"), Ui.Accent);
    }
    bool Write(double v)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            RawAccel.SetRotation(v);
            rotation = RawAccel.GetRotation();
            Reset();
            return true;
        }
        catch (Exception ex) { MessageBox.Show(L("Hata: ", "Error: ") + ex.Message, I18n.Title); return false; }
        finally { Cursor = Cursors.Default; }
    }

    void OpenRawAccel()
    {
        string gui = Path.Combine(RawAccel.Dir, "rawaccel.exe");
        if (!File.Exists(gui)) { MessageBox.Show(L("rawaccel.exe bu klasörde yok.", "rawaccel.exe is not in this folder."), I18n.Title); return; }
        try { Process.Start(new ProcessStartInfo(gui) { WorkingDirectory = RawAccel.Dir, UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(L("RawAccel açılamadı: ", "Could not open Raw Accel: ") + ex.Message, I18n.Title); }
    }

    void RestoreAll()
    {
        var go = MessageBox.Show(L(
            "SensAngle ilk değişikliğinden önce alınan orijinal settings.json'ın TAMAMI geri yüklenecek: Rotation dâhil tüm değişiklikler geri alınır. Devam edilsin mi?",
            "The entire original settings.json saved before SensAngle's first change will be restored: all changes, rotation included, are undone. Continue?"),
            I18n.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (go != DialogResult.Yes) return;
        try
        {
            Cursor = Cursors.WaitCursor;
            string msg = RawAccel.RestoreBackup();
            if (msg != null) { MessageBox.Show(msg, I18n.Title); return; }
            rotation = RawAccel.GetRotation(); Reset(); RefreshDrawer();
            MessageBox.Show(L("Tüm ayarlar orijinaline döndürüldü.", "All settings restored to original."), I18n.Title);
        }
        catch (Exception ex) { MessageBox.Show(L("Hata: ", "Error: ") + ex.Message, I18n.Title); }
        finally { Cursor = Cursors.Default; }
    }

    // ---------- converter ----------
    void RenderConv()
    {
        double s, dpi;
        bool ok = Calc.TryNum(cvSens.Text, out s) & Calc.TryNum(cvDpi.Text, out dpi) && s > 0 && dpi > 0;   // & so both are parsed
        double cm = ok ? Calc.CmPer360(s, Calc.Games[game.SelectedIndex].Yaw, dpi) : 0;
        cvCm.Text = ok ? Calc.Fmt(cm, "0.0") : "–";
        for (int i = 0; i < Calc.Games.Length; i++)
            cvOut[i].Text = ok ? Calc.Fmt(Calc.SensFor(cm, Calc.Games[i].Yaw, dpi), "0." + new string('0', Calc.Games[i].Decimals)) : "–";
    }

    // ---------- drawing ----------
    // The test works in logical W×H coordinates; they are scaled uniformly to fill whatever size the window has.
    void Draw(Graphics g)
    {
        g.Clear(Ui.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float k = Math.Min(canvas.Width / (float)W, canvas.Height / (float)H);
        if (k <= 0) return;
        if (mode == Mode.Line && (locked || lastPts != null))
            using (var p = new Pen(Ui.Line) { DashStyle = DashStyle.Dash }) g.DrawLine(p, 0, canvas.Height / 2, canvas.Width, canvas.Height / 2);
        g.TranslateTransform((canvas.Width - W * k) / 2, (canvas.Height - H * k) / 2);
        g.ScaleTransform(k, k);

        if (mode == Mode.Line) DrawLine(g);
        else if (mode == Mode.Flick) DrawFlick(g);
        else DrawAxis(g);
        if (locked && note != "") Center(g, note, H - 40, 16, Ui.Warn);
        if (locked) Center(g, L("Esc çık", "Esc to leave"), H - 14, 12, Ui.Dim);
    }

    void DrawLine(Graphics g)
    {
        if (lastPts != null && lastPts.Count > 1)
        {
            float minX = lastPts.Min(p => p.X), maxX = lastPts.Max(p => p.X), minY = lastPts.Min(p => p.Y), maxY = lastPts.Max(p => p.Y);
            float s = Math.Min(Math.Min((W - 80) / Math.Max(maxX - minX, 1), (H - 80) / Math.Max(maxY - minY, 1)), 1);
            float ox = W / 2f - s * (minX + maxX) / 2, oy = H / 2f - s * (minY + maxY) / 2;
            using (var pen = new Pen(locked ? Ui.Fg : Ui.Dim, 1.6f)) g.DrawLines(pen, lastPts.Select(p => new PointF(ox + s * p.X, oy + s * p.Y)).ToArray());
            if (!locked && angles.Count > 0)
            {
                float dy = (float)((W / 2 - 60) * Math.Tan(Calc.Median(angles) * Math.PI / 180));
                using (var pen = new Pen(Ui.Accent, 1.8f)) g.DrawLine(pen, 60, H / 2f - dy, W - 60, H / 2f + dy);
            }
        }
        if (locked) { Center(g, L("tur ", "swipe ") + angles.Count % SwipesPerRound + " / " + SwipesPerRound, 18, 14, Ui.Dim); return; }
        if (lastPts != null) { Center(g, L("Devam etmek için tıkla", "Click to continue"), H - 20, 13, Ui.Dim); return; }
        Center(g, L("Tıkla, sol tuşu basılı tutup sola-sağa çiz", "Click, hold the left button and swipe left and right"), 130, 24, Ui.Fg);
        Center(g, L("Raw Accel'e girilecek Rotation değerini bulur. Düz çizmeye çalışma; 5 tur yeter.", "Finds the Rotation value for Raw Accel. Don't try to draw straight; 5 swipes are enough."), 180, 14, Ui.Dim);
        Center(g, L("Değer zamanla kayabilir: birkaç gün sonra ya da fare/tutuş değişince tekrarla.", "The value can shift: repeat after a few days, or a new mouse or grip."), 204, 14, Ui.Dim);
        Center(g, L("Fare yazılımında angle snapping (açı düzeltme) açıksa kapat.", "If angle snapping is on in your mouse software, turn it off."), 256, 14, Ui.Warn);
    }

    void DrawFlick(Graphics g)
    {
        if (locked)
        {
            double tLeft = flFlashUntil - clock.Elapsed.TotalMilliseconds;
            if (tLeft > 0)   // pop fading and growing out from the hit target
            {
                float f = (float)(tLeft / 180), r = T + (1 - f) * 18;
                using (var b = new SolidBrush(Color.FromArgb((int)(170 * f), Ui.Accent))) g.FillEllipse(b, (float)flHitX - r, (float)flHitY - r, 2 * r, 2 * r);
            }
            if (flOn) Target(g, flTx, flTy, flCx, flCy);
            Center(g, angles.Count % FlicksPerRound + " / " + FlicksPerRound + " flick", 18, 14, Ui.Dim);
            return;
        }
        Center(g, angles.Count > 0 ? L("Devam etmek için tıkla", "Click to continue") : L("Tıkla ve çıkan hedeflere flick at", "Click and flick at the targets"),
            angles.Count > 0 ? H / 2 : 150, 24, Ui.Fg);
        if (angles.Count == 0)
            Center(g, L("Çizgi testinde bulduğun değeri doğrular: her flick'in ilk hareketinin yönü ölçülür.", "Checks the value from the line test: the direction of each flick's first movement is measured."), 200, 14, Ui.Dim);
    }

    void DrawAxis(Graphics g)
    {
        using (var p = new Pen(Ui.Line, 3)) { g.DrawLine(p, 330, 290, 630, 290); g.DrawLine(p, 480, 140, 480, 340); }
        if (hCounts.HasValue) using (var p = new Pen(Ui.Accent, 3)) g.DrawLine(p, 340, 290, 620, 290);
        if (vCounts.HasValue) using (var p = new Pen(Ui.Accent, 3)) g.DrawLine(p, 480, 320, 480, 150);
        string step = !hCounts.HasValue ? L("Sol tuşu basılı tut, yatay kaydır, bırak", "Hold the left button, slide sideways, release")
            : !vCounts.HasValue ? L("Şimdi aynı mesafeyi yukarı kaydır", "Now slide the same distance up")
            : L("Tekrar ölçmek için R", "Press R to measure again");
        Center(g, locked ? step : hCounts.HasValue ? step : L("Tıkla, önce yatay sonra dikey kaydır", "Click, slide sideways first, then up"), 60, 22, Ui.Fg);
        Center(g, L("İki yönde aynı mesafe aynı hareketi veriyor mu bakar. İki işaret arası mesafeyi iki kez de aynı tut.", "Checks that both directions move equally. Use the same two-mark distance both times."), 94, 13, Ui.Dim);
    }

    static void Center(Graphics g, string text, float y, float px, Color color)
    {
        // Pixel units: the ScaleTransform already handles the size, points would scale twice.
        using (var f = new Font("Segoe UI", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(color))
        {
            var sz = g.MeasureString(text, f);
            g.DrawString(text, f, b, (W - sz.Width) / 2, y - sz.Height / 2);
        }
    }
    static void Target(Graphics g, double tx, double ty, double cx, double cy)
    {
        using (var b = new SolidBrush(Color.FromArgb(255, 90, 79))) g.FillRectangle(b, (float)tx - T, (float)ty - T, 2 * T, 2 * T);
        using (var p = new Pen(Color.White, 2))
        {
            g.DrawLine(p, (float)cx - 8, (float)cy, (float)cx + 8, (float)cy);
            g.DrawLine(p, (float)cx, (float)cy - 8, (float)cx, (float)cy + 8);
        }
    }
    static double Clamp(double v, double lo, double hi) { return Math.Max(lo, Math.Min(hi, v)); }
}
