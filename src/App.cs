using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]   // 앱 폴더에 놓인 가짜 DLL 을 읽지 않게
[assembly: AssemblyTitle("할 일 메모")]
[assembly: AssemblyProduct("할 일 메모")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]

namespace TodoMemo
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var dir = Storage.DefaultDir();
            string id;
            using (var sha = SHA1.Create())
                id = "TodoMemo-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(dir.ToLowerInvariant()))).Replace("-", "").Substring(0, 12);
            bool first;
            using (var mutex = new Mutex(true, id, out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show"))
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-quit"))
            {
                bool wantQuit = Array.IndexOf(args, "--quit") >= 0;   // 설치 프로그램이 업데이트 전에 종료시킬 때 사용
                if (!first)
                {
                    Native.AllowSetForegroundWindow(-1);
                    (wantQuit ? quit : show).Set();
                    return 0;
                }
                if (wantQuit) return 0;
                try { return new App(new Storage(dir), show, quit, Array.IndexOf(args, "--autostart") >= 0).Run(); }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }

    class App : Application
    {
        readonly Storage storage;
        readonly EventWaitHandle show, quit;
        readonly bool autostarted;
        MainWindow win;
        WF.NotifyIcon tray;

        public App(Storage s, EventWaitHandle show, EventWaitHandle quit, bool autostarted)
        {
            storage = s; this.show = show; this.quit = quit; this.autostarted = autostarted;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        public static Stream Res(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += (s, a) =>
            {
                try
                {
                    var log = new FileInfo(Path.Combine(storage.Dir, "error.log"));
                    if (log.Exists && log.Length > 256 * 1024) log.Delete();   // 오류가 되풀이돼도 끝없이 커지지 않게
                    File.AppendAllText(log.FullName, DateTime.Now + "\r\n" + a.Exception + "\r\n\r\n");
                }
                catch (Exception) { }
                if (win != null) { a.Handled = true; win.Toast("문제가 생겼어요: " + a.Exception.Message); }
            };
            AppData data;
            try
            {
                data = storage.LoadData();
                if (storage.Notice != null) storage.SaveData(data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("할 일을 불러오지 못했어요. 잠시 뒤 다시 실행해 주세요.\n\n" + ex.Message, "할 일 메모");
                Shutdown(1);
                return;
            }
            win = new MainWindow(storage, data, storage.LoadSettings());
            using (var x = Res("Styles.xaml")) win.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(x));
            win.Build();
            MainWindow = win;
            win.ShowActivated = !autostarted;
#if TESTHOOKS
            if (Environment.GetEnvironmentVariable("TODOMEMO_BG") == "1")
            {
                win.ShowActivated = false; win.ShowInTaskbar = false;
                win.StartHooks();
                win.SourceInitialized += (s, a) => win.ToBack();
                win.Loaded += (s, a) => win.ToBack();
            }
#endif
            win.Show();
            MakeTray();
            ThreadPool.RegisterWaitForSingleObject(show, (a, b) => Dispatcher.BeginInvoke(new Action(win.Reveal)), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (a, b) => Dispatcher.BeginInvoke(new Action(Quit)), null, -1, true);
        }

        void MakeTray()
        {
            var toggle = new WF.MenuItem("열기", (s, e) => { if (win.IsShown) { win.SaveEverything(); win.Hide(); } else win.Reveal(); });
            var top = new WF.MenuItem("항상 위에 표시", (s, e) => win.SetTopmost(!win.Topmost));
            var auto = new WF.MenuItem("윈도우 시작 시 자동 실행", (s, e) => AutoStart.Set(!AutoStart.Get()));
            var exit = new WF.MenuItem("종료", (s, e) => Quit());
            var menu = new WF.ContextMenu(new[] { toggle, new WF.MenuItem("-"), top, auto, new WF.MenuItem("-"), exit });
            menu.Popup += (s, e) => { toggle.Text = win.IsShown ? "숨기기" : "열기"; top.Checked = win.Topmost; auto.Checked = AutoStart.Get(); };
#if TESTHOOKS
            win.TrayHook = text =>
            {
                toggle.Text = win.IsShown ? "숨기기" : "열기"; top.Checked = win.Topmost; auto.Checked = AutoStart.Get();
                foreach (WF.MenuItem m in menu.MenuItems) if (m.Text == text) { m.PerformClick(); return "ok"; }
                return "top " + top.Checked + " auto " + auto.Checked + " first " + toggle.Text;
            };
#endif
            using (var ico = Res("app.ico"))
                tray = new WF.NotifyIcon { Icon = new System.Drawing.Icon(ico, WF.SystemInformation.SmallIconSize), Text = "할 일 메모", ContextMenu = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) win.Reveal(); };
        }

        void Quit()
        {
            win.Exiting = true;
            win.Close();
            Shutdown();
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            if (win != null) { win.Exiting = true; win.SaveEverything(); }
            base.OnSessionEnding(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            base.OnExit(e);
        }
    }

    static class AutoStart
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Name = "TodoMemo";

        public static bool Get()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Run))
                if (k == null || k.GetValue(Name) == null) return false;
            // 작업 관리자나 윈도우 설정에서 꺼 둔 경우
            using (var k = Registry.CurrentUser.OpenSubKey(Approved))
            {
                var v = k == null ? null : k.GetValue(Name) as byte[];
                return v == null || v.Length == 0 || (v[0] & 1) == 0;
            }
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Run))
                if (on) k.SetValue(Name, "\"" + Assembly.GetExecutingAssembly().Location + "\" --autostart");
                else k.DeleteValue(Name, false);
            using (var k = Registry.CurrentUser.OpenSubKey(Approved, true))
                if (k != null) k.DeleteValue(Name, false);
        }
    }
}
