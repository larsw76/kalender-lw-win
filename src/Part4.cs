using System.Collections.Generic;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Jahreskalender
{
    class CalendarGrid : Control
    {
        public int Year;
        public Store store;
        public MainForm owner;
        public DateTime? PendingStart;

        public float S = 1f;
        Font f9, f8, fM;

        TextBox editBox;
        DateTime editDate;
        int editRow;

        static readonly string[] MonthNames =
        {
            "Januar", "Februar", "M\u00E4rz", "April", "Mai", "Juni",
            "Juli", "August", "September", "Oktober", "November", "Dezember"
        };

        int px(int v) { return (int)Math.Round(v * S); }

        public CalendarGrid()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void InitFonts(float scale, FontFamily fam)
        {
            S = scale;
            f9 = new Font(fam, px(9), FontStyle.Regular, GraphicsUnit.Pixel);
            f8 = new Font(fam, px(8), FontStyle.Regular, GraphicsUnit.Pixel);
            fM = new Font(fam, px(10), FontStyle.Bold, GraphicsUnit.Pixel);
        }

        static int IsoWeek(DateTime d)
        {
            int dow = (int)d.DayOfWeek;
            if (dow == 0) dow = 7;
            DateTime thu = d.AddDays(4 - dow);
            return CultureInfo.InvariantCulture.Calendar
                .GetWeekOfYear(thu, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        }

        int HeaderH() { return px(20); }

        int RowH() { return Math.Max(px(13), (Height - HeaderH()) / 31); }

        int ColW() { return Math.Max(px(60), Width / 12); }

        Rectangle CellRect(int m, int d)
        {
            int cw = ColW();
            int x = m * cw;
            int w = (m == 11) ? Width - x : cw;
            int y = HeaderH() + (d - 1) * RowH();
            int h = (d == 31) ? Height - y : RowH();
            return new Rectangle(x, y, w, h);
        }

        int LeftZone() { return px(22); }

        Rectangle LineRect(Rectangle cell, int row)
        {
            int lineH = (cell.Height - px(4)) / 2;
            return new Rectangle(cell.X + LeftZone() + px(4), cell.Y + px(2) + row * lineH,
                cell.Width - LeftZone() - px(8), lineH);
        }

        struct Hit
        {
            public int Kind;   // 0 nichts, 1 Zahlenzone, 2 Zeile
            public int Month, Day, Row;
        }

        Hit HitTest(Point p)
        {
            var h = new Hit { Kind = 0 };
            if (p.Y < HeaderH()) return h;
            int rowH = RowH();
            int d = (p.Y - HeaderH()) / rowH + 1;
            if (d > 31) d = 31;
            int cw = ColW();
            int m = p.X / cw;
            if (m > 11) m = 11;
            int x = m * cw;
            int w = (m == 11) ? Width - x : cw;
            if (p.X < x || p.X >= x + w) return h;
            if (d > DateTime.DaysInMonth(Year, m + 1)) return h;
            h.Month = m;
            h.Day = d;
            var cell = CellRect(m, d);
            if (p.X < cell.X + LeftZone())
            {
                h.Kind = 1;
                return h;
            }
            h.Kind = 2;
            int lineH = (cell.Height - px(4)) / 2;
            if (lineH < 1) return h;
            int r = (p.Y - (cell.Y + px(2))) / lineH;
            h.Row = Math.Max(0, Math.Min(1, r));
            return h;
        }

        Color ColBg() { return store.Dark ? Color.Black : Color.White; }
        Color ColLine() { return store.Dark ? Color.FromArgb(0x33, 0x33, 0x33) : Color.FromArgb(0xDD, 0xDD, 0xDD); }
        Color ColText() { return store.Dark ? Color.White : Color.Black; }
        Color ColHl() { return store.Dark ? Color.FromArgb(0x33, 0x33, 0x33) : Color.FromArgb(0xDD, 0xDD, 0xDD); }
        Color ColDay() { return store.Dark ? Color.FromArgb(0x8A, 0xB4, 0xF8) : Color.FromArgb(0x0B, 0x57, 0xD0); }
        Color ColKw() { return store.Dark ? Color.FromArgb(0xFF, 0x7A, 0xC6) : Color.FromArgb(0xE5, 0x39, 0x9B); }
        Color ColVac() { return store.Dark ? Color.FromArgb(0xFF, 0x5C, 0xAA) : Color.FromArgb(0xFF, 0x2F, 0x92); }
        Color ColArrow() { return store.Dark ? Color.FromArgb(0x99, 0x99, 0x99) : Color.FromArgb(0x88, 0x88, 0x88); }
        Color ColHoliday() { return store.Dark ? Color.FromArgb(0xFF, 0x52, 0x52) : Color.FromArgb(0xC6, 0x28, 0x28); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (store == null) return;
            var g = e.Graphics;
            g.Clear(ColBg());

            var hlBrush = new SolidBrush(ColHl());
            var linePen = new Pen(ColLine());
            var kwBrush = new SolidBrush(ColKw());
            var textBrush = new SolidBrush(ColText());
            var arrowBrush = new SolidBrush(ColArrow());
            var vacBrush = new SolidBrush(ColVac());

            try
            {
                int cw = ColW();
                for (int m = 0; m < 12; m++)
                {
                    int x = m * cw;
                    int w = (m == 11) ? Width - x : cw;
                    TextRenderer.DrawText(g, MonthNames[m], fM, new Rectangle(x, 0, w, HeaderH()),
                        ColText(), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
                g.DrawLine(linePen, 0, HeaderH(), Width, HeaderH());
                g.DrawLine(linePen, 0, 0, Width, 0);
                for (int m = 0; m < 12; m++)
                    g.DrawLine(linePen, m * cw, 0, m * cw, HeaderH());
                g.DrawLine(linePen, Width - 1, 0, Width - 1, HeaderH());

                for (int m = 0; m < 12; m++)
                {
                    int dim = DateTime.DaysInMonth(Year, m + 1);
                    int prevDim = (m == 0) ? 31 : DateTime.DaysInMonth(Year, m);
                    for (int d = 1; d <= dim; d++)
                    {
                        var cell = CellRect(m, d);
                        var date = new DateTime(Year, m + 1, d);
                        bool we = date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
                        if (we || Holidays.IsHoliday(date))
                            g.FillRectangle(hlBrush, cell);

                        g.DrawLine(linePen, cell.X, cell.Bottom - 1, cell.Right - 1, cell.Bottom - 1);
                        g.DrawLine(linePen, cell.Right - 1, cell.Y, cell.Right - 1, cell.Bottom - 1);
                        if (m == 0 || d > prevDim)
                            g.DrawLine(linePen, cell.X, cell.Y, cell.X, cell.Bottom - 1);

                        TextRenderer.DrawText(g, d.ToString(CultureInfo.InvariantCulture), f9,
                            new Point(cell.X + px(4), cell.Y + px(1)), ColDay(),
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                        if (date.DayOfWeek == DayOfWeek.Monday)
                        {
                            int kw = IsoWeek(date);
                            TextRenderer.DrawText(g, kw.ToString(CultureInfo.InvariantCulture), f8,
                                new Point(cell.X + px(4), cell.Bottom - px(11)), ColKw(),
                                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                        }

                        string left = null;
                        if (date.DayOfWeek == DayOfWeek.Monday)
                            left = IsoWeek(date).ToString(CultureInfo.InvariantCulture);
                        string hAbb = Holidays.Abbrev(date);
                        if (hAbb != null)
                            left = (left == null) ? hAbb : left + " " + hAbb;
                        if (left != null)
                            TextRenderer.DrawText(g, left, f8,
                                new Point(cell.X + px(4), cell.Bottom - px(11)), ColKw(),
                                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

                        for (int row = 0; row < 2; row++)
                        {
                            var en = store.Find(date, row);
                            if (en == null) continue;
                            var rect = LineRect(cell, row);
                            DrawEntryLine(g, en, rect, textBrush, arrowBrush);
                        }
                    }
                }

                DateTime jan = new DateTime(Year, 1, 1), dec = new DateTime(Year, 12, 31);
                var cellColors = new Dictionary<long, List<int>>();
                foreach (var en in store.Entries)
                {
                    if (!en.Color.HasValue || !en.End.HasValue) continue;
                    DateTime start = en.Date, end = en.End.Value;
                    if (end < start) end = start;
                    if (end < jan || start > dec) continue;
                    if (start < jan) start = jan;
                    if (end > dec) end = dec;
                    for (var dt = start; dt <= end; dt = dt.AddDays(1))
                    {
                        if (dt.Year != Year) continue;
                        int m = dt.Month - 1, d = dt.Day;
                        if (d > DateTime.DaysInMonth(Year, m + 1)) continue;
                        long key = (long)m * 100 + d;
                        List<int> list;
                        if (!cellColors.TryGetValue(key, out list))
                        {
                            list = new List<int>();
                            cellColors[key] = list;
                        }
                        if (!list.Contains(en.Color.Value)) list.Add(en.Color.Value);
                    }
                }
                foreach (var kv in cellColors)
                {
                    int m = (int)(kv.Key / 100), d = (int)(kv.Key % 100);
                    var cell = CellRect(m, d);
                    var cols = kv.Value;
                    cols.Sort();
                    if (cols.Count == 1)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(cols[0])))
                            g.FillRectangle(b, cell.Right - px(2), cell.Y, px(2), cell.Height);
                    }
                    else
                    {
                        int idx = 0;
                        for (int yy = cell.Y; yy < cell.Bottom - 1; yy += px(2))
                        {
                            int hh = Math.Min(px(2), cell.Bottom - 1 - yy);
                            using (var b = new SolidBrush(Color.FromArgb(cols[idx % cols.Count])))
                                g.FillRectangle(b, cell.Right - px(2), yy, px(2), hh);
                            idx++;
                        }
                    }
                }

                DrawVacSpan(g, vacBrush, jan, dec);
                if (PendingStart.HasValue && PendingStart.Value.Year == Year)
                {
                    var ps = PendingStart.Value;
                    var cell = CellRect(ps.Month - 1, ps.Day);
                    for (int yy = cell.Y + 1; yy < cell.Bottom - px(4); yy += px(7))
                        g.FillRectangle(vacBrush, cell.X, yy, px(2), px(4));
                }
            }
            finally
            {
                hlBrush.Dispose();
                linePen.Dispose();
                kwBrush.Dispose();
                textBrush.Dispose();
                arrowBrush.Dispose();
                vacBrush.Dispose();
            }
        }

        void DrawVacSpan(Graphics g, Brush vacBrush, DateTime from, DateTime to)
        {
            foreach (var v in store.Vacs)
            {
                DateTime s = v.Start, en = v.End;
                if (en < s) en = s;
                if (en < from || s > to) continue;
                if (s < from) s = from;
                if (en > to) en = to;
                for (var dt = s; dt <= en; dt = dt.AddDays(1))
                {
                    if (dt.Year != Year) continue;
                    int m = dt.Month - 1, d = dt.Day;
                    if (d > DateTime.DaysInMonth(Year, m + 1)) continue;
                    var cell = CellRect(m, d);
                    for (int yy = cell.Y + 1; yy < cell.Bottom - px(4); yy += px(7))
                        g.FillRectangle(vacBrush, cell.X, yy, px(2), px(4));
                }
            }
        }

        void DrawEntryLine(Graphics g, Entry en, Rectangle rect, Brush textBrush, Brush arrowBrush)
        {
            string txt = (en.Text ?? "").Replace("\r", " ").Replace("\n", " ");
            bool hasColor = en.Color.HasValue;
            int textX = rect.X + (hasColor ? px(9) : 0);
            int avail = rect.Right - textX;

            if (hasColor)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Color.FromArgb(en.Color.Value)))
                    g.FillEllipse(b, rect.X, rect.Y + rect.Height / 2 - px(3), px(6), px(6));
                g.SmoothingMode = SmoothingMode.None;
            }

            if (string.IsNullOrEmpty(txt)) return;

            int textW = TextRenderer.MeasureText(txt, f9).Width;
            bool trunc = textW > avail - px(11);
            int drawW = trunc ? avail - px(11) : avail;
            if (drawW < px(4)) drawW = px(4);
            TextRenderer.DrawText(g, txt, f9, new Rectangle(textX, rect.Y, drawW, rect.Height),
                ColText(), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            if (trunc)
                TextRenderer.DrawText(g, "\u203A", f9, new Point(rect.Right - px(10), rect.Y),
                    ColArrow(), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        bool IsTruncated(Entry en, Rectangle rect)
        {
            if (en == null || string.IsNullOrEmpty(en.Text)) return false;
            string txt = en.Text.Replace("\r", " ").Replace("\n", " ");
            int textX = rect.X + (en.Color.HasValue ? px(9) : 0);
            int avail = rect.Right - textX;
            return TextRenderer.MeasureText(txt, f9).Width > avail - px(11);
        }

        DateTime lastRightNum;
        DateTime lastRightTime;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var h = HitTest(e.Location);
            Cursor = h.Kind == 2 ? Cursors.IBeam : (h.Kind == 1 ? Cursors.Hand : Cursors.Default);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var h = HitTest(e.Location);
            if (h.Kind == 0) return;
            var date = new DateTime(Year, h.Month + 1, h.Day);

            if (h.Kind == 1)
            {
                if (e.Button == MouseButtons.Left)
                {
                    owner.VacClick(date);
                }
                else if (e.Button == MouseButtons.Right)
                {
                    var now = DateTime.UtcNow;
                    if (lastRightNum == date && (now - lastRightTime).TotalMilliseconds < 600)
                    {
                        owner.VacDelete(date);
                        lastRightTime = DateTime.MinValue;
                    }
                    else
                    {
                        lastRightNum = date;
                        lastRightTime = now;
                    }
                }
                return;
            }

            var cell = CellRect(h.Month, h.Day);
            var rect = LineRect(cell, h.Row);

            if (e.Button == MouseButtons.Left)
            {
                var en = store.Find(date, h.Row);
                if (en != null && IsTruncated(en, rect) && e.X >= rect.Right - px(11))
                {
                    owner.OpenModal(date, h.Row);
                }
                else
                {
                    CommitEdit();
                    StartEdit(date, h.Row, rect);
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                owner.ShowEntryMenu(date, h.Row, PointToScreen(e.Location));
            }
        }

        void StartEdit(DateTime date, int row, Rectangle rect)
        {
            if (editBox == null)
            {
                editBox = new TextBox { BorderStyle = BorderStyle.None };
                editBox.LostFocus += (s, e) => CommitEdit();
                editBox.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        CommitEdit();
                        e.SuppressKeyPress = true;
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        HideEdit();
                        e.SuppressKeyPress = true;
                    }
                };
                Controls.Add(editBox);
            }
            var en = store.Get(date, row);
            editDate = date;
            editRow = row;
            editBox.Font = f9;
            editBox.BackColor = ColBg();
            editBox.ForeColor = ColText();
            editBox.Text = en.Text;
            editBox.SetBounds(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2);
            editBox.Visible = true;
            editBox.BringToFront();
            editBox.Focus();
            editBox.SelectAll();
        }

        public void CommitEdit()
        {
            if (editBox == null || !editBox.Visible) return;
            var en = store.Get(editDate, editRow);
            if (en.Text != editBox.Text)
            {
                en.Text = editBox.Text;
                owner.Touch();
            }
            HideEdit();
        }

        void HideEdit()
        {
            if (editBox != null) editBox.Visible = false;
        }
    }
}
