using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace TodoMemo
{
    class Palette
    {
        public string Id, Name;
        public Color Swatch, Header, Paper, Accent, Text, Muted, Line, Soft, Box;
        public Palette(string id, string name, string swatch, string header, string paper, string accent, string text, string muted, string line, string soft, string box = null)
        {
            Id = id; Name = name;
            Swatch = C(swatch); Header = C(header); Paper = C(paper); Accent = C(accent);
            Text = C(text); Muted = C(muted); Line = C(line); Soft = C(soft);
            Box = C(box ?? accent);   // 체크 안 된 체크박스의 테두리
        }
        public static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    }

    /// 브러시 객체는 그대로 두고 색만 바꾼다. 그래서 바탕색과 투명도가 화면을 다시 만들지 않고 즉시 반영된다.
    static class Theme
    {
        public static readonly Palette[] All =
        {
            new Palette("white",  "흰색", "#F8F8F8", "#F8F8F8", "#F8F8F8", "#3A7EBF", "#2D2D2D", "#666666", "#E2E2E2", "#ECECEC", "#767676"),
            new Palette("yellow", "노랑", "#FFF1C2", "#FFE9A3", "#FFF4CF", "#A87200", "#2E2710", "#6B5E36", "#E2D29A", "#F7E3A6"),
            new Palette("green",  "초록", "#DDF5D8", "#C8EDC0", "#E8F8E4", "#2F7A3B", "#1D2B1F", "#4C6350", "#BEDDB8", "#CFECC8"),
            new Palette("blue",   "파랑", "#D8E8FB", "#C3DCF8", "#E4F0FD", "#1F65AE", "#1B2735", "#4A6078", "#B7CFE8", "#CCE1F8"),
            new Palette("pink",   "분홍", "#FCDDE6", "#FACBD9", "#FEE9EF", "#B03A66", "#33202A", "#76505F", "#EBC2CF", "#F8D3DE"),
            new Palette("gray",   "회색", "#E4E5E8", "#D6D8DC", "#ECEDEF", "#4F5863", "#24272B", "#585E66", "#C9CCD1", "#DADDE2"),
        };

        public static readonly SolidColorBrush
            Header = B(), Paper = B(), PaperSolid = B(), Accent = B(), Text = B(), Muted = B(), Line = B(), Soft = B(), Plate = B(), Box = B(),
            Card = new SolidColorBrush(Colors.White), CardLine = new SolidColorBrush(Palette.C("#D4D4D4")),
            Danger = new SolidColorBrush(Palette.C("#C42B1C"));

        public static Palette Current = All[1];
        public static bool PlateOn;
        public static event Action PlateToggled;

        static SolidColorBrush B() { return new SolidColorBrush(Colors.Transparent); }

        public static void Apply(string id, int transparency)
        {
            var p = Array.Find(All, x => x.Id == id) ?? All[1];
            Current = p;
            double t = Math.Max(0, Math.Min(80, transparency)) / 100.0;
            byte a = (byte)Math.Round(255 * (1 - t));
            Header.Color = Color.FromArgb(a, p.Header.R, p.Header.G, p.Header.B);
            Paper.Color = Color.FromArgb(a, p.Paper.R, p.Paper.G, p.Paper.B);
            PaperSolid.Color = p.Paper;
            Accent.Color = p.Accent;
            Text.Color = p.Text;
            // 투명할수록 흐린 글자를 진하게 해서 복잡한 배경에서도 읽히게 한다.
            Muted.Color = Mix(p.Muted, p.Text, Math.Min(1, t * 2));
            Line.Color = Mix(p.Line, p.Muted, t);
            Soft.Color = p.Soft;
            Box.Color = p.Box == p.Accent ? p.Accent : Mix(p.Box, p.Text, t);
            // 글자 줄 뒤에만 까는 종이색 띠. 바탕만으로는 읽기 어려워지는 35%부터 서서히 진해진다.
            bool on = t > 0.35;
            double cover = 0.65 + 0.2 * (t - 0.35) / 0.45;
            Plate.Color = Color.FromArgb((byte)(on ? 255 * (1 - (1 - cover) / t) : 0), p.Paper.R, p.Paper.G, p.Paper.B);
            if (on != PlateOn) { PlateOn = on; if (PlateToggled != null) PlateToggled(); }
        }

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        /// XAML 스타일이 쓰는 색. WPF 는 리소스로 쓰인 브러시를 잠그므로 사본을 넣고, 색이 달라졌을 때만 바꿔 넣는다.
        public static void Sync(ResourceDictionary res)
        {
            var map = new Dictionary<string, SolidColorBrush> { { "Accent", Accent }, { "Text", Text }, { "Box", Box }, { "Soft", Soft }, { "PaperSolid", PaperSolid }, { "Card", Card }, { "CardLine", CardLine } };
            foreach (var kv in map)
            {
                var old = res[kv.Key] as SolidColorBrush;
                if (old != null && old.Color == kv.Value.Color) continue;
                var b = new SolidColorBrush(kv.Value.Color);
                b.Freeze();
                res[kv.Key] = b;
            }
        }
    }
}
