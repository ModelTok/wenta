using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Wenta
{
    public sealed class ZetaCatalog
    {
        public sealed class CatalogEntry
        {
            public string Id;
            public string Type;
            public double[] SizeMinMm;
            public double[] SizeMaxMm;
            public double Zeta;
            public string Source;
            public string Knr;
            public string Notes;

            public CatalogEntry Clone()
            {
                var c = new CatalogEntry();
                c.Id = Id;
                c.Type = Type;
                c.SizeMinMm = SizeMinMm == null ? null : (double[])SizeMinMm.Clone();
                c.SizeMaxMm = SizeMaxMm == null ? null : (double[])SizeMaxMm.Clone();
                c.Zeta = Zeta;
                c.Source = Source;
                c.Knr = Knr;
                c.Notes = Notes;
                return c;
            }
        }

        public const int SchemaVersion = 1;

        public string Name;
        public string Description;
        public int Version = SchemaVersion;
        public readonly List<CatalogEntry> Fittings = new List<CatalogEntry>();

        public readonly List<string> Warnings = new List<string>();

        public static ZetaCatalog Load(string path)
        {
            string json = File.ReadAllText(path);
            return Parse(json, path);
        }

        public static ZetaCatalog Parse(string json, string origin)
        {
            var ser = new JavaScriptSerializer();
            Dictionary<string, object> root;
            try
            {
                root = ser.Deserialize<Dictionary<string, object>>(json);
            }
            catch (Exception ex)
            {
                throw new WentaException("invalid catalog JSON: " + origin + " (" + ex.Message + ")");
            }
            if (root == null)
                throw new WentaException("invalid catalog JSON: " + origin);
            var cat = new ZetaCatalog();
            object v;
            if (root.TryGetValue("name", out v)) cat.Name = v as string;
            if (root.TryGetValue("description", out v)) cat.Description = v as string;
            cat.Version = root.TryGetValue("version", out v)
                ? ParseVersion(v, cat.Name, origin) : 1;
            if (cat.Version > SchemaVersion)
                throw new WentaException(
                    "catalog '" + (cat.Name ?? "?") + "' (" + origin + ") declares version "
                    + cat.Version.ToString(CultureInfo.InvariantCulture)
                    + "; this build supports catalog version "
                    + SchemaVersion.ToString(CultureInfo.InvariantCulture)
                    + " or older");
            var fittings = ValueOrNull(root, "fittings") as System.Collections.ArrayList;
            if (fittings == null)
                throw new WentaException("catalog JSON has no 'fittings' array: " + origin);
            var seen = new HashSet<string>();
            int index = 0;
            foreach (object o in fittings)
            {
                var f = o as Dictionary<string, object>;
                if (f == null)
                    throw new WentaException("catalog " + origin + ": fittings["
                        + index.ToString(CultureInfo.InvariantCulture) + "] is not an object");
                var e = new CatalogEntry();
                e.Id = ValueOrNull(f, "id") as string;
                if (string.IsNullOrEmpty(e.Id))
                    throw new WentaException("catalog " + origin + ": fittings["
                        + index.ToString(CultureInfo.InvariantCulture) + "] has no 'id'");
                if (!seen.Add(e.Id))
                    throw new WentaException("catalog " + origin + ": duplicate fitting id '" + e.Id + "'");
                e.Type = ValueOrNull(f, "type") as string;
                object zeta = ValueOrNull(f, "zeta");
                if (zeta == null || zeta is string || zeta is bool)
                    throw new WentaException("catalog " + origin + ": fitting '" + e.Id + "' has no numeric 'zeta'");
                e.Zeta = Convert.ToDouble(zeta, CultureInfo.InvariantCulture);
                e.Source = ValueOrNull(f, "source") as string;
                e.Knr = ValueOrNull(f, "knr") as string;
                e.Notes = ValueOrNull(f, "notes") as string;
                e.SizeMinMm = ToDoubles(ValueOrNull(f, "size_min_mm"));
                e.SizeMaxMm = ToDoubles(ValueOrNull(f, "size_max_mm"));
                if ((e.SizeMinMm == null) != (e.SizeMaxMm == null))
                    throw new WentaException("catalog " + origin + ": fitting '" + e.Id
                        + "' must give both 'size_min_mm' and 'size_max_mm' or neither");
                if (e.SizeMinMm != null && e.SizeMinMm.Length != e.SizeMaxMm.Length)
                    throw new WentaException("catalog " + origin + ": fitting '" + e.Id
                        + "' has size_min_mm/size_max_mm of different lengths");
                cat.Fittings.Add(e);
                index++;
            }
            return cat;
        }

        public CatalogEntry ById(string id)
        {
            foreach (CatalogEntry e in Fittings)
                if (e.Id == id) return e;
            return null;
        }

        public CatalogEntry Match(string type, double[] sizeMm)
        {
            foreach (CatalogEntry e in Fittings)
            {
                if (e.Type != type) continue;
                if (e.SizeMinMm == null) return e;
                bool ok = true;
                for (int i = 0; i < sizeMm.Length && i < e.SizeMinMm.Length; i++)
                {
                    if (sizeMm[i] < e.SizeMinMm[i] || sizeMm[i] > e.SizeMaxMm[i])
                    { ok = false; break; }
                }
                if (ok) return e;
            }
            return null;
        }

        public double ZetaFor(string type, double[] sizeMm)
        {
            CatalogEntry e = Match(type, sizeMm);
            if (e != null) return e.Zeta;
            return FittingsCorrelationFallback(type, sizeMm);
        }


        public static ZetaCatalog Merge(IList<ZetaCatalog> catalogs)
        {
            if (catalogs == null || catalogs.Count == 0)
                throw new WentaException("Merge needs at least one catalog");
            var merged = new ZetaCatalog();
            var names = new StringBuilder();
            int version = 0;
            var position = new Dictionary<string, int>();
            var owner = new List<ZetaCatalog>();
            for (int c = 0; c < catalogs.Count; c++)
            {
                ZetaCatalog cat = catalogs[c];
                if (cat == null)
                    throw new WentaException("Merge: catalog #"
                        + c.ToString(CultureInfo.InvariantCulture) + " is null");
                if (!string.IsNullOrEmpty(cat.Name))
                {
                    if (names.Length > 0) names.Append('+');
                    names.Append(cat.Name);
                }
                if (cat.Version > version) version = cat.Version;
                foreach (string w in cat.Warnings) merged.Warnings.Add(w);
                foreach (CatalogEntry e in cat.Fittings)
                {
                    CatalogEntry copy = e.Clone();
                    int at;
                    if (position.TryGetValue(e.Id, out at))
                    {
                        CatalogEntry old = merged.Fittings[at];
                        merged.Warnings.Add(OverrideWarning(old, owner[at], copy, cat));
                        merged.Fittings[at] = copy;
                        owner[at] = cat;
                    }
                    else
                    {
                        position[e.Id] = merged.Fittings.Count;
                        merged.Fittings.Add(copy);
                        owner.Add(cat);
                    }
                }
            }
            merged.Name = names.Length > 0 ? names.ToString() : null;
            merged.Version = version > 0 ? version : SchemaVersion;
            return merged;
        }

        public static ZetaCatalog Merge(ZetaCatalog baseCatalog, ZetaCatalog overrides)
        {
            return Merge(new ZetaCatalog[] { baseCatalog, overrides });
        }

        private static string OverrideWarning(CatalogEntry old, ZetaCatalog oldCatalog,
                                              CatalogEntry replacement, ZetaCatalog replacementCatalog)
        {
            return "id " + old.Id
                + ": zeta " + FormatZeta(old.Zeta)
                + " (source " + Provenance(old, oldCatalog) + ")"
                + " overridden by zeta " + FormatZeta(replacement.Zeta)
                + " (source " + Provenance(replacement, replacementCatalog) + ")";
        }

        private static string Provenance(CatalogEntry e, ZetaCatalog owner)
        {
            if (!string.IsNullOrEmpty(e.Source)) return e.Source;
            if (owner != null && !string.IsNullOrEmpty(owner.Name)) return owner.Name;
            return "unknown";
        }

        private static string FormatZeta(double z)
        {
            return z.ToString("R", CultureInfo.InvariantCulture);
        }


        private static int ParseVersion(object v, string name, string origin)
        {
            string label = "catalog '" + (name ?? "?") + "' (" + origin + ")";
            if (v == null || v is string || v is bool)
                throw new WentaException(label + ": 'version' must be a positive integer");
            double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            if (d != Math.Floor(d) || d < 1.0 || d > int.MaxValue)
                throw new WentaException(label + ": 'version' must be a positive integer, got "
                    + d.ToString("R", CultureInfo.InvariantCulture));
            return (int)d;
        }

        private static double FittingsCorrelationFallback(string type, double[] s)
        {
            switch (type)
            {
                case "rect_elbow":
                    return FittingsLibrary.RectangularElbow(s[0] / 1000.0, s[1] / 1000.0,
                                                             s[0] / 1000.0, 90.0);
                case "mitered_elbow":
                    return FittingsLibrary.MiteredElbow(90.0, false);
                case "damper":
                    return FittingsLibrary.DamperButterfly(100.0);
                case "diffuser":
                    return FittingsLibrary.DiffuserCeiling(1.0);
                case "grille":
                    return FittingsLibrary.GrilleReturn(0.15);
                case "tee":
                    return 0.5;
                default:
                    throw new WentaException(
                        "no catalog entry and no correlation for type '" + type + "'");
            }
        }

        private static object ValueOrNull(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) ? v : null;
        }

        private static double[] ToDoubles(object o)
        {
            if (o == null) return null;
            var arr = o as System.Collections.ArrayList;
            if (arr == null)
                throw new WentaException("size_min_mm / size_max_mm must be JSON arrays of numbers");
            var d = new double[arr.Count];
            for (int i = 0; i < arr.Count; i++)
                d[i] = Convert.ToDouble(arr[i], CultureInfo.InvariantCulture);
            return d;
        }
    }
}
