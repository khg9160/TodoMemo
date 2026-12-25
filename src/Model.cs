using System;
using System.Collections.Generic;
using System.Linq;

namespace TodoMemo
{
    // ---- 파일에 저장되는 모양 -------------------------------------------------

    public class TodoItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Memo { get; set; }
        public string TagId { get; set; }
        /// "yyyy-MM-dd". null 이면 "언젠가".
        public string Date { get; set; }
        public bool Done { get; set; }
        public string DoneAt { get; set; }
        public long Order { get; set; }
        /// 중요 표시.
        public bool Star { get; set; }
        /// 마감일 "yyyy-MM-dd". 할 일이 보이는 날짜와는 별개이고, 없으면 null.
        public string Due { get; set; }
    }

    public class Tag
    {
        public string Id { get; set; }
        public string Name { get; set; }
        /// 이름표 색 번호.
        public int Color { get; set; }
    }

    /// 반복 할 일의 한 구간. "이후 모두" 를 고치면 그날부터 새 구간이 생기고, 같은 Group 으로 묶인다.
    public class Segment
    {
        public string Id { get; set; }
        public string Group { get; set; }
        public string Title { get; set; }
        public string Memo { get; set; }
        public string TagId { get; set; }
        /// daily | weekday | weekly
        public string Kind { get; set; }
        /// weekly 일 때의 요일 (0 = 일요일).
        public List<int> Days { get; set; }
        public string Start { get; set; }
        /// null 이면 끝나는 날 없음.
        public string End { get; set; }
        /// 끝나는 날까지 남은 날(D-20)을 목록에 보여준다. 나뉜 구간 모두 같은 값을 갖는다.
        public bool CountDown { get; set; }
        public long Order { get; set; }
        /// 날짜마다 따로 남는 기록: 체크, 이 날만 삭제, 이 날만 수정.
        public Dictionary<string, Occ> Occ { get; set; }

        public Segment() { Days = new List<int>(); Occ = new Dictionary<string, Occ>(); }

        public bool Matches(string date)
        {
            if (string.CompareOrdinal(date, Start) < 0 || End != null && string.CompareOrdinal(date, End) > 0) return false;
            var d = Dates.Parse(date);
            int w = (int)d.DayOfWeek;
            // 평일은 공휴일을 뺀 월~금. 이미 체크하거나 고친 날은 공휴일이어도 기록을 남겨 둔다.
            return Kind == "daily" || Kind == "weekday" && w >= 1 && w <= 5 && (Holidays.Name(d) == null || At(date) != null) || Kind == "weekly" && Days.Contains(w);
        }

        public Occ At(string date) { Occ o; return Occ.TryGetValue(date, out o) ? o : null; }
        public bool Shows(string date) { var o = At(date); return Matches(date) && (o == null || !o.Gone); }

        public Segment Clone()
        {
            var s = (Segment)MemberwiseClone();
            s.Days = Days.ToList();
            s.Occ = Occ.ToDictionary(k => k.Key, k => k.Value.Clone());
            return s;
        }
    }

    public class Occ
    {
        public bool Done { get; set; }
        public string DoneAt { get; set; }
        public bool Star { get; set; }
        /// 이 날만 삭제됨.
        public bool Gone { get; set; }
        /// 이 날만 고친 내용이 있음.
        public bool Own { get; set; }
        public string Title { get; set; }
        public string Memo { get; set; }
        public string TagId { get; set; }
        public Occ Clone() { return (Occ)MemberwiseClone(); }
    }

    public class AppData
    {
        public int Version { get; set; }
        public long NextOrder { get; set; }
        public List<TodoItem> Items { get; set; }
        public List<Segment> Repeats { get; set; }
        public List<Tag> Tags { get; set; }
        /// 사용자가 드래그로 정한 순서. 키는 날짜 또는 "someday".
        public Dictionary<string, List<string>> DayOrder { get; set; }

        public AppData()
        {
            Version = 1;
            NextOrder = 1;
            Items = new List<TodoItem>();
            Repeats = new List<Segment>();
            DayOrder = new Dictionary<string, List<string>>();
            Tags = new List<Tag>
            {
                new Tag { Id = "class", Name = "수업", Color = 0 },
                new Tag { Id = "lab", Name = "연구실", Color = 1 },
                new Tag { Id = "club", Name = "동아리", Color = 2 },
                new Tag { Id = "personal", Name = "개인", Color = 3 },
            };
        }

        /// 손으로 고쳤거나 예전 버전인 파일에서 빠진 값을 채운다.
        public void Normalize()
        {
            Items = Items ?? new List<TodoItem>();
            Repeats = Repeats ?? new List<Segment>();
            Tags = Tags ?? new List<Tag>();
            DayOrder = DayOrder ?? new Dictionary<string, List<string>>();
            Items.RemoveAll(i => i == null || i.Id == null);
            Tags.RemoveAll(t => t == null || t.Id == null);
            Repeats.RemoveAll(s => s == null || s.Group == null || s.Start == null);
            foreach (var i in Items.Where(i => i.Done && i.DoneAt == null)) i.DoneAt = (i.Date ?? Dates.Key(Clock.Today)) + "T00:00:00";
            foreach (var s in Repeats)
            {
                s.Days = s.Days ?? new List<int>();
                s.Occ = s.Occ ?? new Dictionary<string, Occ>();
                foreach (var o in s.Occ.Where(o => o.Value.Done && o.Value.DoneAt == null)) o.Value.DoneAt = o.Key + "T00:00:00";
            }
            var alive = new HashSet<string>(Items.Select(i => i.Id).Concat(Repeats.Select(s => s.Group)));
            foreach (var k in DayOrder.Keys.ToList())
            {
                DayOrder[k].RemoveAll(id => !alive.Contains(id));
                if (DayOrder[k].Count == 0) DayOrder.Remove(k);
            }
        }
    }

    // ---- 화면에 보여줄 한 줄 ---------------------------------------------------

    public class Entry
    {
        /// 둘 중 하나만 채워진다: 한 번짜리 할 일, 또는 반복 할 일의 하루치.
        public TodoItem Item;
        public Segment Seg;
        public string Date;
        public string Title, Memo, TagId, DoneAt, Due;
        /// 남은 날을 보여주기로 한 반복이 끝나는 날.
        public string Until;
        public bool Done, Star;
        public long Order;
        /// 순서 목록에서 쓰는 이름.
        public string Key;
    }

    /// 수정 창에서 정한 내용.
    public class Spec
    {
        public string Title, Memo, TagId, Due;
        /// null 이면 반복 안 함.
        public string Kind;
        public List<int> Days = new List<int>();
        public string Start, End;
        public bool CountDown;

        public bool SameRule(Spec o)
        {
            return Kind == o.Kind && (Kind == null || Start == o.Start && End == o.End && (Kind != "weekly" || Days.OrderBy(x => x).SequenceEqual(o.Days.OrderBy(x => x))));
        }
        public bool Same(Spec o) { return CountDown == o.CountDown && SameButCount(o); }
        public bool SameButCount(Spec o) { return Title == o.Title && (Memo ?? "") == (o.Memo ?? "") && TagId == o.TagId && Due == o.Due && SameRule(o); }
    }

    public class Repo
    {
        public const string Someday = "someday";
        public readonly AppData D;
        readonly Action<AppData> save;

        public Repo(AppData data, Action<AppData> save) { D = data; this.save = save; }

        public void Commit() { save(D); }

        static string NewId() { return Guid.NewGuid().ToString("N").Substring(0, 12); }
        static bool Before(string a, string b) { return string.CompareOrdinal(a, b) < 0; }
        static string Shift(string date, int days) { return Dates.Key(Dates.Parse(date).AddDays(days)); }

        // ---- 읽기 ----

        static Entry Wrap(TodoItem i)
        {
            return new Entry { Item = i, Date = i.Date, Title = i.Title, Memo = i.Memo, TagId = i.TagId, Done = i.Done, DoneAt = i.DoneAt, Star = i.Star, Due = i.Due, Order = i.Order, Key = i.Id };
        }

        Entry Wrap(Segment s, string date)
        {
            var o = s.At(date) ?? new Occ();
            return new Entry
            {
                Seg = s, Date = date, Key = s.Group, Order = s.Order, Done = o.Done, DoneAt = o.DoneAt, Star = o.Star,
                Title = o.Own ? o.Title : s.Title, Memo = o.Own ? o.Memo : s.Memo, TagId = o.Own ? o.TagId : s.TagId,
                Until = s.CountDown ? GroupOf(s.Group).Select(g => g.End).LastOrDefault() : null
            };
        }

        IEnumerable<Entry> Raw(string date)
        {
            var items = D.Items.Where(i => i.Date == date).Select(Wrap);
            return date == null ? items : items.Concat(D.Repeats.Where(s => s.Shows(date)).Select(s => Wrap(s, date)));
        }

        /// 체크 여부와 상관없는 원래 순서. 드래그로 정한 순서가 먼저고, 나머지는 추가한 순서.
        List<Entry> Sequence(string date)
        {
            List<string> order;
            D.DayOrder.TryGetValue(date ?? Someday, out order);
            Func<Entry, int> pos = e => { int p = order == null ? -1 : order.IndexOf(e.Key); return p < 0 ? int.MaxValue : p; };
            return Raw(date).OrderBy(pos).ThenBy(e => e.Order).ToList();
        }

        public List<Entry> ForDate(string date) { return Sequence(date).OrderBy(e => e.Done).ToList(); }

        public List<Entry> ForSomeday() { return Sequence(null).Where(e => !e.Done).ToList(); }

        /// 완료한 일. 최근에 체크한 것부터.
        public List<Entry> AllDone()
        {
            return D.Items.Where(i => i.Done).Select(Wrap)
                .Concat(D.Repeats.SelectMany(s => s.Occ.Where(o => o.Value.Done && s.Shows(o.Key)).Select(o => Wrap(s, o.Key))))
                .OrderByDescending(e => e.DoneAt, StringComparer.Ordinal).ThenByDescending(e => e.Order).ToList();
        }

        /// 못 끝낸 할 일이 있는 날짜들 (달력의 점).
        public HashSet<string> OpenDates(DateTime from, DateTime to)
        {
            var open = new HashSet<string>(D.Items.Where(i => !i.Done && i.Date != null).Select(i => i.Date));
            var result = new HashSet<string>();
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                var k = Dates.Key(d);
                if (open.Contains(k) || D.Repeats.Any(s => s.Shows(k) && !(s.At(k) ?? new Occ()).Done)) result.Add(k);
            }
            return result;
        }

        /// 지난 날짜의 못 끝낸 할 일. 반복 할 일은 들어가지 않는다. date 를 주면 그 날짜 것만.
        public List<TodoItem> Overdue(string date = null)
        {
            var today = Dates.Key(Clock.Today);
            return D.Items.Where(i => !i.Done && i.Date != null && Before(i.Date, today) && (date == null || i.Date == date))
                .OrderBy(i => i.Date, StringComparer.Ordinal).ThenBy(i => i.Order).ToList();
        }

        public Tag TagOf(string id) { return id == null ? null : D.Tags.FirstOrDefault(t => t.Id == id); }

        // ---- 한 번짜리 할 일 ----

        public TodoItem Add(string title, string date, string tagId = null)
        {
            var item = new TodoItem { Id = NewId(), Title = title, Date = date, TagId = tagId, Order = D.NextOrder++ };
            D.Items.Add(item);
            Commit();
            return item;
        }

        public void SetDone(Entry e, bool done)
        {
            var at = done ? Dates.Stamp(Clock.Now) : null;
            if (e.Item != null) { e.Item.Done = done; e.Item.DoneAt = at; }
            else { var o = Record(e.Seg, e.Date); o.Done = done; o.DoneAt = at; Tidy(e.Seg, e.Date); }
            Commit();
        }

        /// 중요 표시. 반복 할 일은 그 날짜에만 남는다.
        public void SetStar(Entry e, bool star)
        {
            if (e.Item != null) e.Item.Star = star;
            else { Record(e.Seg, e.Date).Star = star; Tidy(e.Seg, e.Date); }
            Commit();
        }

        /// 다른 날짜(또는 null = 언젠가)로 옮겨 맨 아래에 둔다. 돌려주는 함수를 부르면 되돌린다.
        public Action Move(List<TodoItem> items, string date)
        {
            var old = items.Select(i => new { Item = i, i.Date, i.Order }).ToList();
            List<string> order;
            foreach (var i in items)
            {
                if (D.DayOrder.TryGetValue(date ?? Someday, out order)) order.Remove(i.Id);
                i.Date = date;
                i.Order = D.NextOrder++;
            }
            Commit();
            return () => { foreach (var o in old) { o.Item.Date = o.Date; o.Item.Order = o.Order; } Commit(); };
        }

        public Action Delete(TodoItem i)
        {
            D.Items.Remove(i);
            Commit();
            return () => { D.Items.Add(i); Commit(); };
        }

        /// 끌어온 줄을 before 앞에, before 가 없으면 after 뒤에 놓는다.
        public void Reorder(string date, string moved, string before, string after)
        {
            var keys = Sequence(date).Select(e => e.Key).ToList();
            keys.Remove(moved);
            keys.Insert(before != null ? keys.IndexOf(before) : keys.IndexOf(after) + 1, moved);
            D.DayOrder[date ?? Someday] = keys;
            Commit();
        }

        // ---- 수정 ----

        List<Segment> GroupOf(string group) { return D.Repeats.Where(s => s.Group == group).OrderBy(s => s.Start, StringComparer.Ordinal).ToList(); }

        /// 수정 창을 열 때의 내용. 반복은 나뉜 구간을 합쳐 전체 시작일과 종료일을 보여준다.
        public Spec SpecOf(Entry e)
        {
            var s = new Spec { Title = e.Title, Memo = e.Memo, TagId = e.TagId, Due = e.Due };
            if (e.Seg == null) return s;
            var g = GroupOf(e.Seg.Group);
            s.Kind = e.Seg.Kind; s.Days = e.Seg.Days.ToList(); s.Start = g[0].Start; s.End = g[g.Count - 1].End; s.CountDown = e.Seg.CountDown;
            return s;
        }

        static Segment Make(Spec s, string group, string start, long order)
        {
            return new Segment { Id = NewId(), Group = group, Title = s.Title, Memo = s.Memo, TagId = s.TagId, Kind = s.Kind, Days = s.Kind == "weekly" ? s.Days.ToList() : new List<int>(), Start = start, End = s.End, CountDown = s.CountDown, Order = order };
        }

        /// 남은 날 표시는 보여주는 방식일 뿐이라 날짜를 가리지 않고 반복 전체에 적용한다.
        public void SetCountDown(string group, bool on)
        {
            foreach (var s in GroupOf(group)) s.CountDown = on;
            Commit();
        }

        public void SaveItem(TodoItem i, Spec s)
        {
            if (s.Kind == null) { i.Title = s.Title; i.Memo = s.Memo; i.TagId = s.TagId; i.Due = s.Due; Commit(); return; }
            var seg = Make(s, i.Id, s.Start, i.Order);
            bool keep = false;
            if (i.Done || i.Star)
            {
                if (i.Date != null && seg.Matches(i.Date)) seg.Occ[i.Date] = new Occ { Done = i.Done, DoneAt = i.DoneAt, Star = i.Star };
                else if (i.Done) { seg.Group = NewId(); keep = true; }   // 반복에 들어맞지 않는 완료 기록은 그대로 남긴다
            }
            if (!keep) D.Items.Remove(i);
            D.Repeats.Add(seg);
            Commit();
        }

        static Occ Record(Segment s, string date)
        {
            var o = s.At(date);
            if (o == null) s.Occ[date] = o = new Occ();
            return o;
        }
        static void Tidy(Segment s, string date) { var o = s.At(date); if (o != null && !o.Done && !o.Gone && !o.Own && !o.Star) s.Occ.Remove(date); }

        /// 반복의 하루치를 독립된 할 일로 떼어 낸다.
        TodoItem Detach(Segment s, string date)
        {
            var e = Wrap(s, date);
            var i = new TodoItem { Id = NewId(), Title = e.Title, Memo = e.Memo, TagId = e.TagId, Date = date, Done = e.Done, DoneAt = e.DoneAt, Star = e.Star, Order = s.Order };
            List<string> order;
            int at;
            if (D.DayOrder.TryGetValue(date, out order) && (at = order.IndexOf(s.Group)) >= 0) order.Insert(at, i.Id);
            D.Items.Add(i);
            return i;
        }

        /// 이 날만 수정.
        public void SaveOne(Entry e, Spec s)
        {
            var o = Record(e.Seg, e.Date);
            if (s.Kind == null)
            {
                var i = Detach(e.Seg, e.Date);
                i.Title = s.Title; i.Memo = s.Memo; i.TagId = s.TagId; i.Due = s.Due;
                e.Seg.Occ[e.Date] = new Occ { Gone = true };
            }
            else
            {
                o.Own = true; o.Title = s.Title; o.Memo = s.Memo; o.TagId = s.TagId;
                foreach (var g in GroupOf(e.Seg.Group)) g.CountDown = s.CountDown;
            }
            Commit();
        }

        /// from 보다 앞만 남기고 잘라 낸 뒤, 잘려 나간 날짜들의 기록을 돌려준다.
        List<KeyValuePair<string, Segment>> CutFrom(string group, string from)
        {
            var records = new List<KeyValuePair<string, Segment>>();
            foreach (var s in GroupOf(group))
            {
                var whole = s.Clone();
                foreach (var d in s.Occ.Keys.Where(d => !Before(d, from)).ToList())
                {
                    if (whole.Matches(d)) records.Add(new KeyValuePair<string, Segment>(d, whole));
                    s.Occ.Remove(d);
                }
                if (s.End == null || !Before(s.End, from)) s.End = Shift(from, -1);
                if (Before(s.End, s.Start)) D.Repeats.Remove(s);
            }
            return records;
        }

        void KeepDone(IEnumerable<KeyValuePair<string, Segment>> records)
        {
            foreach (var r in records) { var o = r.Value.At(r.Key); if (o.Done && !o.Gone) Detach(r.Value, r.Key); }
        }

        /// 이 날부터 모두 수정. 이전 날짜의 내용과 완료 기록은 건드리지 않는다.
        public void SaveFuture(Entry e, Spec s)
        {
            string day = e.Date, group = e.Seg.Group;
            long order = e.Seg.Order;
            var old = SpecOf(e);
            bool hasPast = Before(GroupOf(group)[0].Start, day);
            var today = Wrap(e.Seg, day);
            var records = CutFrom(group, day);

            if (s.Kind == null)
            {
                KeepDone(records.Where(r => r.Key != day));
                var i = new TodoItem { Id = NewId(), Title = s.Title, Memo = s.Memo, TagId = s.TagId, Date = day, Due = s.Due, Done = today.Done, DoneAt = today.DoneAt, Star = today.Star, Order = order };
                List<string> keys;
                int at;
                if (D.DayOrder.TryGetValue(day, out keys) && (at = keys.IndexOf(group)) >= 0) keys.Insert(at, i.Id);
                D.Items.Add(i);
                Commit();
                return;
            }

            foreach (var g in GroupOf(group)) g.CountDown = s.CountDown;
            string start = hasPast && !Before(day, s.Start) ? day : s.Start;
            if (hasPast && s.Start != old.Start) TrimStart(group, s.Start);
            if (hasPast && s.End != null && Before(s.End, day))
            {
                KeepDone(CutFrom(group, Shift(s.End, 1)));   // 종료일을 과거로 당긴 경우
                KeepDone(records);
                Commit();
                return;
            }
            var seg = Make(s, group, start, order);
            foreach (var r in records)
            {
                var o = r.Value.At(r.Key);
                if (seg.Matches(r.Key)) { seg.Occ[r.Key] = new Occ { Done = o.Done, DoneAt = o.DoneAt, Gone = o.Gone, Star = o.Star }; Tidy(seg, r.Key); }
                else if (o.Done && !o.Gone) Detach(r.Value, r.Key);
            }
            D.Repeats.Add(seg);
            Commit();
        }

        /// 남아 있는 앞쪽 구간의 시작일을 옮긴다. 밀려난 날의 완료 기록은 독립된 할 일로 남긴다.
        void TrimStart(string group, string start)
        {
            var g = GroupOf(group);
            if (g.Count == 0) return;
            if (Before(start, g[0].Start)) { g[0].Start = start; return; }
            foreach (var s in g.Where(x => Before(x.Start, start)))
            {
                var whole = s.Clone();
                var lost = s.Occ.Keys.Where(d => Before(d, start)).ToList();
                KeepDone(lost.Where(whole.Matches).Select(d => new KeyValuePair<string, Segment>(d, whole)).ToList());
                foreach (var d in lost) s.Occ.Remove(d);
                s.Start = start;
                if (s.End != null && Before(s.End, start)) D.Repeats.Remove(s);
            }
        }

        // ---- 반복 삭제 ----

        Action Snapshot(string group)
        {
            var segs = GroupOf(group).Select(s => s.Clone()).ToList();
            var items = new HashSet<TodoItem>(D.Items);
            return () =>
            {
                D.Repeats.RemoveAll(s => s.Group == group);
                D.Repeats.AddRange(segs);
                // 삭제하면서 떼어 낸 완료 기록만 거둬들인다
                D.Items.RemoveAll(i => !items.Contains(i) && i.Done && i.Order == segs[0].Order);
                Commit();
            };
        }

        public Action DeleteOne(Entry e)
        {
            var back = Snapshot(e.Seg.Group);
            e.Seg.Occ[e.Date] = new Occ { Gone = true };
            Commit();
            return back;
        }

        public Action DeleteFuture(Entry e)
        {
            var back = Snapshot(e.Seg.Group);
            KeepDone(CutFrom(e.Seg.Group, e.Date).Where(r => r.Key != e.Date));
            Commit();
            return back;
        }

        // ---- 태그 ----

        public Tag AddTag(string name, int color)
        {
            var t = new Tag { Id = NewId(), Name = name, Color = color };
            D.Tags.Add(t);
            Commit();
            return t;
        }

        /// 태그만 없애고 할 일은 태그 없이 남긴다.
        public void DeleteTag(Tag t)
        {
            D.Tags.Remove(t);
            foreach (var i in D.Items) if (i.TagId == t.Id) i.TagId = null;
            foreach (var s in D.Repeats)
            {
                if (s.TagId == t.Id) s.TagId = null;
                foreach (var o in s.Occ.Values) if (o.TagId == t.Id) o.TagId = null;
            }
            Commit();
        }
    }
}
