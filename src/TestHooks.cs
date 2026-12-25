#if TESTHOOKS
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TodoMemo
{
    /// 테스트 빌드에만 들어간다. 마우스와 키보드를 쓰지 않고 뒤에 깔린 창을 조작하는 통로.
    partial class MainWindow
    {
        FrameworkElement hookTarget;
        public Func<string, string> TrayHook;
        public void ToBack() { if (Topmost) return; Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, 0x13); }

        public void StartHooks()
        {
            var t = new Thread(() =>
            {
                using (var pipe = new NamedPipeServerStream("TodoMemo-test-" + System.Diagnostics.Process.GetCurrentProcess().Id))
                {
                    pipe.WaitForConnection();
                    var r = new StreamReader(pipe, new UTF8Encoding(false));
                    var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        string answer;
                        try { answer = (string)Dispatcher.Invoke(new Func<string>(() => HookRun(line))); }
                        catch (Exception ex) { answer = "ERR " + (ex.InnerException ?? ex).Message; }
                        Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle);
                        w.WriteLine(answer.Replace("\r", " ").Replace("\n", " "));
                    }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        /// 설명서용 캡처. 화면에 보이는 것과 같은 그림을 3배로 그린다.
        static void Snap(FrameworkElement el, string path, double radius, double k)
        {
            double w = el.ActualWidth, h = el.ActualHeight;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), radius, radius));
                dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, w, h) }, null, new Rect(0, 0, w, h));
            }
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Round(w * k), (int)Math.Round(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            bmp.Render(dv);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) png.Save(f);
            // 클릭 표시를 정확한 자리에 놓을 수 있게 보이는 요소의 이름과 위치를 함께 적는다.
            File.WriteAllLines(path + ".tsv", Tree(el).Where(f => f.Visibility == Visibility.Visible && f.ActualWidth > 0 && !(string.IsNullOrEmpty(AutomationProperties.GetAutomationId(f)) && string.IsNullOrEmpty(NameOf(f)))).Select(f =>
            {
                var a = f.TransformToAncestor(el).Transform(new Point());
                return FormattableString.Invariant($"{AutomationProperties.GetAutomationId(f)}\t{(NameOf(f) ?? "").Replace("\r", " ").Replace("\n", " ")}\t{a.X}\t{a.Y}\t{f.ActualWidth}\t{f.ActualHeight}");
            }));
        }

        static IEnumerable<FrameworkElement> Tree(DependencyObject o)
        {
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(o, i);
                var f = c as FrameworkElement;
                if (f != null && f.Visibility == Visibility.Collapsed) continue;
                if (f != null) yield return f;
                foreach (var x in Tree(c)) yield return x;
            }
        }
        static string NameOf(FrameworkElement f)
        {
            if (f is InkText) return ((InkText)f).Text;
            if (f is TextBlock) return ((TextBlock)f).Text;
            return AutomationProperties.GetName(f);
        }
        FrameworkElement HookFind(string q)
        {
            int n = 0, at = q.LastIndexOf('@');
            if (at > 0 && int.TryParse(q.Substring(at + 1), out n)) q = q.Substring(0, at);
            return Tree(root).Where(f => q[0] == '#' ? AutomationProperties.GetAutomationId(f) == q.Substring(1) : NameOf(f) == q).Skip(n).FirstOrDefault();
        }

        static object Peek(object o, string name)
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            for (var t = o as Type ?? o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, F); if (f != null) return f.GetValue(f.IsStatic ? null : o);
                var p = t.GetProperty(name, F); if (p != null) return p.GetValue(o, null);
            }
            return null;
        }

        /// 아직 돌고 있는 애니메이션들. 가만히 있을 때는 비어 있어야 한다.
        string Clocks()
        {
            var context = typeof(Visual).Assembly.GetType("System.Windows.Media.MediaContext").GetMethod("From", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(null, new object[] { Dispatcher });
            var group = Peek(Peek(context, "TimeManager"), "TimeManagerClock") ?? Peek(Peek(context, "TimeManager"), "_timeManagerClock");
            var found = new List<string>();
            foreach (var x in (System.Collections.IEnumerable)(Peek(group, "InternalRootChildren") ?? Peek(group, "_rootChildren") ?? new object[0]))
            {
                var c = (x is WeakReference ? ((WeakReference)x).Target : x) as System.Windows.Media.Animation.Clock;
                if (c == null || c.CurrentState != System.Windows.Media.Animation.ClockState.Active) continue;
                found.Add(c.Timeline.GetType().Name + " " + c.Timeline.RepeatBehavior + " " + c.Timeline.Duration);
            }
            var focus = Keyboard.FocusedElement as FrameworkElement;
            return found.Count + " active [" + string.Join("; ", found) + "] focus=" + (focus == null ? "none" : NameOf(focus) + "/" + focus.GetType().Name + "/" + focus.IsVisible) + " window active=" + IsActive + " foreground=" + (Native.GetForegroundWindow() == hwnd);
        }

        string HookRun(string line)
        {
            int sp = line.IndexOf(' ');
            string cmd = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1);
            if (cmd == "dump") return string.Join(" | ", Tree(root).Where(f => (f is InkText || f is TextBlock) && f.IsVisible).Select(NameOf).Where(s => !string.IsNullOrEmpty(s) && s[0] < 0xE000));
            if (cmd == "clocks") return Clocks();
            if (cmd == "mem")
            {
                for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
                using (var me = System.Diagnostics.Process.GetCurrentProcess()) return "managed " + GC.GetTotalMemory(true) / 1024 + "KB private " + me.PrivateMemorySize64 / 1024 / 1024 + "MB handles " + me.HandleCount + " threads " + me.Threads.Count;
            }
            if (cmd == "tray") return TrayHook(arg);
            if (cmd == "snap") { foreach (var b in Tree(root).OfType<TextBox>()) b.CaretBrush = Brushes.Transparent; UpdateLayout(); var q = arg.Split('>'); Snap(root, q[0].Trim(), 8, q.Length > 1 ? double.Parse(q[1]) : 3); return "ok"; }
            if (cmd == "hover") { DependencyObject h = HookFind(arg); while (!(h is Border && AutomationProperties.GetAutomationId(h) == "Row")) h = VisualTreeHelper.GetParent(h); ((UIElement)h).RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = MouseEnterEvent }); return "ok"; }
            if (cmd == "snapmenu")   // 우클릭 메뉴. 화면에 띄우지 않고 같은 모양으로 그린다: 할 일 > 파일 > 배율
            {
                var q = arg.Split('>');
                DependencyObject h = HookFind(q[0].Trim());
                while (!(h is Border && AutomationProperties.GetAutomationId(h) == "Row")) h = VisualTreeHelper.GetParent(h);
                var row = rows.First(x => x.El == h);
                var m = new ContextMenu { Style = (Style)FindResource(typeof(ContextMenu)) };
                m.Resources.MergedDictionaries.Add(Resources);
                FillMenu(m, row.E);
                m.Measure(new Size(1000, 1000)); m.Arrange(new Rect(m.DesiredSize)); m.UpdateLayout();
                Snap(m, q[1].Trim(), 0, double.Parse(q[2]));
                return "ok";
            }
            if (cmd == "dragshow")   // 끄는 중의 모습: 끄는 줄 번호 > 덮을 줄 번호 > 그 줄에서 내려온 거리 (같은 완료 상태끼리 센 번호)
            {
                var q = arg.Split('>').Select(int.Parse).ToArray();
                if (drag == null) StartDrag(rows[q[0]]);
                DragTo(SlotTop(rows[q[1]]) + q[2]);
                return "ok";
            }
            if (cmd == "dpi")   // 다른 화면 배율에서의 글자 배치
            {
                double k = double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
                VisualTreeHelper.SetRootDpi(this, new DpiScale(k, k));
                foreach (var f in Tree(root)) f.InvalidateMeasure();
                UpdateLayout();
                return "ok";
            }
            if (cmd == "broken") { var bad = Tree(root).OfType<InkText>().Where(t => t.IsVisible && t.Broken()).Select(t => t.Text).ToList(); return bad.Count == 0 ? "none" : string.Join(", ", bad); }
            if (cmd == "dragdrop") { EndDrag(true); return "ok"; }
            if (cmd == "nocaret") { foreach (var b in Tree(root).OfType<TextBox>()) b.CaretBrush = Brushes.Transparent; return "ok"; }
            if (cmd == "where") { var w = HookFind(arg); if (w == null) return "ERR not found: " + arg; var a = w.TranslatePoint(new Point(), root); return FormattableString.Invariant($"{a.X} {a.Y} {w.ActualWidth} {w.ActualHeight}"); }
            if (cmd == "find") return HookFind(arg) != null ? "yes" : "no";
            if (cmd == "type") { var b = (TextBox)hookTarget; b.Text = b.Text + arg.Replace("\\n", "\r\n"); return "ok"; }
            if (cmd == "clear") { ((TextBox)hookTarget).Clear(); return "ok"; }
            if (cmd == "text") return ((TextBox)HookFind(arg)).Text;
            if (cmd == "key")
            {
                var key = (Key)Enum.Parse(typeof(Key), arg);
                UIElement t = hookTarget != null && hookTarget.IsVisible ? (UIElement)hookTarget : this;
                foreach (var ev in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent, Keyboard.PreviewKeyUpEvent, Keyboard.KeyUpEvent })
                    t.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, key) { RoutedEvent = ev });
                return "ok";
            }
            var parts = arg.Split('>');
            var f0 = HookFind(parts[0].Trim());
            if (f0 == null) return "ERR not found: " + parts[0];
            if (cmd == "bounds") { var p = f0.PointToScreen(new Point()); var p2 = f0.PointToScreen(new Point(f0.ActualWidth, f0.ActualHeight)); return p.X + " " + p.Y + " " + p2.X + " " + p2.Y; }
            if (cmd == "slide") { ((Slider)f0).Value = double.Parse(parts[1]); return "ok"; }
            if (cmd == "menu")
            {
                DependencyObject d = f0;
                while (!(d is Border && AutomationProperties.GetAutomationId(d) == "Row")) d = VisualTreeHelper.GetParent(d);
                var row = rows.First(r => r.El == d);
                FillMenu(row.El.ContextMenu, row.E);
                var names = row.El.ContextMenu.Items.OfType<MenuItem>().ToList();
                if (parts.Length < 2) return string.Join(" | ", names.Select(m => m.Header));
                var item = names.FirstOrDefault(m => (string)m.Header == parts[1].Trim());
                if (item == null) return "ERR no menu item: " + parts[1];
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                return "ok";
            }
            if (cmd == "dbl")
                for (DependencyObject d = f0; d != null; d = VisualTreeHelper.GetParent(d))
                    if (d is ToggleButton) { var t = (ToggleButton)d; t.IsChecked = !t.IsChecked; t.IsChecked = !t.IsChecked; return "ok"; }
            if (cmd == "click" || cmd == "dbl")
            {
                if (cmd == "click")
                    for (DependencyObject d = f0; d != null; d = VisualTreeHelper.GetParent(d))
                    {
                        if (d is ToggleButton) { ((ToggleButton)d).IsChecked = !((ToggleButton)d).IsChecked; return "ok"; }
                        if (d is ButtonBase)
                        {
                            if (!((ButtonBase)d).IsEnabled) return "ERR disabled: " + arg;
                            ((ButtonBase)d).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                            return "ok";
                        }
                        if (d is TextBox) { hookTarget = (TextBox)d; return "ok"; }
                    }
                if (cmd == "click" && (f0 == title || f0 == subtitle)) { if (tab == Tab.Day) OnDateClick(); return "ok"; }
                var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent };
                typeof(MouseButtonEventArgs).GetField("_count", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(e, cmd == "dbl" ? 2 : 1);
                f0.RaiseEvent(e);
                return "ok";
            }
            return "ERR unknown " + cmd;
        }
    }
}
#endif
