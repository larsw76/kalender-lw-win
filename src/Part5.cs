using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Jahreskalender
{
    public class MainForm : Form
    {
        readonly Bar bar = new Bar();
        readonly CalendarGrid grid = new CalendarGrid();
        readonly Store store;
        readonly FontFamily fam;
        int year;
        bool half;

        int px(int v)
        {
            return (int)Math.Round(v * DeviceDpi / 96f);
        }

        public MainForm()
        {
            store = Store.Load();
            year = DateTime.Today.Year;
            Text = "Jahreskalender";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds;
            KeyPreview = true;

            fam = PickFamily();
            bar.InitFonts(DeviceDpi / 96f, fam);
            grid.InitFonts(DeviceDpi / 96f, fam);

            grid.store = store;
            grid.owner = this;
            grid.Year = year;

            bar.Year = year;
            bar.Dark = store.Dark;

            bar.Dock = DockStyle.Top;
            bar.Height = px(34);
            grid.Dock = DockStyle.Fill;

            Controls.Add(grid);
            Controls.Add(bar);

            bar.PrevYear += () => ShiftYear(-1);
            bar.NextYear += () => ShiftYear(1);
            bar.ToggleDark += ToggleDark;
            bar.ToggleHalf += ToggleHalfScreen;
            bar.Import += ImportCsv;
            bar.Export += ExportCsv;
            bar.CloseReq += Close;

            FormClosed += (s, e) => store.Save();

            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                var st = asm.GetManifestResourceStream("Jahreskalender.icon.ico");
                if (st != null)
                {
                    Icon = new Icon(st);
                    st.Dispose();
                }
            }
            catch { }
        }

        static FontFamily PickFamily()
        {
            string[] prefs = { "Bahnschrift", "Arial Narrow", "Franklin Gothic Medium", "Segoe UI" };
            try
            {
                using (var fc = new InstalledFontCollection())
                {
                    var names = fc.Families.Select(f => f.Name).ToArray();
                    foreach (var p in prefs)
                        foreach (var n in names)
                            if (string.Equals(n, p, StringComparison.OrdinalIgnoreCase))
                                return new FontFamily(n);
                }
            }
            catch { }
            return FontFamily.GenericSansSerif;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == (Keys.Left | Keys.Control)) { ShiftYear(-1); return true; }
            if (k == (Keys.Right | Keys.Control)) { ShiftYear(1); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        void ShiftYear(int delta)
        {
            grid.CommitEdit();
            year += delta;
            grid.PendingStart = null;
            grid.Year = year;
            bar.Year = year;
            bar.Invalidate();
            grid.Invalidate();
        }

        void ToggleHalfScreen()
        {
            grid.CommitEdit();
            if (!half)
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                half = true;
                bar.Half = true;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = new Rectangle(wa.Right - wa.Width / 2, wa.Top,
                    wa.Width / 2, wa.Height);
            }
            else
            {
                half = false;
                bar.Half = false;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
                Bounds = Screen.PrimaryScreen.Bounds;
            }
            bar.Invalidate();
            grid.Invalidate();
        }

        void ToggleDark()
        {
            grid.CommitEdit();
            store.Dark = !store.Dark;
            bar.Dark = store.Dark;
            bar.Invalidate();
            grid.Invalidate();
            Touch();
        }

        public void Touch()
        {
            store.Save();
            grid.Invalidate();
        }

        public void VacClick(DateTime d)
        {
            DateTime? pending = grid.PendingStart;
            if (!pending.HasValue)
            {
                grid.PendingStart = d;
                grid.Invalidate();
                return;
            }
            var s = pending.Value;
            grid.PendingStart = null;
            var a = s <= d ? s : d;
            var b = s <= d ? d : s;
            store.Vacs.RemoveAll(v => v.Start == a && v.End == b);
            store.Vacs.Add(new Vac { Start = a, End = b });
            Touch();
        }

        public void VacDelete(DateTime start)
        {
            int n = store.Vacs.RemoveAll(v => v.Start == start);
            if (n > 0) Touch();
        }

        public void ShowEntryMenu(DateTime d, int row, Point screenPos)
        {
            var menu = new ContextMenuStrip { Font = new Font(fam, px(10), FontStyle.Regular, GraphicsUnit.Pixel) };
            var pal = new PalettePanel(DeviceDpi / 96f);
            pal.BackColor = store.Dark ? Color.Black : Color.White;
            pal.Pick += c => { menu.Close(); SetColor(d, row, c); };
            var host = new ToolStripControlHost(pal) { Margin = new Padding(3) };
            menu.Items.Add(host);
            menu.Items.Add("Ende w\u00E4hlen", null, (s, e) => { menu.Close(); PickEnd(d, row); });
            menu.Items.Add("Reihe l\u00F6schen", null, (s, e) => { menu.Close(); DelRow(d, row); });
            menu.Show(screenPos);
        }

        public void SetColor(DateTime d, int row, int argb)
        {
            var en = store.Get(d, row);
            en.Color = argb;
            if (!en.End.HasValue) en.End = d;
            Touch();
        }

        public void PickEnd(DateTime d, int row)
        {
            var en = store.Get(d, row);
            if (!en.Color.HasValue)
            {
                en.Color = PalettePanel.Muted[17];
                if (!en.End.HasValue) en.End = d;
            }
            using (var dlg = new DateDialog(en.End ?? d))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    en.End = dlg.Selected;
                    Touch();
                }
            }
        }

        public void DelRow(DateTime d, int row)
        {
            var en = store.Find(d, row);
            if (en == null) return;
            en.Text = "";
            en.Color = null;
            en.End = null;
            Touch();
        }

        public void OpenModal(DateTime d, int row)
        {
            grid.CommitEdit();
            var en = store.Get(d, row);
            using (var dlg = new TextDialog(
                d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + "  \u00B7  Zeile " + (row + 1),
                en.Text, new Font(fam, px(11), FontStyle.Regular, GraphicsUnit.Pixel), store.Dark))
            {
                dlg.Changed += t => { en.Text = t; Touch(); };
                dlg.ShowDialog(this);
            }
        }

        static readonly string[] DateFormats =
        {
            "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "yyyy/MM/dd", "dd.MM.yy", "d.M.yy", "yyyyMMdd"
        };

        static bool TryParseDate(string s, out DateTime d)
        {
            d = DateTime.MinValue;
            s = s.Trim().Trim('"').Trim();
            foreach (var f in DateFormats)
                if (DateTime.TryParseExact(s, f, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    return true;
            return DateTime.TryParse(s, CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out d);
        }

        static bool TryParseDateStrict(string s, out DateTime d)
        {
            d = DateTime.MinValue;
            s = s.Trim().Trim('"').Trim();
            foreach (var f in DateFormats)
                if (DateTime.TryParseExact(s, f, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    return true;
            return false;
        }

        static bool TryParseRange(string s, out DateTime a, out DateTime b)
        {
            a = DateTime.MinValue;
            b = DateTime.MinValue;
            s = s.Trim().Trim('"').Trim();
            if (s.IndexOf('-') < 0) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '-') continue;
                DateTime l, r;
                if (TryParseDateStrict(s.Substring(0, i), out l) && TryParseDateStrict(s.Substring(i + 1), out r))
                {
                    a = l;
                    b = r;
                    return true;
                }
            }
            return false;
        }

        static void CountYear(Dictionary<int, int> years, int y)
        {
            int n;
            years.TryGetValue(y, out n);
            years[y] = n + 1;
        }

        static void AssignEntry(Store store, DateTime d, string title, int? color, DateTime? end)
        {
            var e0 = store.Find(d, 0);
            var e1 = store.Find(d, 1);
            int target;
            if (e0 == null || (string.IsNullOrEmpty(e0.Text) && !e0.Color.HasValue))
                target = 0;
            else if (e1 == null || (string.IsNullOrEmpty(e1.Text) && !e1.Color.HasValue))
                target = 1;
            else target = 1;
            var en = store.Get(d, target);
            if (target == 1 && e1 != null && !string.IsNullOrEmpty(e1.Text))
                en.Text = e1.Text + " \u00B7 " + title;
            else
                en.Text = title;
            if (color.HasValue)
            {
                en.Color = color;
                en.End = end;
            }
        }

        static string CsvEsc(string s)
        {
            if (s.IndexOf(';') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        void ImportCsv()
        {
            grid.CommitEdit();
            using (var ofd = new OpenFileDialog
            {
                Title = "Termine importieren (CSV)",
                Filter = "CSV-Dateien (*.csv;*.txt)|*.csv;*.txt|Alle Dateien|*.*"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                int imported = 0, skipped = 0, rangeIdx = 0;
                var years = new Dictionary<int, int>();
                try
                {
                    var lines = File.ReadAllLines(ofd.FileName);
                    foreach (var raw in lines)
                    {
                        var line = raw.Trim().TrimStart('\uFEFF');
                        if (line.Length == 0) continue;
                        int idx = line.IndexOfAny(new[] { ';', '\t', ',' });
                        if (idx <= 0) { skipped++; continue; }
                        var dateField = line.Substring(0, idx);
                        var title = line.Substring(idx + 1).Trim();
                        if (title.Length >= 2 && title[0] == '"' && title[title.Length - 1] == '"')
                            title = title.Substring(1, title.Length - 2).Replace("\"\"", "\"");
                        if (title.Length == 0) { skipped++; continue; }

                        DateTime d, d2;
                        if (TryParseDate(dateField, out d))
                        {
                            if (string.Equals(title, "Urlaub", StringComparison.OrdinalIgnoreCase))
                            {
                                store.Vacs.RemoveAll(v => v.Start == d && v.End == d);
                                store.Vacs.Add(new Vac { Start = d, End = d });
                                imported++;
                                CountYear(years, d.Year);
                            }
                            else
                            {
                                AssignEntry(store, d, title, null, null);
                                imported++;
                                CountYear(years, d.Year);
                            }
                        }
                        else if (TryParseRange(dateField, out d, out d2))
                        {
                            if (d2 < d) { var t = d; d = d2; d2 = t; }
                            if (string.Equals(title, "Urlaub", StringComparison.OrdinalIgnoreCase))
                            {
                                store.Vacs.RemoveAll(v => v.Start == d && v.End == d2);
                                store.Vacs.Add(new Vac { Start = d, End = d2 });
                                imported++;
                                for (var dv = d; dv <= d2; dv = dv.AddDays(1))
                                    CountYear(years, dv.Year);
                            }
                            else
                            {
                                int argb = PalettePanel.Muted[(rangeIdx * 5) % PalettePanel.Muted.Length];
                                rangeIdx++;
                                AssignEntry(store, d, title, argb, d2);
                                imported++;
                                for (var dt = d; dt <= d2; dt = dt.AddDays(1))
                                    CountYear(years, dt.Year);
                            }
                        }
                        else { skipped++; continue; }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Import fehlgeschlagen:\n" + ex.Message,
                        "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var yl = new List<int>(years.Keys);
                yl.Sort();
                int best = year, bestN = -1;
                foreach (var kv in years)
                    if (kv.Value > bestN) { bestN = kv.Value; best = kv.Key; }
                if (yl.Count > 0 && best != year)
                {
                    grid.CommitEdit();
                    year = best;
                    grid.PendingStart = null;
                    grid.Year = year;
                    bar.Year = year;
                    bar.Invalidate();
                }
                Touch();
                string yTxt = yl.Count == 0 ? ""
                    : " (" + (yl.Count == 1 ? "Jahr " : "Jahre ") +
                      string.Join(", ", yl) + ")";
                MessageBox.Show(this, imported + " Termin(e) importiert" + yTxt +
                    (skipped > 0 ? ", " + skipped + " Zeile(n) \u00FCbersprungen." : "."),
                    "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void ExportCsv()
        {
            grid.CommitEdit();
            using (var sfd = new SaveFileDialog
            {
                Title = "Termine exportieren (CSV)",
                Filter = "CSV-Datei (*.csv)|*.csv",
                FileName = "termine_" + year + ".csv"
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                var sb = new StringBuilder();
                sb.Append("Datum;Titel\r\n");
                int count = 0;
                foreach (var en in store.Entries
                    .Where(e => !string.IsNullOrEmpty(e.Text))
                    .OrderBy(e => e.Date).ThenBy(e => e.Row))
                {
                    if (en.Color.HasValue && en.End.HasValue && en.End.Value > en.Date)
                    {
                        sb.Append(en.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))
                          .Append('-')
                          .Append(en.End.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))
                          .Append(';');
                    }
                    else
                    {
                        sb.Append(en.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))
                          .Append(';');
                    }
                    sb.Append(CsvEsc(en.Text))
                      .Append("\r\n");
                    count++;
                }
                try
                {
                    File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Export fehlgeschlagen:\n" + ex.Message,
                        "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                MessageBox.Show(this, count + " Termin(e) exportiert.",
                    "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
