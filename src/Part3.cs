using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Jahreskalender
{
    class Bar : Control
    {
        public int Year;
        public bool Dark;
        public bool Half;
        public float S = 1f;

        public event Action PrevYear, NextYear, ToggleDark, ToggleHalf, Import, Export, CloseReq;

        Font fIcon, fYear, fFall;
        bool hasMdl2 = true;
        int hover = -1;

        Rectangle[] btn;   // 0 prev, 1 next, 2 dark, 3 import, 4 export, 5 half, 6 close
        Rectangle yearRect;

        int px(int v) { return (int)Math.Round(v * S); }

        public void InitFonts(float scale, FontFamily fam)
        {
            S = scale;
            fYear = new Font(fam, px(15), FontStyle.Bold, GraphicsUnit.Pixel);
            fFall = new Font(fam, px(12), FontStyle.Regular, GraphicsUnit.Pixel);
            try
            {
                using (var fc = new InstalledFontCollection())
                {
                    hasMdl2 = fc.Families.Any(f => f.Name == "Segoe MDL2 Assets");
                }
            }
            catch { hasMdl2 = false; }
            fIcon = hasMdl2
                ? new Font("Segoe MDL2 Assets", px(12), FontStyle.Regular, GraphicsUnit.Pixel)
                : fFall;
        }

        public void UpdateLayout()
        {
            btn = new Rectangle[7];
            int bw = px(30), bh = px(24);
            int y = (Height - bh) / 2;
            int x = px(6);
            btn[0] = new Rectangle(x, y, bw, bh); x += bw + px(4);
            yearRect = new Rectangle(x, y, px(74), bh); x += yearRect.Width + px(4);
            btn[1] = new Rectangle(x, y, bw, bh);
            int rx = Width - px(6) - bw;
            btn[6] = new Rectangle(rx, y, bw, bh); rx -= bw + px(4);
            btn[4] = new Rectangle(rx, y, bw, bh); rx -= bw + px(4);
            btn[3] = new Rectangle(rx, y, bw, bh); rx -= bw + px(4);
            btn[5] = new Rectangle(rx, y, bw, bh); rx -= bw + px(4);
            btn[2] = new Rectangle(rx, y, bw, bh);
        }

        string Glyph(int i)
        {
            if (hasMdl2)
            {
                switch (i)
                {
                    case 0: return "\uE76B";
                    case 1: return "\uE76C";
                    case 2: return Dark ? "\uE706" : "\uE708";
                    case 3: return "\uE896";
                    case 4: return "\uE898";
                    case 5: return Half ? "\uE73F" : "\uE740";
                    case 6: return "\uE8BB";
                }
            }
            switch (i)
            {
                case 0: return "<";
                case 1: return ">";
                case 2: return Dark ? "*" : "o";
                case 3: return "v";
                case 4: return "^";
                case 5: return Half ? "\u29C9" : "\u25A1";
                case 6: return "x";
            }
            return "";
        }

        Color Bg() { return Dark ? Color.Black : Color.White; }
        Color Fg() { return Dark ? Color.White : Color.Black; }
        Color LineCol() { return Dark ? Color.FromArgb(0x33, 0x33, 0x33) : Color.FromArgb(0xDD, 0xDD, 0xDD); }

        public Bar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        int Hit(Point p)
        {
            if (btn == null) return -1;
            for (int i = 0; i < btn.Length; i++)
                if (btn[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateLayout();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(e.Location);
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int h = Hit(e.Location);
            if (h == 0 && PrevYear != null) PrevYear();
            if (h == 1 && NextYear != null) NextYear();
            if (h == 2 && ToggleDark != null) ToggleDark();
            if (h == 5 && ToggleHalf != null) ToggleHalf();
            if (h == 3 && Import != null) Import();
            if (h == 4 && Export != null) Export();
            if (h == 6 && CloseReq != null) CloseReq();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (btn == null) UpdateLayout();
            var g = e.Graphics;
            g.Clear(Bg());
            using (var p = new Pen(LineCol()))
                g.DrawLine(p, 0, Height - 1, Width, Height - 1);

            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var b = new SolidBrush(Fg()))
            {
                g.DrawString(Year.ToString(CultureInfo.InvariantCulture), fYear, b, yearRect, sf);
                for (int i = 0; i < btn.Length; i++)
                {
                    bool hov = i == hover;
                    if (i == 6 && hov)
                    {
                        using (var hb = new SolidBrush(Color.FromArgb(0xE8, 0x11, 0x23)))
                            g.FillRectangle(hb, btn[i]);
                        using (var wb = new SolidBrush(Color.White))
                            g.DrawString(Glyph(i), fIcon, wb, btn[i], sf);
                        continue;
                    }
                    if (hov)
                    {
                        using (var hb = new SolidBrush(Dark ? Color.FromArgb(0x26, 0x26, 0x26) : Color.FromArgb(0xF2, 0xF2, 0xF2)))
                            g.FillRectangle(hb, btn[i]);
                    }
                    g.DrawString(Glyph(i), fIcon, b, btn[i], sf);
                }
            }
        }
    }
}
