using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TodoMemo
{
    enum Tab { Day, Someday, Done }

    partial class MainWindow : Window
    {
        readonly Storage storage;
        readonly Repo repo;
        readonly Settings settings;

        Grid root, overlay;
        InkText title, subtitle, placeholder;
        Button prev, next;
        readonly Button[] tabButtons = new Button[3];
        readonly InkText[] tabTexts = new InkText[3];
        readonly Border[] tabLines = new Border[3];
        ScrollViewer scroll;
        StackPanel list;
        TextBox input;
        FrameworkElement inputArea;
        Button gear;
        Border toast;

        Tab tab = Tab.Day;
        DateTime day = Clock.Today, today = Clock.Today;
        string DayKey { get { return Dates.Key(day); } }

        public MainWindow(Storage storage, AppData data, Settings settings)
        {
            this.storage = storage;
            this.settings = settings;
            repo = new Repo(data, SaveData);
            Title = "할 일 메모";
            Width = settings.W; Height = settings.H;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Transparent;
            UseLayoutRounding = true;
            FontFamily = InkText.UiFont;
            FontSize = 14;
            Topmost = settings.Topmost;
            using (var s = App.Res("app.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            ApplyTheme();
            Theme.PlateToggled += () => RedrawText(this);
            settingsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            settingsTimer.Tick += (s, e) => FlushSettings();
            settle.Tick += (s, e) => Settle();
            LocationChanged += (s, e) => SettingsSoon();
            SizeChanged += (s, e) => { SettingsSoon(); foreach (var r in rows) Stack(r); };
        }

        void ApplyTheme() { Theme.Apply(settings.Color, settings.Transparency); Theme.Sync(Resources); }

        // ---- 저장 ----

        DispatcherTimer retry;
        void SaveData(AppData d)
        {
            try { storage.SaveData(d); if (retry != null) { retry.Stop(); retry = null; } }
            catch (Exception ex)
            {
                Toast("저장하지 못했어요. 잠시 뒤 다시 시도할게요. (" + ex.Message + ")");
                if (retry != null) { retry.Interval = TimeSpan.FromSeconds(Math.Min(60, retry.Interval.TotalSeconds * 2)); return; }   // 계속 안 되면 점점 뜸하게
                retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                retry.Tick += (s, e) => SaveData(repo.D);
                retry.Start();
            }
        }

        void Backup() { try { storage.BackupDaily(); } catch (Exception ex) { Toast("백업하지 못했어요: " + ex.Message); } }

        // ---- 화면 뼈대 ----

        static void RedrawText(DependencyObject o)
        {
            if (o is InkText) ((InkText)o).InvalidateVisual();
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++) RedrawText(VisualTreeHelper.GetChild(o, i));
        }

        T Id<T>(T e, string id, string name = null) where T : DependencyObject
        {
            AutomationProperties.SetAutomationId(e, id);
            if (name != null) AutomationProperties.SetName(e, name);
            return e;
        }

        Style S(string key) { return (Style)FindResource(key); }

        Button IconButton(string glyph, string id, string name, Action click, double size = 14, double box = 32)
        {
            var b = new Button
            {
                Style = S("Flat"), Width = box, Height = box, Padding = new Thickness(0), ToolTip = name,
                Content = new InkText { Text = glyph, Family = InkText.IconFont, Size = size, Align = TextAlignment.Center }
            };
            b.Click += (s, e) => click();
            return Id(b, id, name);
        }

        public void Build()
        {
            root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) });
            Content = root;

            var paper = new Border { Background = Theme.Paper };
            Grid.SetRow(paper, 1); Grid.SetRowSpan(paper, 2);
            root.Children.Add(paper);
            root.Children.Add(BuildHeader());

            list = new StackPanel { Margin = new Thickness(7, 7, 0, 7) };
            scroll = Id(new ScrollViewer { Style = S("Overlay"), Content = list, Margin = new Thickness(0, 0, 7, 0) }, "List");
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var bar = BuildInputBar();
            Grid.SetRow(bar, 2);
            root.Children.Add(bar);

            overlay = new Grid { Visibility = Visibility.Collapsed };
            Grid.SetRowSpan(overlay, 3);
            root.Children.Add(overlay);

            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            clock.Tick += (s, e) => { CheckMidnight(); RestCaret(); };
            clock.Start();
            Activated += (s, e) => CheckMidnight();
            Loaded += (s, e) => { if (ShowActivated) input.Focus(); if (storage.Notice != null) Toast(storage.Notice); };
            PreviewKeyDown += OnKeys;
            // 터치패드 탭처럼 누르자마자 떼면 입력칸이 마우스를 계속 잡고 있어 다음 클릭이 먹히지 않는 일을 막는다.
            PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Released && Mouse.Captured is TextBox) Mouse.Capture(null); };
            Backup();
            Refresh();
        }

        FrameworkElement BuildHeader()
        {
            var head = new Grid { Background = Theme.Header };
            head.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
            head.RowDefinitions.Add(new RowDefinition());

            title = Id(new InkText { Size = 18, Weight = FontWeights.Bold, Align = TextAlignment.Center }, "Title");
            subtitle = Id(new InkText { Size = 12, Fill = Theme.Muted, Align = TextAlignment.Center, Margin = new Thickness(0, -3, 0, 0) }, "Subtitle");
            var center = new StackPanel { Margin = new Thickness(44, 9, 44, 0), HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent };
            center.Children.Add(title);
            center.Children.Add(subtitle);
            head.Children.Add(center);

            prev = IconButton("\uE76B", "Prev", "이전 날", () => GoTo(day.AddDays(-1)));
            next = IconButton("\uE76C", "Next", "다음 날", () => GoTo(day.AddDays(1)));
            prev.HorizontalAlignment = HorizontalAlignment.Left; prev.Margin = new Thickness(28, 4, 0, 0);
            next.HorizontalAlignment = HorizontalAlignment.Right; next.Margin = new Thickness(0, 4, 28, 0);
            head.Children.Add(prev);
            head.Children.Add(next);

            // 스티커 메모처럼 오른쪽 위 구석에. 크기 조절 가장자리와 겹치지 않게 조금 띄운다.
            var close = IconButton("\uE711", "Close", "닫기", Close, 11, 24);
            close.ToolTip = "닫기 (시계 옆에 숨어 있어요)";
            close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top;
            close.Margin = new Thickness(0, 6, 6, 0);
            close.Focusable = false;
            head.Children.Add(close);
            // 창이 좁으면 화살표를 좁혀 날짜와 닫기 버튼 사이에 들어가게 한다.
            head.SizeChanged += (s, e) => prev.Width = next.Width = head.ActualWidth < 270 ? 24 : 30;

            var line = new Border { Height = 1, Background = Theme.Line, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(line, 1);
            head.Children.Add(line);
            var tabs = new Grid { Margin = new Thickness(14, 0, 14, 0) };
            Grid.SetRow(tabs, 1);
            var names = new[] { "날짜별", "언젠가", "완료" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                tabs.ColumnDefinitions.Add(new ColumnDefinition());
                tabTexts[i] = new InkText { Text = names[i], Size = 13.5, Align = TextAlignment.Center };
                tabButtons[i] = Id(new Button { Style = S("Flat"), Content = tabTexts[i], Margin = new Thickness(0, 2, 0, 3) }, "Tab" + i, names[i]);
                tabButtons[i].Click += (s, e) => SwitchTab((Tab)n);
                tabLines[i] = new Border { Height = 2.5, CornerRadius = new CornerRadius(1), Background = Theme.Accent, VerticalAlignment = VerticalAlignment.Bottom };
                Grid.SetColumn(tabButtons[i], i); Grid.SetColumn(tabLines[i], i);
                tabs.Children.Add(tabButtons[i]); tabs.Children.Add(tabLines[i]);
            }
            head.Children.Add(tabs);

            center.Cursor = Cursors.Hand;
            head.MouseLeftButtonDown += (s, e) => { HeaderDown(e, tab == Tab.Day && center.IsMouseOver ? OnDateClick : (Action)null); };
            head.MouseMove += HeaderMove;
            head.MouseLeftButtonUp += HeaderUp;
            return head;
        }

        // ---- 날짜 영역: 끌면 창 이동, 제자리에서 놓으면 클릭 ----

        Point? grab;
        Action grabClick;
        void HeaderDown(MouseButtonEventArgs e, Action click)
        {
            grab = e.GetPosition(this);
            grabClick = click;
            ((UIElement)e.Source).CaptureMouse();
            e.Handled = true;
        }
        void HeaderMove(object s, MouseEventArgs e)
        {
            if (grab == null || e.LeftButton != MouseButtonState.Pressed) return;
            var d = e.GetPosition(this) - grab.Value;
            if (Math.Abs(d.X) < 4 && Math.Abs(d.Y) < 4) return;
            grab = null;
            Mouse.Capture(null);
            // 끌기로 판단하기까지 움직인 만큼 먼저 따라가서, 잡은 지점이 커서 밑에 그대로 있게 한다.
            Native.RECT r;
            Native.GetWindowRect(hwnd, out r);
            Native.SetWindowPos(hwnd, IntPtr.Zero, r.L + (int)Math.Round(d.X * Scale), r.T + (int)Math.Round(d.Y * Scale), 0, 0, 0x15);
            DragMove();
        }
        void HeaderUp(object s, MouseButtonEventArgs e)
        {
            if (grab == null) return;
            grab = null;
            Mouse.Capture(null);
            if (grabClick != null) grabClick();
        }

        // ---- 아래 입력줄 ----

        FrameworkElement BuildInputBar()
        {
            var g = new Grid { Margin = new Thickness(16, 0, 14, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var line = new Border { Height = 1, Background = Theme.Line, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 2, 0) };
            Grid.SetColumnSpan(line, 2);
            g.Children.Add(line);

            var area = new Border { CornerRadius = new CornerRadius(6), Margin = new Thickness(-6, 6, 4, 6) };
            var inner = new Grid();
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(31) });
            inner.ColumnDefinitions.Add(new ColumnDefinition());
            var plus = IconButton("\uE710", "Plus", "할 일 추가", () => { if (input.Text.Trim() != "") Submit(); input.Focus(); }, 14, 30);
            inner.Children.Add(plus);
            placeholder = new InkText { Text = "할 일 추가", Size = 14, Fill = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(6, 0, 0, 0) };
            Grid.SetColumn(placeholder, 1);
            input = Id(new TextBox
            {
                FontSize = 14, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Theme.Text, CaretBrush = Theme.Text,
                Padding = new Thickness(4, 0, 4, 0), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 500
            }, "Input", "할 일 추가");
            Grid.SetColumn(input, 1);
            inner.Children.Add(placeholder);
            inner.Children.Add(input);
            area.Child = inner;
            g.Children.Add(area);
            inputArea = area;

            Action look = () =>
            {
                placeholder.Visibility = input.Text == "" && !composing ? Visibility.Visible : Visibility.Hidden;
                // 입력하는 글자는 투명도와 상관없이 또렷해야 하므로 바탕을 불투명하게 깐다.
                area.Background = input.Text != "" || composing ? Theme.PaperSolid : Brushes.Transparent;
            };
            input.TextChanged += (s, e) => look();
            TextCompositionManager.AddPreviewTextInputStartHandler(input, (s, e) => { composing = true; look(); });
            TextCompositionManager.AddPreviewTextInputUpdateHandler(input, (s, e) => { composing = true; look(); });
            TextCompositionManager.AddPreviewTextInputHandler(input, (s, e) => { composing = false; Dispatcher.BeginInvoke(look, DispatcherPriority.Background); });
            input.PreviewKeyDown += InputKeyDown;
            input.PreviewKeyUp += InputKeyUp;

            gear = IconButton("\uE713", "Gear", "설정", OnGear, 18, 34);
            gear.Margin = new Thickness(0, 1, 0, 0);
            Grid.SetColumn(gear, 1);
            g.Children.Add(gear);
            return g;
        }

        // 한글을 조합하는 중에 누른 Enter 는 조합을 끝내는 신호로 먼저 오고, 입력기에 따라 진짜 Enter 가 한 번 더 온다.
        // 한 번 누르는 동안 딱 한 번만 추가되도록, 진짜 Enter 가 오지 않은 경우에만 키를 뗄 때 추가한다.
        bool composing, imeEnter, enterUsed;
        void InputKeyDown(object s, KeyEventArgs e)
        {
            if (e.Key == Key.ImeProcessed && e.ImeProcessedKey == Key.Enter) { imeEnter = true; return; }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (e.IsRepeat || enterUsed) return;
            enterUsed = true;
            Submit();
        }
        void InputKeyUp(object s, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && !(e.Key == Key.ImeProcessed && e.ImeProcessedKey == Key.Enter)) return;
            bool pending = imeEnter && !enterUsed;
            imeEnter = enterUsed = false;
            if (pending) Submit();
        }

        void Submit()
        {
            var text = input.Text.Trim();
            if (text == "") return;
            input.Clear();
            composing = false;
            AddTodo(text);
        }

        // ---- 이동 ----

        void GoTo(DateTime d)
        {
            SavePending();
            day = d.Date;
            scroll.ScrollToTop();
            Refresh();
        }

        /// 다른 프로그램이 위젯을 뒤에서 켜면 창은 자기가 앞에 있는 줄 알고 입력칸의 커서를 계속 깜빡이며 CPU 를 쓴다.
        void RestCaret() { if (Keyboard.FocusedElement is TextBox && Native.GetForegroundWindow() != hwnd) Keyboard.ClearFocus(); }

        void CheckMidnight()
        {
            var now = Clock.Today;
            if (now == today) return;
            bool follow = day == today;
            today = now;
            Backup();
            if (follow) day = now;
            Refresh();
        }

        /// 화면 전체를 다시 그린다. 저장을 기다리는 체크는 그대로 둔다.
        void Draw()
        {
            stale = false;
            RefreshHeader();
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)tab == i;
                tabTexts[i].Weight = on ? FontWeights.Bold : FontWeights.Normal;
                tabTexts[i].Fill = on ? Theme.Text : Theme.Muted;
                tabLines[i].Visibility = on ? Visibility.Visible : Visibility.Hidden;
            }
            inputArea.Visibility = tab == Tab.Done ? Visibility.Hidden : Visibility.Visible;
            prev.Visibility = next.Visibility = tab == Tab.Day ? Visibility.Visible : Visibility.Hidden;
            list.Children.Clear();
            FillList();
        }

    }
}
