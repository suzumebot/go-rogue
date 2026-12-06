using System;
using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>盤の中の長方形の範囲（r0, c0 から h 行 w 列）。盤からはみ出してもよい（はみ出した分は ClipRange で削る）</summary>
    public sealed class BoardRange
    {
        public int R0;
        public int C0;
        public int H;
        public int W;
        /// <summary>候補を選ぶときの基準からの距離（選び終わったら使わない）</summary>
        internal double Dist;

        public BoardRange(int r0, int c0, int h, int w)
        {
            R0 = r0;
            C0 = c0;
            H = h;
            W = w;
        }

        public BoardRange Strip() => new BoardRange(R0, C0, H, W);

        public bool Same(BoardRange o) => o != null && R0 == o.R0 && C0 == o.C0 && H == o.H && W == o.W;

        public override string ToString() => $"{R0},{C0},{H},{W}";
    }

    /// <summary>形の1つの置き方</summary>
    public sealed class Placement
    {
        public int Oi;
        public int R;
        public int C;
        public int[] Pts;
        /// <summary>置いた結果（CpuDecide の中で入る）</summary>
        public ResolveResult Res;
        internal bool Keeps3;
    }

    /// <summary>CPU が考えるのに使う局面</summary>
    public sealed class CpuView
    {
        public RogueBoard Board;
        public HashSet<string> History;
        /// <summary>色ごとの最後に置いた点（[Colors.P] と [Colors.C]。0 番は使わない）</summary>
        public int[][] LastPts = { Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>() };
        public StoneMeta Meta;
        /// <summary>③の予告の範囲（盤に入っている部分）。なければ null</summary>
        public BoardRange Range3;
        public double Komi;
        /// <summary>相手が直前に終局の判定に数えるパスをした</summary>
        public bool PlayerPassedCounted;
    }

    public sealed class CpuOptions
    {
        /// <summary>この手で置けない点。なければ null</summary>
        public HashSet<int> Ban;
        /// <summary>③の形（①②で自分の③の範囲を狭めないようにするため）。なければ null</summary>
        public string Slot3;
        /// <summary>罠を見抜いた（罠の石を取る手・偽の石につながる手を避ける）</summary>
        public bool TrapAvoid;
        /// <summary>③を止めた石を取りにくる</summary>
        public bool HuntBlockers;
    }

    public sealed class CpuDecision
    {
        /// <summary>place・pass・resign</summary>
        public string Type;
        /// <summary>パスを終局の判定に数える</summary>
        public bool Counted;
        /// <summary>③の形が置けずにパスした</summary>
        public bool Blocked;
        public string Why;
        public string Key;
        public int[] Pts;
        public ResolveResult Res;
        public BoardRange Range;
        public bool ForcedSelfBlock;
        /// <summary>形が置けずに普通の石にしたときの、元の形</summary>
        public string FallbackFrom;
    }

    /// <summary>範囲・置き方・評価・CPU の1手（試作 core.js の後半）</summary>
    public static class CpuCore
    {
        public static int DefaultSize(int n) => n <= 5 ? 3 : 5;

        public static int RangeEmpty(RogueBoard b, BoardRange r)
        {
            int k = 0;
            for (int rr = r.R0; rr < r.R0 + r.H; rr++)
            {
                for (int c = r.C0; c < r.C0 + r.W; c++)
                {
                    if (b[rr * b.N + c] == Colors.Empty)
                    {
                        k++;
                    }
                }
            }

            return k;
        }

        public static bool InRange(int n, BoardRange r, int p)
        {
            if (r == null)
            {
                return true;
            }

            int rr = p / n, c = p % n;
            return rr >= r.R0 && rr < r.R0 + r.H && c >= r.C0 && c < r.C0 + r.W;
        }

        /// <summary>範囲の置き場所の候補（「中」「全」は1つ）。普通の石（予告なし）なら null 1つ</summary>
        public static List<BoardRange> RangeCandidates(RogueBoard b, CpuSlot slot, int[][] lastPts)
        {
            int n = b.N;
            if (slot.S == Shapes.Normal && !slot.Force)
            {
                return new List<BoardRange> { null };
            }

            if (slot.R == "全")
            {
                return new List<BoardRange> { new BoardRange(0, 0, n, n) };
            }

            int h = Math.Min(n, slot.H > 0 ? slot.H : DefaultSize(n)), w = Math.Min(n, slot.W > 0 ? slot.W : DefaultSize(n));
            string type = slot.R;
            int[] bas = type == "自" ? lastPts[Colors.C] : type == "相" ? lastPts[Colors.P] : null;
            if ((type == "自" || type == "相") && (bas == null || bas.Length == 0))
            {
                type = "中";
            }

            if (type == "中")
            {
                return new List<BoardRange> { new BoardRange((n - h) / 2, (n - w) / 2, h, w) };
            }

            var outList = new List<BoardRange>();
            if (type == "乱")
            {
                var sizes = h == w ? new[] { (h, w) } : new[] { (h, w), (w, h) };
                foreach (var (hh, ww) in sizes)
                {
                    for (int r0 = 0; r0 <= n - hh; r0++)
                    {
                        for (int c0 = 0; c0 <= n - ww; c0++)
                        {
                            outList.Add(new BoardRange(r0, c0, hh, ww));
                        }
                    }
                }

                return outList;
            }

            if (type == "隅")
            {
                return new List<BoardRange> { new BoardRange(0, 0, h, w), new BoardRange(0, n - w, h, w), new BoardRange(n - h, 0, h, w), new BoardRange(n - h, n - w, h, w) };
            }

            var near = new List<int>();
            var nearSet = new HashSet<int>();
            foreach (int p in bas)
            {
                int pr = p / n, pc = p % n;
                for (int dr = -1; dr <= 1; dr++)
                {
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        if (dr == 0 && dc == 0)
                        {
                            continue;
                        }

                        int rr = pr + dr, cc = pc + dc;
                        if (rr >= 0 && rr < n && cc >= 0 && cc < n && nearSet.Add(rr * n + cc))
                        {
                            near.Add(rr * n + cc);
                        }
                    }
                }
            }

            double br = 0, bc = 0;
            foreach (int p in bas)
            {
                br += p / n;
            }

            br /= bas.Length;
            foreach (int p in bas)
            {
                bc += p % n;
            }

            bc /= bas.Length;
            for (int r0 = 0; r0 <= n - h; r0++)
            {
                for (int c0 = 0; c0 <= n - w; c0++)
                {
                    var r = new BoardRange(r0, c0, h, w);
                    bool any = false;
                    foreach (int p in near)
                    {
                        if (InRange(n, r, p))
                        {
                            any = true;
                            break;
                        }
                    }

                    if (any)
                    {
                        r.Dist = Math.Abs(r0 + (h - 1) / 2.0 - br) + Math.Abs(c0 + (w - 1) / 2.0 - bc);
                        outList.Add(r);
                    }
                }
            }

            return outList;
        }

        /// <summary>
        /// 予告する範囲（③）: 置き方が1つ以上ある位置だけを選ぶ。どこにも置けなければ null。
        /// 自・相・隅は置き方の数が一番多い位置（同じなら基準に近い位置、それも同じなら乱数）、中は天元を中心にした位置（置けなければ中央に一番近い置ける位置）、全は盤全体
        /// </summary>
        public static BoardRange ComputeRange(RogueBoard b, CpuSlot slot, int[][] lastPts, Rng rng)
        {
            int n = b.N;
            if (slot.S == Shapes.Normal && !slot.Force)
            {
                return null;
            }

            int Count(BoardRange r)
            {
                int k = 0;
                foreach (var m in PlacementsIn(b, slot.S, r))
                {
                    bool eye = false;
                    foreach (int p in m.Pts)
                    {
                        if (b.IsOwnEye(p, Colors.C))
                        {
                            eye = true;
                            break;
                        }
                    }

                    if (!eye)
                    {
                        k++;
                    }
                }

                return k;
            }

            var cands = RangeCandidates(b, slot, lastPts);
            if (slot.R == "乱")
            {
                var ok = cands.FindAll(r => Count(r) > 0);
                return ok.Count > 0 ? ok[(int)(rng.Next() * ok.Count)].Strip() : null;
            }

            bool isCenter = cands.Count == 1 && slot.R != "全";
            if (isCenter)
            {
                var r0 = cands[0];
                if (Count(r0) > 0)
                {
                    return r0.Strip();
                }

                cands = new List<BoardRange>();
                for (int rr = 0; rr <= n - r0.H; rr++)
                {
                    for (int c0 = 0; c0 <= n - r0.W; c0++)
                    {
                        cands.Add(new BoardRange(rr, c0, r0.H, r0.W) { Dist = Math.Abs(rr - r0.R0) + Math.Abs(c0 - r0.C0) });
                    }
                }
            }

            BoardRange best = null;
            double k0 = 0, k1 = 0, k2 = 0;
            foreach (var r in cands)
            {
                int k = Count(r);
                if (k == 0)
                {
                    continue;
                }

                // 中は「中央に近い」を優先、それ以外は「置き方の数」を優先
                double a = isCenter ? -r.Dist : k, c = isCenter ? k : -r.Dist, d = rng.Next();
                if (best == null || a > k0 || (a == k0 && (c > k1 || (c == k1 && d > k2))))
                {
                    best = r;
                    k0 = a;
                    k1 = c;
                    k2 = d;
                }
            }

            return best?.Strip();
        }

        /// <summary>範囲の中に、形をすべて空き点に置ける置き方（向き違いで同じ点の組は1つ）。範囲が null なら盤全体</summary>
        public static List<Placement> PlacementsIn(RogueBoard b, string key, BoardRange r)
        {
            int n = b.N;
            var outList = new List<Placement>();
            var seen = new HashSet<string>();
            int count = Shapes.Orients(key).All.Count;
            for (int oi = 0; oi < count; oi++)
            {
                for (int rr = 0; rr < n; rr++)
                {
                    for (int c = 0; c < n; c++)
                    {
                        var pts = Shapes.PointsFor(n, key, oi, rr, c);
                        if (pts == null || !b.AllEmpty(pts))
                        {
                            continue;
                        }

                        // 範囲に入っていればよいのは、対称石では最初の石だけ
                        bool inside;
                        if (key == Shapes.Taisho)
                        {
                            inside = InRange(n, r, pts[0]);
                        }
                        else
                        {
                            inside = true;
                            foreach (int p in pts)
                            {
                                if (!InRange(n, r, p))
                                {
                                    inside = false;
                                    break;
                                }
                            }
                        }

                        if (!inside)
                        {
                            continue;
                        }

                        var sorted = (int[])pts.Clone();
                        Array.Sort(sorted);
                        if (!seen.Add(string.Join(",", sorted)))
                        {
                            continue;
                        }

                        outList.Add(new Placement { Oi = oi, R = rr, C = c, Pts = pts });
                    }
                }
            }

            return outList;
        }

        static readonly Dictionary<int, int[][]> InfCache = new Dictionary<int, int[][]>();

        /// <summary>点ごとの影響の表（距離1は重み2、距離2は重み1。点と重みを交互に並べる）</summary>
        static int[][] InfluenceTable(int n)
        {
            if (InfCache.TryGetValue(n, out var t))
            {
                return t;
            }

            t = new int[n * n][];
            for (int p = 0; p < n * n; p++)
            {
                int r = p / n, c = p % n;
                var list = new List<int>();
                for (int dr = -2; dr <= 2; dr++)
                {
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        int d = Math.Abs(dr) + Math.Abs(dc);
                        if (d == 0 || d > 2)
                        {
                            continue;
                        }

                        int rr = r + dr, cc = c + dc;
                        if (rr >= 0 && rr < n && cc >= 0 && cc < n)
                        {
                            list.Add(rr * n + cc);
                            list.Add(d == 1 ? 2 : 1);
                        }
                    }
                }

                t[p] = list.ToArray();
            }

            InfCache[n] = t;
            return t;
        }

        /// <summary>評価の重み（試作で調整する値）</summary>
        public static int InfluenceWeight(int n) => 4;

        /// <summary>盤面の評価（go-drop の Evaluator を小さい盤と地に合わせたもの）。me から見て大きいほど良い</summary>
        public static double Evaluate(RogueBoard b, int me)
        {
            int n = b.N, opp = Colors.Opp(me);
            var seen = new bool[n * n];
            double score = 0;
            int mine = 0, theirs = 0;
            var g = new List<int>();
            for (int p = 0; p < n * n; p++)
            {
                int v = b[p];
                if (v == Colors.Empty || seen[p])
                {
                    continue;
                }

                int libs = b.Group(p, g);
                foreach (int s in g)
                {
                    seen[s] = true;
                }

                int k = g.Count;
                if (v == me)
                {
                    mine += k;
                    if (libs == 1)
                    {
                        score -= 14 * k;
                    }
                    else if (libs == 2)
                    {
                        score -= 3 * k;
                    }
                    else if (libs == 3)
                    {
                        score -= 0.8 * k;
                    }
                }
                else
                {
                    theirs += k;
                    if (libs == 1)
                    {
                        score += 4 * k;
                    }
                    else if (libs == 2)
                    {
                        score += 1.5 * k;
                    }
                    else if (libs == 3)
                    {
                        score += 0.4 * k;
                    }
                }
            }

            score += (mine - theirs) * 10;
            var tab = InfluenceTable(n);
            int infW = InfluenceWeight(n);
            for (int p = 0; p < n * n; p++)
            {
                if (b[p] != Colors.Empty)
                {
                    continue;
                }

                var l = tab[p];
                int t = 0;
                for (int i = 0; i < l.Length; i += 2)
                {
                    int v = b[l[i]];
                    if (v == me)
                    {
                        t += l[i + 1];
                    }
                    else if (v == opp)
                    {
                        t -= l[i + 1];
                    }
                }

                if (t >= 2)
                {
                    score += infW;
                }
                else if (t <= -2)
                {
                    score -= infW;
                }
            }

            return score;
        }

        /// <summary>普通の石を1つ打てる点があるか（自分の眼、同じ盤面に戻る点は除く）</summary>
        public static bool CanPlayAnyStone(CpuView g, int color)
        {
            var b = g.Board;
            for (int p = 0; p < b.Area; p++)
            {
                if (b[p] != Colors.Empty || b.IsOwnEye(p, color))
                {
                    continue;
                }

                if (!g.History.Contains(Capture.PlaceStones(b, color, new[] { p }, g.Meta).Board.Key()))
                {
                    return true;
                }
            }

            return false;
        }

        static readonly CpuSlot NormalSlot = new CpuSlot { S = Shapes.Normal, R = "全" };

        /// <summary>CPU の1手。slot はパターンの今の手、slotIndex は 0〜2、noise はゆらぎの大きさ</summary>
        public static CpuDecision Decide(CpuView g, CpuSlot slot, int slotIndex, double noise, Rng rng, CpuOptions opts)
        {
            opts = opts ?? new CpuOptions();
            var b = g.Board;
            int n = b.N;
            // 相手が直前に（数える）パスをして、今終われば勝っているならパス
            if (g.PlayerPassedCounted)
            {
                var s0 = Capture.AreaScore(b);
                if (s0.C + g.Komi > s0.P)
                {
                    return new CpuDecision { Type = "pass", Counted = true, Why = "勝っているので様子見" };
                }
            }

            // 投了: 普通の石を打てる場所がなく、今終われば負けている など
            {
                var s = Capture.AreaScore(b);
                if (s.C + g.Komi < s.P)
                {
                    if (!CanPlayAnyStone(g, Colors.C))
                    {
                        return new CpuDecision { Type = "resign", Why = "打てる場所がない" };
                    }

                    int cpuStones = 0, pStones = 0;
                    for (int p = 0; p < n * n; p++)
                    {
                        if (b[p] == Colors.C)
                        {
                            cpuStones++;
                        }
                        else if (b[p] == Colors.P)
                        {
                            pStones++;
                        }
                    }

                    if (cpuStones == 0 && s.P == n * n && pStones * 2 >= n * n)
                    {
                        return new CpuDecision { Type = "resign", Why = "盤のすべてが相手の地" };
                    }

                    int neutral = 0;
                    for (int p = 0; p < n * n; p++)
                    {
                        if (b[p] == Colors.Empty && s.Owner[p] == 0)
                        {
                            neutral++;
                        }
                    }

                    if ((cpuStones + pStones) * 5 >= n * n * 2 && s.P - (s.C + g.Komi) > neutral + n)
                    {
                        return new CpuDecision { Type = "resign", Why = "逆転の見込みがない" };
                    }
                }
            }

            string key = slot.S;
            var range = slotIndex == 2 ? g.Range3 : null;
            List<Placement> raw;
            if (slotIndex == 2)
            {
                raw = PlacementsIn(b, key, range);
            }
            else
            {
                // 1・2手目の範囲は予告しないので、範囲の置き場所の候補のどれかに収まる置き方から選ぶ
                var seen = new HashSet<string>();
                raw = new List<Placement>();
                foreach (var rr in RangeCandidates(b, slot, g.LastPts))
                {
                    foreach (var m in PlacementsIn(b, key, rr))
                    {
                        var sorted = (int[])m.Pts.Clone();
                        Array.Sort(sorted);
                        if (seen.Add(string.Join(",", sorted)))
                        {
                            raw.Add(m);
                        }
                    }
                }
            }

            var ban = opts.Ban;
            var cands = new List<Placement>();
            foreach (var m in raw)
            {
                bool skip = false;
                foreach (int p in m.Pts)
                {
                    if (b.IsOwnEye(p, Colors.C) || (ban != null && ban.Contains(p)))
                    {
                        skip = true;
                        break;
                    }
                }

                if (skip)
                {
                    continue;
                }

                m.Res = Capture.PlaceStones(b, Colors.C, m.Pts, g.Meta);
                if (!g.History.Contains(m.Res.Board.Key()))
                {
                    cands.Add(m);
                }
            }

            if (cands.Count == 0)
            {
                // 1手目・2手目は予告していない「確実に来る手」なので、形が置けなければ普通の石を置く（3手目は封じられたのでパス）
                if (slotIndex < 2 && key != Shapes.Normal)
                {
                    var d = Decide(g, NormalSlot, slotIndex, noise, rng, opts);
                    if (d.Type == "place")
                    {
                        d.FallbackFrom = key;
                    }

                    return d;
                }

                return new CpuDecision { Type = "pass", Counted = false, Blocked = true, Range = range, Why = key == Shapes.Normal ? "打てる場所がない" : $"{ShapeNames.Of(key)}を置けない" };
            }

            double cur = Evaluate(b, Colors.C);
            // 1手目・2手目は、自分の3手目の範囲を狭めないようにする（自分で封じる手は最後の手段）
            bool guard3 = slotIndex < 2 && g.Range3 != null && opts.Slot3 != null;
            int before3 = guard3 ? PlacementsIn(b, opts.Slot3, g.Range3).Count : 0;
            Placement best = null;
            double bestV = double.NegativeInfinity, bestRaw = double.NegativeInfinity;
            foreach (var m in cands)
            {
                double v = Evaluate(m.Res.Board, Colors.C);
                if (guard3 && before3 > 0)
                {
                    int after3 = PlacementsIn(m.Res.Board, opts.Slot3, g.Range3).Count;
                    if (after3 == 0)
                    {
                        v -= 1000;
                    }
                    else
                    {
                        m.Keeps3 = true;
                        v -= 2 * (before3 - after3);
                    }
                }

                // 罠を見抜いたときは、罠の石を取る手と偽の石につながる手を避ける
                if (opts.TrapAvoid)
                {
                    foreach (int q in m.Res.Captured)
                    {
                        var rec = g.Meta?.Get(q);
                        if (rec != null && !string.IsNullOrEmpty(rec.Trap))
                        {
                            v -= 30;
                        }
                    }

                    bool fake = false;
                    foreach (int p in m.Pts)
                    {
                        foreach (int q in b.Neighbors(p))
                        {
                            var rec = g.Meta?.Get(q);
                            if (b[q] == Colors.C && rec != null && rec.Fake)
                            {
                                fake = true;
                            }
                        }
                    }

                    if (fake)
                    {
                        v -= 30;
                    }
                }

                if (opts.HuntBlockers && slotIndex < 2 && g.Range3 != null)
                {
                    int k = 0;
                    foreach (int p in m.Res.Captured)
                    {
                        if (InRange(n, g.Range3, p))
                        {
                            k++;
                        }
                    }

                    v += 8 * k;
                }

                double rawV = v;
                v += rng.Next() * noise;
                if (v > bestV)
                {
                    bestV = v;
                    best = m;
                    bestRaw = rawV;
                }
            }

            if (bestRaw < cur)
            {
                return new CpuDecision { Type = "pass", Counted = true, Why = "打つと損になる" };
            }

            bool anyKeeps = false;
            foreach (var m in cands)
            {
                anyKeeps |= m.Keeps3;
            }

            return new CpuDecision { Type = "place", Key = key, Pts = best.Pts, Res = best.Res, Range = range, ForcedSelfBlock = guard3 && before3 > 0 && !anyKeeps };
        }
    }
}
