using System;
using System.Globalization;

namespace TodoMemo
{
    /// 현재 시각. 테스트 빌드에서만 TODOMEMO_NOW 로 시각을 바꿀 수 있다.
    static class Clock
    {
#if TESTHOOKS
        static readonly TimeSpan Offset = ReadOffset();
        static TimeSpan ReadOffset()
        {
            var s = Environment.GetEnvironmentVariable("TODOMEMO_NOW");
            return string.IsNullOrEmpty(s) ? TimeSpan.Zero
                : DateTime.Parse(s, CultureInfo.InvariantCulture) - DateTime.Now;
        }
        public static DateTime Now { get { return DateTime.Now + Offset; } }
#else
        public static DateTime Now { get { return DateTime.Now; } }
#endif
        public static DateTime Today { get { return Now.Date; } }
    }

    static class Dates
    {
        static readonly CultureInfo Ko = CultureInfo.GetCultureInfo("ko-KR");
        public static string Key(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static DateTime Parse(string s) { return DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string Stamp(DateTime d) { return d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture); }
        public static string Long(DateTime d) { return d.ToString("M월 d일 dddd", Ko); }
        /// 실제 오늘 기준: D-7, D-Day, D+1
        public static string DDay(string due) { int n = DaysLeft(due); return n == 0 ? "D-Day" : n > 0 ? "D-" + n : "D+" + -n; }
        public static int DaysLeft(string due) { return (int)(Parse(due) - Clock.Today).TotalDays; }
        /// 가까운 날짜는 연도를 빼고 보여준다.
        public static string Short(DateTime d)
        {
            return Math.Abs((d - Clock.Today).TotalDays) < 300 ? d.ToString("M월 d일", Ko) : d.ToString("yyyy년 M월 d일", Ko);
        }
    }
}
