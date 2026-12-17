using System;
using System.Collections.Generic;
using System.Linq;

namespace GoRogue.Game
{
    /// <summary>置く前の予告（試作 ui.js の preview の結果）</summary>
    public sealed class MovePreview
    {
        /// <summary>置けない理由。置けるなら null</summary>
        public string Bad;
        /// <summary>形の点（表示用）</summary>
        public int[] Pts = Array.Empty<int>();
        /// <summary>実際に石が置かれる点。なければ null</summary>
        public int[] Placed;
        /// <summary>石が重なる点</summary>
        public int[] Occ;
        /// <summary>積み石で飛ばす点</summary>
        public int[] Skip;
        public ResolveResult Res;
        /// <summary>置いたあとの③の残りの置き方。範囲がなければ null</summary>
        public int? Rem;
        /// <summary>歩石：動かす石を選んだ（-1: なし）</summary>
        public int Pick = -1;
        /// <summary>散弾石：3×3の空き点（ここからランダムに3つ）</summary>
        public int[] Sandan;
        public int Center = -1;
        public int Kuzushi = -1;
        public int Kinshi = -1;
        public int DodaiAt = -1;
        public int MarkX = -1;
        public int MoveFrom = -1;
        /// <summary>白黒の石の色（Pts と同じ並び）</summary>
        public int[] Cols;
        /// <summary>跳ね石で増えた点</summary>
        public List<int> Extra = new List<int>();
        /// <summary>色を変えた・入れ替えた相手の石</summary>
        public List<int> Conv = new List<int>();

        internal static MovePreview Fail(string bad, int[] pts = null, int[] occ = null, int[] skip = null) =>
            new MovePreview { Bad = bad, Pts = pts ?? Array.Empty<int>(), Occ = occ, Skip = skip };
    }

    public sealed partial class Match
    {
        public string ShapeOfCard(Card card)
        {
            if (card.Key == "tsumi")
            {
                return new[] { "normal", "niko", "dango" }[Math.Min(Tsumi, 2)];
            }

            if (card.Key == "kagami")
            {
                return CpuLastKey ?? "normal";
            }

            return card.Def.Shape;
        }

        public string CurKey()
        {
            if (Sel < 0)
            {
                return null;
            }

            return ShapeOfCard(Hand[Sel]);
        }

        int[] MixedColors(string key, int[] pts)
        {
            bool Adj(int a, int b) => Array.IndexOf(Neighbors(a), b) >= 0;
            if (key == "shirokuro")
            {
                return new[] { Colors.P, Colors.C };
            }

            if (key == "oreo" || key == "gyaku")
            {
                int mid = -1;
                foreach (int q in pts)
                {
                    if (pts.Where(o => o != q).All(o => Adj(q, o)))
                    {
                        mid = q;
                        break;
                    }
                }

                return pts.Select(q => (q == mid) == (key == "oreo") ? Colors.C : Colors.P).ToArray();
            }

            if (key == "ichimatsu")
            {
                // 押した点が自分の色（回転するたびに入れ替わる）
                int p0 = Cursor >= 0 ? Cursor : pts[0], par = (p0 / N + p0 % N + Oi) % 2;
                return pts.Select(q => (q / N + q % N) % 2 == par ? Colors.P : Colors.C).ToArray();
            }

            return pts.Select(_ => Colors.P).ToArray();
        }

        /// <summary>連打石の2か所目など：普通の石1つ（自殺手とコウは不可）</summary>
        public MovePreview PreviewSimple(int p)
        {
            if (PBan().Contains(p))
            {
                return MovePreview.Fail(PBanWhy(p), new[] { p });
            }

            if (Rendan == "fuji" && !(Range3 != null && CpuCore.InRange(N, Range3, p)))
            {
                return MovePreview.Fail("封じ石：2つ目は③の範囲の中に置く", new[] { p });
            }

            if (Board[p] != Colors.Empty)
            {
                return MovePreview.Fail("石が重なる", new[] { p }, new[] { p });
            }

            var res = Capture.PlaceStones(Board, Colors.P, new[] { p }, Meta);
            if (res.Lost.Contains(p))
            {
                return MovePreview.Fail("置いてもすぐ取られるので打てない（自殺手）", new[] { p });
            }

            if (History.Contains(res.Board.Key()))
            {
                return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", new[] { p });
            }

            return new MovePreview { Pts = new[] { p }, Placed = new[] { p }, Res = res, Rem = Remaining3(res.Board) };
        }

