using System.Windows.Forms;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;

namespace Jahreskalender
{
    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            return Val(s, ref i);
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                i++;
                var d = new Dictionary<string, object>();
                Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (i < s.Length)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    i++;
                    d[k] = Val(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; break; }
                }
                return d;
            }
            if (c == '[')
            {
                i++;
                var l = new List<object>();
                Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (i < s.Length)
                {
                    l.Add(Val(s, ref i));
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; break; }
                }
                return l;
            }
            if (c == '"') return Str(s, ref i);
            if (c == 't') { i += 4; return (object)true; }
            if (c == 'f') { i += 5; return (object)false; }
            if (c == 'n') { i += 4; return null; }
            int st = i;
            while (i < s.Length && "-+.eE0123456789".IndexOf(s[i]) >= 0) i++;
            string num = s.Substring(st, i - st);
            if (num.IndexOf('.') >= 0 || num.IndexOf('e') >= 0 || num.IndexOf('E') >= 0)
                return double.Parse(num, CultureInfo.InvariantCulture);
            return long.Parse(num, CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            i++;
            var sb = new StringBuilder();
            while (i < s.Length && s[i] != '"')
            {
                char ch = s[i];
                if (ch == '\\')
                {
                    i++;
                    if (i >= s.Length) break;
                    char e = s[i];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 < s.Length)
                            {
                                sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16));
                                i += 4;
                            }
                            break;
                    }
                }
                else sb.Append(ch);
                i++;
            }
            i++;
            return sb.ToString();
        }

        public static string Esc(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }

    static class Holidays
    {
        static readonly Dictionary<int, HashSet<DateTime>> Cache = new Dictionary<int, HashSet<DateTime>>();

        static DateTime Easter(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100;
            int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int mo = (h + l - 7 * m + 114) / 31;
            int da = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(y, mo, da);
        }

        public static bool IsHoliday(DateTime d)
        {
            HashSet<DateTime> set;
            if (!Cache.TryGetValue(d.Year, out set))
            {
                set = new HashSet<DateTime>();
                var e = Easter(d.Year);
                int y = d.Year;
                set.Add(new DateTime(y, 1, 1));      // Neujahr
                set.Add(e.AddDays(-2));              // Karfreitag
                set.Add(e.AddDays(1));               // Ostermontag
                set.Add(new DateTime(y, 5, 1));      // Tag der Arbeit
                set.Add(e.AddDays(39));              // Christi Himmelfahrt
                set.Add(e.AddDays(50));              // Pfingstmontag
                set.Add(new DateTime(y, 10, 3));     // Tag der Deutschen Einheit
                set.Add(new DateTime(y, 10, 31));    // Reformationstag
                set.Add(new DateTime(y, 12, 25));    // 1. Weihnachtstag
                set.Add(new DateTime(y, 12, 26));    // 2. Weihnachtstag
                Cache[d.Year] = set;
            }
            return set.Contains(d.Date);
        }

        public static string Abbrev(DateTime d)
        {
            if (!IsHoliday(d)) return null;
            var e = Easter(d.Year);
            if (d == new DateTime(d.Year, 1, 1)) return "NEU";
            if (d == e.AddDays(-2)) return "KAR";
            if (d == e.AddDays(1)) return "OST";
            if (d == new DateTime(d.Year, 5, 1)) return "MAI";
            if (d == e.AddDays(39)) return "HIM";
            if (d == e.AddDays(50)) return "PFI";
            if (d == new DateTime(d.Year, 10, 3)) return "EIN";
            if (d == new DateTime(d.Year, 10, 31)) return "REF";
            if (d == new DateTime(d.Year, 12, 25)) return "WEI";
            if (d == new DateTime(d.Year, 12, 26)) return "ZWE";
            return null;
        }
    }

    class DateDialog : Form
    {
        public DateTime Selected;

        public DateDialog(DateTime init)
        {
            Text = "Ende w\u00E4hlen";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            var mc = new MonthCalendar { MaxSelectionCount = 1 };
            mc.SelectionStart = init;
            mc.DateSelected += (s, e) => { Selected = e.Start; DialogResult = DialogResult.OK; };
            Controls.Add(mc);
            ClientSize = new Size(250, 175);
        }
    }

    class TextDialog : Form
    {
        readonly TextBox tb;
        readonly Timer t;

        public event Action<string> Changed;

        public TextDialog(string title, string text, Font f, bool dark)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 200);
            tb = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                Font = f,
                ScrollBars = ScrollBars.Vertical,
                Text = text,
                BackColor = dark ? Color.Black : Color.White,
                ForeColor = dark ? Color.White : Color.Black
            };
            Controls.Add(tb);
            t = new Timer { Interval = 400 };
            t.Tick += (s, e) => { t.Stop(); Fire(); };
            tb.TextChanged += (s, e) => { t.Stop(); t.Start(); };
            FormClosed += (s, e) => { t.Stop(); Fire(); };
        }

        void Fire()
        {
            if (Changed != null) Changed(tb.Text);
        }
    }

    class PalettePanel : Control
    {
        public static readonly int[] Muted = new int[]
        {
            unchecked((int)0xFF8B0000), unchecked((int)0xFFB5493A), unchecked((int)0xFFC97B63), unchecked((int)0xFFD9A08C), unchecked((int)0xFF7A6A53), unchecked((int)0xFF9C8B6E), unchecked((int)0xFF6B705C), unchecked((int)0xFF4F5D42),
            unchecked((int)0xFF2E5339), unchecked((int)0xFF4E7A51), unchecked((int)0xFF86A97C), unchecked((int)0xFFA9C5A0), unchecked((int)0xFF1F4E5F), unchecked((int)0xFF3D7080), unchecked((int)0xFF6C9AA8), unchecked((int)0xFFA3C1CB),
            unchecked((int)0xFF2C3E70), unchecked((int)0xFF46598C), unchecked((int)0xFF6C7FB3), unchecked((int)0xFF9BA7CE), unchecked((int)0xFF5B3A6E), unchecked((int)0xFF7D5E90), unchecked((int)0xFFA584B8), unchecked((int)0xFFC7A9D4),
            unchecked((int)0xFF6E2231), unchecked((int)0xFF94455A), unchecked((int)0xFFB27485), unchecked((int)0xFFD0A3AF), unchecked((int)0xFF5C4A32), unchecked((int)0xFF8A744C), unchecked((int)0xFFB39B6B), unchecked((int)0xFFD6C49A)
        };

        const int Cols = 8, Rows = 4;

        public event Action<int> Pick;

        readonly int Sq, Cell, Pad;

        public PalettePanel(float scale)
        {
            Cell = (int)Math.Round(14 * scale);
            Pad = (int)Math.Round(4 * scale);
            Sq = (int)Math.Round(10 * scale);
            Width = Pad + Cols * Cell + Pad;
            Height = Pad + Rows * Cell + Pad;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.Clear(BackColor);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    using (var b = new SolidBrush(Color.FromArgb(Muted[r * Cols + c])))
                        g.FillRectangle(b, Pad + c * Cell, Pad + r * Cell, Sq, Sq);
                }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int c = (e.X - Pad) / Cell, r = (e.Y - Pad) / Cell;
            if (c >= 0 && c < Cols && r >= 0 && r < Rows && Pick != null)
                Pick(Muted[r * Cols + c]);
        }
    }
}
