using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace TodoMemo
{
    /// 종이 위에 놓이는 글자. 바탕이 많이 투명해지면 글자 줄 뒤에 종이색 띠를 깔아 어떤 배경에서도 읽히게 한다.
    class InkText : FrameworkElement
    {
#if TESTHOOKS   // 글꼴이 다른 PC 에서 어떻게 보이는지 확인할 때
        public static readonly FontFamily UiFont = new FontFamily(Environment.GetEnvironmentVariable("TODOMEMO_FONT") ?? "Noto Sans KR, Malgun Gothic, Segoe UI");
        public static readonly FontFamily IconFont = new FontFamily(Environment.GetEnvironmentVariable("TODOMEMO_ICONS") ?? "Segoe Fluent Icons, Segoe MDL2 Assets");
#else
        public static readonly FontFamily UiFont = new FontFamily("Noto Sans KR, Malgun Gothic, Segoe UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
#endif

        string text = "";
        public string Text { get { return text; } set { value = value ?? ""; if (text == value) return; text = value; Reset(); } }
        double size = 14;
        public double Size { get { return size; } set { size = value; Reset(); } }
        FontWeight weight = FontWeights.Normal;
        public FontWeight Weight { get { return weight; } set { if (weight == value) return; weight = value; Reset(); } }
        Brush fill = Theme.Text;
        public Brush Fill { get { return fill; } set { fill = value; Reset(); } }
        public FontFamily Family = UiFont;
        public bool Strike;
        /// 글 끝에 붙는 작은 아이콘 (반복 표시).
        public string Icon;
        /// 제목 앞의 별표와 그 색. 취소선은 긋지 않는다.
        public string Lead;
        public Brush LeadFill;
        public int MaxLines;
        /// 불투명한 카드나 버튼 위에 있으면 false. 띠를 깔지 않는다.
        public bool OnPaper = true;
        public TextAlignment Align = TextAlignment.Left;

        const string Gap = "\u00A0\u2009";
        FormattedText fmt;
        Geometry plate;
        double fmtWidth = -1, need;

        public InkText() { SnapsToDevicePixels = true; }

#if TESTHOOKS
        /// 한 줄로 들어갈 자리가 있는데도 꺾였는지.
        public bool Broken()
        {
            if (fmt == null || text == "" || text.Contains("\n")) return false;
            var one = new FormattedText(text, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight, new Typeface(Family, FontStyles.Normal, weight, FontStretches.Normal), size, fill, null, TextFormattingMode.Ideal, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            return Align != TextAlignment.Left && one.Width < ActualWidth + 2 && (fmt.Height > one.Height * 1.5 || fmt.MaxTextWidth > 0 && fmt.MaxTextWidth < one.Width - 0.001);
        }
#endif

        void Reset() { fmt = null; plate = null; InvalidateMeasure(); InvalidateVisual(); }

        FormattedText Build(double width)
        {
            if (fmt != null && Math.Abs(fmtWidth - width) < 0.01) return fmt;
            var dpi = VisualTreeHelper.GetDpi(this);
            int lead = Lead == null ? 0 : Lead.Length + 1;   // 별표 + 빈칸
            var full = (Lead == null ? "" : Lead + "\u00A0") + text + (Icon == null ? "" : Gap + Icon);
            var f = new FormattedText(full, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight,
                new Typeface(Family, FontStyles.Normal, weight, FontStretches.Normal), size, fill, null,
                TextFormattingMode.Ideal, dpi.PixelsPerDip);
            f.TextAlignment = Align;
            if (Strike) f.SetTextDecorations(TextDecorations.Strikethrough, lead, text.Length);
            if (Lead != null)
            {
                f.SetFontFamily(IconFont, 0, Lead.Length);
                f.SetFontSize(size * 0.9, 0, Lead.Length);
                f.SetForegroundBrush(LeadFill, 0, Lead.Length);
            }
            if (Icon != null)
            {
                f.SetFontFamily(IconFont, lead + text.Length + Gap.Length, Icon.Length);
                f.SetFontSize(size * 0.86, lead + text.Length + Gap.Length, Icon.Length);
                f.SetForegroundBrush(Theme.Muted, lead + text.Length + Gap.Length, Icon.Length);
            }
            if (!double.IsInfinity(width)) f.MaxTextWidth = Math.Max(1, width);
            if (MaxLines > 0) { f.MaxLineCount = MaxLines; f.Trimming = TextTrimming.CharacterEllipsis; }
            fmt = f; fmtWidth = width; plate = null;
            return f;
        }

        /// 화면 픽셀에 맞춰 올린다. 125% 같은 배율에서는 정수로만 올리면 WPF 가 다시 픽셀에 맞추면서 글자보다 좁아질 수 있다.
        double RoundUp(double v)
        {
            double k = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            return Math.Ceiling(Math.Ceiling(v) * k - 0.001) / k;
        }

        protected override Size MeasureOverride(Size available)
        {
            var f = Build(available.Width);
            need = f.WidthIncludingTrailingWhitespace;
            return new Size(Math.Min(available.Width, RoundUp(need)), RoundUp(f.Height));
        }

        protected override Size ArrangeOverride(Size final)
        {
            // 가운데 정렬은 실제 폭에 맞춰야 하고, 왼쪽 정렬은 폭이 줄 때만 다시 계산하면 된다.
            // 반올림 때문에 1픽셀쯤 모자란 것은 줄을 바꿀 이유가 아니므로 글자에 필요한 폭을 그대로 쓴다.
            if (Align != TextAlignment.Left) Build(final.Width < need && final.Width > need - 1 ? need + 0.01 : final.Width);
            else if (final.Width < fmtWidth && fmt != null && fmt.WidthIncludingTrailingWhitespace > final.Width + 0.5)
                Build(final.Width);
            return final;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (fmt == null) Build(double.IsInfinity(fmtWidth) || fmtWidth < 0 ? ActualWidth : fmtWidth);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // 글자 사이 빈 곳도 클릭되게
            if (Theme.PlateOn && OnPaper)
            {
                if (plate == null) plate = BuildPlate();
                dc.DrawGeometry(Theme.Plate, null, plate);
            }
            dc.DrawText(fmt, new Point());
        }

        Geometry BuildPlate()
        {
            var lines = fmt.BuildHighlightGeometry(new Point());
            Geometry all = null;
            if (lines != null)
                foreach (var fig in lines.GetFlattenedPathGeometry().Figures)
                {
                    var r = new PathGeometry(new[] { fig }).Bounds;
                    var one = new RectangleGeometry(new Rect(r.X - 4, r.Y, r.Width + 8, r.Height), 4, 4);
                    all = all == null ? (Geometry)one : Geometry.Combine(all, one, GeometryCombineMode.Union, null);
                }
            all = all ?? Geometry.Empty;
            all.Freeze();
            return all;
        }

        protected override void OnDpiChanged(DpiScale a, DpiScale b) { Reset(); }

        protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }
        class Peer : FrameworkElementAutomationPeer
        {
            public Peer(InkText o) : base(o) { }
            protected override string GetNameCore() { return ((InkText)Owner).Text; }
            protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Text; }
            protected override string GetClassNameCore() { return "InkText"; }
        }
    }
}