        /// <summary>歩石：動かす石を選んでから、同じ行か列の空き点へ（間に石があってもよい）</summary>
        MovePreview PreviewMove(int p)
        {
            if (MoveFrom < 0 || (Board[p] == Colors.P && p != MoveFrom))
            {
                if (Board[p] != Colors.P)
                {
                    return MovePreview.Fail("動かす自分の石を押す");
                }

                return new MovePreview { Pick = p };
            }

            int a = MoveFrom;
            if (!SameLine(a, p))
            {
                return MovePreview.Fail("動かす石と同じ行か列の空き点を押す");
            }

            if (Board[p] != Colors.Empty)
            {
                return MovePreview.Fail("石が重なる", new[] { p }, new[] { p });
            }

            var res = Capture.MutateAndResolve(Board, Colors.P, (nb, m) =>
            {
                nb[a] = Colors.Empty;
                nb[p] = Colors.P;
                if (m != null && m.Has(a))
                {
                    var rec = m.Get(a).Clone();
                    if (rec.Grow != null && rec.Grow.Tip == a)
                    {
                        rec.Grow.Tip = p; // 伸びる先の起点も一緒に動かす
                    }

                    m.Set(p, rec);
                    m.Remove(a);
                }

                return new[] { p };
            }, Meta);
            if (res.Lost.Contains(p))
            {
                return MovePreview.Fail("動かすとすぐ取られるので動かせない", new[] { p });
            }

            if (History.Contains(res.Board.Key()))
            {
                return MovePreview.Fail("同じ盤面に戻るので動かせない（コウ）", new[] { p });
            }

            return new MovePreview { Pts = new[] { p }, Placed = new[] { p }, Res = res, Rem = Remaining3(res.Board), MoveFrom = a };
        }

        /// <summary>今選んでいる石を p に置いたときの予告。p が -1 なら null</summary>
        public MovePreview Preview(int p)
        {
            if (p < 0)
            {
                return null;
            }

            var r0 = PreviewInner(p);
            if (r0 != null && r0.Bad == null)
            {
                var ban = PBan();
                if (ban.Count > 0)
                {
                    var pts = r0.Sandan != null ? Array.Empty<int>() : (r0.Placed ?? r0.Pts);
                    foreach (int q in pts)
                    {
                        if (ban.Contains(q))
                        {
                            return MovePreview.Fail(PBanWhy(q), pts);
                        }
                    }
                }
            }

            return r0;
        }

