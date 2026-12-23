using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace TodoMemo
{
    /// 세 탭의 목록과 할 일 한 줄.
    partial class MainWindow
    {
        class Row { public Entry E; public Border El; public StackPanel Side; }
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
            var row = new Row { E = e, El = el, Side = side };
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
            if (e.Due == null || e.Done || e.Seg != null) return null;
            bool soon = Dates.DaysLeft(e.Due) <= 1;
            var tip = "마감일 " + Dates.Long(Dates.Parse(e.Due));
            if (!soon) return Id(new InkText { Text = Dates.DDay(e.Due), Size = 12, Fill = Theme.Muted, Margin = new Thickness(8, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, ToolTip = tip }, "Due");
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

        Point? dragFrom;
        Row drag;
        int dropAt;
        DropLine dropLine;

        /// 놓일 자리를 보여주는 선.
        class DropLine : Adorner
        {
            public double Y;
            public DropLine(UIElement o) : base(o) { IsHitTestVisible = false; }
            protected override void OnRender(DrawingContext dc)
            {
                double w = ((FrameworkElement)AdornedElement).ActualWidth;
                dc.DrawRoundedRectangle(Theme.Accent, null, new Rect(6, Y - 1.5, Math.Max(0, w - 15), 3), 1.5, 1.5);
            }
        }

        void RowMove(Row row, MouseEventArgs a)
        {
            if (a.LeftButton != MouseButtonState.Pressed) { dragFrom = null; return; }
            var p = a.GetPosition(list);
            if (drag == null)
            {
                if (dragFrom == null || (p - dragFrom.Value).Length < 5) return;
                if (rows.Count(r => r.E.Done == row.E.Done) < 2) return;
                drag = row;
                row.El.Opacity = 0.45;
                row.El.Background = Brushes.Transparent;
                AdornerLayer.GetAdornerLayer(list).Add(dropLine = new DropLine(list));
                row.El.CaptureMouse();
            }
            var y = a.GetPosition(scroll).Y;
            if (y < 24) scroll.ScrollToVerticalOffset(scroll.VerticalOffset - 8);
            else if (y > scroll.ActualHeight - 24) scroll.ScrollToVerticalOffset(scroll.VerticalOffset + 8);

            var group = rows.Where(r => r.E.Done == drag.E.Done).ToList();
            dropAt = 0;
            double lineY = 0;
            for (int i = 0; i < group.Count; i++)
            {
                double top = group[i].El.TranslatePoint(new Point(), list).Y, h = group[i].El.ActualHeight;
                if (i == 0) lineY = top;
                if (p.Y > top + h / 2) { dropAt = i + 1; lineY = top + h; }
            }
            dropLine.Y = lineY;
            dropLine.InvalidateVisual();
        }

        void EndDrag(bool drop)
        {
            var row = drag;
            drag = null; dragFrom = null;
            AdornerLayer.GetAdornerLayer(list).Remove(dropLine);
            row.El.Opacity = 1;
            row.El.ReleaseMouseCapture();
            if (!drop) return;
            var group = rows.Where(r => r.E.Done == row.E.Done).ToList();
            int from = group.IndexOf(row);
            SavePending();
            if (dropAt == from || dropAt == from + 1) return;
            repo.Reorder(row.E.Date, row.E.Key, dropAt < group.Count ? group[dropAt].E.Key : null, dropAt > 0 ? group[dropAt - 1].E.Key : null);
            Refresh();
        }
    }
}
