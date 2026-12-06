using System;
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
            bar.Import += ImportCsv;
            bar.Export += ExportCsv;
            bar.CloseReq += Close;

            FormClosed += (s, e) => store.Save();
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
            menu.Items.Add("reihe l\u00F6schen", null, (s, e) => { menu.Close(); DelRow(d, row); });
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
                int imported = 0, skipped = 0;
                try
                {
                    var lines = File.ReadAllLines(ofd.FileName);
                    foreach (var raw in lines)
                    {
                        var line = raw.Trim().TrimStart('\uFEFF');
                        if (line.Length == 0) continue;
                        int idx = line.IndexOfAny(new[] { ';', '\t', ',' });
                        if (idx <= 0) { skipped++; continue; }
                        DateTime d;
                        if (!TryParseDate(line.Substring(0, idx), out d)) { skipped++; continue; }
                        var title = line.Substring(idx + 1).Trim();
                        if (title.Length >= 2 && title[0] == '"' && title[title.Length - 1] == '"')
                            title = title.Substring(1, title.Length - 2).Replace("\"\"", "\"");
                        if (title.Length == 0) { skipped++; continue; }

                        var e0 = store.Find(d, 0);
                        var e1 = store.Find(d, 1);
                        if (e0 == null || (string.IsNullOrEmpty(e0.Text) && !e0.Color.HasValue))
                            store.Get(d, 0).Text = title;
                        else if (e1 == null || (string.IsNullOrEmpty(e1.Text) && !e1.Color.HasValue))
                            store.Get(d, 1).Text = title;
                        else
                            store.Get(d, 1).Text = (e1.Text ?? "") + " \u00B7 " + title;
                        imported++;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Import fehlgeschlagen:\n" + ex.Message,
                        "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Touch();
                MessageBox.Show(this, imported + " Termin(e) importiert" +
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
                    sb.Append(en.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))
                      .Append(';')
                      .Append(CsvEsc(en.Text))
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
