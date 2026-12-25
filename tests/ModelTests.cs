// 화면 없이 할 일 규칙과 저장을 검사한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TodoMemo;

static class ModelTests
{
    static int fails, passes;
    static void Is(string name, object got, object want)
    {
        if (Equals(got, want)) { passes++; return; }
        fails++; Console.WriteLine("FAIL " + name + "\n   got  " + got + "\n   want " + want);
    }
    static Repo New() { return new Repo(new AppData(), d => { }); }
    static string Titles(Repo r, string d) { return string.Join(",", r.ForDate(d).Select(e => (e.Done ? "x" : "") + e.Title)); }
    static Entry On(Repo r, string d, int n = 0) { return r.ForDate(d).Where(e => e.Seg != null).ElementAt(n); }
    static Spec Rule(string kind, string start, string end, params int[] days) { return new Spec { Title = "R", Kind = kind, Start = start, End = end, Days = days.ToList() }; }
    static Repo Rep(Spec s) { var r = New(); r.SaveItem(r.Add(s.Title, s.Start), s); return r; }
    /// 12월 d1~d2일에 보이는 날과 상태
    static string Days(Repo r, int a, int b) { return string.Join(" ", Enumerable.Range(a, b - a + 1).Select(d => new { d, e = r.ForDate("2026-12-" + d.ToString("00")) }).Where(x => x.e.Count > 0).Select(x => x.d + string.Concat(x.e.Select(e => (e.Done ? "x" : "") + e.Title)))); }

