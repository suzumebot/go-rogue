using System;
using System.Collections.Generic;

namespace GoRogue.Game
{
    public enum BoardEventType
    {
        /// <summary>身代わり人形だけが取られた</summary>
        Doll,
        /// <summary>取られない石が残った</summary>
        Guard,
        /// <summary>鎧が1回守って外れた</summary>
        Armor,
        /// <summary>復活石が取られた</summary>
        Seed,
        /// <summary>罠のある石が取られた（Kind に種類）</summary>
        Trap,
        /// <summary>爆弾が取られた</summary>
        Bomb,
    }

    public readonly struct BoardEvent
    {
        public readonly BoardEventType Type;
        public readonly int P;
        public readonly string Kind;

        public BoardEvent(BoardEventType type, int p, string kind = null)
        {
            Type = type;
            P = p;
            Kind = kind;
        }

        public override string ToString() => Kind == null ? Type + "@" + P : Type + ":" + Kind + "@" + P;
    }

    /// <summary>石を置いたり盤を書き換えたりした結果。元の盤と meta は書き換えない</summary>
    public sealed class ResolveResult
    {
        public RogueBoard Board;
        /// <summary>取った相手の石（取った順）</summary>
        public readonly List<int> Captured = new List<int>();
        /// <summary>取られた自分の石（取った順）</summary>
        public readonly List<int> Lost = new List<int>();
        /// <summary>複製した meta（元が null なら null）</summary>
        public StoneMeta Meta;
        public readonly List<BoardEvent> Events = new List<BoardEvent>();
    }

    public readonly struct AreaResult
    {
        public readonly int P;
        public readonly int C;
        /// <summary>点ごとの持ち主（0: どちらでもない）</summary>
        public readonly sbyte[] Owner;

        public AreaResult(int p, int c, sbyte[] owner)
        {
            P = p;
            C = c;
            Owner = owner;
        }
    }

    /// <summary>取りと地の計算（試作 core.js の removeGroup・placeStones・mutateAndResolve・captureIfDead・areaScore）</summary>
    public static class Capture
    {
        /// <summary>
        /// 呼吸点のなくなった連を取る。取った点を返す（守られている石は残る）。
        /// 身代わり人形があり、ほかに取られる石があるときは、人形だけが取られる
        /// </summary>
        public static List<int> RemoveGroup(RogueBoard nb, List<int> stones, StoneMeta meta, List<BoardEvent> events)
        {
            if (meta != null)
            {
                int doll = -1;
                foreach (int s in stones)
                {
                    var r = meta.Get(s);
                    if (r != null && r.Doll)
                    {
                        doll = s;
                        break;
                    }
                }

                if (doll >= 0 && stones.Count > 1)
                {
                    bool othersTaken = false;
                    foreach (int s in stones)
                    {
                        if (s != doll && !(meta.Get(s)?.IsGuarded ?? false))
                        {
                            othersTaken = true;
                            break;
                        }
                    }

                    if (othersTaken)
                    {
                        nb[doll] = Colors.Empty;
                        meta.Remove(doll);
                        events.Add(new BoardEvent(BoardEventType.Doll, doll));
                        return new List<int> { doll };
                    }
                }
            }

            var removed = new List<int>();
            foreach (int s in stones)
            {
                var rec = meta?.Get(s);
                if (rec != null && rec.IsGuarded)
                {
                    events.Add(new BoardEvent(BoardEventType.Guard, s));
                    continue;
                }

                if (rec != null && rec.Armor)
                {
                    var nr = rec.Clone();
                    nr.Armor = false;
                    if (nr.Label == "鎧")
                    {
                        nr.Label = "";
                    }

                    meta.Set(s, nr);
                    events.Add(new BoardEvent(BoardEventType.Armor, s));
                    continue;
                }

                removed.Add(s);
            }

            foreach (int s in removed)
            {
                var rec = meta?.Get(s);
                if (rec != null)
                {
                    if (rec.Seed)
                    {
                        events.Add(new BoardEvent(BoardEventType.Seed, s));
                    }

                    if (!string.IsNullOrEmpty(rec.Trap))
                    {
                        events.Add(new BoardEvent(BoardEventType.Trap, s, rec.Trap));
                    }

                    if (rec.Bomb)
                    {
                        events.Add(new BoardEvent(BoardEventType.Bomb, s));
                    }
                }

                meta?.Remove(s);
                nb[s] = Colors.Empty;
            }

            return removed;
        }

