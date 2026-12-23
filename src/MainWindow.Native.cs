using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TodoMemo
{
    /// 창 자체의 동작: 테두리 없는 모양, 크기 조절, 위치 기억, 숨기기.
    partial class MainWindow
    {
        const double Edge = 7, Corner = 14, MinSide = 240;
        IntPtr hwnd;
        public bool Exiting;
        DispatcherTimer settingsTimer;

        double Scale { get { return Native.GetDpiForWindow(hwnd) / 96.0; } }
        public bool IsShown { get { return IsVisible && WindowState != WindowState.Minimized; } }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            hwnd = new WindowInteropHelper(this).Handle;
            var src = HwndSource.FromHwnd(hwnd);
            src.AddHook(Hook);
            // 레이어드 창 대신 DWM 합성으로 투명하게 만든다. 완전히 투명한 곳도 마우스에 그대로 잡히고 크기 조절이 부드럽다.
            src.CompositionTarget.BackgroundColor = Colors.Transparent;
            var rgn = Native.CreateRectRgn(0, 0, -1, -1);
            var bb = new Native.BLURBEHIND { Flags = 3, Enable = 1, Region = rgn };
            Native.DwmEnableBlurBehindWindow(hwnd, ref bb);
            Native.DeleteObject(rgn);
            int round = 2; Native.DwmSetWindowAttribute(hwnd, 33, ref round, 4);
            Native.SetStyle(hwnd, Native.GetStyle(hwnd) & ~0x10000L);   // 최대화 없음
            Place(settings.HasBounds);
        }

        // ---- 위치와 크기 ----

        void Place(bool remembered)
        {
            double w = Math.Max(MinSide, settings.W), h = Math.Max(MinSide, settings.H);
            Native.RECT want;
            if (remembered) want = new Native.RECT { L = settings.X, T = settings.Y, R = settings.X + (int)w, B = settings.Y + 40 };
            else
            {
                var p = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                want = new Native.RECT { L = p.Right - 1, T = p.Top, R = p.Right, B = p.Top + 40 };
            }
            var mon = Native.MonitorFromRect(ref want, 2);
            var mi = new Native.MONITORINFO { Size = 40 };
            Native.GetMonitorInfo(mon, ref mi);
            uint dx, dy;
            double s = Native.GetDpiForMonitor(mon, 0, out dx, out dy) == 0 ? dx / 96.0 : 1;
            int pw = (int)Math.Round(w * s), ph = (int)Math.Round(h * s);
            int x = remembered ? settings.X : mi.Work.R - pw - (int)(40 * s), y = remembered ? settings.Y : mi.Work.T + (int)(40 * s);

            // 잡고 옮길 수 있을 만큼 위쪽이 보이지 않으면 화면 안으로 데려온다.
            int seenW = Math.Min(x + pw, mi.Work.R) - Math.Max(x, mi.Work.L), seenH = Math.Min(y + (int)(40 * s), mi.Work.B) - Math.Max(y, mi.Work.T);
            if (seenW < 90 * s || seenH < 24 * s)
            {
                pw = Math.Min(pw, mi.Work.W); ph = Math.Min(ph, mi.Work.H);
                x = Math.Max(mi.Work.L, Math.Min(x, mi.Work.R - pw));
                y = Math.Max(mi.Work.T, Math.Min(y, mi.Work.B - ph));
            }
            const uint NoZNoAct = 0x4 | 0x10;
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, NoZNoAct | 1);   // 먼저 옮겨 그 모니터의 배율을 받는다
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, pw, ph, NoZNoAct);
        }

        void RememberBounds()
        {
            if (hwnd == IntPtr.Zero || WindowState != WindowState.Normal) return;
            Native.RECT r;
            if (!Native.GetWindowRect(hwnd, out r)) return;
            double s = Scale, w = r.W / s, h = r.H / s;
            if (settings.HasBounds && settings.X == r.L && settings.Y == r.T && Math.Abs(settings.W - w) < 0.01 && Math.Abs(settings.H - h) < 0.01) return;
            settings.X = r.L; settings.Y = r.T; settings.W = w; settings.H = h; settings.HasBounds = true;
            settingsDirty = true;
        }

        bool settingsDirty;
        void SettingsSoon() { settingsDirty = true; settingsTimer.Stop(); settingsTimer.Start(); }

        /// 종료 직전에 부른다.
        public void SaveEverything() { SavePending(); FlushSettings(); }

        public void FlushSettings()
        {
            settingsTimer.Stop();
            RememberBounds();
            if (!settingsDirty) return;
            try { storage.SaveSettings(settings); settingsDirty = false; }
            catch (Exception ex) { Toast("설정을 저장하지 못했어요: " + ex.Message); }
        }

        // ---- 보이기와 숨기기 ----

        public void Reveal()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            FlushSettings();
            Place(true);
            Activate();
            Native.SetForegroundWindow(hwnd);
        }

        public void SetTopmost(bool on) { Topmost = on; settings.Topmost = on; SettingsSoon(); }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            SavePending();
            FlushSettings();
            if (!Exiting) { e.Cancel = true; Hide(); }
            base.OnClosing(e);
        }

        // ---- 창 메시지 ----

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            switch (msg)
            {
                case 0x83:   // WM_NCCALCSIZE: 창 전체를 내용 영역으로 쓴다
                    if (w == IntPtr.Zero) break;
                    handled = true;
                    return IntPtr.Zero;
                case 0x84:   // WM_NCHITTEST
                    handled = true;
                    return new IntPtr(HitTest(l));
                case 0x86:   // WM_NCACTIVATE: 기본 테두리를 그리지 않게
                    handled = true;
                    return Native.DefWindowProc(h, msg, w, new IntPtr(-1));
                case 0x14:   // WM_ERASEBKGND: 지우지 않아야 깜빡이지 않는다
                    handled = true;
                    return new IntPtr(1);
                case 0xA3:   // WM_NCLBUTTONDBLCLK: 가장자리 더블클릭으로 늘어나지 않게
                    handled = true;
                    break;
                case 0x112:  // WM_SYSCOMMAND
                    if ((w.ToInt64() & 0xFFF0) == 0xF030) handled = true;   // SC_MAXIMIZE
                    break;
                case 0x46:   // WM_WINDOWPOSCHANGING: 크기를 바꿀 때 예전 그림을 옮겨 붙이지 않게
                    unsafe
                    {
                        var p = (Native.WINDOWPOS*)l;
                        if ((p->Flags & 1) == 0) p->Flags |= 0x100;
                    }
                    break;
                case 0x24:   // WM_GETMINMAXINFO
                    unsafe
                    {
                        var m = (Native.MINMAXINFO*)l;
                        int min = (int)Math.Ceiling(MinSide * Scale);
                        m->MinTrack.X = min; m->MinTrack.Y = min;
                        m->MaxTrack.X = 32000; m->MaxTrack.Y = 32000;
                    }
                    handled = true;
                    break;
                case 0x232:  // WM_EXITSIZEMOVE
                    FlushSettings();
                    break;
                case 0x7E:   // WM_DISPLAYCHANGE: 모니터 구성이 바뀜. 윈도우가 정리할 시간을 준 뒤 확인한다
                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                    t.Tick += (s, e) => { t.Stop(); if (WindowState == WindowState.Normal) { RememberBounds(); Place(true); SettingsSoon(); } };
                    t.Start();
                    break;
            }
            return IntPtr.Zero;
        }

        int HitTest(IntPtr l)
        {
            int px = (short)(l.ToInt64() & 0xFFFF), py = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Native.RECT r;
            Native.GetWindowRect(hwnd, out r);
            double s = Scale;
            double x = (px - r.L) / s, y = (py - r.T) / s, w = r.W / s, h = r.H / s;
            bool left = x < Edge, right = x >= w - Edge, top = y < Edge, bottom = y >= h - Edge;
            if (left || right || top || bottom)
            {
                bool nl = x < Corner, nr = x >= w - Corner, nt = y < Corner, nb = y >= h - Corner;
                if (nt && nl) return 13; if (nt && nr) return 14; if (nb && nl) return 16; if (nb && nr) return 17;
                return left ? 10 : right ? 11 : top ? 12 : 15;
            }
            return 1;
        }
    }
}
