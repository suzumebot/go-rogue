using System;
using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>石の形の1つの向き。Cells は (行, 列) を左上 (0,0) にそろえて並べたもの</summary>
    public sealed class Orient
    {
        public readonly int[] Rows;
        public readonly int[] Cols;
        public readonly int H;
        public readonly int W;
        /// <summary>押した点が形の枠のどこに来るか（枠の真ん中。偶数の幅は上・左寄り）</summary>
        public readonly int AnchorRow;
        public readonly int AnchorCol;
        public readonly string Sig;

        internal Orient(List<(int r, int c)> cells)
        {
            Rows = new int[cells.Count];
            Cols = new int[cells.Count];
            int h = 0, w = 0;
            var sig = new System.Text.StringBuilder();
            for (int i = 0; i < cells.Count; i++)
            {
                Rows[i] = cells[i].r;
                Cols[i] = cells[i].c;
                h = Math.Max(h, cells[i].r + 1);
                w = Math.Max(w, cells[i].c + 1);
                sig.Append(cells[i].r).Append(',').Append(cells[i].c).Append(';');
            }

            H = h;
            W = w;
            AnchorRow = (h - 1) / 2;
            AnchorCol = (w - 1) / 2;
            Sig = sig.ToString();
        }

        public int Count => Rows.Length;
    }

    /// <summary>形の向きの一覧。All は8通り（0〜3: 回転、4〜7: 反転してから回転）、Unique は見た目が違うものだけ</summary>
    public sealed class OrientSet
    {
        public readonly IReadOnlyList<Orient> All;
        public readonly IReadOnlyList<Orient> Unique;

        internal OrientSet(List<Orient> all, List<Orient> unique)
        {
            All = all;
            Unique = unique;
        }
    }

    /// <summary>石の形（試作 core.js の SHAPES・orients・pointsFor）</summary>
    public static class Shapes
    {
        public const string Normal = "normal";
        /// <summary>対称石: 押した点と、天元を挟んだ反対側の点に置く。表示用の形は大斜め石と同じ</summary>
        public const string Taisho = "taisho";

        static readonly Dictionary<string, string[]> Rows = new Dictionary<string, string[]>
        {
            { "normal", new[] { "x" } },
            { "niko", new[] { "xx" } },
            { "tobi", new[] { "x.x" } },
            { "keima", new[] { "x..", "..x" } },
            { "sanren", new[] { "xxx" } },
            { "L", new[] { "x.", "x.", "xx" } },
            { "T", new[] { "xxx", ".x." } },
            { "S", new[] { ".xx", "xx." } },
            { "dango", new[] { "xx", "xx" } },
            { "juji", new[] { ".x.", "x.x", ".x." } },
            { "kuchi", new[] { "xxx", "x.x", "xxx" } },
            { "naname", new[] { "x..", ".x.", "..x" } },
            { "kyushi", new[] { "xxx", "xxx", "xxx" } },
            { "ishigaki", new[] { "xxx", "xxx" } },
            { "onaname", new[] { "x..", "...", "..x" } },
            { "taisho", new[] { "x..", "...", "..x" } },
        };

        static readonly Dictionary<string, OrientSet> Cache = new Dictionary<string, OrientSet>();

        public static bool Exists(string key) => Rows.ContainsKey(key);

        public static IEnumerable<string> Keys => Rows.Keys;

        public static OrientSet Orients(string key)
        {
            if (Cache.TryGetValue(key, out var set))
            {
                return set;
            }

            var baseCells = new List<(int r, int c)>();
            var rows = Rows[key];
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                {
                    if (rows[r][c] == 'x')
                    {
                        baseCells.Add((r, c));
                    }
                }
            }

            var all = new List<Orient>();
            for (int m = 0; m < 2; m++)
            {
                var cur = new List<(int r, int c)>();
                foreach (var p in baseCells)
                {
                    cur.Add(m == 1 ? (p.r, -p.c) : p);
                }

                for (int k = 0; k < 4; k++)
                {
                    all.Add(new Orient(Normalize(cur)));
                    var next = new List<(int r, int c)>();
                    foreach (var p in cur)
                    {
                        next.Add((p.c, -p.r));
                    }

                    cur = next;
                }
            }

            var seen = new HashSet<string>();
            var unique = new List<Orient>();
            foreach (var o in all)
            {
                if (seen.Add(o.Sig))
                {
                    unique.Add(o);
                }
            }

            set = new OrientSet(all, unique);
            Cache[key] = set;
            return set;
        }

        static List<(int r, int c)> Normalize(List<(int r, int c)> cells)
        {
            int mr = int.MaxValue, mc = int.MaxValue;
            foreach (var p in cells)
            {
                mr = Math.Min(mr, p.r);
                mc = Math.Min(mc, p.c);
            }

            var outList = new List<(int r, int c)>();
            foreach (var p in cells)
            {
                outList.Add((p.r - mr, p.c - mc));
            }

            outList.Sort((a, b) => a.r != b.r ? a.r.CompareTo(b.r) : a.c.CompareTo(b.c));
            return outList;
        }

        /// <summary>置く点の一覧。盤の外にはみ出すときは null</summary>
        public static int[] PointsFor(int n, string key, int orient, int r, int c)
        {
            if (key == Taisho)
            {
                if (r < 0 || r >= n || c < 0 || c >= n)
                {
                    return null;
                }

                int p = r * n + c, q = n * n - 1 - p;
                return p == q ? new[] { p } : new[] { p, q };
            }

            var o = Orients(key).All[orient];
            var pts = new int[o.Count];
            for (int i = 0; i < o.Count; i++)
            {
                int rr = r + o.Rows[i] - o.AnchorRow, cc = c + o.Cols[i] - o.AnchorCol;
                if (rr < 0 || rr >= n || cc < 0 || cc >= n)
                {
                    return null;
                }

                pts[i] = rr * n + cc;
            }

            return pts;
        }
    }

    /// <summary>形の名前（試作 core.js の SHAPE_NAME）</summary>
    public static class ShapeNames
    {
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "normal", "普通" }, { "niko", "二子石" }, { "tobi", "一間トビ石" }, { "keima", "桂馬石" }, { "sanren", "三連石" },
            { "L", "L石" }, { "T", "T石" }, { "S", "S石" }, { "dango", "団子石" }, { "juji", "十字石" }, { "kuchi", "口石" }, { "naname", "斜め三子" },
            { "kyushi", "九子石" }, { "ishigaki", "石垣石" }, { "taisho", "対称石" }, { "onaname", "大斜め石" },
        };

        public static string Of(string key) => Names.TryGetValue(key, out var s) ? s : key;
    }
}