        /// <summary>
        /// 石をまとめて置く。相手の連を先に取り、次に呼吸点のない自分の連を取る。
        /// ただし相手の石を取った連は取らない（杭などで相手の連の一部が残り、置いた石に呼吸点がなくても残る）
        /// </summary>
        public static ResolveResult PlaceStones(RogueBoard b, int color, IList<int> pts, StoneMeta meta0)
        {
            var res = new ResolveResult { Board = b.Clone(), Meta = meta0?.Clone() };
            var nb = res.Board;
            int opp = Colors.Opp(color);
            foreach (int p in pts)
            {
                nb[p] = color;
            }

            var g = new List<int>();
            var done = new HashSet<int>();
            // 石を取った連のうち、守られて残った石（杭・鎧・根性・盾、人形が身代わりになった残り）
            var fought = new HashSet<int>();
            foreach (int p in pts)
            {
                foreach (int q in nb.Neighbors(p))
                {
                    if (nb[q] == opp && !done.Contains(q))
                    {
                        int libs = nb.Group(q, g);
                        done.UnionWith(g);
                        if (libs == 0)
                        {
                            var removed = RemoveGroup(nb, g, res.Meta, res.Events);
                            res.Captured.AddRange(removed);
                            if (removed.Count > 0)
                            {
                                foreach (int s in g)
                                {
                                    if (nb[s] == opp)
                                    {
                                        fought.Add(s);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            var done2 = new HashSet<int>();
            foreach (int p in pts)
            {
                if (nb[p] != color || done2.Contains(p))
                {
                    continue;
                }

                int libs = nb.Group(p, g);
                done2.UnionWith(g);
                // 相手の石を取った連は自殺手にならない（取った連の残りの石に接していれば、呼吸点がなくても残る）
                if (libs == 0 && !TouchesAny(nb, g, fought))
                {
                    res.Lost.AddRange(RemoveGroup(nb, g, res.Meta, res.Events));
                }
            }

            return res;
        }

        static bool TouchesAny(RogueBoard b, List<int> stones, HashSet<int> set)
        {
            if (set.Count == 0)
            {
                return false;
            }

            foreach (int s in stones)
            {
                foreach (int q in b.Neighbors(s))
                {
                    if (set.Contains(q))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 盤を書き換えてから取りを判定する（オセロ・寝返り・入れ替えなど）。
        /// mutate は複製した盤と meta を書き換え、変わった点の一覧を返す。変わった点とその周りについて、相手の連 → 自分の連の順に取る
        /// </summary>
        public static ResolveResult MutateAndResolve(RogueBoard b, int color, Func<RogueBoard, StoneMeta, IList<int>> mutate, StoneMeta meta0)
        {
            var res = new ResolveResult { Board = b.Clone(), Meta = meta0?.Clone() };
            var nb = res.Board;
            int opp = Colors.Opp(color);
            var touched = mutate(nb, res.Meta) ?? Array.Empty<int>();
            var g = new List<int>();
            var done = new HashSet<int>();
            foreach (int t in touched)
            {
                foreach (int q in AndNeighbors(nb, t))
                {
                    if (nb[q] == opp && !done.Contains(q))
                    {
                        int libs = nb.Group(q, g);
                        done.UnionWith(g);
                        if (libs == 0)
                        {
                            res.Captured.AddRange(RemoveGroup(nb, g, res.Meta, res.Events));
                        }
                    }
                }
            }

            // 自分の連も、変わった点とその周りを調べる（相手の色で置いた石が、自分の連の最後の呼吸点をふさぐことがある）
            var done2 = new HashSet<int>();
            foreach (int t in touched)
            {
                foreach (int q in AndNeighbors(nb, t))
                {
                    if (nb[q] != color || done2.Contains(q))
                    {
                        continue;
                    }

                    int libs = nb.Group(q, g);
                    done2.UnionWith(g);
                    if (libs == 0)
                    {
                        res.Lost.AddRange(RemoveGroup(nb, g, res.Meta, res.Events));
                    }
                }
            }

            return res;
        }

        static IEnumerable<int> AndNeighbors(RogueBoard b, int p)
        {
            yield return p;
            foreach (int q in b.Neighbors(p))
            {
                yield return q;
            }
        }

        /// <summary>守りが切れた石などについて、その点の連に呼吸点がなければ取る。取った点は Captured に入る</summary>
        public static ResolveResult CaptureIfDead(RogueBoard b, StoneMeta meta, int p)
        {
            var res = new ResolveResult { Board = b.Clone(), Meta = meta.Clone() };
            if (res.Board[p] == Colors.Empty)
            {
                return res;
            }

            var g = new List<int>();
            if (res.Board.Group(p, g) == 0)
            {
                res.Captured.AddRange(RemoveGroup(res.Board, g, res.Meta, res.Events));
            }

            return res;
        }

        /// <summary>地の計算（盤上の石はすべて生き。片方の色だけに囲まれた空き点がその色の地。呪われた点はプレイヤーの地）</summary>
        public static AreaResult AreaScore(RogueBoard b)
        {
            int n = b.N, area = n * n, sp = 0, sc = 0;
            var owner = new sbyte[area];
            var seen = new bool[area];
            var cursed = b.Cursed;
            for (int p = 0; p < area; p++)
            {
                int v = b[p];
                if (v == Colors.P)
                {
                    sp++;
                    owner[p] = Colors.P;
                }
                else if (v == Colors.C)
                {
                    sc++;
                    owner[p] = Colors.C;
                }
                else if (cursed != null && cursed.Contains(p))
                {
                    sp++;
                    owner[p] = Colors.P;
                    seen[p] = true;
                }
            }

            var region = new List<int>();
            for (int p = 0; p < area; p++)
            {
                if (b[p] != Colors.Empty || seen[p])
                {
                    continue;
                }

                region.Clear();
                region.Add(p);
                seen[p] = true;
                int touch = 0;
                for (int i = 0; i < region.Count; i++)
                {
                    foreach (int q in b.Neighbors(region[i]))
                    {
                        int v = b[q];
                        if (v == Colors.Empty)
                        {
                            if (cursed != null && cursed.Contains(q))
                            {
                                touch |= Colors.P;
                            }
                            else if (!seen[q])
                            {
                                seen[q] = true;
                                region.Add(q);
                            }
                        }
                        else
                        {
                            touch |= v;
                        }
                    }
                }

                if (touch == Colors.P || touch == Colors.C)
                {
                    foreach (int q in region)
                    {
                        owner[q] = (sbyte)touch;
                    }

                    if (touch == Colors.P)
                    {
                        sp += region.Count;
                    }
                    else
                    {
                        sc += region.Count;
                    }
                }
            }

            return new AreaResult(sp, sc, owner);
        }
    }
}
