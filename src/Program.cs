using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Jahreskalender
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class Entry
    {
        public DateTime Date;
        public int Row;            // 0 oder 1
        public string Text = "";
        public int? Color;         // ARGB oder null
        public DateTime? End;      // Ende der farbigen Randmarkierung
    }

    public class Vac
    {
        public DateTime Start;
        public DateTime End;
    }

    public class Store
    {
        public bool Dark;
        public List<Entry> Entries = new List<Entry>();
        public List<Vac> Vacs = new List<Vac>();

        static string Dir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Jahreskalender");
        }

        static string DataPath()
        {
            return Path.Combine(Dir(), "kalender.json");
        }

        static string ISO(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public Entry Find(DateTime d, int r)
        {
            foreach (var e in Entries)
                if (e.Date == d && e.Row == r) return e;
            return null;
        }

        public Entry Get(DateTime d, int r)
        {
            var e = Find(d, r);
            if (e == null)
            {
                e = new Entry { Date = d, Row = r };
                Entries.Add(e);
            }
            return e;
        }

        public void Prune()
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                var e = Entries[i];
                if (string.IsNullOrEmpty(e.Text) && !e.Color.HasValue)
                    Entries.RemoveAt(i);
            }
        }

        public void Save()
        {
            Prune();
            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"dark\":").Append(Dark ? "true" : "false");
            sb.Append(",\"vacs\":[");
            bool first = true;
            foreach (var v in Vacs)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"s\":\"").Append(ISO(v.Start)).Append("\",\"e\":\"").Append(ISO(v.End)).Append("\"}");
            }
            sb.Append("],\"entries\":[");
            first = true;
            foreach (var en in Entries)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"d\":\"").Append(ISO(en.Date)).Append("\",\"r\":").Append(en.Row);
                sb.Append(",\"t\":\"").Append(Json.Esc(en.Text ?? "")).Append("\"");
                sb.Append(",\"c\":").Append(en.Color.HasValue ? en.Color.Value.ToString(CultureInfo.InvariantCulture) : "null");
                sb.Append(",\"e\":").Append(en.End.HasValue ? "\"" + ISO(en.End.Value) + "\"" : "null");
                sb.Append("}");
            }
            sb.Append("]}");
            try
            {
                Directory.CreateDirectory(Dir());
                File.WriteAllText(DataPath(), sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static Store Load()
        {
            var s = new Store();
            try
            {
                var p = DataPath();
                if (File.Exists(p))
                {
                    var d = Json.Parse(File.ReadAllText(p)) as Dictionary<string, object>;
                    if (d != null)
                    {
                        if (d.ContainsKey("dark")) s.Dark = Equals(d["dark"], true);
                        var vacs = GetList(d, "vacs");
                        if (vacs != null)
                            foreach (var o in vacs)
                            {
                                var v = o as Dictionary<string, object>;
                                if (v == null) continue;
                                DateTime ds, de;
                                if (TryGetDate(v, "s", out ds) && TryGetDate(v, "e", out de))
                                    s.Vacs.Add(new Vac { Start = ds, End = de });
                            }
                        var ents = GetList(d, "entries");
                        if (ents != null)
                            foreach (var o in ents)
                            {
                                var v = o as Dictionary<string, object>;
                                if (v == null) continue;
                                DateTime dd;
                                if (!TryGetDate(v, "d", out dd)) continue;
                                var en = new Entry
                                {
                                    Date = dd,
                                    Row = GetInt(v, "r"),
                                    Text = GetStr(v, "t")
                                };
                                object cobj;
                                if (v.TryGetValue("c", out cobj) && cobj is long) en.Color = (int)(long)cobj;
                                DateTime ee;
                                if (TryGetDate(v, "e", out ee)) en.End = ee;
                                s.Entries.Add(en);
                            }
                    }
                }
                CleanupRanges(s);
            }
            catch { }
            return s;
        }

        static void CleanupRanges(Store s)
        {
            foreach (var en in s.Entries)
            {
                if (!en.Color.HasValue || !en.End.HasValue) continue;
                if (en.End.Value <= en.Date) continue;
                for (int i = s.Entries.Count - 1; i >= 0; i--)
                {
                    var o = s.Entries[i];
                    if (o.Color.HasValue || o.Text != en.Text) continue;
                    if (o.Date <= en.Date || o.Date > en.End.Value) continue;
                    o.Text = "";
                }
            }
        }

        static List<object> GetList(Dictionary<string, object> d, string k)
        {
            object o;
            return d.TryGetValue(k, out o) ? o as List<object> : null;
        }

        static int GetInt(Dictionary<string, object> d, string k)
        {
            object o;
            if (d.TryGetValue(k, out o) && o is long) return (int)(long)o;
            return 0;
        }

        static string GetStr(Dictionary<string, object> d, string k)
        {
            object o;
            return d.TryGetValue(k, out o) ? o as string : "";
        }

        static bool TryGetDate(Dictionary<string, object> d, string k, out DateTime dt)
        {
            dt = DateTime.MinValue;
            object o;
            if (!d.TryGetValue(k, out o)) return false;
            var s = o as string;
            if (string.IsNullOrEmpty(s)) return false;
            return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out dt);
        }
    }
}
