using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TodoMemo
{
    /// 카드 한 장을 창 안에 맞춰 놓는다. 창이 작으면 위로 올라가고, 그래도 모자라면 카드 안이 스크롤된다.
    class CardPanel : Panel
    {
        public bool AtBottom;
        public double MaxCardWidth = 340;
        const double Gap = 8;

        protected override Size MeasureOverride(Size a)
        {
            var s = new Size(Math.Min(MaxCardWidth, Math.Max(0, a.Width - 2 * Gap - 6)), Math.Max(0, a.Height - 2 * Gap));
            foreach (UIElement c in InternalChildren) c.Measure(s);
            return new Size(0, 0);
        }
        protected override Size ArrangeOverride(Size f)
        {
            double w = Math.Min(MaxCardWidth, Math.Max(0, f.Width - 2 * Gap - 6));
            foreach (UIElement c in InternalChildren)
            {
                double h = Math.Min(c.DesiredSize.Height, Math.Max(0, f.Height - 2 * Gap));
                double y = AtBottom ? Math.Max(Gap, f.Height - 58 - h) : Math.Max(Gap, Math.Min(56, f.Height - Gap - h));
                c.Arrange(new Rect(Math.Round((f.Width - w) / 2), Math.Round(y), w, h));
            }
            return f;
        }
    }

    /// 창 안에 뜨는 카드들: 달력, 설정, 선택 창, 알림.
    partial class MainWindow
    {
        class Layer { public Grid Host; public Action Dismiss, Closed; }
        readonly List<Layer> layers = new List<Layer>();

        /// dismiss: 바깥을 누르거나 Esc 를 눌렀을 때 할 일. 비우면 그냥 닫는다.
        Layer OpenCard(UIElement content, bool atBottom, string id, Action dismiss = null, Action closed = null)
        {
            var layer = new Layer { Closed = closed };
            layer.Dismiss = dismiss ?? (() => CloseCard(layer));
            var scrim = new Border { Background = Brushes.Transparent };
            scrim.MouseLeftButtonDown += (s, e) => { if (e.GetPosition(root).Y < 96) HeaderDown(e, layer.Dismiss); else { e.Handled = true; layer.Dismiss(); } };
            scrim.MouseMove += HeaderMove;
            scrim.MouseLeftButtonUp += HeaderUp;
            scrim.MouseRightButtonUp += (s, e) => e.Handled = true;

            // 그림자는 별도 판에 줘야 카드 글자가 흐려지지 않는다.
            var box = new Grid();
            box.Children.Add(new Border { Background = Theme.Card, CornerRadius = new CornerRadius(10), Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.32 } });
            box.Children.Add(Id(new Border { Background = Theme.Card, CornerRadius = new CornerRadius(10), Child = content }, id));
            KeyboardNavigation.SetTabNavigation(box, KeyboardNavigationMode.Cycle);
            var panel = new CardPanel { AtBottom = atBottom };
            panel.Children.Add(box);
            layer.Host = new Grid();
            layer.Host.Children.Add(scrim);
            layer.Host.Children.Add(panel);
            layers.Add(layer);
            overlay.Children.Add(layer.Host);
            overlay.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() => { if (!box.IsKeyboardFocusWithin) box.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); }), DispatcherPriority.Input);
            return layer;
        }

        void CloseCard(Layer l)
        {
            if (!layers.Remove(l)) return;
            overlay.Children.Remove(l.Host);
            if (layers.Count == 0) { overlay.Visibility = Visibility.Collapsed; input.Focus(); }
            if (l.Closed != null) l.Closed();
        }

        static TextBlock Label(string s, double size = 13, bool bold = false) { return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22)), TextWrapping = TextWrapping.Wrap }; }

        Button TextButton(string text, string style, string id, Action click)
        {
            var b = Id(new Button { Style = S(style), Content = text, FontSize = 13 }, id, text);
            b.Click += (s, e) => click();
            return b;
        }

        // ---- 달력 ----

        static readonly Brush DayInk = new SolidColorBrush(Palette.C("#222222")), DayPale = new SolidColorBrush(Palette.C("#9A9A9A")),
            Red = new SolidColorBrush(Palette.C("#C42B1C")), RedPale = new SolidColorBrush(Palette.C("#DB9A94")),
            Blue = new SolidColorBrush(Palette.C("#2563B0")), BluePale = new SolidColorBrush(Palette.C("#94AFD2"));

        /// 한국 달력처럼 일요일과 공휴일은 빨간색, 토요일은 파란색. 다른 달의 날짜는 옅게.
        static Brush DayBrush(DayOfWeek w, bool holiday, bool pale)
        {
            if (holiday || w == DayOfWeek.Sunday) return pale ? RedPale : Red;
            if (w == DayOfWeek.Saturday) return pale ? BluePale : Blue;
            return pale ? DayPale : DayInk;
        }

        void OnDateClick() { OpenCalendar(day, null, GoTo, "오늘로 이동", () => GoTo(Clock.Today)); }

        /// 날짜를 고르는 달력. 날짜 이동, 날짜 정하기, 반복 시작일과 종료일에 함께 쓴다.
        void OpenCalendar(DateTime? selected, string heading, Action<DateTime> pick, string extra, Action onExtra)
        {
            var month = new DateTime((selected ?? Clock.Today).Year, (selected ?? Clock.Today).Month, 1);
            Layer layer = null;
            var panel = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            if (heading != null) { var h = Label(heading, 13, true); h.HorizontalAlignment = HorizontalAlignment.Center; h.Margin = new Thickness(0, 0, 0, 2); panel.Children.Add(h); }

            var top = new Grid { Height = 36, Margin = new Thickness(0, 0, 0, 4) };
            var name = Id(Label("", 15, true), "CalTitle");
            name.HorizontalAlignment = HorizontalAlignment.Center; name.VerticalAlignment = VerticalAlignment.Center;
            top.Children.Add(name);
            var grid = new UniformGrid { Columns = 7 };
            Action draw = null;
            var back = IconButton("\uE76B", "CalPrev", "이전 달", () => { month = month.AddMonths(-1); draw(); }, 13);
            var fwd = IconButton("\uE76C", "CalNext", "다음 달", () => { month = month.AddMonths(1); draw(); }, 13);
            back.HorizontalAlignment = HorizontalAlignment.Left; fwd.HorizontalAlignment = HorizontalAlignment.Right;
            ((InkText)back.Content).OnPaper = ((InkText)fwd.Content).OnPaper = false;
            top.Children.Add(back); top.Children.Add(fwd);
            panel.Children.Add(top);

            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 4) };
            for (int i = 0; i < 7; i++) week.Children.Add(new TextBlock { Text = "일월화수목금토"[i].ToString(), FontSize = 12, Foreground = i % 6 == 0 ? DayBrush((DayOfWeek)i, false, false) : Brushes.DimGray, HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(week);
            panel.Children.Add(grid);
            var names = Id(new WrapPanel { Margin = new Thickness(6, 6, 0, 0) }, "CalHolidays");
            panel.Children.Add(names);

            draw = () =>
            {
                name.Text = month.ToString("yyyy년 M월");
                grid.Children.Clear();
                var first = month.AddDays(-(int)month.DayOfWeek);
                int weeks = (int)Math.Ceiling(((int)month.DayOfWeek + DateTime.DaysInMonth(month.Year, month.Month)) / 7.0);
                var open = repo.OpenDates(first, first.AddDays(weeks * 7 - 1));
                for (int i = 0; i < weeks * 7; i++)
                {
                    var d = first.AddDays(i);
                    bool sel = selected == d, now = d == Clock.Today, dot = open.Contains(Dates.Key(d));
                    var num = new TextBlock { Text = d.Day.ToString(), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    var holiday = Holidays.Name(d);
                    num.Foreground = sel ? Brushes.White : DayBrush(d.DayOfWeek, holiday != null, d.Month != month.Month);
                    if (sel || now) num.FontWeight = FontWeights.Bold;
                    var cell = new Grid();
                    if (now && !sel) cell.Children.Add(new Border { BorderBrush = Theme.Accent, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(8) });
                    cell.Children.Add(num);
                    if (dot) cell.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = sel ? Brushes.White : Theme.Accent, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
                    var b = Id(new Button { Style = S("Flat"), Content = cell, Height = 35, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = sel ? Theme.Accent : Brushes.Transparent }, "D" + Dates.Key(d) + (dot ? "-dot" : ""), Dates.Long(d) + (holiday != null ? ", " + holiday : "") + (dot ? ", 할 일 있음" : ""));
                    if (holiday != null) b.ToolTip = holiday;
                    num.Margin = new Thickness(0, 7, 0, 8);
                    b.Click += (s, e) => { CloseCard(layer); pick(d); };
                    grid.Children.Add(b);
                }
                names.Children.Clear();
                foreach (var h in Holidays.InMonth(month))
                {
                    var l = Label(h.Key.Day + "일 " + h.Value, 12);
                    l.Foreground = Red; l.Margin = new Thickness(0, 0, 12, 2);
                    names.Children.Add(l);
                }
            };
            draw();
            if (extra != null)
            {
                var b = TextButton(extra, "Primary", "CalExtra", () => { CloseCard(layer); onExtra(); });
                b.Margin = new Thickness(0, 10, 0, 0);
                panel.Children.Add(b);
            }
            layer = OpenCard(new ScrollViewer { Style = S("Overlay"), Content = panel }, false, "Calendar");
        }

        // ---- 설정 ----

        void OnGear()
        {
            Layer layer = null;
            var p = new StackPanel { Margin = new Thickness(16, 14, 16, 14) };
            p.Children.Add(Label("설정", 16, true));
            var l1 = Label("바탕색", 13, true); l1.Margin = new Thickness(0, 12, 0, 8); p.Children.Add(l1);

            var colors = new UniformGrid { Columns = 6 };
            var rings = new Dictionary<string, Ellipse>();
            Action mark = () => { foreach (var r in rings) r.Value.Visibility = r.Key == Theme.Current.Id ? Visibility.Visible : Visibility.Hidden; };
            foreach (var pal in Theme.All)
            {
                var c = pal;
                var g = new Grid { Width = 38, Height = 38 };
                g.Children.Add(new Ellipse { Width = 31, Height = 31, Fill = new SolidColorBrush(c.Swatch), Stroke = new SolidColorBrush(Color.FromRgb(0xA8, 0xA8, 0xA8)), StrokeThickness = 1 });
                g.Children.Add(rings[c.Id] = new Ellipse { Stroke = Theme.Accent, StrokeThickness = 2 });
                var st = new StackPanel();
                st.Children.Add(g);
                st.Children.Add(new TextBlock { Text = c.Name, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brushes.Black, Margin = new Thickness(0, 1, 0, 0) });
                var b = Id(new Button { Style = S("Flat"), Content = st, Padding = new Thickness(0, 2, 0, 2) }, "Color-" + c.Id, c.Name);
                b.Click += (s, e) => { settings.Color = c.Id; ApplyTheme(); mark(); SettingsSoon(); };
                colors.Children.Add(b);
            }
            colors.SizeChanged += (s, e) => colors.Columns = e.NewSize.Width < 232 ? 3 : 6;
            mark();
            p.Children.Add(colors);

            var head = new Grid { Margin = new Thickness(0, 12, 0, 2) };
            head.Children.Add(Label("투명도", 13, true));
            var pct = Id(Label(settings.Transparency + "%"), "Percent"); pct.HorizontalAlignment = HorizontalAlignment.Right; head.Children.Add(pct);
            p.Children.Add(head);
            var slider = Id(new Slider { Minimum = 0, Maximum = 80, Value = settings.Transparency, IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = 5 }, "Slider", "투명도");
            slider.ValueChanged += (s, e) =>
            {
                settings.Transparency = (int)Math.Round(slider.Value);
                pct.Text = settings.Transparency + "%";
                ApplyTheme();
                SettingsSoon();
            };
            p.Children.Add(slider);
            var ends = new Grid();
            ends.Children.Add(Label("불투명", 12));
            var r2 = Label("투명", 12); r2.HorizontalAlignment = HorizontalAlignment.Right; ends.Children.Add(r2);
            p.Children.Add(ends);

            gear.Background = new SolidColorBrush(Color.FromArgb(0x1C, 0, 0, 0));
            layer = OpenCard(new ScrollViewer { Style = S("Overlay"), Content = p }, true, "Settings", null, () => gear.Background = Brushes.Transparent);
        }

        // ---- 고르기 창 ----

        class Choice { public string Text, Id, Style = "Chip"; public Action Do; public bool Disabled; }

        void Ask(string question, string detail, params Choice[] choices)
        {
            Layer layer = null;
            var p = new StackPanel { Margin = new Thickness(16, 16, 16, 14) };
            p.Children.Add(Id(Label(question, 14, true), "Question"));
            if (detail != null) { var d = Label(detail, 12.5); d.Margin = new Thickness(0, 5, 0, 0); d.Foreground = Brushes.DimGray; p.Children.Add(d); }
            var row = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            foreach (var c in choices.Concat(new[] { new Choice { Text = "취소", Id = "Cancel", Style = "Flat", Do = () => { } } }))
            {
                var ch = c;
                var b = TextButton(c.Text, c.Style, "Choice" + c.Id, () => { CloseCard(layer); ch.Do(); });
                b.IsEnabled = !c.Disabled;
                b.Margin = new Thickness(0, 0, 0, 6);
                b.Padding = new Thickness(10, 7, 10, 7);
                row.Children.Add(b);
            }
            p.Children.Add(row);
            layer = OpenCard(new ScrollViewer { Style = S("Overlay"), Content = p }, false, "Ask");
        }

        // ---- 알림과 실행 취소 ----

        DispatcherTimer toastTimer;
        Action undo;

        public void Toast(string message) { Toast(message, null); }

        void Toast(string message, Action onUndo)
        {
            if (root == null) return;
            HideToast();
            undo = onUndo;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Id(new TextBlock { Text = message, Foreground = Brushes.White, FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }, "ToastText"));
            if (onUndo != null)
            {
                var b = TextButton("실행 취소", "Flat", "Undo", Undo);
                b.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD9, 0x66)); b.FontWeight = FontWeights.Bold; b.Padding = new Thickness(8, 4, 8, 4); b.Margin = new Thickness(6, 0, -4, 0);
                Grid.SetColumn(b, 1);
                g.Children.Add(b);
            }
            toast = Id(new Border { Child = g, Background = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(12, 0, 12, 56), VerticalAlignment = VerticalAlignment.Bottom, MaxWidth = 420 }, "Toast");
            Grid.SetRowSpan(toast, 3);
            root.Children.Add(toast);
            toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(onUndo != null ? 7 : 4) };
            toastTimer.Tick += (s, e) => HideToast();
            toastTimer.Start();
        }

        void HideToast()
        {
            if (toastTimer != null) toastTimer.Stop();
            if (toast != null) root.Children.Remove(toast);
            toast = null; undo = null;
        }

        void Undo()
        {
            var u = undo;
            HideToast();
            if (u == null) return;
            u();
            Refresh();
        }

        void OnKeys(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && layers.Count > 0) { e.Handled = true; layers[layers.Count - 1].Dismiss(); }
            else if (e.Key == Key.Escape && drag != null) { e.Handled = true; EndDrag(false); }
            else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && undo != null && layers.Count == 0 && input.Text == "") { e.Handled = true; Undo(); }
        }
    }
}