    static int Main()
    {
        // 규칙: 2026-12-23 은 수요일
        var r = Rep(Rule("daily", "2026-12-21", "2026-12-24"));
        Is("daily range", Days(r, 19, 27), "21R 22R 23R 24R");
        r = Rep(Rule("weekday", "2026-12-22", "2027-01-09"));
        Is("weekday", Days(r, 18, 31), "22R 23R 24R 28R 29R 30R 31R");
        Is("weekday next year", Titles(r, "2027-01-08") + "/" + Titles(r, "2027-01-09") + "/" + Titles(r, "2027-01-11"), "R//");
        r = Rep(Rule("weekly", "2026-12-20", null, 1, 6));
        Is("weekly mon+sat, no end", Days(r, 14, 31) + Titles(r, "2030-01-05"), "21R 26R 28RR");

        // 체크는 날짜마다 따로
        r = Rep(Rule("daily", "2026-12-21", "2026-12-26"));
        r.SetDone(On(r, "2026-12-22"), true);
        Is("check one day", Days(r, 20, 27), "21R 22xR 23R 24R 25R 26R");
        Is("dots", string.Join(",", r.OpenDates(new DateTime(2026, 12, 20), new DateTime(2026, 12, 23)).OrderBy(x => x)), "2026-12-21,2026-12-23");
        r.SetDone(On(r, "2026-12-22"), false);
        Is("uncheck leaves no trace", r.D.Repeats[0].Occ.Count, 0);
        r.SetDone(On(r, "2026-12-22"), true);

        // 하루만 삭제 + 되돌리기
        var undo = r.DeleteOne(On(r, "2026-12-24"));
        Is("delete one day", Days(r, 20, 27), "21R 22xR 23R 25R 26R");
        undo();
        Is("undo delete one", Days(r, 20, 27), "21R 22xR 23R 24R 25R 26R");

        // 하루만 수정
        r.SaveOne(On(r, "2026-12-23"), new Spec { Title = "Z", Kind = "daily", Start = "2026-12-21", End = "2026-12-26" });
        Is("edit one day", Days(r, 20, 27), "21R 22xR 23Z 24R 25R 26R");

        // 이후 모두 삭제: 지난 완료 기록 유지
        r.SetDone(On(r, "2026-12-25"), true);
        undo = r.DeleteFuture(On(r, "2026-12-24"));
        Is("delete future keeps done", Days(r, 20, 27), "21R 22xR 23Z 25xR");
        undo();
        Is("undo delete future", Days(r, 20, 27), "21R 22xR 23Z 24R 25xR 26R");
        Is("undo leaves no extra items", r.D.Items.Count, 0);

        // 이후 모두 수정
        var s = r.SpecOf(On(r, "2026-12-24")); s.Title = "N";
        r.SaveFuture(On(r, "2026-12-24"), s);
        Is("edit future", Days(r, 20, 27), "21R 22xR 23Z 24N 25xN 26N");
        s = r.SpecOf(On(r, "2026-12-26"));
        Is("spec spans segments", s.Start + "~" + s.End, "2026-12-21~2026-12-26");
        // 나뉜 뒤에도 앞쪽 날짜에서 이후 모두를 고치면 뒤 구간까지 바뀐다
        s = r.SpecOf(On(r, "2026-12-22")); s.Title = "M"; r.SaveFuture(On(r, "2026-12-22"), s);
        Is("edit future across segments", Days(r, 20, 27), "21R 22xM 23M 24M 25xM 26M");
        // 규칙 변경: 맞지 않게 된 완료 기록은 남는다
        s = r.SpecOf(On(r, "2026-12-23")); s.Kind = "weekly"; s.Days = new List<int> { 6 }; s.End = null;
        r.SaveFuture(On(r, "2026-12-23"), s);
        Is("rule change keeps done", Days(r, 20, 31), "21R 22xM 25xM 26M");
        // 반복 끄기
        r = Rep(Rule("daily", "2026-12-21", null)); r.SetDone(On(r, "2026-12-21"), true); r.SetDone(On(r, "2026-12-23"), true);
        s = r.SpecOf(On(r, "2026-12-22")); s.Kind = null; r.SaveFuture(On(r, "2026-12-22"), s);
        Is("repeat off from day", Days(r, 20, 31), "21xR 22R 23xR");
        r = Rep(Rule("daily", "2026-12-21", "2026-12-23"));
        s = r.SpecOf(On(r, "2026-12-22")); s.Kind = null; s.Title = "Solo"; r.SaveOne(On(r, "2026-12-22"), s);
        Is("repeat off one day", Days(r, 20, 31), "21R 22Solo 23R");
        // 시작일, 종료일 변경
        r = Rep(Rule("daily", "2026-12-21", "2026-12-26")); r.SetDone(On(r, "2026-12-21"), true);
        s = r.SpecOf(On(r, "2026-12-23")); s.Start = "2026-12-22"; r.SaveFuture(On(r, "2026-12-23"), s);
        Is("start later keeps done", Days(r, 19, 27), "21xR 22R 23R 24R 25R 26R");
        s = r.SpecOf(On(r, "2026-12-23")); s.Start = "2026-12-20"; r.SaveFuture(On(r, "2026-12-23"), s);
        Is("start earlier", Days(r, 19, 22).StartsWith("20R 21") && Days(r, 23, 27) == "23R 24R 25R 26R", true);
        s = r.SpecOf(On(r, "2026-12-24")); s.End = "2026-12-22"; r.SaveFuture(On(r, "2026-12-24"), s);
        Is("end before current day", Days(r, 22, 27), "22R");
        r = Rep(Rule("daily", "2026-12-21", "2026-12-26"));
        s = r.SpecOf(On(r, "2026-12-23")); s.Start = "2026-12-25"; r.SaveFuture(On(r, "2026-12-23"), s);
        Is("start after current day", Days(r, 19, 27), "25R 26R");
        r = Rep(Rule("daily", "2026-12-21", "2026-12-23"));
        s = r.SpecOf(On(r, "2026-12-21")); s.Title = "All"; r.SaveFuture(On(r, "2026-12-21"), s);
        Is("edit from first day", Days(r, 19, 27) + r.D.Repeats.Count, "21All 22All 23All1");

        // 완료 목록, 가져오기에서 반복 제외
        r = Rep(Rule("daily", "2020-01-01", null)); r.Add("late", "2020-01-02");
        Is("overdue excludes repeats", string.Join(",", r.Overdue().Select(i => i.Title)), "late");
        r.SetDone(On(r, "2020-01-03"), true);
        Is("done list has repeat day", string.Join(",", r.AllDone().Select(e => e.Title + e.Date)), "R2020-01-03");
        r.SetDone(r.AllDone()[0], false);
        Is("uncheck from done list", Titles(r, "2020-01-03"), "R");
        // 완료된 할 일을 반복으로
        r = New(); var it = r.Add("D", "2026-12-26"); r.SetDone(r.ForDate("2026-12-26")[0], true);
        r.SaveItem(it, new Spec { Title = "D", Kind = "weekday", Start = "2026-12-26" });
        Is("done item to non-matching repeat", Days(r, 25, 29), "26xD 28D 29D");

        // 순서
        r = Rep(Rule("daily", "2026-12-21", null)); r.Add("a", "2026-12-23"); r.Add("b", "2026-12-23");
        var e3 = r.ForDate("2026-12-23"); r.Reorder("2026-12-23", e3[2].Key, e3[0].Key, null);
        Is("reorder with repeat", Titles(r, "2026-12-23"), "b,R,a");
        r.SetDone(r.ForDate("2026-12-23")[0], true); Is("done sinks", Titles(r, "2026-12-23"), "R,a,xb");
        r.SetDone(r.ForDate("2026-12-23")[2], false); Is("uncheck returns to place", Titles(r, "2026-12-23"), "b,R,a");

        // 언젠가 왕복
        r = New(); it = r.Add("s", null); r.SetDone(r.ForSomeday()[0], true);
        Is("someday done leaves list", r.ForSomeday().Count, 0); r.SetDone(r.AllDone()[0], false); Is("someday returns", r.ForSomeday().Count, 1);
        undo = r.Move(new List<TodoItem> { it }, "2026-12-23"); Is("moved to date", Titles(r, "2026-12-23"), "s"); undo(); Is("moved back", r.ForSomeday().Count, 1);

        // 태그 삭제
        r = Rep(new Spec { Title = "R", TagId = "lab", Kind = "daily", Start = "2026-12-21" }); r.Add("x", "2026-12-21", "lab");
        r.DeleteTag(r.TagOf("lab")); Is("tag delete keeps todos", Titles(r, "2026-12-21") + r.ForDate("2026-12-21").Count(e => e.TagId != null), "R,x0");

        // 중요 표시와 마감일
        r = Rep(Rule("daily", "2026-12-21", "2026-12-26")); r.SetStar(On(r, "2026-12-23"), true);
        Func<string> stars = () => string.Join(",", Enumerable.Range(21, 6).Where(x => r.ForDate("2026-12-" + x).Any(e => e.Star)));
        Is("repeat star is per day", stars(), "23");
        s = r.SpecOf(On(r, "2026-12-22")); s.Title = "N"; r.SaveFuture(On(r, "2026-12-22"), s); Is("star survives future edit", stars(), "23");
        r.SetStar(On(r, "2026-12-23"), false); Is("unstar leaves no trace", r.D.Repeats.Sum(x => x.Occ.Count), 0);
        r.SetStar(On(r, "2026-12-24"), true); s = r.SpecOf(On(r, "2026-12-24")); s.Kind = null; r.SaveOne(On(r, "2026-12-24"), s); Is("star survives detach", stars(), "24");
        r = New(); it = r.Add("x", "2026-12-23"); r.SetStar(r.ForDate("2026-12-23")[0], true); it.Due = "2026-12-30"; r.SetDone(r.ForDate("2026-12-23")[0], true); Is("done keeps star and due", it.Star + it.Due, "True2026-12-30");
        Is("d-day text", string.Join(" ", new[] { 7, 1, 0, -1 }.Select(n => Dates.DDay(Dates.Key(Clock.Today.AddDays(n))))), "D-7 D-1 D-Day D+1");

        // 반복이 끝나는 날까지 남은 날
        Func<string, string> until = d => string.Join(",", r.ForDate(d).Select(e => e.Until ?? "-"));
        r = Rep(Rule("daily", "2026-12-21", "2027-01-12")); Is("countdown off by default", until("2026-12-23"), "-");
        r.SetCountDown(r.D.Repeats[0].Group, true); Is("countdown on every day", until("2026-12-21") + until("2026-12-23") + until("2027-01-12"), "2027-01-122027-01-122027-01-12");
        s = r.SpecOf(On(r, "2026-12-23")); Is("spec keeps countdown", s.CountDown, true); s.Title = "N"; r.SaveFuture(On(r, "2026-12-23"), s);
        Is("countdown uses end of whole series", until("2026-12-21") + until("2026-12-23"), "2027-01-122027-01-12");
        s = r.SpecOf(On(r, "2026-12-25")); s.End = "2026-12-30"; r.SaveFuture(On(r, "2026-12-25"), s); Is("countdown follows new end", until("2026-12-21") + until("2026-12-26"), "2026-12-302026-12-30");
        s = r.SpecOf(On(r, "2026-12-25")); s.Memo = "m"; s.CountDown = false; r.SaveOne(On(r, "2026-12-25"), s); Is("one-day edit turns it off everywhere", until("2026-12-21") + until("2026-12-26"), "--");
        s = r.SpecOf(On(r, "2026-12-26")); s.Kind = null; s.CountDown = false; r.SetCountDown(r.D.Repeats[0].Group, true); r.SaveOne(On(r, "2026-12-26"), s); Is("detached day has none", until("2026-12-26") + until("2026-12-27"), "-2026-12-30");

        // 공휴일: 2026년은 천문연구원 표와 규정, 2027년은 월력요항, 2028년은 규정으로 계산한 목록과 대조
        Func<int, string> days = y => string.Join(" ", Enumerable.Range(1, 12).SelectMany(m => Holidays.InMonth(new DateTime(y, m, 1))).Select(h => h.Key.ToString("MMdd") + (h.Value == "대체공휴일" ? "+" : "")));
        Is("holidays 2024", days(2024), "0101 0209 0210 0211 0212+ 0301 0410 0505 0506+ 0515 0606 0815 0916 0917 0918 1001 1003 1009 1225");
        Is("holidays 2025", days(2025), "0101 0127 0128 0129 0130 0301 0303+ 0505 0506+ 0603 0606 0815 1003 1005 1006 1007 1008+ 1009 1225");
        Is("holidays 2026", days(2026), "0101 0216 0217 0218 0301 0302+ 0501 0505 0524 0525+ 0603 0606 0717 0815 0817+ 0924 0925 0926 1003 1005+ 1009 1225");
        Is("holidays 2027", days(2027), "0101 0206 0207 0208 0209+ 0301 0501 0503+ 0505 0513 0606 0717 0719+ 0815 0816+ 0914 0915 0916 1003 1004+ 1009 1011+ 1225 1227+");
        Is("holidays 2028", days(2028), "0101 0126 0127 0128 0301 0412 0501 0502 0505 0606 0717 0815 1002 1003 1004 1005+ 1009 1225");
        Is("holiday names", string.Join("/", new[] { "2027-02-07", "2027-02-08", "2028-10-03", "2025-05-05", "2026-12-24", "2026-12-25" }.Select(d => Holidays.Name(Dates.Parse(d)) ?? "-")), "설날/설 연휴/추석, 개천절/어린이날, 부처님 오신 날/-/성탄절");
        Is("two substitutes do not collide", days(2039).Contains("1001 1002 1003 1004+ 1005+"), true);
        Is("every supported year works", Enumerable.Range(2020, 40).Count(y => days(y) != ""), 27);

        // 평일 반복은 공휴일에 쉰다
        Func<string> shown = () => string.Join(",", Enumerable.Range(21, 11).Where(x => r.ForDate("2026-12-" + x).Any(e => e.Title == "R")));
        r = Rep(Rule("weekday", "2026-12-21", null)); Is("weekday skips holiday", shown(), "21,22,23,24,28,29,30,31");
        Is("no dot on holiday", r.OpenDates(new DateTime(2026, 12, 24), new DateTime(2026, 12, 28)).Count, 2);
        r.D.Repeats[0].Occ["2026-12-25"] = new Occ { Done = true, DoneAt = "2026-12-25T09:00:00" };
        Is("done holiday record stays", shown() + r.AllDone().Count, "21,22,23,24,25,28,29,30,311");
        s = r.SpecOf(On(r, "2026-12-23")); s.Memo = "m"; r.SaveFuture(On(r, "2026-12-23"), s); Is("record survives future edit", shown() + r.AllDone().Count, "21,22,23,24,25,28,29,30,311");
        r = Rep(Rule("weekly", "2026-12-21", null, 1, 2, 3, 4, 5)); Is("picked days include holiday", shown(), "21,22,23,24,25,28,29,30,31");
        r = Rep(Rule("daily", "2026-12-24", "2026-12-26")); Is("daily includes holiday", shown(), "24,25,26");

        Files();
        Console.WriteLine((fails == 0 ? "ALL OK" : fails + " FAILED") + " (" + passes + " pass)");
        return fails;
    }

