using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public class TurkPort : Form
{
    const float W = 1280, H = 816;

    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
    }

    string root = AppDomain.CurrentDomain.BaseDirectory;
    string game = "", language = "English", theme = "Sunset", page = "Home", query = "";
    Dictionary<string, object> data = new Dictionary<string, object>();

    readonly List<KeyValuePair<RectangleF, Action>> hits = new List<KeyValuePair<RectangleF, Action>>();
    readonly List<float> cpu = new List<float>(), ram = new List<float>(), mem = new List<float>();
    long lastIdle, lastKernel, lastUser;
    float scale = 1, offX, offY;
    PointF mouse;
    int hover = -1;
    Graphics g;
    Timer timer = new Timer();

    Color Bg = Color.FromArgb(18, 14, 40), Side = Color.FromArgb(23, 18, 50), Card = Color.FromArgb(31, 25, 64);
    Color White = Color.FromArgb(244, 241, 255), Muted = Color.FromArgb(154, 147, 190);
    Color Green = Color.FromArgb(32, 201, 151), Amber = Color.FromArgb(255, 160, 40);
    Color A { get { return theme == "Arctic" ? Color.FromArgb(37, 99, 235) : Color.FromArgb(124, 36, 232); } }
    Color B { get { return theme == "Arctic" ? Color.FromArgb(34, 184, 207) : Color.FromArgb(196, 52, 240); } }

    public TurkPort()
    {
        Text = "TurkPort";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Bg;
        StartPosition = FormStartPosition.CenterScreen;
        float dpi;
        using (Graphics x = Graphics.FromHwnd(IntPtr.Zero)) dpi = x.DpiX / 96f;
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        float k = Math.Min(dpi, Math.Min(wa.Width * .94f / W, wa.Height * .9f / H));
        ClientSize = new Size((int)(W * k), (int)(H * k));
        MinimumSize = new Size(900, 620);
        LoadData();
        Sample();
        timer.Interval = 1000;
        timer.Tick += delegate { Sample(); Invalidate(); };
        timer.Start();
    }

    string T(string en, string tr) { return language == "Turkish" ? tr : en; }

    void LoadData()
    {
        try
        {
            string f = Path.Combine(root, "Data", "settings.json");
            if (!File.Exists(f)) return;
            data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f)) ?? new Dictionary<string, object>();
            if (data.ContainsKey("game")) game = Convert.ToString(data["game"]);
            if (data.ContainsKey("language")) language = Convert.ToString(data["language"]);
            if (data.ContainsKey("theme")) theme = Convert.ToString(data["theme"]);
        }
        catch { data = new Dictionary<string, object>(); }
    }

    void SaveData()
    {
        try
        {
            string folder = Path.Combine(root, "Data");
            Directory.CreateDirectory(folder);
            data["game"] = game;
            data["language"] = language;
            data["theme"] = theme;
            File.WriteAllText(Path.Combine(folder, "settings.json"), new JavaScriptSerializer().Serialize(data));
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Settings"); }
    }

    static void Push(List<float> l, float v) { l.Add(v); if (l.Count > 40) l.RemoveAt(0); }

    void Sample()
    {
        long i, k, u;
        if (GetSystemTimes(out i, out k, out u))
        {
            long total = (k - lastKernel) + (u - lastUser);
            Push(cpu, lastKernel == 0 || total <= 0 ? 0 : Math.Max(0, 100f * (total - (i - lastIdle)) / total));
            lastIdle = i; lastKernel = k; lastUser = u;
        }
        MemStatus m = new MemStatus();
        m.Length = (uint)Marshal.SizeOf(typeof(MemStatus));
        if (GlobalMemoryStatusEx(ref m)) Push(ram, m.Load);
        using (Process p = Process.GetCurrentProcess()) Push(mem, p.WorkingSet64 / 1048576f);
    }

    static float Last(List<float> l) { return l.Count == 0 ? 0 : l[l.Count - 1]; }

    // ---------- drawing helpers ----------
    static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    void Fill(RectangleF r, float rad, Color c)
    {
        using (GraphicsPath p = Round(r, rad))
        using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
    }

    void Grad(RectangleF r, float rad, Color c1, Color c2)
    {
        using (GraphicsPath p = Round(r, rad))
        using (LinearGradientBrush b = new LinearGradientBrush(r, c1, c2, 20f)) g.FillPath(b, p);
    }

    void Dot(float x, float y, float d, Color c)
    {
        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
    }

    void Txt(string s, float x, float y, float size, Color c, bool bold = false, float width = 0, string family = "Segoe UI")
    {
        using (Font f = new Font(family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (SolidBrush b = new SolidBrush(c))
        using (StringFormat sf = new StringFormat())
        {
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            if (width > 0) g.DrawString(s, f, b, new RectangleF(x, y, width, size * 1.6f), sf);
            else g.DrawString(s, f, b, x, y, sf);
        }
    }

    void Glyph(int code, float x, float y, float size, Color c) { Txt(((char)code).ToString(), x, y, size, c, false, 0, "Segoe MDL2 Assets"); }

    void Hit(RectangleF r, Action a)
    {
        if (r.Contains(mouse)) Fill(r, 9, Color.FromArgb(22, 255, 255, 255));
        hits.Add(new KeyValuePair<RectangleF, Action>(r, a));
    }

    void Button(string s, float x, float y, float w, Action a, bool primary = true)
    {
        RectangleF r = new RectangleF(x, y, w, 40);
        if (primary) Grad(r, 9, A, B); else Fill(r, 9, Color.FromArgb(50, 42, 96));
        using (Font f = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = sf.LineAlignment = StringAlignment.Center;
            g.DrawString(s, f, Brushes.White, r, sf);
        }
        Hit(r, a);
    }

    void Panel_(float x, float y, float w, float h, string title)
    {
        Fill(new RectangleF(x, y, w, h), 14, Card);
        Edge(new RectangleF(x, y, w, h), 14);
        if (title != null) Txt(title, x + 16, y + 14, 15, White, true, w - 30);
    }

    void Spark(List<float> v, RectangleF r, float max, Color c)
    {
        if (v.Count < 2) return;
        PointF[] pts = new PointF[v.Count];
        for (int i = 0; i < v.Count; i++)
            pts[i] = new PointF(r.X + r.Width * i / (v.Count - 1), r.Bottom - r.Height * Math.Min(1, v[i] / Math.Max(1, max)));
        List<PointF> area = new List<PointF>(pts);
        area.Add(new PointF(r.Right, r.Bottom));
        area.Add(new PointF(r.X, r.Bottom));
        using (SolidBrush b = new SolidBrush(Color.FromArgb(40, c))) g.FillPolygon(b, area.ToArray());
        using (Pen p = new Pen(c, 2)) g.DrawLines(p, pts);
    }

    void Pad(float x, float y, float s)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(s, s);
        g.RotateTransform(-10);
        Color body = Color.FromArgb(236, 230, 255);
        Dot(-100, -25, 100, body);
        Dot(0, -25, 100, body);
        Fill(new RectangleF(-60, -45, 120, 80), 26, body);
        Fill(new RectangleF(-66, -8, 40, 14), 4, A);
        Fill(new RectangleF(-53, -21, 14, 40), 4, A);
        Dot(42, -26, 15, B); Dot(62, -8, 15, Amber); Dot(22, -8, 15, Green); Dot(42, 10, 15, A);
        g.Restore(st);
    }

    void Edge(RectangleF r, float rad)
    {
        using (GraphicsPath p = Round(r, rad))
        using (Pen pen = new Pen(Color.FromArgb(38, 190, 170, 255))) g.DrawPath(pen, p);
    }

    void Glow(float x, float y, float rad, Color c)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(x - rad, y - rad, rad * 2, rad * 2);
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterColor = c;
                b.SurroundColors = new[] { Color.FromArgb(0, c) };
                g.FillPath(b, p);
            }
        }
    }

    void Star(float x, float y, float r)
    {
        float q = r * .25f;
        g.FillPolygon(Brushes.White, new[] {
            new PointF(x, y - r), new PointF(x + q, y - q), new PointF(x + r, y), new PointF(x + q, y + q),
            new PointF(x, y + r), new PointF(x - q, y + q), new PointF(x - r, y), new PointF(x - q, y - q) });
    }

    // TurkPort mark: a crescent holding a play button
    void Logo(float x, float y, float s)
    {
        Grad(new RectangleF(x, y, s, s), s * .28f, A, B);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddArc(x + s * .14f, y + s * .16f, s * .68f, s * .68f, 39.2f, 281.6f);
            p.AddArc(x + s * .31f, y + s * .23f, s * .54f, s * .54f, 307.3f, -254.6f);
            p.CloseFigure();
            g.FillPath(Brushes.White, p);
        }
        using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 196, 70)))
            g.FillPolygon(b, new[] { new PointF(x + s * .50f, y + s * .36f), new PointF(x + s * .76f, y + s * .50f), new PointF(x + s * .50f, y + s * .64f) });
    }

    // ---------- shell ----------
    protected override void OnPaint(PaintEventArgs e)
    {
        g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        scale = Math.Max(.1f, Math.Min(ClientSize.Width / W, ClientSize.Height / H));
        offX = (ClientSize.Width - W * scale) / 2;
        offY = (ClientSize.Height - H * scale) / 2;
        g.TranslateTransform(offX, offY);
        g.ScaleTransform(scale, scale);
        hits.Clear();

        using (SolidBrush b = new SolidBrush(Side)) g.FillRectangle(b, 0, 0, 200, H);
        Glow(1000, 0, 430, Color.FromArgb(55, B));
        Glow(230, 816, 380, Color.FromArgb(40, A));
        Logo(14, 16, 44);
        Txt("TurkPort", 66, 24, 22, White, true);

        string[] ids = { "Home", "Games", "FPS", "System", "Updates", "Settings" };
        int[] icons = { 0xE80F, 0xE7FC, 0xEC4A, 0xE977, 0xE895, 0xE713 };
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            float y = 96 + i * 50;
            RectangleF r = new RectangleF(8, y, 180, 42);
            if (page == id) { Grad(r, 10, A, B); Fill(new RectangleF(0, y + 9, 4, 24), 2, White); }
            Glyph(icons[i], 24, y + 13, 16, page == id ? White : Muted);
            Txt(Name_(id), 54, y + 11, 14, page == id ? White : Muted, page == id);
            Hit(r, delegate { page = id; });
        }

        Grad(new RectangleF(14, 634, 172, 166), 16, A, Color.FromArgb(70, 24, 130));
        Pad(100, 682, .45f);
        Txt(T("Your game", "Oyunun"), 28, 720, 16, White, true);
        Button(T("Select game", "Oyun seç"), 28, 750, 144, SelectGame, false);

        Button("▶  " + T("Play", "Oyna"), 218, 18, 120, Play);
        Fill(new RectangleF(354, 18, 330, 40), 9, Card);
        Txt(query.Length > 0 ? query + "|" : T("Type a page name, press Enter", "Sayfa adı yaz, Enter'a bas"), 368, 29, 13, query.Length > 0 ? White : Muted, false, 280);
        Glyph(0xE721, 656, 30, 15, Muted);

        Glyph(0xE706, 1040, 29, 18, White);
        Hit(new RectangleF(1032, 20, 34, 36), delegate { theme = theme == "Arctic" ? "Sunset" : "Arctic"; SaveData(); });
        Glyph(0xEA8F, 1082, 29, 18, White);
        Hit(new RectangleF(1074, 20, 34, 36), delegate { page = "Updates"; });
        if (File.Exists(Package)) Dot(1096, 25, 8, Amber);
        Fill(new RectangleF(1122, 16, 140, 44), 10, Card);
        Edge(new RectangleF(1122, 16, 140, 44), 10);
        Txt(DateTime.Now.ToString("HH:mm"), 1136, 17, 18, White, true);
        Txt(DateTime.Now.ToString("d MMMM, ddd", new System.Globalization.CultureInfo(language == "Turkish" ? "tr-TR" : "en-US")), 1137, 41, 10, Muted, false, 120);

        if (page == "Home") Home();
        else if (page == "Games") Games();
        else if (page == "FPS") Fps();
        else if (page == "System") { Panel_(218, 86, 1044, 330, Name_("System")); Specs(134, 5, 52); }
        else if (page == "Updates") Updates();
        else SettingsPage();
    }

    string Name_(string id)
    {
        if (id == "Home") return T("Dashboard", "Ana sayfa");
        if (id == "Games") return T("My games", "Oyunlarım");
        if (id == "FPS") return "FPS Lab";
        if (id == "System") return T("System", "Sistem");
        if (id == "Updates") return T("Updates", "Güncellemeler");
        return T("Settings", "Ayarlar");
    }

    // ---------- pages ----------
    void Home()
    {
        Grad(new RectangleF(218, 86, 760, 260), 18, Color.FromArgb(48, 18, 100), A);
        Txt(T("Pick your game and", "Oyununu seç,"), 246, 124, 32, White, true);
        Txt(T("start with one click", "tek tıkla başlat"), 246, 166, 32, White, true);
        Txt(T("Everything for your launcher in one place.", "Başlatıcınla ilgili her şey tek yerde."), 248, 218, 14, White);
        Button(T("Play now", "Şimdi oyna"), 248, 270, 140, Play);
        float[,] c = { { 650, 116, 20 }, { 920, 112, 30 }, { 900, 290, 18 }, { 690, 296, 28 } };
        for (int i = 0; i < 4; i++) Dot(c[i, 0], c[i, 1], c[i, 2], Color.FromArgb(210, Amber));
        using (Pen ring = new Pen(Color.FromArgb(35, 255, 255, 255), 2))
            for (int d = 170; d <= 250; d += 40) g.DrawEllipse(ring, 808 - d / 2, 216 - d / 2, d, d);
        Glow(808, 216, 140, Color.FromArgb(130, B));
        Star(600, 120, 9); Star(948, 210, 12); Star(560, 300, 7);
        Pad(808, 216, 1.15f);

        Stat(218, T("Processor usage", "İşlemci kullanımı"), "%" + (int)Last(cpu), cpu, 100, true);
        Stat(475, T("Memory usage", "Bellek kullanımı"), "%" + (int)Last(ram), ram, 100, false);
        Stat(732, T("TurkPort memory", "TurkPort belleği"), (int)Last(mem) + " MB", mem, 100, false);

        Panel_(992, 86, 270, 260, T("System disk", "Sistem diski"));
        float used = 0; string free = "-";
        try
        {
            DriveInfo d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            used = 1f - (float)d.AvailableFreeSpace / d.TotalSize;
            free = (d.AvailableFreeSpace / 1073741824) + " GB";
        }
        catch { }
        using (Pen back = new Pen(Color.FromArgb(62, 54, 108), 28)) { back.StartCap = back.EndCap = LineCap.Round; g.DrawArc(back, 1037, 140, 180, 180, 180, 180); }
        using (Pen front = new Pen(B, 28)) { front.StartCap = front.EndCap = LineCap.Round; g.DrawArc(front, 1037, 140, 180, 180, 180, Math.Max(1, 180 * used)); }
        Txt("%" + (int)(used * 100), 1095, 196, 30, White, true);
        Dot(1012, 308, 9, B); Txt(T("Used", "Dolu"), 1026, 303, 12, Muted);
        Dot(1108, 308, 9, Color.FromArgb(62, 54, 108)); Txt(T("Free ", "Boş ") + free, 1122, 303, 12, Muted);

        Panel_(992, 360, 270, 440, T("Status", "Durum"));
        Row(0, T("Game file", "Oyun dosyası"), File.Exists(game) ? T("Found", "Bulundu") : T("Missing", "Yok"), File.Exists(game) ? Green : Amber);
        Row(1, T("Update package", "Güncelleme paketi"), File.Exists(Package) ? T("Ready", "Hazır") : T("None", "Yok"), File.Exists(Package) ? Amber : Muted);
        Row(2, T("Updater script", "Güncelleyici"), File.Exists(Updater) ? T("Found", "Bulundu") : T("Missing", "Yok"), File.Exists(Updater) ? Green : Amber);
        Row(3, T("Language", "Dil"), language == "Turkish" ? "Türkçe" : "English", B);
        Row(4, T("Theme", "Tema"), theme, B);

        Txt(T("Shortcuts", "Kısayollar"), 218, 496, 18, White, true);
        string[] ids = { "Games", "FPS", "System", "Updates" };
        int[] icons = { 0xE7FC, 0xEC4A, 0xE977, 0xE895 };
        Color[] tint = { B, Amber, Green, Color.FromArgb(77, 120, 255) };
        for (int i = 0; i < 4; i++)
        {
            string id = ids[i];
            float x = 218 + i * 193;
            Grad(new RectangleF(x, 528, 181, 100), 12, tint[i], Card);
            Glyph(icons[i], x + 66, 554, 46, White);
            Txt(Name_(id), x + 4, 636, 14, White, true, 177);
            Hit(new RectangleF(x, 528, 181, 134), delegate { page = id; });
        }
        Panel_(218, 672, 760, 128, T("My computer", "Bilgisayarım"));
        Specs(710, 3, 28);
    }

    void Stat(float x, string title, string value, List<float> v, float max, bool active)
    {
        RectangleF r = new RectangleF(x, 360, 245, 120);
        if (active) Grad(r, 14, A, B); else { Fill(r, 14, Card); Edge(r, 14); }
        Txt(title, x + 16, 374, 13, White, false, 215);
        Txt(value, x + 14, 408, 26, White, true);
        Spark(v, new RectangleF(x + 125, 405, 105, 52), max, active ? White : B);
    }

    void Row(int i, string name, string badge, Color c)
    {
        float y = 406 + i * 74;
        Fill(new RectangleF(1004, y, 246, 50), 10, Color.FromArgb(39, 32, 78));
        Txt(name, 1014, y + 16, 13, White, false, 140);
        Fill(new RectangleF(1160, y + 12, 80, 26), 7, Color.FromArgb(45, c));
        Txt(badge, 1166, y + 17, 12, c, true, 72);
    }

    void Specs(float y, int count, float step)
    {
        string[,] s = {
            { T("Device", "Cihaz"), Environment.MachineName },
            { "Windows", Environment.OSVersion.VersionString },
            { T("Processor", "İşlemci"), Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "-" },
            { T("Logical processors", "Mantıksal işlemci"), Environment.ProcessorCount.ToString() },
            { T("Architecture", "Mimari"), Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit" } };
        for (int i = 0; i < count; i++)
        {
            Txt(s[i, 0], 238, y + i * step, 13, Muted);
            Txt(s[i, 1], 420, y + i * step, 13, White, false, 540);
        }
    }

    void Games()
    {
        Panel_(218, 86, 1044, 300, T("Game library", "Oyun kitaplığı"));
        Grad(new RectangleF(240, 134, 300, 220), 14, A, B);
        Pad(390, 244, 1f);
        Txt(game.Length == 0 ? T("Add a game", "Oyun ekle") : Path.GetFileNameWithoutExtension(game), 570, 150, 24, White, true, 660);
        Txt(game.Length == 0 ? T("No game selected.", "Henüz oyun seçilmedi.") : game, 572, 196, 13, Muted, false, 660);
        Button(T("Select game", "Oyun seç"), 572, 300, 150, SelectGame, false);
        Button("▶  " + T("Play now", "Şimdi oyna"), 734, 300, 160, Play);
    }

    void Fps()
    {
        string[] n = { T("Processor %", "İşlemci %"), T("Memory %", "Bellek %") };
        for (int i = 0; i < 2; i++)
        {
            float x = 218 + i * 528;
            List<float> v = i == 0 ? cpu : ram;
            Panel_(x, 86, 516, 320, n[i]);
            Txt("%" + (int)Last(v), x + 16, 46 + 86, 40, White, true);
            Spark(v, new RectangleF(x + 20, 200, 476, 180), 100, i == 0 ? B : Green);
        }
        Txt(T("Game FPS measurement is not implemented yet.", "Oyun FPS ölçümü henüz eklenmedi."), 220, 424, 14, Muted);
    }

    void Updates()
    {
        bool ready = File.Exists(Package);
        Panel_(218, 86, 1044, 240, T("Update center", "Güncelleme merkezi"));
        Glyph(0xE895, 244, 146, 48, B);
        Txt(ready ? T("Update package found", "Güncelleme paketi bulundu") : T("No update package", "Güncelleme paketi yok"), 320, 144, 22, White, true);
        Txt(Package, 322, 184, 13, Muted, false, 900);
        Button(T("Install update", "Güncellemeyi kur"), 322, 252, 190, Install);
    }

    void SettingsPage()
    {
        Panel_(218, 86, 1044, 140, T("Theme", "Tema"));
        Button("Sunset", 236, 150, 150, delegate { theme = "Sunset"; SaveData(); }, theme != "Arctic");
        Button("Arctic", 398, 150, 150, delegate { theme = "Arctic"; SaveData(); }, theme == "Arctic");
        Panel_(218, 242, 1044, 140, T("Language", "Dil"));
        Button("English", 236, 306, 150, delegate { language = "English"; SaveData(); }, language != "Turkish");
        Button("Türkçe", 398, 306, 150, delegate { language = "Turkish"; SaveData(); }, language == "Turkish");
    }

    // ---------- actions ----------
    string Package { get { return Path.Combine(root, "Updates", "update.dat"); } }
    string Updater { get { return Path.Combine(root, "TurkPortUpdater.ps1"); } }

    void Play()
    {
        if (!File.Exists(game)) { page = "Games"; return; }
        try { Process.Start(new ProcessStartInfo(game) { WorkingDirectory = Path.GetDirectoryName(game), UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "TurkPort"); }
    }

    void SelectGame()
    {
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Title = T("Choose a game", "Oyun seç");
            d.Filter = T("Programs", "Programlar") + " (*.exe)|*.exe";
            d.RestoreDirectory = true;
            if (d.ShowDialog(this) != DialogResult.OK) return;
            game = d.FileName;
            page = "Games";
            SaveData();
        }
    }

    void Install()
    {
        if (!File.Exists(Package)) { MessageBox.Show("Updates\\update.dat bulunamadi."); return; }
        if (!File.Exists(Updater)) { MessageBox.Show("TurkPortUpdater.ps1 bulunamadi."); return; }
        Process.Start(new ProcessStartInfo {
            FileName = "powershell.exe",
            // a trailing backslash before the closing quote would break argument parsing
            Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + Updater + "\" -Package \"" + Package +
                "\" -Root \"" + root.TrimEnd('\\') + "\" -ProcessId " + Process.GetCurrentProcess().Id,
            WorkingDirectory = root,
            UseShellExecute = true
        });
        Application.Exit();
    }

    // ---------- input ----------
    protected override void OnMouseMove(MouseEventArgs e)
    {
        mouse = new PointF((e.X - offX) / scale, (e.Y - offY) / scale);
        int now = hits.FindIndex(h => h.Key.Contains(mouse));
        if (now != hover) { hover = now; Cursor = now >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        PointF p = new PointF((e.X - offX) / scale, (e.Y - offY) / scale);
        int i = hits.FindIndex(h => h.Key.Contains(p));
        if (i >= 0) { hits[i].Value(); Invalidate(); }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        char c = e.KeyChar;
        if (c == '\b') { if (query.Length > 0) query = query.Substring(0, query.Length - 1); }
        else if (c == 27) query = "";
        else if (c == '\r')
        {
            foreach (string id in new[] { "Home", "Games", "FPS", "System", "Updates", "Settings" })
                if (query.Length > 0 && Name_(id).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0) { page = id; break; }
            query = "";
        }
        else if (!Char.IsControl(c) && query.Length < 30) query += c;
        Invalidate();
        base.OnKeyPress(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveData();
        timer.Stop();
        base.OnFormClosing(e);
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TurkPort());
    }
}
