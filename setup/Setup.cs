// 할 일 메모 설치 프로그램. 관리자 권한 없이 현재 사용자에게만 설치한다.
//   (옵션 없음)        설치 창
//   /S                 조용히 설치 (/NORUN: 설치 뒤 실행하지 않음)
//   /D=폴더            설치할 폴더 (맨 뒤에 적는다)
//   --uninstall [/S]   제거. 할 일 데이터는 기본으로 남긴다.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: AssemblyTitle("할 일 메모 설치")]
[assembly: AssemblyProduct("할 일 메모")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]

static class Setup
{
    const string AppName = "할 일 메모", Version = "1.2.2", UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TodoMemo";
    static string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TodoMemo");
    static string Exe { get { return Path.Combine(dir, "TodoMemo.exe"); } }
    static string Remover { get { return Path.Combine(dir, "Uninstall.exe"); } }
    static string StartMenu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); } }
    static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); } }

    [STAThread]
    static int Main(string[] args)
    {
        bool silent = args.Contains("/S"), uninstall = args.Contains("--uninstall");
        var d = args.FirstOrDefault(a => a.StartsWith("/D="));
        if (d != null) dir = Path.GetFullPath(d.Substring(3));
        else if (uninstall) dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        Application.EnableVisualStyles();
        try
        {
            if (uninstall) return Uninstall(silent);
            if (silent) { Install(false); if (!args.Contains("/NORUN")) Process.Start(Exe); return 0; }
            Application.Run(new Window());
            return 0;
        }
        catch (Exception ex)
        {
            if (silent) Console.Error.WriteLine(ex); else MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    /// 실행 중인 앱을 정상 종료시키고 파일이 풀릴 때까지 기다린다.
    static void StopApp()
    {
        if (!File.Exists(Exe)) return;
        using (var p = Process.Start(new ProcessStartInfo(Exe, "--quit") { UseShellExecute = false })) p.WaitForExit(5000);
        for (int i = 0; ; i++)
        {
            try { using (File.Open(Exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; }
            catch (IOException) { if (i >= 50) throw new Exception("실행 중인 " + AppName + "을(를) 종료한 뒤 다시 시도해 주세요."); Thread.Sleep(100); }
        }
    }

    public static void Install(bool desktop)
    {
        Directory.CreateDirectory(dir);
        StopApp();
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TodoMemo.exe"))
        using (var f = File.Create(Exe + ".new")) s.CopyTo(f);
        if (File.Exists(Exe)) File.Delete(Exe);
        File.Move(Exe + ".new", Exe);
        var self = Assembly.GetExecutingAssembly().Location;
        if (!string.Equals(self, Remover, StringComparison.OrdinalIgnoreCase)) File.Copy(self, Remover, true);

        Shortcut(StartMenu);
        if (desktop) Shortcut(Desktop);
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayVersion", Version);
            k.SetValue("DisplayIcon", Exe);
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", "\"" + Remover + "\" --uninstall");
            k.SetValue("QuietUninstallString", "\"" + Remover + "\" --uninstall /S");
            k.SetValue("EstimatedSize", (int)((new FileInfo(Exe).Length + new FileInfo(Remover).Length) / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    static void Shortcut(string path)
    {
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Action<string, string> set = (n, v) => link.GetType().InvokeMember(n, BindingFlags.SetProperty, null, link, new object[] { v });
        set("TargetPath", Exe); set("WorkingDirectory", dir); set("Description", "날짜별 할 일 위젯");
        link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    static int Uninstall(bool silent)
    {
        bool wipe = false;
        if (!silent)
            using (var w = new RemoveWindow()) { if (w.ShowDialog() != DialogResult.OK) return 0; wipe = w.Wipe; }
        StopApp();
        foreach (var f in new[] { StartMenu, Desktop, Exe }) if (File.Exists(f)) File.Delete(f);
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null) k.DeleteValue("TodoMemo", false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        if (wipe) WipeData();
        if (!silent) MessageBox.Show("제거했어요." + (wipe ? "" : "\n할 일 데이터는 남겨 두었어요. 다시 설치하면 그대로 이어집니다."), AppName);
        // 실행 중인 자기 자신은 지울 수 없으므로 끝난 뒤 지운다. 폴더는 비어 있을 때만 지워진다.
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c ping -n 3 127.0.0.1 >nul & del \"" + Remover + "\" & rmdir \"" + dir + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        return 0;
    }

    /// 이 앱이 만든 파일만 골라 지운다.
    static void WipeData()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TodoMemo");
        if (!Directory.Exists(data)) return;
        var backups = Path.Combine(data, "backups");
        if (Directory.Exists(backups))
        {
            foreach (var f in Directory.GetFiles(backups, "data-*.json*")) File.Delete(f);
            if (!Directory.EnumerateFileSystemEntries(backups).Any()) Directory.Delete(backups);
        }
        foreach (var pattern in new[] { "data.json*", "data.broken-*.json", "settings.json*", "error.log" })
            foreach (var f in Directory.GetFiles(data, pattern)) File.Delete(f);
        if (!Directory.EnumerateFileSystemEntries(data).Any()) Directory.Delete(data);
    }

    class Base : Form
    {
        protected Base(string title, int height)
        {
            Text = title;
            Font = new Font("Malgun Gothic", 9.5f);
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(400, height);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; BackColor = Color.White;
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        }
        protected T Put<T>(T c, string text, int x, int y, int w, int h) where T : Control { c.Text = text; c.SetBounds(x, y, w, h); Controls.Add(c); return c; }
        protected Label Heading(string s) { var l = Put(new Label(), s, 24, 20, 350, 30); l.Font = new Font(Font.FontFamily, 14, FontStyle.Bold); return l; }
    }

    class Window : Base
    {
        public Window() : base(AppName + " 설치", 236)
        {
            Heading(AppName + " " + Version);
            Put(new Label(), "관리자 권한 없이 내 계정에만 설치해요.\n이미 설치되어 있으면 할 일은 그대로 두고 앱만 새 버전으로 바꿔요.", 24, 58, 356, 48);
            var desk = Put(new CheckBox { Checked = true }, "바탕화면에 바로가기 만들기", 26, 114, 340, 24);
            var run = Put(new CheckBox { Checked = true }, "설치 후 바로 실행", 26, 140, 340, 24);
            var go = Put(new Button(), "설치", 188, 186, 92, 32);
            var no = Put(new Button { DialogResult = DialogResult.Cancel }, "취소", 288, 186, 88, 32);
            AcceptButton = go; CancelButton = no;
            no.Click += (s, e) => Close();
            go.Click += (s, e) =>
            {
                go.Enabled = false;
                try
                {
                    Install(desk.Checked);
                    if (run.Checked) Process.Start(Exe);
                    else MessageBox.Show(this, "설치했어요. 시작 메뉴에서 '" + AppName + "'를 찾아 실행하세요.", AppName);
                    Close();
                }
                catch (Exception ex) { MessageBox.Show(this, "설치하지 못했어요.\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error); go.Enabled = true; }
            };
        }
    }

    class RemoveWindow : Base
    {
        readonly CheckBox wipe;
        public bool Wipe { get { return wipe.Checked; } }
        public RemoveWindow() : base(AppName + " 제거", 190)
        {
            Heading(AppName + "를 제거할까요?");
            Put(new Label(), "할 일 데이터는 PC에 남겨 두어요.", 24, 58, 356, 24);
            wipe = Put(new CheckBox(), "할 일과 백업, 설정도 모두 삭제 (되돌릴 수 없음)", 26, 88, 356, 24);
            var go = Put(new Button { DialogResult = DialogResult.OK }, "제거", 188, 140, 92, 32);
            var no = Put(new Button { DialogResult = DialogResult.Cancel }, "취소", 288, 140, 88, 32);
            AcceptButton = go; CancelButton = no;
        }
    }
}