    static void Files()
    {
        var dir = Path.Combine(Path.GetTempPath(), "todomemo-test-" + Guid.NewGuid().ToString("N"));
        var st = new Storage(dir); string data = Path.Combine(dir, "data.json");
        Is("empty start", st.LoadData().Items.Count, 0);
        var r = new Repo(st.LoadData(), st.SaveData);
        r.Add("한글 \"따옴표\" 😀\n줄", "2026-12-23");
        r.SaveItem(r.Add("R", "2026-12-23"), Rule("weekly", "2026-12-23", null, 3)); r.SetDone(On(r, "2026-12-23"), true);
        var r2 = new Repo(new Storage(dir).LoadData(), d => { });
        Is("roundtrip", Titles(r2, "2026-12-23"), "한글 \"따옴표\" 😀\n줄,xR"); Is("roundtrip rule", Titles(r2, "2026-12-30"), "R");
        // 저장 도중 꺼짐: 반쯤 쓰인 임시 파일은 무시
        File.WriteAllText(data + ".tmp", "{\"Items\":[{"); Is("half-written temp ignored", new Storage(dir).LoadData().Items.Count, 1);
        // 본 파일이 깨짐: 직전 사본으로 복구하고 깨진 파일은 보관
        r.Add("last", "2026-12-23"); File.WriteAllText(data, "{\"Items\":[{\"Id"); var s2 = new Storage(dir);
        Is("recover from prev", s2.LoadData().Items.Count, 1); Is("notice", s2.Notice != null, true); Is("broken kept", Directory.GetFiles(dir, "data.broken-*").Length, 1);
        r.Commit(); r.Commit();
        // 백업 7개
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        for (int i = 1; i <= 9; i++) File.WriteAllText(Path.Combine(dir, "backups", "data-2020-01-0" + i + ".json"), "{}");
        st.BackupDaily(); st.BackupDaily();
        var b = Directory.GetFiles(Path.Combine(dir, "backups")).Select(Path.GetFileName).OrderBy(x => x).ToList();
        Is("7 backups", b.Count + b[0] + b[6], "7data-2020-01-04.jsondata-" + Dates.Key(Clock.Today) + ".json");
        // 본 파일과 직전 사본이 모두 깨지면 백업에서
        File.WriteAllText(data, "x"); File.WriteAllText(data + ".prev", ""); Is("recover from backup", new Storage(dir).LoadData().Items.Count, 2);
        Directory.Delete(dir, true);
    }
}