        MovePreview PreviewInner(int p)
        {
            if (Rendan != null)
            {
                return PreviewSimple(p);
            }

            if (Sel < 0)
            {
                return null;
            }

            string key = CurKey();
            int r = p / N, c = p % N;
            var card = Hand[Sel];
            var def = card.Def;
            // 石工の重ね置き：使えない石（2026-12-17）
            if (Kasane)
            {
                string why = KasaneBlock(card);
                if (why != "")
                {
                    return MovePreview.Fail(why);
                }
            }

            if (def.Action == "ayumi")
            {
                return PreviewMove(p);
            }

            // 崩し石：自分の石を1つ取り除く（取られた扱いにはしない）
            if (def.Action == "kuzushi")
            {
                if (Board[p] != Colors.P)
                {
                    return MovePreview.Fail("取り除く自分の石を押す");
                }

                var res = Capture.MutateAndResolve(Board, Colors.P, (nb, m) =>
                {
                    nb[p] = Colors.Empty;
                    m?.Remove(p);
                    return Array.Empty<int>();
                }, Meta);
                if (History.Contains(res.Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので取り除けない（コウ）");
                }

                return new MovePreview { Placed = Array.Empty<int>(), Res = res, Rem = Remaining3(res.Board), Kuzushi = p, MarkX = p };
            }

            // 立入禁止石：空き点を1つ、この局の間 CPU が置けない点にする
            if (def.Action == "kinshi")
            {
                if (Board[p] != Colors.Empty)
                {
                    return MovePreview.Fail("空き点を押す");
                }

                if (CpuBan().Contains(p))
                {
                    return MovePreview.Fail("すでにCPUが置けない点");
                }

                var res = new ResolveResult { Board = Board.Clone(), Meta = Meta };
                return new MovePreview { Placed = Array.Empty<int>(), Res = res, Rem = Remaining3(Board), Kinshi = p, MarkX = p };
            }

            // 土台石に普通の石を重ねる：上下左右の空き点すべてに置く
            if (card.Key == "normal" && Board[p] == Colors.P && Meta.Get(p) != null && Meta.Get(p).Dodai)
            {
                var pban = PBan();
                var empt = Neighbors(p).Where(q => Board[q] == Colors.Empty && !pban.Contains(q)).ToArray();
                if (empt.Length == 0)
                {
                    return MovePreview.Fail("土台石の上下左右に空き点がない");
                }

                var res = Capture.MutateAndResolve(Board, Colors.P, (nb, m) =>
                {
                    foreach (int q in empt)
                    {
                        nb[q] = Colors.P;
                    }

                    if (m != null)
                    {
                        var rr = m.Get(p).Clone();
                        rr.Dodai = false;
                        rr.Label = "";
                        m.Set(p, rr);
                    }

                    return empt;
                }, Meta);
                if (empt.Any(q => res.Lost.Contains(q)))
                {
                    return MovePreview.Fail("置くとすぐ取られるので打てない（自殺手）", empt);
                }

                if (History.Contains(res.Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", empt);
                }

                return new MovePreview { Pts = empt, Placed = empt, Res = res, Rem = Remaining3(res.Board), DodaiAt = p };
            }

            if (def.Action == "kumotsu")
            {
                return MovePreview.Fail("仕切り直し石は置かない。「使う」を押す");
            }

            if (def.Effect == "sandan")
            {
                var area = new List<int>();
                for (int dr = -1; dr <= 1; dr++)
                {
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int rr = r + dr, cc = c + dc;
                        if (rr >= 0 && rr < N && cc >= 0 && cc < N && Board[rr * N + cc] == Colors.Empty)
                        {
                            area.Add(rr * N + cc);
                        }
                    }
                }

                if (area.Count == 0)
                {
                    return MovePreview.Fail("周りに空き点がない");
                }

                // 空き点が3つ以下なら置く場所は決まるので、コウをここで調べる
                if (area.Count <= 3 && History.Contains(Capture.PlaceStones(Board, Colors.P, area, Meta).Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", area.ToArray());
                }

                return new MovePreview { Sandan = area.ToArray(), Center = p };
            }

            int[] pts;
            var skip = new List<int>();
            if (card.Key == "shirokuro")
            {
                // 白黒二子石：押した点に黒、回転で選んだ向き（上・右・下・左）の隣に白
                int q = Step(p, Oi % 4);
                if (q < 0)
                {
                    return MovePreview.Fail("盤からはみ出す", new[] { p });
                }

                pts = new[] { p, q };
                var occ = pts.Where(x => Board[x] != Colors.Empty).ToArray();
                if (occ.Length > 0)
                {
                    return MovePreview.Fail("石が重なる", pts, occ);
                }
            }
            else if (card.Key == "tsumi")
            {
                // 積み石：石がある点と盤の外は飛ばして、置ける点にだけ置く
                var o = Shapes.Orients(key).All[Oi];
                var list = new List<int>();
                for (int i = 0; i < o.Count; i++)
                {
                    int rr = r + o.Rows[i] - o.AnchorRow, cc = c + o.Cols[i] - o.AnchorCol;
                    if (rr < 0 || rr >= N || cc < 0 || cc >= N)
                    {
                        continue;
                    }

                    int q = rr * N + cc;
                    if (Board[q] == Colors.Empty)
                    {
                        list.Add(q);
                    }
                    else
                    {
                        skip.Add(q);
                    }
                }

                if (list.Count == 0)
                {
                    return MovePreview.Fail("置ける点がない", null, null, skip.ToArray());
                }

                pts = list.ToArray();
            }
            else
            {
                pts = Shapes.PointsFor(N, key, Oi, r, c);
                if (pts == null)
                {
                    return MovePreview.Fail("盤からはみ出す");
                }

                if (Kasane)
                {
                    // 重ね置き：自分の石と重なる点は飛ばして、空いている点にだけ置く。相手の石とは重ねられない
                    var opp = pts.Where(q => Board[q] != Colors.Empty && Board[q] != Colors.P).ToArray();
                    if (opp.Length > 0)
                    {
                        return MovePreview.Fail("相手の石と重なる（重ね置きは自分の石とだけ重ねられる）", pts, opp);
                    }

                    skip.AddRange(pts.Where(q => Board[q] == Colors.P));
                    pts = pts.Where(q => Board[q] == Colors.Empty).ToArray();
                    if (pts.Length == 0)
                    {
                        return MovePreview.Fail("置ける点がない", Array.Empty<int>(), null, skip.ToArray());
                    }
                }
                else
                {
                    var occ = pts.Where(q => Board[q] != Colors.Empty).ToArray();
                    if (occ.Length > 0)
                    {
                        return MovePreview.Fail("石が重なる", pts, occ);
                    }
                }
            }

            if (Kasane && Reserve <= 0)
            {
                return MovePreview.Fail("気合がないので「重ね置き」は使えない（普通の石を2回打つと1つ貯まる）", pts);
            }

            if (def.NeedNormal && !Hand.Where((h, i) => i != Sel && h.Key == "normal").Any())
            {
                return MovePreview.Fail("手札に普通の石がないと使えない", pts);
            }

            // 盤を書き換える効果（跳ね石・オセロ・寝返り石・入れ替え石・染め石）
            string eff = def.Effect;
            if (eff == "mixed")
            {
                var cols = MixedColors(card.Key, pts);
                var mine = pts.Where((q, i) => cols[i] == Colors.P).ToArray();
                var res = Capture.MutateAndResolve(Board, Colors.P, (nb, m) =>
                {
                    for (int i = 0; i < pts.Length; i++)
                    {
                        nb[pts[i]] = cols[i];
                        if (card.Key == "gyaku" && cols[i] == Colors.C && m != null)
                        {
                            m.Set(pts[i], new StoneRec { Fake = true, Label = "偽" });
                        }
                    }

                    return (int[])pts.Clone();
                }, Meta);
                if (mine.All(q => res.Lost.Contains(q)))
                {
                    return MovePreview.Fail("置いてもすぐ取られるので打てない（自殺手）", pts);
                }

                if (History.Contains(res.Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", pts);
                }

                return new MovePreview { Pts = pts, Placed = pts, Res = res, Rem = Remaining3(res.Board), Skip = skip.ToArray(), Cols = cols };
            }

            if (eff == "hane" || eff == "othello" || eff == "negaeri" || eff == "irekae" || eff == "some")
            {
                int d = Oi % 4;
                var pv = new MovePreview { Pts = pts, Skip = skip.ToArray() };
                var placed = new List<int>(pts);
                var res = Capture.MutateAndResolve(Board, Colors.P, (nb, m) =>
                {
                    foreach (int q in pts)
                    {
                        nb[q] = Colors.P;
                    }

                    var touched = new List<int>(pts);
                    if (eff == "hane")
                    {
                        int q = StepOn(nb, pts[0], d), k = 0;
                        while (q >= 0 && nb[q] == Colors.C)
                        {
                            q = StepOn(nb, q, d);
                            k++;
                        }

                        if (k > 0 && q >= 0 && nb[q] == Colors.Empty)
                        {
                            nb[q] = Colors.P;
                            pv.Extra.Add(q);
                            touched.Add(q);
                            placed.Add(q);
                        }
                    }
                    else if (eff == "othello")
                    {
                        int mid = (pts[0] + pts[1]) / 2;
                        if (nb[mid] == Colors.C && !MarkedAt(mid))
                        {
                            nb[mid] = Colors.P;
                            pv.Conv.Add(mid);
                            touched.Add(mid);
                        }
                    }
                    else if (eff == "negaeri")
                    {
                        int q = Step(pts[0], d);
                        if (q >= 0 && nb[q] == Colors.C && !MarkedAt(q))
                        {
                            nb[q] = Colors.P;
                            pv.Conv.Add(q);
                            touched.Add(q);
                        }
                    }
                    else if (eff == "irekae")
                    {
                        int q = Step(pts[0], d);
                        if (q >= 0 && nb[q] == Colors.C && !MarkedAt(q))
                        {
                            nb[pts[0]] = Colors.C;
                            nb[q] = Colors.P;
                            pv.Conv.Add(q);
                            touched.Add(q);
                            placed.Clear();
                            placed.Add(q);
                        }
                    }
                    else
                    {
                        var seen = new HashSet<int>();
                        var g = new List<int>();
                        foreach (int q in Neighbors(pts[0]))
                        {
                            if (nb[q] != Colors.C || seen.Contains(q))
                            {
                                continue;
                            }

                            nb.Group(q, g);
                            seen.UnionWith(g);
                            if (g.Count <= 2 && !g.Any(MarkedAt))
                            {
                                foreach (int s in g)
                                {
                                    nb[s] = Colors.P;
                                    pv.Conv.Add(s);
                                    touched.Add(s);
                                }
                            }
                        }
                    }

                    return touched;
                }, Meta);
                if (placed.All(q => res.Lost.Contains(q)))
                {
                    return MovePreview.Fail("置いてもすぐ取られるので打てない（自殺手）", pts);
                }

                if (History.Contains(res.Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", pts);
                }

                pv.Placed = placed.ToArray();
                pv.Res = res;
                pv.Rem = Remaining3(res.Board);
                return pv;
            }

            // 取られない石は、置いた瞬間から守られている（囲まれた点に置いても残る）
            {
                var res = Capture.PlaceStones(Board, Colors.P, pts, WithGuards(card, pts));
                if (pts.All(q => res.Lost.Contains(q)))
                {
                    return MovePreview.Fail("置いてもすぐ取られるので打てない（自殺手）", pts);
                }

                if (History.Contains(res.Board.Key()))
                {
                    return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", pts);
                }

                return new MovePreview { Pts = pts, Placed = pts, Res = res, Rem = Remaining3(res.Board), Skip = skip.ToArray() };
            }
        }

        int StepOn(RogueBoard b, int p, int d) => Step(p, d);

        /// <summary>置く石の守り（取りの判定の前に付ける）</summary>
        StoneMeta WithGuards(Card card, int[] pts)
        {
            var m = Meta.Clone();
            string eff = card.Def.Effect;

            void Add(int p, Action<StoneRec> f)
            {
                var r = m.Get(p)?.Clone() ?? new StoneRec();
                f(r);
                m.Set(p, r);
            }

            if (eff == "perm")
            {
                foreach (int p in pts)
                {
                    Add(p, r =>
                    {
                        r.Perm = true;
                        r.Label = card.Key == "daikoku" ? "柱" : "杭";
                    });
                }
            }

            if (eff == "kusabi")
            {
                foreach (int p in pts)
                {
                    Add(p, r =>
                    {
                        r.Perm = true;
                        r.Kusabi = true;
                        r.Label = "楔";
                    });
                }
            }

            if (eff == "yoroi")
            {
                foreach (int p in pts)
                {
                    Add(p, r =>
                    {
                        r.Armor = true;
                        r.Label = "鎧";
                    });
                }
            }

            if (eff == "konjo")
            {
                foreach (int p in pts)
                {
                    Add(p, r =>
                    {
                        r.Konjo = true;
                        r.KonjoUntil = PTurn + 1;
                        r.Label = "根";
                    });
                }
            }

            if (eff == "tate")
            {
                foreach (int p in pts)
                {
                    var list = new List<int> { p };
                    list.AddRange(Neighbors(p).Where(q => Board[q] == Colors.P));
                    foreach (int q in list)
                    {
                        Add(q, r =>
                        {
                            r.Shield = true;
                            r.ShieldUntil = PTurn + 1;
                        });
                    }
                }
            }

            return m;
        }

        /// <summary>この石を盤のどこかに置けるか（置けない石は手札で薄く見せる）</summary>
        public bool CanPlaceAnywhere(Card card)
        {
            var def = card.Def;
            if (card.Key == "tsumi" || def.Effect == "sandan")
            {
                return Board.Cells.Any(v => v == Colors.Empty);
            }

            if (def.Action == "kumotsu")
            {
                return Hand.Count > 1;
            }

            if (def.Action == "kuzushi")
            {
                return Board.Cells.Any(v => v == Colors.P);
            }

            if (def.Action == "kinshi")
            {
                var b = CpuBan();
                for (int q = 0; q < Board.Area; q++)
                {
                    if (Board[q] == Colors.Empty && !b.Contains(q))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (def.Action == "ayumi")
            {
                for (int p = 0; p < Board.Area; p++)
                {
                    if (Board[p] != Colors.P)
                    {
                        continue;
                    }

                    for (int q = 0; q < Board.Area; q++)
                    {
                        if (Board[q] == Colors.Empty && SameLine(p, q))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            return CpuCore.PlacementsIn(Board, ShapeOfCard(card), null).Count > 0;
        }
    }
}
