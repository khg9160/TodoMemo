using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace TodoMemo
{
    /// 세 탭의 목록과 할 일 한 줄.
    partial class MainWindow
    {
        class Row { public Entry E; public Border El; public StackPanel Side, Tools; public TranslateTransform Move; public ScaleTransform Size; public Border Lift; public double Shift; }
        readonly List<Row> rows = new List<Row>();
        int doneDays = 30;

        void SwitchTab(Tab t)
        {
            SavePending();
            tab = t;
            doneDays = 30;
            scroll.ScrollToTop();
            Refresh();
        }

        void RefreshHeader()
        {
            if (tab == Tab.Day)
            {
                title.Text = Dates.Long(day);
                subtitle.Text = day == today ? "오늘" : day.Year != today.Year ? day.Year + "년" : "";
                var holiday = Holidays.Name(day);
                if (holiday != null) subtitle.Text += (subtitle.Text == "" ? "" : " · ") + holiday;
            }
            else if (tab == Tab.Someday) { title.Text = "언젠가 할 일"; subtitle.Text = repo.ForSomeday().Count + "개"; }
            else { title.Text = "완료한 일"; subtitle.Text = "최근 " + doneDays + "일"; }
        }

        void AddTodo(string text)
        {
            repo.Add(text, tab == Tab.Day ? DayKey : null, filterTag);   // 모아 보는 중이면 그 태그를 달아 바로 보이게
            Refresh();
            // 새 할 일이 보이도록. 완료된 줄 위에 들어가므로 마지막 미완료 줄로 맞춘다.
            var last = rows.LastOrDefault(r => !r.E.Done);
            if (last != null) { UpdateLayout(); last.El.BringIntoView(); }
        }

        void FillList()
        {
            rows.Clear();
            if (repo.TagOf(filterTag) == null) filterTag = null;
            if (filterTag != null) list.Children.Add(FilterBar());
            if (tab == Tab.Done) { FillDone(); return; }
            if (tab == Tab.Day && day <= today)
            {
                var late = repo.Overdue(day == today ? null : DayKey).Where(i => filterTag == null || i.TagId == filterTag).ToList();
                if (late.Count > 0) list.Children.Add(LateBar(late));
            }
            var items = (tab == Tab.Day ? repo.ForDate(DayKey) : repo.ForSomeday()).Where(Passes).ToList();
            foreach (var e in items) AddRow(e);
            if (items.Count == 0) Empty(filterTag != null ? "이 태그의 할 일이 없어요" : tab == Tab.Day ? "할 일이 없어요" : "언제 할지 안 정한 일을 여기에 모아 두세요");
        }

        bool Passes(Entry e) { return filterTag == null || e.TagId == filterTag; }

        void Empty(string text) { list.Children.Add(Id(new InkText { Text = text, Size = 13, Fill = Theme.Muted, Align = TextAlignment.Center, Margin = new Thickness(12, 18, 19, 0) }, "Empty")); }

        void FillDone()
        {
            var all = repo.AllDone().Where(Passes).ToList();
            var since = Dates.Key(today.AddDays(-doneDays));
            string group = null;
            int shown = 0;
            foreach (var e in all)
            {
                var d = e.DoneAt.Substring(0, 10);
                if (string.CompareOrdinal(d, since) <= 0) break;
                if (d != group)
                {
                    var when = Dates.Parse(d);
                    var name = when == today ? "오늘" : when == today.AddDays(-1) ? "어제" : (when.Year != today.Year ? when.Year + "년 " : "") + Dates.Long(when);
                    list.Children.Add(new InkText { Text = name, Size = 13, Weight = FontWeights.Bold, Margin = new Thickness(9, group == null ? 6 : 12, 9, 2) });
                    group = d;
                }
                AddRow(e);
                shown++;
            }
            if (all.Count == 0) Empty("아직 완료한 일이 없어요");
            else if (shown == 0) Empty("최근 " + doneDays + "일 동안 완료한 일이 없어요");
            if (shown < all.Count)
            {
                var next = Dates.Parse(all[shown].DoneAt.Substring(0, 10));
                var b = TextButton("더 보기", "Chip", "More", () =>
                {
                    do doneDays += 30; while (next <= today.AddDays(-doneDays));   // 빈 구간은 건너뛴다
                    Refresh();
                });
                b.HorizontalAlignment = HorizontalAlignment.Center;
                b.Margin = new Thickness(0, 12, 7, 8);
                list.Children.Add(b);
            }
        }

        FrameworkElement LateBar(List<TodoItem> late)
        {
            var w = new DockPanel();
            var b = TextButton("오늘로 가져오기", "Primary", "Bring", () =>
            {
                var back = repo.Move(late, Dates.Key(today));
                Refresh();
                Toast(late.Count + "개를 오늘로 가져왔어요", back);
            });
            b.Padding = new Thickness(10, 5, 10, 5); b.FontSize = 12.5;
            DockPanel.SetDock(b, Dock.Right);
            w.Children.Add(b);
            w.Children.Add(Id(new InkText { Text = (day == today ? "지난 할 일 " : "못 끝낸 일 ") + late.Count + "개", Size = 13, OnPaper = false, VerticalAlignment = VerticalAlignment.Center }, "Late"));
            return new Border { Child = w, Background = Theme.Soft, CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 6, 6, 6), Margin = new Thickness(5, 2, 9, 5) };
        }

        void AddRow(Entry e)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(MakeCheck(e));

            var body = new StackPanel();
            Grid.SetColumn(body, 1);
            body.Children.Add(Id(new InkText { Text = e.Title, Size = 15, Strike = e.Done, Fill = e.Done ? Theme.Muted : Theme.Text, Icon = e.Seg != null ? "\uE895" : null, Lead = e.Star ? "\uE735" : null, LeadFill = e.Done ? StarFaded : StarFill }, "RowTitle"));
            if (!string.IsNullOrWhiteSpace(e.Memo))
                body.Children.Add(Id(new InkText { Text = e.Memo.Trim(), Size = 12.5, Fill = Theme.Muted, MaxLines = 3, Margin = new Thickness(0, 1, 0, 0) }, "RowMemo"));
            g.Children.Add(body);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -1, 0, -1), Visibility = Visibility.Hidden };
            tools.Children.Add(RowTool("\uE70F", "EditBtn", "수정", 12.5, () => EditEntry(e)));
            tools.Children.Add(RowTool("\uE711", "Delete", "삭제", 11, () => DeleteEntry(e)));
            Grid.SetColumn(tools, 1);
            g.Children.Add(tools);

            // 마감일과 태그. 창이 좁으면 위아래로 쌓아 제목 자리를 남긴다.
            var side = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            var due = DueBadge(e);
            if (due != null) side.Children.Add(due);
            var badge = TagBadge(e);
            if (badge != null) side.Children.Add(badge);
            Grid.SetColumn(side, 2);
            g.Children.Add(side);

            var el = Id(new Border { Child = g, Padding = new Thickness(9, 9, 9, 9), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Focusable = true, FocusVisualStyle = S("Focus") }, "Row", e.Title);
            var row = new Row { E = e, El = el, Side = side, Tools = tools };
            Stack(row);
            var hover = new SolidColorBrush(Color.FromArgb(0x0C, 0, 0, 0));
            el.MouseEnter += (s, a) => { if (drag == null) { el.Background = hover; tools.Visibility = Visibility.Visible; } };
            el.MouseLeave += (s, a) => { el.Background = Brushes.Transparent; tools.Visibility = Visibility.Hidden; };
            el.MouseLeftButtonDown += (s, a) =>
            {
                a.Handled = true;
                el.Focus();
                dragFrom = tab == Tab.Done ? (Point?)null : a.GetPosition(list);
            };
            el.MouseMove += (s, a) => RowMove(row, a);
            el.MouseLeftButtonUp += (s, a) => { dragFrom = null; if (drag != null) EndDrag(true); };
            el.LostMouseCapture += (s, a) => { if (drag != null) EndDrag(false); };
            el.KeyDown += (s, a) =>
            {
                if (a.OriginalSource != el) return;
                if (a.Key == Key.Space) { ToggleDone(e); FocusRow(e.Key); }
                else if (a.Key == Key.Enter || a.Key == Key.F2) EditEntry(e);
                else if (a.Key == Key.Delete) DeleteEntry(e);
                else return;
                a.Handled = true;
            };
            el.ContextMenu = new ContextMenu();
            el.ContextMenuOpening += (s, a) => FillMenu(el.ContextMenu, e);
            rows.Add(row);
            list.Children.Add(el);
        }

        static readonly Brush StarFill = new SolidColorBrush(Palette.C("#C77700")), StarFaded = new SolidColorBrush(Palette.C("#80C77700"));

        void ToggleDone(Entry e) { SavePending(); repo.SetDone(e, !e.Done); Refresh(); }

        /// 줄에 마우스를 올리면 나오는 작은 버튼.
        Button RowTool(string glyph, string id, string name, double size, Action click)
        {
            var b = IconButton(glyph, id, name, click, size, 24);
            ((InkText)b.Content).OnPaper = false;
            b.Background = Theme.PaperSolid;
            b.Focusable = false;
            return b;
        }

        /// 마감까지 남은 날. 하루 전부터는 어떤 바탕색에서도 눈에 띄는 빨간 이름표가 된다.
        FrameworkElement DueBadge(Entry e)
        {
            if (e.Done) return null;
            Func<string, string, FrameworkElement> plain = (d, hint) => Id(new InkText { Text = Dates.DDay(d), Size = 12, Fill = Theme.Muted, Margin = new Thickness(8, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, ToolTip = hint }, "Due");
            // 반복이 끝나는 날은 서두를 마감이 아니므로 가까워져도 빨갛게 하지 않는다.
            if (e.Until != null) return Dates.DaysLeft(e.Until) < 0 ? null : plain(e.Until, Dates.Long(Dates.Parse(e.Until)) + "까지 반복");
            if (e.Due == null || e.Seg != null) return null;
            var tip = "마감일 " + Dates.Long(Dates.Parse(e.Due));
            if (Dates.DaysLeft(e.Due) > 1) return plain(e.Due, tip);
            return new Border
            {
                Background = Theme.Danger, CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(8, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, ToolTip = tip,
                Child = Id(new TextBlock { Text = Dates.DDay(e.Due), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }, "Due")
            };
        }

        void Stack(Row r) { r.Side.Orientation = ActualWidth < 300 ? Orientation.Vertical : Orientation.Horizontal; }

        void FocusRow(string key) { var r = rows.FirstOrDefault(x => x.E.Key == key); if (r != null) r.El.Focus(); }

        // ---- 우클릭 메뉴 ----

        void FillMenu(ContextMenu m, Entry e)
        {
            SavePending();   // 메뉴 글자가 방금 누른 체크와 맞도록. 화면은 메뉴가 닫힌 뒤 정리된다
            if (stale) settle.Start();
            m.Items.Clear();
            Action<string, Action> add = (text, act) => { var i = Id(new MenuItem { Header = text }, "Menu", text); i.Click += (s, a) => act(); m.Items.Add(i); };
            add(e.Done ? "완료 해제" : "완료", () => ToggleDone(e));
            add(e.Star ? "중요 표시 해제" : "중요 표시", () => { repo.SetStar(e, !e.Star); Refresh(); });
            add("수정", () => EditEntry(e));
            if (e.Item != null && !e.Done)
            {
                if (e.Date == null) add("오늘 할 일로 보내기", () => MoveTo(e, today));
                add(e.Date == null ? "날짜 정하기" : "날짜 바꾸기", () => OpenCalendar(e.Date == null ? (DateTime?)null : Dates.Parse(e.Date), "언제 할까요?", d => MoveTo(e, d), null, null));
                if (e.Date != null) add("언젠가로 보내기", () => MoveTo(e, null));
            }
            add("삭제", () => DeleteEntry(e));
        }

        void MoveTo(Entry e, DateTime? d)
        {
            SavePending();
            var key = d == null ? null : Dates.Key(d.Value);
            if (key == e.Date) return;
            var back = repo.Move(new List<TodoItem> { e.Item }, key);
            Refresh();
            Toast(d == null ? "언젠가로 보냈어요" : (d == today ? "오늘" : Dates.Short(d.Value)) + " 할 일로 옮겼어요", back);
        }

        // ---- 드래그로 순서 바꾸기 ----
        // 집으면 살짝 작아져 마우스를 따라오고, 다른 줄은 비켜 자리를 만든다. 놓으면 그 자리로 가면서 원래 크기로 커진다.

        const double LiftScale = 0.95;
        Point? dragFrom;
        Row drag;
        List<Row> dragGroup;   // 함께 순서를 바꿀 수 있는 줄 (완료 상태가 같은 것끼리)
        double dragGrab;       // 줄 위쪽 끝에서 마우스까지의 거리
        int dropAt;

        static double SlotTop(Row r) { return System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(r.El).Y; }
        static double Top(Row r) { return SlotTop(r) + (r.Move == null ? 0 : r.Move.Y); }

        /// 지금 값에서 목표 값까지 부드럽게. 윈도우에서 애니메이션 효과를 껐으면 바로 바꾼다.
        static void Ease(IAnimatable o, DependencyProperty p, double to, int ms, Action done = null)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                o.BeginAnimation(p, null);
                ((DependencyObject)o).SetValue(p, to);
                if (done != null) done();
                return;
            }
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            if (done != null) a.Completed += (s, e) => done();
            o.BeginAnimation(p, a);
        }

        static void Movable(Row r)
        {
            if (r.Move != null) return;
            r.Move = new TranslateTransform();
            r.Size = new ScaleTransform();
            r.El.RenderTransformOrigin = new Point(0.5, 0.5);
            r.El.RenderTransform = new TransformGroup { Children = { r.Size, r.Move } };
        }

        static void PlaceAt(Row r, double offset) { Movable(r); r.Move.BeginAnimation(TranslateTransform.YProperty, null); r.Move.Y = offset; }

        static void SlideTo(Row r, double offset)
        {
            if (r.Shift == offset) return;
            Movable(r);
            r.Shift = offset;
            Ease(r.Move, TranslateTransform.YProperty, offset, 170);
        }

        /// 떠 있는 줄의 종이와 그림자. 글자가 흐려지지 않게 글자 뒤에 따로 깐다.
        static void AddLift(Row r)
        {
            DropLift(r);
            r.Lift = new Border { Background = Theme.PaperSolid, CornerRadius = new CornerRadius(8), Margin = new Thickness(-9), IsHitTestVisible = false, Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Direction = 270, Opacity = 0.3 } };
            Grid.SetColumnSpan(r.Lift, 3);
            ((Grid)r.El.Child).Children.Insert(0, r.Lift);
            Panel.SetZIndex(r.El, 1);
        }
        static void DropLift(Row r)
        {
            if (r.Lift == null) return;
            ((Grid)r.El.Child).Children.Remove(r.Lift);
            r.Lift = null;
            Panel.SetZIndex(r.El, 0);
        }

        /// 제자리로 가면서 커지고 그림자가 사라진다.
        static void Land(Row r)
        {
            var lift = r.Lift;
            Ease(r.Move, TranslateTransform.YProperty, 0, 220);
            Ease(r.Size, ScaleTransform.ScaleXProperty, 1, 220);
            Ease(r.Size, ScaleTransform.ScaleYProperty, 1, 220);
            Ease(lift, OpacityProperty, 0, 260, () => { if (r.Lift == lift) DropLift(r); });   // 그사이 다시 집었으면 그대로 둔다
        }

        void StartDrag(Row row)
        {
            drag = row;
            dragGroup = rows.Where(r => r.E.Done == row.E.Done).ToList();
            dropAt = dragGroup.IndexOf(row);
            Movable(row);
            AddLift(row);
            row.El.Background = Brushes.Transparent;
            row.Tools.Visibility = Visibility.Hidden;
            Ease(row.Size, ScaleTransform.ScaleXProperty, LiftScale, 130);
            Ease(row.Size, ScaleTransform.ScaleYProperty, LiftScale, 130);
        }

        /// 집은 줄의 위쪽 끝을 top 에 두고, 이웃 줄을 절반 넘게 덮으면 그 줄이 비킨다.
        void DragTo(double top)
        {
            double h = drag.El.ActualHeight;
            var end = dragGroup[dragGroup.Count - 1];
            top = Math.Max(SlotTop(dragGroup[0]) - 6, Math.Min(SlotTop(end) + end.El.ActualHeight - h + 6, top));
            PlaceAt(drag, top - SlotTop(drag));

            int from = dragGroup.IndexOf(drag);
            Func<int, double> mid = i => SlotTop(dragGroup[i]) + dragGroup[i].El.ActualHeight / 2;
            dropAt = from;
            while (dropAt > 0 && top < mid(dropAt - 1)) dropAt--;
            if (dropAt == from) for (int i = from + 1; i < dragGroup.Count && top + h > mid(i); i++) dropAt = i + 1;
            for (int i = 0; i < dragGroup.Count; i++)
                if (i != from) SlideTo(dragGroup[i], i >= dropAt && i < from ? h : i > from && i < dropAt ? -h : 0);
        }

        void RowMove(Row row, MouseEventArgs a)
        {
            if (a.LeftButton != MouseButtonState.Pressed) { dragFrom = null; return; }
            var p = a.GetPosition(list);
            if (drag == null)
            {
                if (dragFrom == null || (p - dragFrom.Value).Length < 5) return;
                if (rows.Count(r => r.E.Done == row.E.Done) < 2) return;
                dragGrab = p.Y - Top(row);
                StartDrag(row);
                row.El.CaptureMouse();
            }
            var y = a.GetPosition(scroll).Y;
            if (y < 24) scroll.ScrollToVerticalOffset(scroll.VerticalOffset - 8);
            else if (y > scroll.ActualHeight - 24) scroll.ScrollToVerticalOffset(scroll.VerticalOffset + 8);
            DragTo(p.Y - dragGrab);
        }

        void EndDrag(bool drop)
        {
            var row = drag;
            var group = dragGroup;
            drag = null; dragFrom = null; dragGroup = null;
            row.El.ReleaseMouseCapture();
            int from = group.IndexOf(row);
            if (drop) SavePending();
            if (!drop || dropAt == from || dropAt == from + 1)
            {
                foreach (var r in group) if (r != row) SlideTo(r, 0);
                Land(row);
                return;
            }
            // 순서는 바로 저장하고, 새로 그린 줄들이 방금 보이던 자리에서 출발해 제자리로 간다.
            var seen = group.ToDictionary(r => BoxKey(r.E), Top);
            var key = BoxKey(row.E);
            double size = row.Size.ScaleX;
            repo.Reorder(row.E.Date, row.E.Key, dropAt < group.Count ? group[dropAt].E.Key : null, dropAt > 0 ? group[dropAt - 1].E.Key : null);
            Refresh();
            UpdateLayout();
            foreach (var r in rows)
            {
                double was;
                if (!seen.TryGetValue(BoxKey(r.E), out was)) continue;
                PlaceAt(r, was - SlotTop(r));
                if (BoxKey(r.E) != key) { Ease(r.Move, TranslateTransform.YProperty, 0, 170); continue; }
                r.Size.ScaleX = r.Size.ScaleY = size;
                AddLift(r);
                Land(r);
            }
        }
    }
}
