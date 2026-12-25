using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TodoMemo
{
    /// 한국의 공휴일 (관공서의 공휴일에 관한 규정, 2026년 5월 시행 기준). 인터넷 없이 계산한다.
    /// 해마다 되풀이되지 않는 임시공휴일과 선거일은 Special 에 직접 적어야 한다.
    static class Holidays
    {
        const int First = 2024, Last = 2050;   // 앞은 규칙이 달랐고, 뒤는 음력 자료가 없다

        static readonly Dictionary<string, string> Special = new Dictionary<string, string>
        {
            { "2024-04-10", "국회의원 선거일" }, { "2024-10-01", "임시공휴일" },
            { "2025-01-27", "임시공휴일" }, { "2025-06-03", "대통령 선거일" },
            { "2026-06-03", "지방선거일" }, { "2028-04-12", "국회의원 선거일" },
        };

        static readonly KoreanLunisolarCalendar Lunar = new KoreanLunisolarCalendar();
        static readonly Dictionary<int, SortedDictionary<DateTime, string>> years = new Dictionary<int, SortedDictionary<DateTime, string>>();

        /// 공휴일 이름. 공휴일이 아니면 null.
        public static string Name(DateTime d)
        {
            string s;
            return Year(d.Year).TryGetValue(d.Date, out s) ? s : null;
        }

        static SortedDictionary<DateTime, string> Year(int y)
        {
            SortedDictionary<DateTime, string> all;
            if (!years.TryGetValue(y, out all)) years[y] = all = y < First || y > Last ? new SortedDictionary<DateTime, string>() : Make(y);
            return all;
        }

        static DateTime FromLunar(int y, int month, int day)
        {
            int leap = Lunar.GetLeapMonth(y);   // 윤달이 끼면 그 뒤의 달은 번호가 하나씩 밀린다
            return Lunar.ToDateTime(y, leap > 0 && month >= leap ? month + 1 : month, day, 0, 0, 0, 0);
        }

        static SortedDictionary<DateTime, string> Make(int y)
        {
            var all = new SortedDictionary<DateTime, string>();
            var extra = new SortedSet<DateTime>();   // 대체공휴일이 생기는 날
            // sat, sun: 그 요일과 겹치면 대체공휴일이 생기는지. 평일에 다른 공휴일과 겹쳐도 생긴다.
            Action<DateTime, string, bool, bool> add = (d, name, sat, sun) =>
            {
                bool weekend = d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday;
                if (sat && d.DayOfWeek == DayOfWeek.Saturday || sun && d.DayOfWeek == DayOfWeek.Sunday || sun && !weekend && all.ContainsKey(d)) extra.Add(d);
                all[d] = all.ContainsKey(d) ? all[d] + ", " + name : name;
            };
            Action<int, int, string, bool> fix = (m, d, name, sub) => add(new DateTime(y, m, d), name, sub, sub);
            Action<DateTime, string, string> three = (d, name, around) =>
            {
                add(d.AddDays(-1), around, false, true); add(d, name, false, true); add(d.AddDays(1), around, false, true);
            };

            fix(1, 1, "신정", false);
            three(FromLunar(y, 1, 1), "설날", "설 연휴");
            fix(3, 1, "삼일절", true);
            if (y >= 2026) fix(5, 1, "노동절", true);
            fix(5, 5, "어린이날", true);
            add(FromLunar(y, 4, 8), "부처님 오신 날", true, true);
            fix(6, 6, "현충일", false);
            if (y >= 2026) fix(7, 17, "제헌절", true);
            fix(8, 15, "광복절", true);
            three(FromLunar(y, 8, 15), "추석", "추석 연휴");
            fix(10, 3, "개천절", true);
            fix(10, 9, "한글날", true);
            fix(12, 25, "성탄절", true);
            foreach (var s in Special) if (Dates.Parse(s.Key).Year == y) add(Dates.Parse(s.Key), s.Value, false, false);

            foreach (var from in extra)
            {
                var d = from.AddDays(1);
                while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday || all.ContainsKey(d)) d = d.AddDays(1);
                all[d] = "대체공휴일";
            }
            return all;
        }

        /// 그 달의 공휴일.
        public static List<KeyValuePair<DateTime, string>> InMonth(DateTime month)
        {
            return Year(month.Year).Where(h => h.Key.Month == month.Month).ToList();
        }
    }
}
