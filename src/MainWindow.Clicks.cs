using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TodoMemo
{
    /// 체크박스의 한 번 클릭(완료)과 더블클릭(중요 표시).
    /// 체크는 화면에 바로 보이고, 저장과 자리 이동은 더블클릭이 아니라는 것이 확실해진 뒤에 한다.
    partial class MainWindow
    {
        class Pending { public Entry E; public bool Done; public int At; }
        readonly Dictionary<string, Pending> pending = new Dictionary<string, Pending>();
        readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        bool stale;
        bool MenuOpen { get { return rows.Any(r => r.El.ContextMenu.IsOpen); } }

        static string BoxKey(Entry e) { return e.Key + "/" + e.Date; }

        CheckBox MakeCheck(Entry e)
        {
            Pending wait;
            bool shown = pending.TryGetValue(BoxKey(e), out wait) ? wait.Done : e.Done;
            // 보이는 상자는 20px 그대로, 눌리는 영역만 32px. 줄 높이(40px) 안이라 위아래 줄과 겹치지 않는다.
            var c = Id(new CheckBox { Style = S("Check"), IsChecked = shown, Width = 32, Height = 32, Focusable = false, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, -5, 0, -5) }, "Check", e.Title);
            RoutedEventHandler click = (s, a) => BoxClick(e, c.IsChecked == true);
            c.Checked += click;
            c.Unchecked += click;
            return c;
        }

        void BoxClick(Entry e, bool shown)
        {
            var key = BoxKey(e);
            int now = Environment.TickCount;
            Pending p;
            if (pending.TryGetValue(key, out p) && now - p.At <= System.Windows.Forms.SystemInformation.DoubleClickTime)
            {
                // 같은 상자를 다시 눌렀다: 첫 클릭은 없던 일로 하고 (상자는 이미 원래 모습) 중요 표시만 바꾼다.
                pending.Remove(key);
                repo.SetStar(e, !e.Star);
                Draw();
                return;
            }
            if (e.Seg != null) HideToast();   // 반복 삭제 되돌리기가 이 체크를 덮지 않게
            pending[key] = new Pending { E = e, Done = shown, At = now };
            settle.Start();
        }

        /// 기다리던 체크를 저장한다. onlyOld 면 더블클릭 시간이 지난 것만.
        void SavePending(bool onlyOld = false)
        {
            int now = Environment.TickCount;
            foreach (var kv in pending.ToList())
            {
                if (onlyOld && now - kv.Value.At <= System.Windows.Forms.SystemInformation.DoubleClickTime) continue;
                pending.Remove(kv.Key);
                if (kv.Value.E.Done != kv.Value.Done)
                {
                    repo.SetDone(kv.Value.E, kv.Value.Done);
                    kv.Value.E.Done = kv.Value.Done;
                }
                stale = true;
            }
        }

        void Settle()
        {
            SavePending(true);
            // 누르거나 끄는 중이거나 다른 상자가 기다리는 동안 줄이 움직이면 엉뚱한 줄을 누르게 된다.
            if (pending.Count > 0 || MenuOpen || drag != null || Mouse.LeftButton == MouseButtonState.Pressed) return;
            settle.Stop();
            if (stale) Draw();
        }

        /// 저장을 마치고 화면을 현재 상태에 맞춘다.
        void Refresh() { SavePending(); Draw(); }
    }
}
