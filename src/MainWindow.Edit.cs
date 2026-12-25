using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TodoMemo
{
    /// 할 일 수정 창과 태그.
    partial class MainWindow
    {
        // ---- 태그 색 ----

        static readonly string[,] TagColors =
        {
            { "#FBE0CB", "#A63F00" }, { "#D2E3F8", "#1B57A0" }, { "#CBEAD5", "#1A6A3B" }, { "#E9DBF6", "#7338A3" },
            { "#FAD6D6", "#A8231C" }, { "#CBEBEC", "#0A6166" }, { "#F9E7A6", "#6F5200" }, { "#DFE2E6", "#474D55" },
        };
        static Brush TagBack(int c) { return new SolidColorBrush(Palette.C(TagColors[Mod(c), 0])); }
        static Brush TagText(int c) { return new SolidColorBrush(Palette.C(TagColors[Mod(c), 1])); }
        static int Mod(int c) { int n = TagColors.GetLength(0); return ((c % n) + n) % n; }

        string filterTag;

        FrameworkElement TagBadge(Entry e)
        {
            var t = repo.TagOf(e.TagId);
            if (t == null) return null;
            var b = Id(new Button
            {
                Style = S("Badge"), Content = new TextBlock { Text = t.Name, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = TagText(t.Color), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 84 },
                Background = TagBack(t.Color), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, Opacity = e.Done ? 0.75 : 1,
                ToolTip = filterTag == t.Id ? "모아 보기 해제" : "이 태그만 모아 보기"
            }, "Badge", t.Name);
            b.Click += (s, a) => { filterTag = filterTag == t.Id ? null : t.Id; scroll.ScrollToTop(); Refresh(); };
            return b;
        }

        FrameworkElement FilterBar()
        {
            var t = repo.TagOf(filterTag);
            var row = new DockPanel();
            var off = TextButton("해제", "Flat", "FilterOff", () => { filterTag = null; Refresh(); });
            off.Padding = new Thickness(8, 2, 8, 2);
            off.Foreground = Theme.Text;
            DockPanel.SetDock(off, Dock.Right);
            row.Children.Add(off);
            row.Children.Add(new InkText { Text = "'" + t.Name + "' 태그만 보는 중", Size = 13, OnPaper = false, VerticalAlignment = VerticalAlignment.Center });
            return new Border { Child = row, Background = Theme.Soft, CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 4, 5, 4), Margin = new Thickness(5, 2, 9, 5) };
        }

        // ---- 수정 창 ----

        void EditEntry(Entry e)
        {
            SavePending();
            if (stale) Draw();
            var old = repo.SpecOf(e);
            var spec = repo.SpecOf(e);
            if (spec.Start == null) spec.Start = old.Start = e.Date ?? Dates.Key(today);
            Layer layer = null;

            var p = new StackPanel { Margin = new Thickness(16, 14, 16, 4) };
            var name = Id(new TextBox { Text = e.Title, FontSize = 16, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxLength = 500, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(-9, -4, -9, 0), BorderBrush = Brushes.Transparent }, "EditTitle", "제목");
            name.CaretIndex = name.Text.Length;
            p.Children.Add(name);
            Func<string, TextBlock> caption = s => { var l = Label(s, 13, true); l.Margin = new Thickness(0, 9, 0, 6); return l; };

            p.Children.Add(caption("태그"));
            var tags = new WrapPanel();
            p.Children.Add(tags);
            Action drawTags = null;
            drawTags = () =>
            {
                tags.Children.Clear();
                if (repo.TagOf(spec.TagId) == null) spec.TagId = null;
                foreach (var t in repo.D.Tags)
                {
                    var tag = t;
                    var b = TextButton(t.Name, "Chip", "Tag-" + t.Name, () => { spec.TagId = spec.TagId == tag.Id ? null : tag.Id; drawTags(); });
                    b.Tag = spec.TagId == t.Id ? "on" : null;
                    tags.Children.Add(b);
                }
                var m = TextButton("태그 관리", "Flat", "TagManage", () => OpenTags(() => { if (repo.TagOf(old.TagId) == null) old.TagId = null; drawTags(); }));
                m.Foreground = Brushes.DimGray; m.Padding = new Thickness(8, 5, 8, 5); m.Margin = new Thickness(0, 0, 0, 6);
                tags.Children.Add(m);
            };
            drawTags();

            // 마감일은 할 일이 보이는 날짜와 별개다. 반복 할 일에는 없다.
            var dueArea = new StackPanel();
            var dueRow = new WrapPanel();
            dueArea.Children.Add(caption("마감일"));
            dueArea.Children.Add(dueRow);
            p.Children.Add(dueArea);
            Action drawDue = null;
            drawDue = () =>
            {
                dueRow.Children.Clear();
                Action<string> chose = d => { spec.Due = d; drawDue(); };
                var b = TextButton(spec.Due == null ? "없음" : Dates.Short(Dates.Parse(spec.Due)) + " (" + Dates.DDay(spec.Due) + ")", "Chip", "DueDate", () =>
                    OpenCalendar(spec.Due == null ? (DateTime?)null : Dates.Parse(spec.Due), "마감일", d => chose(Dates.Key(d)), "마감일 없음", () => chose(null)));
                dueRow.Children.Add(b);
            };
            drawDue();

            p.Children.Add(caption("반복"));
            var kinds = new WrapPanel();
            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 6), MaxWidth = 280, HorizontalAlignment = HorizontalAlignment.Left };
            var range = new WrapPanel();
            p.Children.Add(kinds); p.Children.Add(week); p.Children.Add(range);
            Action drawRepeat = null;
            drawRepeat = () =>
            {
                dueArea.Visibility = spec.Kind == null ? Visibility.Visible : Visibility.Collapsed;
                kinds.Children.Clear(); week.Children.Clear(); range.Children.Clear();
                foreach (var k in new[] { new[] { null, "안 함" }, new[] { "daily", "매일" }, new[] { "weekday", "평일" }, new[] { "weekly", "요일 선택" } })
                {
                    var kind = k[0];
                    var b = TextButton(k[1], "Chip", "Kind-" + (kind ?? "none"), () =>
                    {
                        spec.Kind = kind;
                        if (kind == "weekly" && spec.Days.Count == 0) spec.Days.Add((int)Dates.Parse(spec.Start).DayOfWeek);
                        drawRepeat();
                    });
                    if (kind == "weekday") b.ToolTip = "월요일부터 금요일까지, 공휴일은 빼고";
                    b.Tag = spec.Kind == kind ? "on" : null;
                    kinds.Children.Add(b);
                }
                week.Visibility = spec.Kind == "weekly" ? Visibility.Visible : Visibility.Collapsed;
                if (spec.Kind == "weekly")
                    for (int i = 0; i < 7; i++)
                    {
                        int d = i;
                        var b = TextButton("일월화수목금토"[i].ToString(), "Chip", "Day" + i, () => { if (!spec.Days.Remove(d)) spec.Days.Add(d); drawRepeat(); });
                        b.Padding = new Thickness(0, 4, 0, 4); b.Margin = new Thickness(0, 0, 3, 0);
                        b.Tag = spec.Days.Contains(d) ? "on" : null;
                        week.Children.Add(b);
                    }
                if (spec.Kind == null) return;
                Action<string> word = s => { var l = Label(s); l.VerticalAlignment = VerticalAlignment.Center; l.Margin = new Thickness(0, 0, 8, 6); range.Children.Add(l); };
                range.Children.Add(TextButton(Dates.Short(Dates.Parse(spec.Start)), "Chip", "Start", () =>
                    OpenCalendar(Dates.Parse(spec.Start), "시작하는 날", d => { spec.Start = Dates.Key(d); drawRepeat(); }, null, null)));
                word("부터");
                range.Children.Add(TextButton(spec.End == null ? "종료일 없음" : Dates.Short(Dates.Parse(spec.End)), "Chip", "End", () =>
                    OpenCalendar(spec.End == null ? (DateTime?)null : Dates.Parse(spec.End), "끝나는 날", d => { spec.End = Dates.Key(d); drawRepeat(); }, "종료일 없음", () => { spec.End = null; drawRepeat(); })));
                if (spec.End == null) return;
                word("까지");
                var count = TextButton("D-day 표시", "Chip", "CountDown", () => { spec.CountDown = !spec.CountDown; drawRepeat(); });
                count.ToolTip = "끝나는 날까지 남은 날을 목록에 보여줘요";
                count.Tag = spec.CountDown ? "on" : null;
                range.Children.Add(count);
            };
            drawRepeat();

            p.Children.Add(caption("메모"));
            var memo = Id(new TextBox { Text = e.Memo ?? "", FontSize = 13, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 58, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalContentAlignment = VerticalAlignment.Top }, "EditMemo", "메모");
            p.Children.Add(memo);
            var error = Id(Label("", 12.5), "EditError");
            error.Foreground = Theme.Danger; error.Margin = new Thickness(0, 6, 0, 0); error.Visibility = Visibility.Collapsed;

            Action collect = () =>
            {
                spec.Title = name.Text.Replace("\r", " ").Replace("\n", " ").Trim();
                spec.Memo = memo.Text.Trim() == "" ? null : memo.Text.TrimEnd();
                if (spec.Kind != null) spec.Due = null;
                if (spec.Kind == null || spec.End == null) spec.CountDown = false;
            };
            Action saveAll = () =>
            {
                collect();
                string wrong = spec.Title == "" ? "제목을 적어 주세요." :
                    spec.Kind == "weekly" && spec.Days.Count == 0 ? "반복할 요일을 하나 이상 골라 주세요." :
                    spec.Kind != null && spec.End != null && string.CompareOrdinal(spec.End, spec.Start) < 0 ? "끝나는 날이 시작하는 날보다 빨라요." : null;
                if (wrong != null) { error.Text = wrong; error.Visibility = Visibility.Visible; return; }
                if (spec.Same(old)) { CloseCard(layer); return; }
                if (e.Seg == null) { CloseCard(layer); repo.SaveItem(e.Item, spec); Refresh(); TellNext(spec, spec.Start); return; }
                if (spec.SameButCount(old)) { CloseCard(layer); repo.SetCountDown(e.Seg.Group, spec.CountDown); Refresh(); return; }

                bool onlyLater = spec.Kind != null && !spec.SameRule(old);
                Ask("반복 할 일이에요. 어디까지 바꿀까요?", onlyLater ? "반복 규칙은 이 날만 바꿀 수 없어서 이후 모두에 적용돼요." : "지난 완료 기록은 그대로 남아요.",
                    new Choice { Text = "이 날만", Id = "One", Disabled = onlyLater, Do = () => { CloseCard(layer); repo.SaveOne(e, spec); Refresh(); } },
                    new Choice { Text = "이후 모두", Id = "Future", Do = () => { CloseCard(layer); repo.SaveFuture(e, spec); Refresh(); TellNext(spec, string.CompareOrdinal(e.Date, spec.Start) > 0 ? e.Date : spec.Start); } });
            };

            var foot = new Grid { Margin = new Thickness(16, 6, 16, 14) };
            var del = TextButton("삭제", "Flat", "EditDelete", () => { CloseCard(layer); DeleteEntry(e); });
            del.Foreground = Theme.Danger; del.HorizontalAlignment = HorizontalAlignment.Left; del.Padding = new Thickness(8, 6, 8, 6); del.Margin = new Thickness(-8, 0, 0, 0);
            var ok = TextButton("저장", "Primary", "EditSave", saveAll);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Children.Add(del); foot.Children.Add(ok);

            // 창이 작아도 저장 버튼은 항상 보이고, 가운데만 스크롤된다.
            var card = new Grid();
            card.RowDefinitions.Add(new RowDefinition());
            card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            card.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            card.Children.Add(new ScrollViewer { Style = S("Overlay"), Content = p });
            error.Margin = new Thickness(16, 4, 16, 0);
            Grid.SetRow(error, 1); card.Children.Add(error);
            Grid.SetRow(foot, 2); card.Children.Add(foot);

            name.PreviewKeyDown += (s, a) => { if (a.Key == Key.Enter) { a.Handled = true; saveAll(); } };
            memo.PreviewKeyDown += (s, a) => { if (a.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { a.Handled = true; saveAll(); } };

            layer = OpenCard(card, false, "Edit", () =>
            {
                collect();
                if (spec.Same(old)) { CloseCard(layer); return; }
                Ask("바꾼 내용을 저장할까요?", null,
                    new Choice { Text = "저장", Id = "Save", Do = saveAll },
                    new Choice { Text = "저장하지 않기", Id = "Discard", Do = () => CloseCard(layer) });
            });
        }

        /// 반복으로 바꾼 뒤 지금 보는 날에는 안 보일 때, 언제 나타나는지 알려준다.
        void TellNext(Spec s, string from)
        {
            if (s.Kind == null || tab == Tab.Done) return;
            var probe = new Segment { Kind = s.Kind, Days = s.Days, Start = s.Start, End = s.End };
            if (tab == Tab.Day && probe.Matches(DayKey)) return;
            for (var d = Dates.Parse(from); d < Dates.Parse(from).AddDays(15); d = d.AddDays(1))
                if (probe.Matches(Dates.Key(d))) { Toast(Dates.Long(d) + "부터 반복돼요"); return; }
            Toast("정한 기간 안에 해당하는 요일이 없어요");
        }

        void DeleteEntry(Entry e)
        {
            SavePending();
            Action<Action> done = back => { Refresh(); Toast("삭제했어요", back); };
            if (e.Seg == null) { done(repo.Delete(e.Item)); return; }
            Ask("반복 할 일이에요. 어디까지 삭제할까요?", "지난 완료 기록은 그대로 남아요.",
                new Choice { Text = "이 날만", Id = "One", Do = () => done(repo.DeleteOne(e)) },
                new Choice { Text = "이후 모두", Id = "Future", Do = () => done(repo.DeleteFuture(e)) });
        }

        // ---- 태그 관리 ----

        void OpenTags(Action closed)
        {
            var p = new StackPanel { Margin = new Thickness(16, 14, 16, 14) };
            p.Children.Add(Label("태그 관리", 16, true));
            var rowsPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            p.Children.Add(rowsPanel);
            string open = null;
            Action draw = null;
            draw = () =>
            {
                rowsPanel.Children.Clear();
                foreach (var t in repo.D.Tags)
                {
                    var tag = t;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                    var color = Id(new Button { Style = S("Flat"), Width = 32, Height = 32, Padding = new Thickness(0), ToolTip = "색 바꾸기", Content = Swatch(t.Color, false) }, "TagColor-" + t.Name, t.Name + " 색 바꾸기");
                    color.Click += (s, e) => { open = open == tag.Id ? null : tag.Id; draw(); };
                    var x = IconButton("\uE74D", "TagDelete-" + t.Name, "태그 삭제", () => Ask("'" + tag.Name + "' 태그를 삭제할까요?", "할 일은 태그 없이 그대로 남아요.",
                        new Choice { Text = "태그 삭제", Id = "TagDelete", Do = () => { if (filterTag == tag.Id) filterTag = null; repo.DeleteTag(tag); draw(); Refresh(); } }), 13);
                    ((InkText)x.Content).OnPaper = false;
                    DockPanel.SetDock(x, Dock.Right);
                    var box = Id(new TextBox { Text = t.Name, FontSize = 13, MaxLength = 12, Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(7, 4, 7, 4) }, "TagName-" + t.Name, "태그 이름");
                    box.TextChanged += (s, e) => { var n = box.Text.Trim(); if (n == "" || n == tag.Name) return; tag.Name = n; repo.Commit(); Refresh(); };
                    box.LostKeyboardFocus += (s, e) => { if (box.Text.Trim() == "") box.Text = tag.Name; };
                    row.Children.Add(color); row.Children.Add(x); row.Children.Add(box);
                    rowsPanel.Children.Add(row);
                    if (open != t.Id) continue;
                    var pick = new WrapPanel { Margin = new Thickness(2, 0, 0, 8) };
                    for (int i = 0; i < TagColors.GetLength(0); i++)
                    {
                        int c = i;
                        var b = Id(new Button { Style = S("Flat"), Width = 30, Height = 30, Padding = new Thickness(0), Content = Swatch(i, Mod(t.Color) == i) }, "Pick" + i, "색 " + (i + 1));
                        b.Click += (s, e) => { tag.Color = c; repo.Commit(); open = null; draw(); Refresh(); };
                        pick.Children.Add(b);
                    }
                    rowsPanel.Children.Add(pick);
                }
            };
            draw();

            var add = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var fresh = Id(new TextBox { FontSize = 13, MaxLength = 12, Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 6, 0) }, "TagNew", "새 태그 이름");
            Action create = () =>
            {
                var n = fresh.Text.Trim();
                if (n == "" || repo.D.Tags.Any(t => t.Name == n)) { fresh.Focus(); return; }
                int free = Enumerable.Range(0, TagColors.GetLength(0)).FirstOrDefault(i => repo.D.Tags.All(t => Mod(t.Color) != i));
                repo.AddTag(n, free);
                fresh.Clear();
                draw();
            };
            var plus = TextButton("추가", "Primary", "TagAdd", create);
            plus.Padding = new Thickness(12, 5, 12, 5);
            DockPanel.SetDock(plus, Dock.Right);
            fresh.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; create(); } };
            add.Children.Add(plus); add.Children.Add(fresh);
            p.Children.Add(add);
            OpenCard(new ScrollViewer { Style = S("Overlay"), Content = p }, false, "Tags", null, closed);
        }

        static FrameworkElement Swatch(int color, bool on)
        {
            return new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = TagBack(color), BorderBrush = TagText(color), BorderThickness = new Thickness(on ? 3 : 1.5) };
        }
    }
}
