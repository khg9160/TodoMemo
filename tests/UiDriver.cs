// 실제 마우스와 키보드로 앱을 조작하는 테스트 도구. 표준 입력으로 명령을 한 줄씩 받는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using WF = System.Windows.Forms;

static class UiDriver
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct KI { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; public int P1, P2; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type; public KI K; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT p);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public PT P; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr h, int id);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetStyleEx(IntPtr h, int i);
    delegate bool EnumProc(IntPtr h, IntPtr l);

    static int pid; static IntPtr hwnd; static int fails; static WF.Form back;
    static string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TodoMemo.exe");

    static RECT R() { RECT r; GetWindowRect(hwnd, out r); return r; }
    static double S() { return GetDpiForWindow(hwnd) / 96.0; }

    static bool FindWindow()
    {
        hwnd = IntPtr.Zero;
        EnumWindows((h, l) => { int p; GetWindowThreadProcessId(h, out p); var s = new StringBuilder(99); GetWindowText(h, s, 99);
            if (p == pid && s.ToString() == "할 일 메모") hwnd = h; return true; }, IntPtr.Zero);
        return hwnd != IntPtr.Zero;
    }
    static void Ours(int x, int y)
    {
        int p; GetWindowThreadProcessId(WindowFromPoint(new PT { X = x, Y = y }), out p);
        if (p != pid) throw new Exception("point " + x + "," + y + " is not over the app");
    }
    static void OursKeys() { int p; GetWindowThreadProcessId(GetForegroundWindow(), out p); if (p != pid) throw new Exception("app is not foreground"); }
    static void Move(int x, int y) { SetCursorPos(x, y); mouse_event(1, 1, 0, 0, IntPtr.Zero); SetCursorPos(x, y); Thread.Sleep(25); }
    static void Click(int x, int y, int n, bool right)
    {
        Move(x, y); Ours(x, y);
        for (int i = 0; i < n; i++) { mouse_event(right ? 8u : 2u, 0, 0, 0, IntPtr.Zero); Thread.Sleep(45); mouse_event(right ? 16u : 4u, 0, 0, 0, IntPtr.Zero); Thread.Sleep(30); }
        Thread.Sleep(130);
    }
    static void Drag(int x1, int y1, int x2, int y2)
    {
        Move(x1, y1); Ours(x1, y1);
        mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(60);
        for (int i = 1; i <= 15; i++) { SetCursorPos(x1 + (x2 - x1) * i / 15, y1 + (y2 - y1) * i / 15); mouse_event(1, 0, 0, 0, IntPtr.Zero); Thread.Sleep(8); }
        Thread.Sleep(60); mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(130);
    }
    static void Key(ushort vk, bool up, ushort scan = 0, uint extra = 0)
    { SendInput(1, new[] { new INPUT { Type = 1, K = new KI { Vk = vk, Scan = scan, Flags = (up ? 2u : 0) | extra } } }, Marshal.SizeOf(typeof(INPUT))); Thread.Sleep(8); }

    static IEnumerable<AutomationElement> Roots()
    {
        return AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)).Cast<AutomationElement>();
    }
    /// "#id" 는 AutomationId, 그 밖에는 이름. 뒤에 "@n" 이면 n번째.
    static AutomationElement Find(string q)
    {
        int n = 0; int at = q.LastIndexOf('@');
        if (at > 0 && int.TryParse(q.Substring(at + 1), out n)) q = q.Substring(0, at);
        var c = q[0] == '#' ? new PropertyCondition(AutomationElement.AutomationIdProperty, q.Substring(1)) : new PropertyCondition(AutomationElement.NameProperty, q);
        for (int t = 0; t < 8; t++)
        {
            var all = Roots().SelectMany(r => r.FindAll(TreeScope.Descendants, c).Cast<AutomationElement>()).Where(e => !e.Current.BoundingRectangle.IsEmpty && !e.Current.IsOffscreen).ToList();
            if (all.Count > n) return all[n];
            Thread.Sleep(100);
        }
        return null;
    }
    static Point Mid(string q)
    {
        var e = Find(q); if (e == null) throw new Exception("not found: " + q);
        var b = e.Current.BoundingRectangle; return new Point((int)(b.X + b.Width / 2), (int)(b.Y + b.Height / 2));
    }
    static string Dump()
    {
        if (bg) return Ask("dump");
        var c = new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty, "InkText"), new PropertyCondition(AutomationElement.ClassNameProperty, "TextBlock"));
        return string.Join(" | ", Roots().SelectMany(r => r.FindAll(TreeScope.Descendants, c).Cast<AutomationElement>()).Where(e => !e.Current.IsOffscreen).Select(e => e.Current.Name).Where(s => s != "" && s[0] < 0xE000));
    }
    static Bitmap Shot(int pad)
    {
        if (bg)   // 보이지 않는 바탕화면은 화면에서 읽을 수 없으므로 앱이 그린 그림을 받는다
        {
            var f = System.IO.Path.GetTempFileName();
            try { Ask("snap " + f + " > " + S().ToString(System.Globalization.CultureInfo.InvariantCulture)); using (var m = new System.IO.MemoryStream(System.IO.File.ReadAllBytes(f))) using (var p = new Bitmap(m)) return new Bitmap(p); }
            finally { System.IO.File.Delete(f); System.IO.File.Delete(f + ".tsv"); }
        }
        var r = R(); var b = new Bitmap(r.R - r.L + pad * 2, r.B - r.T + pad * 2);
        using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.L - pad, r.T - pad, 0, 0, b.Size);
        return b;
    }
    static void Check(string name, bool ok, string info = "") { Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (info == "" ? "" : "  [" + info + "]")); if (!ok) fails++; }

    static void Backdrop(string kind)
    {
        if (back != null) { back.Invoke(new Action(back.Close)); back = null; }
        if (kind == "off") return;
        var ready = new ManualResetEvent(false);
        var r = R();
        var th = new Thread(() =>
        {
            back = new WF.Form { FormBorderStyle = WF.FormBorderStyle.None, ShowInTaskbar = false, StartPosition = WF.FormStartPosition.Manual, Bounds = new Rectangle(r.L - 60, r.T - 60, r.R - r.L + 120, r.B - r.T + 120) };
            if (kind == "busy") back.Paint += (s, e) => { var rnd = new Random(3); for (int i = 0; i < 900; i++) using (var br = new SolidBrush(Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256)))) e.Graphics.FillRectangle(br, rnd.Next(back.Width), rnd.Next(back.Height), rnd.Next(10, 70), rnd.Next(4, 40)); };
            else back.BackColor = ColorTranslator.FromHtml(kind);
            back.Shown += (s, e) => { SetWindowPos(back.Handle, hwnd, 0, 0, 0, 0, 0x13); ready.Set(); };
            WF.Application.Run(back);
        });
        th.SetApartmentState(ApartmentState.STA); th.IsBackground = true; th.Start(); ready.WaitOne(); Thread.Sleep(400);
    }

    // ---- 백그라운드 모드: 마우스와 키보드를 쓰지 않고 앱의 테스트 통로로 조작 ----
    static bool bg = Environment.GetEnvironmentVariable("TODOMEMO_BG") == "1";
    static System.IO.Pipes.NamedPipeClientStream pipe; static StreamReader pr; static StreamWriter pw;
    static string Ask(string c)
    {
        if (pipe == null) { pipe = new System.IO.Pipes.NamedPipeClientStream("TodoMemo-test-" + pid); pipe.Connect(8000); pr = new StreamReader(pipe, new UTF8Encoding(false)); pw = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true }; }
        pw.WriteLine(c); var a = pr.ReadLine() ?? "ERR closed";
        if (a.StartsWith("ERR")) throw new Exception(a); return a;
    }
    static bool Has(string q) { return Ask("find " + q) == "yes"; }
    static bool RunBg(string cmd, string arg)
    {
        switch (cmd)
        {
            case "click": case "dbl": case "menu": case "slide": case "type": case "key": case "clear": Ask(cmd + " " + arg); return true;
            case "tray": Ask("tray " + arg); return true;
            case "broken": { var t = Ask("broken"); Check("broken " + arg, t == "none", t); return true; }
            case "dpi": case "snap": case "nocaret": case "snapmenu": case "dragshow": case "dragdrop": Ask(cmd + " " + arg); return true;
            case "resting": { var t = Ask("clocks"); Check("resting", t.StartsWith("0 active"), t); return true; }
            case "mem": Console.WriteLine("MEM " + arg + " = " + Ask("mem")); return true;
            case "clocks": Console.WriteLine("CLOCKS " + arg + " = " + Ask("clocks")); return true;
            case "where": Console.WriteLine("WHERE " + arg + " = " + Ask("where " + arg)); return true;
            case "hoverrow": Ask("hover " + arg); return true;
            case "trayis": { var t = Ask("tray ?"); Check("tray " + arg, t == arg, t); return true; }
            case "right": case "hover": case "front": case "backdrop": return true;
            case "has": { bool ok = Has(arg); Check("has " + arg, ok, ok ? "" : Ask("dump")); return true; }
            case "hasnt": { bool ok = !Has(arg); Check("hasnt " + arg, ok, ok ? "" : Ask("dump")); return true; }
            case "text": { var q = arg.Split('>'); var t = Ask("text " + q[0].Trim()); Check("text " + arg, t == q[1].Trim(), t); return true; }
            case "menuis": { var q = arg.Split('>'); var t = Ask("menu " + q[0].Trim()); Check("menu " + arg, t == q[1].Trim(), t); return true; }
            case "inside": { var b = Ask("bounds " + arg).Split(' ').Select(double.Parse).ToArray(); var r = R(); Check("inside " + arg, b[0] >= r.L && b[1] >= r.T && b[2] <= r.R && b[3] <= r.B, string.Join(",", b)); return true; }
            case "quit": case "kill": if (pipe != null) { pipe.Dispose(); pipe = null; } return false;
        }
        return false;
    }

    // ---- 실제 입력 모드: 사용자가 PC 를 쓰는 중이면 시작하지 않고, 도중에 쓰면 멈춘다 ----
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);
    static uint LastInput() { var l = new LASTINPUT { Size = 8 }; GetLastInputInfo(ref l); return l.Time; }
    static uint mine;
    static readonly HashSet<string> Real = new HashSet<string> { "start", "click", "tap", "burst", "burstat", "dbl", "right", "hover", "front", "clickat", "dragto", "drag", "type", "key", "scan", "edges", "cursors", "smooth" };
    static void WaitIdle(int seconds, int limit)
    {
        for (int t = 0; Environment.TickCount - (int)LastInput() < seconds * 1000; t++)
        {
            if (t >= limit) throw new OperationCanceledException("USER ACTIVE: not started");
            Thread.Sleep(1000);
        }
        mine = LastInput();
    }

    // ---- 배경 시험은 보이지 않는 별도 바탕화면에서 한다. 쓰고 있는 화면의 포커스를 가져가지 않는다 ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUP { public int Size; public string R, Desktop, Title; public int X, Y, W, H, CW, CH, Fill, Flags; public short Show, R2; public IntPtr R3, In, Out, Err; }
    [StructLayout(LayoutKind.Sequential)] struct STARTED { public IntPtr Process, Thread; public int Pid, Tid; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string exe, string args, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref STARTUP s, out STARTED p);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out int code);
    const string DesktopName = "TodoMemo-tests";
    static IntPtr hidden;
    /// 창이 하나도 없는 새 스레드에서만 바탕화면을 바꿀 수 있다.
    static int OnHiddenDesktop(Func<int> body)
    {
        int code = 98;
        var t = new Thread(() =>
        {
            var d = CreateDesktop(DesktopName, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
            if (d == IntPtr.Zero || !SetThreadDesktop(d)) { Console.WriteLine("FAIL 별도 바탕화면을 만들지 못함"); return; }
            code = body();
        });
        t.Start(); t.Join();
        return code;
    }
    static int StartHidden()
    {
        var s = new STARTUP { Desktop = DesktopName }; s.Size = Marshal.SizeOf(s);
        STARTED p;
        if (!CreateProcess(exe, "\"" + exe + "\"", IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref s, out p)) throw new System.ComponentModel.Win32Exception();
        hidden = p.Process;
        return p.Pid;
    }
    [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h, int ms);
    static int ExitCode() { int code; if (app != null) return app.ExitCode; return hidden != IntPtr.Zero && GetExitCodeProcess(hidden, out code) ? code : 0; }

    static Process app;   // 먼저 꺼져도 종료 코드를 확인할 수 있게 들고 있는다
    static void Run(string cmd, string arg)
    {
        if (bg && RunBg(cmd, arg)) return;
        var a = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        RECT r; double s;
        switch (cmd)
        {
            case "exe": exe = arg; break;
            case "env": Environment.SetEnvironmentVariable(a[0], a.Length > 1 ? arg.Substring(a[0].Length + 1) : null); break;
            case "start":
                if (bg) pid = StartHidden(); else { app = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }); pid = app.Id; }
                for (int i = 0; i < 100 && !(FindWindow() && IsWindowVisible(hwnd)); i++) Thread.Sleep(100);
                Thread.Sleep(500); Console.WriteLine("started " + pid); if (!bg) Run("front", ""); break;
            case "attach": pid = int.Parse(arg); FindWindow(); break;
            case "again": Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }).WaitForExit(5000); Thread.Sleep(700); break;
            case "quit": Process.Start(new ProcessStartInfo(exe, "--quit") { UseShellExecute = false }).WaitForExit(5000); { bool gone = hidden != IntPtr.Zero ? WaitForSingleObject(hidden, 5000) == 0 : (app ?? Process.GetProcessById(pid)).WaitForExit(5000); Check("app exited", gone && ExitCode() == 0, gone ? "exit code " + ExitCode() : ""); } break;
            case "kill": Process.GetProcessById(pid).Kill(); Thread.Sleep(300); break;
            case "front": SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); SetWindowPos(hwnd, new IntPtr(-2), 0, 0, 0, 0, 0x13); r = R(); Click(r.L + 60, r.T + 14, 1, false); break;
            case "click": { var p = Mid(arg); Click(p.X, p.Y, 1, false); break; }
            case "item": { var js = File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("TODOMEMO_DIR"), "data.json")); var m = System.Text.RegularExpressions.Regex.Match(js, "\"Id\":\"" + a[0] + "\"[^}]*\"" + a[1] + "\":(\"[^\"]*\"|[a-z0-9]+)"); var v = m.Groups[1].Value.Trim('"'); Check("saved " + arg, v == a[2], v); break; }
            case "checked": { var q = arg.Split('>'); var v = ((TogglePattern)Find(q[0].Trim()).GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState.ToString(); Check("checked " + arg, v == q[1].Trim(), v); break; }
            case "onscreen": { r = R(); var w = WF.Screen.FromRectangle(new Rectangle(r.L, r.T, r.R - r.L, r.B - r.T)).WorkingArea; Check("window is inside a monitor", w.Contains(new Rectangle(r.L, r.T, r.R - r.L, r.B - r.T)), r.L + "," + r.T); break; }
            case "burst": foreach (var q in arg.Split('>')) { var p = Mid(q.Trim()); Click(p.X, p.Y, 1, false); } break;
            case "burstat": for (int i = 0; i < a.Length; i += 2) { r = R(); s = S(); SetCursorPos(r.L + (int)(int.Parse(a[i]) * s), r.T + (int)(int.Parse(a[i + 1]) * s)); mouse_event(1, 0, 0, 0, IntPtr.Zero); Thread.Sleep(20); PT c; GetCursorPos(out c); Ours(c.X, c.Y); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(30); mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(50); } break;
            case "tap": { var p = Mid(arg); Move(p.X, p.Y); Ours(p.X, p.Y); mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(130); break; }
            case "dbl": { var p = Mid(arg); Click(p.X, p.Y, 2, false); break; }
            case "right": { var p = Mid(arg); Click(p.X, p.Y, 1, true); break; }
            case "hover": { var p = Mid(arg); Move(p.X, p.Y); Thread.Sleep(150); break; }
            case "clickat": r = R(); s = S(); Click(r.L + (int)(double.Parse(a[0]) * s), r.T + (int)(double.Parse(a[1]) * s), a.Length > 2 ? int.Parse(a[2]) : 1, false); break;
            case "dragto": { var q = arg.Split('>'); var p = Mid(q[0].Trim()); var t = Mid(q[1].Trim()); Console.WriteLine("drag " + p + " -> " + t); int dy = q.Length > 2 ? int.Parse(q[2]) : 0; Drag(p.X, p.Y, t.X, t.Y + dy); break; }
            case "drag": r = R(); s = S(); Drag(r.L + (int)(double.Parse(a[0]) * s), r.T + (int)(double.Parse(a[1]) * s), r.L + (int)(double.Parse(a[2]) * s), r.T + (int)(double.Parse(a[3]) * s)); break;
            case "place": SetWindowPos(hwnd, IntPtr.Zero, int.Parse(a[0]), int.Parse(a[1]), (int)(int.Parse(a[2]) * S()), (int)(int.Parse(a[3]) * S()), 0x14); Thread.Sleep(500); break;
            case "type": OursKeys(); foreach (var ch in arg.Replace("\\n", "\r")) { Key(0, false, ch, 4); Key(0, true, ch, 4); } Thread.Sleep(150); break;
            case "key":
                OursKeys();
                { var ks = arg.Split('+').Select(k => (ushort)(int)Enum.Parse(typeof(WF.Keys), k)).ToList(); foreach (var k in ks) Key(k, false); ks.Reverse(); foreach (var k in ks) Key(k, true); }
                Thread.Sleep(250); break;
            case "scan": OursKeys(); foreach (var ch in arg) { ushort vk = (ushort)char.ToUpper(ch); if (ch == '~') vk = 0x15; if (ch == '!') vk = 0x0D; Key(vk, false); Key(vk, true); Thread.Sleep(40); } Thread.Sleep(300); break;
            case "wait": Thread.Sleep(int.Parse(arg)); break;
            case "backdrop": Backdrop(arg); break;
            case "shot": { using (var b = Shot(back != null ? 12 : 0)) b.Save(arg, ImageFormat.Png); break; }
            case "rect": r = R(); Console.WriteLine(arg + " rect " + r.L + "," + r.T + " " + (r.R - r.L) + "x" + (r.B - r.T)); break;
            case "rectis": r = R(); { var got = r.L + " " + r.T + " " + (r.R - r.L) + " " + (r.B - r.T); Check("rect is " + arg, got == arg, got); } break;
            case "topmost": Check("topmost " + arg, ((GetStyleEx(hwnd, -20) & 8) != 0) == bool.Parse(arg)); break;
            case "count": { var q = arg.Split('>'); int n = Dump().Split(new[] { " | " }, 0).Count(x => x == q[0].Trim()); Check("count " + arg, n == int.Parse(q[1]), n.ToString()); break; }
            case "dump": Console.WriteLine(arg + ": " + Dump()); break;
            case "has": { bool ok = Find(arg) != null; Check("has " + arg, ok, ok ? "" : Dump()); } break;
            case "hasnt": Thread.Sleep(150); { bool gone = !Dump().Split(new[] { " | " }, 0).Contains(arg) && (arg[0] != '#' || Find(arg) == null); Check("hasnt " + arg, gone, gone ? "" : Dump()); } break;
            case "visible": Check("visible=" + arg, IsWindowVisible(hwnd) == bool.Parse(arg)); break;
            case "order": { var d = Dump(); var items = d.Split(new[] { " | " }, 0).ToList(); int last = -1; bool ok = true; foreach (var t in arg.Split('|')) { int i = items.FindIndex(last + 1, x => x.StartsWith(t.Trim(), StringComparison.Ordinal)); if (i <= last) ok = false; last = i; } Check("order " + arg, ok, ok ? "" : d); } break;
            case "pixel": r = R(); s = S(); using (var b = Shot(0)) { var c = b.GetPixel((int)(double.Parse(a[0]) * s), (int)(double.Parse(a[1]) * s)); var hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); if (a.Length > 2) Check("pixel " + a[0] + "," + a[1] + " = " + a[2], hex == a[2], hex); else Console.WriteLine("pixel " + a[0] + "," + a[1] + " " + hex); } break;
            case "inside": { var e = Find(arg); if (e == null) { Check("inside " + arg, false, "not found"); break; } var b = e.Current.BoundingRectangle; r = R(); Check("inside " + arg, b.Left >= r.L && b.Right <= r.R && b.Top >= r.T && b.Bottom <= r.B, b.ToString()); } break;
            case "edges": Edges(); break;
            case "cursors": Cursors(); break;
            case "smooth": Smooth(arg); break;
            case "fg": { int p; GetWindowThreadProcessId(GetForegroundWindow(), out p); Check("foreground=" + arg, (p == pid) == bool.Parse(arg)); } break;
            case "say": Console.WriteLine("== " + arg); break;
            default: throw new Exception("unknown " + cmd);
        }
    }

    static readonly string[] Names = { "left", "right", "top", "bottom", "top-left", "top-right", "bottom-left", "bottom-right" };
    static readonly int[] Codes = { 10, 11, 12, 15, 13, 14, 16, 17 };
    static Point EdgePoint(int i, int inset)
    {
        var r = R(); int mx = (r.L + r.R) / 2, my = (r.T + r.B) / 2, l = r.L + inset, t = r.T + inset, rr = r.R - 1 - inset, b = r.B - 1 - inset;
        return new[] { new Point(l, my), new Point(rr, my), new Point(mx, t), new Point(mx, b), new Point(l, t), new Point(rr, t), new Point(l, b), new Point(rr, b) }[i];
    }
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    /// 크기를 바꾸는 동안 매 화면마다 가장자리에 바탕이 채워져 있는지(뒤 배경이 드러나지 않는지) 잰다.
    static void Smooth(string which)
    {
        int i = Array.IndexOf(Names, which); var p = EdgePoint(i, 4);
        int sx = which.Contains("left") ? -1 : which.Contains("right") ? 1 : 0, sy = which.Contains("top") ? -1 : which.Contains("bottom") ? 1 : 0;
        Move(p.X, p.Y); Ours(p.X, p.Y); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(60);
        int frames = 0, bad = 0, worst = 0; var bg = back.BackColor;
        for (int k = 1; k <= 60; k++)
        {
            int d = k <= 30 ? k * 6 : (60 - k) * 6;
            SetCursorPos(p.X + sx * d, p.Y + sy * d); mouse_event(1, 0, 0, 0, IntPtr.Zero);
            DwmFlush(); DwmFlush();
            using (var b = Shot(0))
            {
                int gap = 0, y = sy == 0 ? b.Height * 2 / 3 : 0, x = sx == 0 ? 60 : 0;
                for (int g = 0; g < 80; g++)
                {
                    int px = sx > 0 ? b.Width - 3 - g : sx < 0 ? 2 + g : 60, py = sy > 0 ? b.Height - 3 - g : sy < 0 ? 2 + g : b.Height * 2 / 3;
                    if (sx != 0 && sy != 0) { px = sx > 0 ? b.Width - 6 - g : 5 + g; py = sy > 0 ? b.Height - 6 - g : 5 + g; }
                    var c = b.GetPixel(px, py);
                    if (Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B) < 40) gap++; else break;
                }
                frames++; if (gap > 0) bad++; worst = Math.Max(worst, gap);
            }
        }
        mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(200);
        Check("smooth " + which, bad <= frames / 20, frames + " frames, " + bad + " with uncovered edge, worst " + worst + "px");
    }

    static void Edges()
    {
        for (int i = 0; i < 8; i++)
        {
            var p = EdgePoint(i, 5); var b = R();
            int dx = Names[i].Contains("left") ? -30 : Names[i].Contains("right") ? 30 : 0, dy = Names[i].Contains("top") ? -24 : Names[i].Contains("bottom") ? 24 : 0;
            Drag(p.X, p.Y, p.X + dx, p.Y + dy);
            var n = R();
            bool ok = n.L - b.L == Math.Min(0, dx) && n.R - b.R == Math.Max(0, dx) && n.T - b.T == Math.Min(0, dy) && n.B - b.B == Math.Max(0, dy);
            Check("resize " + Names[i], ok, (b.R - b.L) + "x" + (b.B - b.T) + " -> " + (n.R - n.L) + "x" + (n.B - n.T));
            Drag(p.X + dx, p.Y + dy, p.X, p.Y);
        }
    }
    static void Cursors()
    {
        int[] ids = { 32644, 32644, 32645, 32645, 32642, 32643, 32643, 32642 };
        for (int i = 0; i < 8; i++)
            foreach (int inset in new[] { 0, 6 })
            {
                var p = EdgePoint(i, inset); Move(p.X, p.Y); Thread.Sleep(60);
                var ci = new CURSORINFO { Size = Marshal.SizeOf(typeof(CURSORINFO)) }; GetCursorInfo(ref ci);
                int hit = SendMessage(hwnd, 0x84, IntPtr.Zero, new IntPtr((p.Y << 16) | (p.X & 0xFFFF))).ToInt32();
                Check("cursor " + Names[i] + " inset " + inset, ci.Cursor == LoadCursor(IntPtr.Zero, ids[i]) && hit == Codes[i], "hit " + hit);
            }
    }

    [STAThread]
    static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        return bg ? OnHiddenDesktop(Play) : Play();
    }

    static int Play()
    {
        var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        var one = new Mutex(false, "TodoMemo-real-mouse-test");
        if (!bg) try { one.WaitOne(); } catch (AbandonedMutexException) { }
        PT old; GetCursorPos(out old);
        if (!bg) try { WaitIdle(8, int.Parse(Environment.GetEnvironmentVariable("TODOMEMO_WAIT") ?? "45")); } catch (OperationCanceledException ex) { Console.WriteLine(ex.Message); return 99; }
        string line;
        while ((line = input.ReadLine()) != null)
        {
            line = line.Trim(); if (line == "" || line[0] == '/') continue;
            int sp = line.IndexOf(' ');
            try
            {
                var name = sp < 0 ? line : line.Substring(0, sp);
                if (!bg && Real.Contains(name) && LastInput() != mine) throw new OperationCanceledException("USER ACTIVE: stopped");
                Run(sp < 0 ? line : line.Substring(0, sp), sp < 0 ? "" : line.Substring(sp + 1)); 
                mine = LastInput();
            }
            catch (OperationCanceledException ex) { Console.WriteLine(ex.Message); fails++; try { Process.GetProcessById(pid).Kill(); } catch (Exception) { } break; }
            catch (Exception ex) { Console.WriteLine("FAIL " + line + "  !! " + ex.Message); fails++; }
            if (fails >= 3) { Console.WriteLine("ABORT: too many failures"); try { Process.GetProcessById(pid).Kill(); } catch (Exception) { } break; }
        }
        if (!bg) SetCursorPos(old.X, old.Y);
        Console.WriteLine(fails == 0 ? "ALL OK" : fails + " FAILED");
        return fails;
    }
}
