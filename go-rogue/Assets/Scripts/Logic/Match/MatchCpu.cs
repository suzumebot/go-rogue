using System;
using System.Collections.Generic;
using System.Linq;

namespace GoRogue.Game
{
    /// <summary>最後に置いた手（盤の印と、CPU が石を置いたかの判定に使う）</summary>
    public sealed class LastMove
    {
        public int Color;
        public int[] Pts;
    }

    /// <summary>CPU の手番と対局の始め（試作 ui.js の cpuTurn・cpuAdvance・endCpuTurn・newPattern・convertFakes・startBattle）</summary>
    public sealed partial class Match
    {
        static readonly Dictionary<string, string> FxName = new Dictionary<string, string>
        {
            { "kui", "杭石" }, { "bomb", "爆弾石" }, { "negaeri", "寝返り石" }, { "shirokuro", "白黒二子石" },
            { "matta", "待った石" }, { "kinsoku", "通行止め石" }, { "tane", "種まき石" }, { "bun", "分裂石" },
        };

        /// <summary>難易度（GameData.Diffs の番号）</summary>
        public int Diff = 1;

        /// <summary>最後に置いた手。石を置かなかった手番のあとは null</summary>
        public LastMove Last;

        /// <summary>第2形態になったとき、その理由（画面が「第2形態！」を出す。出したら null に戻す）</summary>
        public string Phase2Why;

        public static string SlotName(CpuSlot s) => s.Fx != null ? FxName[s.Fx] : s.S == Shapes.Normal ? "普通の石" : ShapeNames.Of(s.S);

        /// <summary>対局を始める（手札を引き、CPU の最初の模様を決める）</summary>
        public void Start()
        {
            DrawHand(null);
            NewPattern();
            if (InkyoNote != "")
            {
                InkyoNote = "";
            }

            Msg = $"{Cpu.Name}（{Cpu.Kind}）との対局。コミ {Komi.ToString(System.Globalization.CultureInfo.InvariantCulture)}。ヒント：{Cpu.Hint}";
            PlayerTurnStart();
        }

        /// <summary>CPU の次の模様（3手の並び）を決める。最終ボスはここで第2形態になる</summary>
        public void NewPattern()
        {
            var bas = Cpu;
            PatCount++;
            if (bas.Phase2 != null && !Phase2)
            {
                var ph = bas.Phase2;
                int allN = Board.Cells.Count(v => v != Colors.Empty);
                var s = ScoreNow();
                string why = "";
                if (ph.When == "round4OrLosing")
                {
                    if (PatCount >= 4)
                    {
                        why = "CPUの③が3回終わった";
                    }
                    else if (PatCount > 1 && s.C + Komi < s.P)
                    {
                        why = "劣勢になった";
                    }
                }
                else if (ph.When == "fill20")
                {
                    if (allN >= Board.Area * 0.2)
                    {
                        why = "盤の2割が埋まった";
                    }
                }

                if (why != "")
                {
                    Phase2 = true;
                    OrderPos = 0;
                    Msg = $"{bas.Name}が第2形態になった！";
                    Phase2Why = why;
                }
            }

            // 結界師：CPU が③を打つたびに（と対局の初めに）、あなたの石の隣の空き点から1つを選び、次の③まであなたが置けない点にする
            PBanPattern = -1;
            if (bas.Trait == "kekkai")
            {
                var cand = new List<int>();
                for (int p = 0; p < Board.Area; p++)
                {
                    if (Board[p] == Colors.Empty && Neighbors(p).Any(q => Board[q] == Colors.P))
                    {
                        cand.Add(p);
                    }
                }

                if (cand.Count > 0)
                {
                    PBanPattern = cand[(int)(Rng.Next() * cand.Count)];
                }
            }

            string sel = Phase2 ? bas.Phase2.Sel : bas.Sel;
            var pats = Patterns;
            if (sel == "loop")
            {
                PatIdx = 0;
            }
            else if (sel == "random")
            {
                PatIdx = (int)(Rng.Next() * pats.Count);
            }
            else
            {
                var order = bas.Order;
                PatIdx = order[OrderPos++ % order.Count];
            }

            Slot = 0;
            MimicKey = null; // 物真似師：この模様であなたが使った特殊石の形
            var s3raw = pats[PatIdx][2];
            var s3 = s3raw.S == "mimic" ? NormalSlot : s3raw;
            bool ranged = s3.S != Shapes.Normal || s3.Force; // 効果つきの普通の石（杭石・爆弾石）も範囲を予告する
            Range3 = !ranged || Sealed ? null : CpuCore.ComputeRange(Board, s3, LastPts, Rng);
            // 置ける位置がどこにもなければ、このラウンドの3手目は普通の石（大技なし）
            NoRoom3 = !Sealed && ranged && Range3 == null;
            // 策士の読み：③が普通の石でも、2×2 の範囲を予告する（縛り石のあとは 1×1）
            if (Range3 == null && Slot3().S == Shapes.Normal && Chara == "tact")
            {
                Range3 = ReadRange(Sealed ? 1 : 2);
            }

            SetRange3(Range3);
        }

        /// <summary>CPU の1手（罠で飛ぶ・足止め・乗っ取り・投了・効果つきの石・パス・封じ）</summary>
        // ---------------------------------------------------------------- テスト用：CPU の手を代わりに打つ
        // 2026-12-14 に作者の判断で足した（演出やルールを、狙った場面ですぐ確かめるため）。試作にはない。公開のときにまとめて隠す。
        // CPU が手を決めるところだけを差し替え、決めた手を盤に置いて効果を出すところは、ふつうの対局と同じ処理を通す。

        /// <summary>テスト用：次の CpuTurn で、CPU が決める代わりに使う手（null なら CPU が自分で決める）</summary>
        public CpuDecision ManualCpu;

        /// <summary>テスト用：今の CPU の手番に置く石（足止めされていれば普通の石）</summary>
        public CpuSlot ManualSlot()
        {
            var slot = SlotAt(Slot);
            return NerfNext && slot.S != Shapes.Normal ? NormalSlot : slot;
        }

        /// <summary>テスト用：今の CPU の石を点 q（向き oi）に置いたらどうなるか。置けなければ Bad に理由が入る</summary>
        public MovePreview ManualPreview(int q, int oi)
        {
            if (q < 0)
            {
                return null;
            }

            var slot = ManualSlot();
            var all = Shapes.Orients(slot.S).All;
            var pts = Shapes.PointsFor(N, slot.S, ((oi % all.Count) + all.Count) % all.Count, q / N, q % N);
            if (pts == null)
            {
                return MovePreview.Fail("盤からはみ出す");
            }

            var occ = pts.Where(x => Board[x] != Colors.Empty).ToArray();
            if (occ.Length > 0)
            {
                return MovePreview.Fail("石が重なる", pts, occ);
            }

            var ban = CpuBan();
            if (pts.Any(ban.Contains))
            {
                return MovePreview.Fail("CPUが置けない点", pts);
            }

            // ③の大技は、予告した範囲の中にしか置けない（ふつうの CPU と同じ。対称石は最初の石だけ）
            bool big = Slot == 2 && !(NerfNext && SlotAt(Slot).S != Shapes.Normal) && Range3 != null;
            if (big && (slot.S == "taisho" ? !CpuCore.InRange(N, Range3, pts[0]) : !pts.All(x => CpuCore.InRange(N, Range3, x))))
            {
                return MovePreview.Fail("③は範囲の中に置く", pts);
            }

            var res = Capture.PlaceStones(Board, Colors.C, pts, Meta);
            if (pts.All(x => res.Lost.Contains(x)))
            {
                return MovePreview.Fail("置いてもすぐ取られるので打てない（自殺手）", pts);
            }

            if (History.Contains(res.Board.Key()))
            {
                return MovePreview.Fail("同じ盤面に戻るので打てない（コウ）", pts);
            }

            return new MovePreview { Pts = pts, Placed = pts, Res = res, Cols = pts.Select(_ => Colors.C).ToArray() };
        }

        /// <summary>テスト用：CPU の石を点 q（向き oi）に置く手。置けなければ null</summary>
        public CpuDecision ManualPlace(int q, int oi)
        {
            var pv = ManualPreview(q, oi);
            if (pv == null || pv.Bad != null)
            {
                return null;
            }

            return new CpuDecision { Type = "place", Key = ManualSlot().S, Pts = pv.Pts, Res = pv.Res, Range = Slot == 2 ? Range3 : null };
        }

        /// <summary>テスト用：CPU のパス（終局の判定に数える）</summary>
        public static CpuDecision ManualPass()
        {
            return new CpuDecision { Type = "pass", Counted = true, Why = "テスト用：CPUの手をパスにした" };
        }

        public void CpuTurn()
        {
            var manual = ManualCpu; // テスト用：代わりに打つ手（罠で手番が飛ぶときは使わない）
            ManualCpu = null;
            if (Over)
            {
                return;
            }

            // 罠石：CPU の1手が飛ぶ
            if (SkipCpu > 0)
            {
                SkipCpu--;
                Msg = "CPU：罠にかかって、この1手は打てない（終局の判定には数えない）";
                Callout("罠！", "CPUの1手が飛んだ", "you");
                Last = null;
                Marks = null;
                BanNext = new HashSet<int>();
                NerfNext = false;
                CpuTurnBan = null;
                CpuAdvance();
                return;
            }

            var slot = SlotAt(Slot);
            int slotI = Slot;
            var diff = GameData.Diffs[Diff];
            var opts = new CpuOptions { HuntBlockers = Cpu.Hunt, Slot3 = Slot3().S, Ban = CpuBan() };
            opts.TrapAvoid = Rng.Next() < diff.TrapAvoid;
            // 足止め石：この1手は普通の石1つ（どこでもよい）
            bool nerfed = NerfNext && slot.S != Shapes.Normal;
            if (NerfNext)
            {
                NerfNext = false;
                if (nerfed)
                {
                    slot = NormalSlot;
                    slotI = 0;
                    opts.Slot3 = null;
                }
            }

            var view = new CpuView { Board = Board, History = History, LastPts = LastPts, Meta = Meta, Range3 = Range3, Komi = Komi, PlayerPassedCounted = PlayerPassedCounted };
            var d = manual ?? CpuCore.Decide(view, slot, slotI, diff.Noise, Rng, opts);
            if (nerfed && d.Type == "pass" && !d.Counted)
            {
                d.Why = "足止めされて打てる場所がない";
            }

            CpuTurnBan = opts.Ban;
            BanNext = new HashSet<int>();
            string nm = SlotName(slot);
            // 乗っ取り石：③の大技を自分の色で置く
            if (d.Type == "place" && Hijack && Slot == 2)
            {
                Hijack = false;
                var res = Capture.PlaceStones(Board, Colors.P, d.Pts, Meta);
                if (!History.Contains(res.Board.Key()) && !d.Pts.All(q => res.Lost.Contains(q)))
                {
                    CpuLastKey = nerfed ? "normal" : slot.S;
                    ApplyPlace(Colors.P, d.Pts, res);
                    Msg = $"乗っ取り石：CPUの③の{(nerfed ? "普通の石" : nm)}を、あなたの色で置いた！" + (res.Captured.Count > 0 ? $"CPUの石を{res.Captured.Count}つ取った。" : "") + HandleEvents(res.Events, Colors.P);
                    CpuAdvance();
                    return;
                }
            }

            if (d.Type == "resign")
            {
                Msg = $"CPU：投了（{d.Why}）";
                Last = null;
                Marks = null;
                FinishBattle(false, false, true);
                return;
            }

            if (d.Type == "place")
            {
                CpuLastKey = d.FallbackFrom != null || nerfed ? "normal" : slot.S;
                // ボスの効果つきの石：置く前に守りや爆弾を付けてから取りを判定する
                string fx = !nerfed && d.FallbackFrom == null ? slot.Fx : null;
                if (fx == "kui" || fx == "bomb" || fx == "tane" || fx == "bun")
                {
                    var m0 = Meta.Clone();
                    foreach (int q in d.Pts)
                    {
                        StoneRec rec;
                        if (fx == "bomb")
                        {
                            rec = new StoneRec { Bomb = true, Label = "爆" };
                        }
                        else if (fx == "tane")
                        {
                            rec = new StoneRec { CGrow = new CGrowRec { Type = "tane", At = CTurn + 2 }, Label = "種" };
                        }
                        else if (fx == "bun")
                        {
                            rec = new StoneRec { CGrow = new CGrowRec { Type = "bun", Next = CTurn + 3, Left = 3 }, Label = "分" };
                        }
                        else
                        {
                            rec = new StoneRec { Perm = true, Label = "杭" };
                        }

                        m0.Set(q, rec);
                    }

                    var r2 = Capture.PlaceStones(Board, Colors.C, d.Pts, m0);
                    if (!History.Contains(r2.Board.Key()))
                    {
                        d.Res = r2;
                    }
                }

                if (fx == "negaeri" || fx == "shirokuro")
                {
                    // 一番よくなる向きを選ぶ
                    var choices = new List<(int q, int v)[]>();
                    if (fx == "negaeri")
                    {
                        // 寝返り石：あなたの石の隣の空き点すべてから、一番よい置き場所と寝返らせる石を選ぶ
                        var ban = CpuBan();
                        for (int p0 = 0; p0 < Board.Area; p0++)
                        {
                            if (Board[p0] != Colors.Empty || ban.Contains(p0))
                            {
                                continue;
                            }

                            foreach (int q in Neighbors(p0))
                            {
                                if (Board[q] == Colors.P && !MarkedAt(q))
                                {
                                    choices.Add(new[] { (p0, Colors.C), (q, Colors.C) });
                                }
                            }
                        }
                    }
                    else
                    {
                        choices.Add(new[] { (d.Pts[0], Colors.C), (d.Pts[1], Colors.P) });
                        choices.Add(new[] { (d.Pts[0], Colors.P), (d.Pts[1], Colors.C) });
                    }

                    ResolveResult bestRes = null;
                    (int q, int v)[] bestO = null;
                    double bestV = 0;
                    foreach (var o in choices)
                    {
                        var r2 = Capture.MutateAndResolve(Board, Colors.C, (nb, m) =>
                        {
                            foreach (var (q, v) in o)
                            {
                                nb[q] = v;
                            }

                            return o.Select(x => x.q).ToArray();
                        }, Meta);
                        if (History.Contains(r2.Board.Key()))
                        {
                            continue;
                        }

                        if (o.Where(x => x.v == Colors.C).All(x => r2.Lost.Contains(x.q)))
                        {
                            continue;
                        }

                        double v2 = CpuCore.Evaluate(r2.Board, Colors.C);
                        if (bestRes == null || v2 > bestV)
                        {
                            bestRes = r2;
                            bestO = o;
                            bestV = v2;
                        }
                    }

                    if (bestRes != null)
                    {
                        d.Res = bestRes;
                        d.Pts = new[] { bestO[0].q };
                        if (fx == "negaeri")
                        {
                            FxFlip(bestO.Skip(1).Select(x => x.q));
                        }
                    }
                }

                if (fx == "matta" || fx == "kinsoku")
                {
                    int p0 = d.Pts[0], r = p0 / N, c = p0 % N;
                    var ban = new HashSet<int>();
                    if (fx == "matta")
                    {
                        foreach (int q in Neighbors(p0))
                        {
                            ban.Add(q);
                        }
                    }
                    else
                    {
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                int rr = r + dr, cc = c + dc;
                                if (rr >= 0 && rr < N && cc >= 0 && cc < N)
                                {
                                    ban.Add(rr * N + cc);
                                }
                            }
                        }
                    }

                    PBanNext = ban;
                }

                ApplyPlace(Colors.C, d.Pts, d.Res);
                string ev = HandleEvents(d.Res.Events, Colors.C);
                Msg = (d.FallbackFrom != null ? $"CPU：{ShapeNames.Of(d.FallbackFrom)}を置ける場所がないので、普通の石を置いた。" : nerfed ? "CPU：足止めされて、普通の石を置いた。" : $"CPU：{nm}を置いた。")
                    + (d.Res.Captured.Count > 0 ? $"あなたの石が{d.Res.Captured.Count}つ取られた。" : "") + ev;
                // 逆オレオ：CPU の石が偽の石につながったら、すぐに自分の色に変える
                string fk = ConvertFakes();
                if (fk != "")
                {
                    Msg += fk;
                    UpdateBlocked3();
                }
            }
            else if (d.Counted)
            {
                PassCount++;
                Msg = $"CPU：パス（{d.Why}）";
                Callout("パス", "CPU", "cpu");
                Last = null;
                Marks = null;
            }
            else
            {
                bool sealed3 = Slot == 2 && Range3 != null;
                if (sealed3)
                {
                    LogSealed++;
                }

                Msg = sealed3 ? $"CPU：③の{nm}を置けない！ 封じた（パス。終局の判定には数えない）" : $"CPU：{d.Why}のでパス（終局の判定には数えない）";
                // 策士：③を封じたら、奪った手を使える（手札を補充する前に、残りの手札でもう1手打てる）
                if (sealed3 && HandPending && Hand.Count > 0)
                {
                    ExtraTurn = true;
                    ActionsLeft = 1;
                    Msg += " 奪った手：手札を補充する前に、残りの手札でもう1手打てる！";
                }

                if (sealed3)
                {
                    Callout("封じた！", ExtraTurn ? "CPUの③はパス　奪った手：もう1手" : "CPUの③はパス", "you");
                }
                else
                {
                    Callout("パス", "CPU（" + d.Why + "）", "cpu");
                }

                Last = null;
                Marks = null;
            }

            CpuAdvance();
        }

        void CpuAdvance()
        {
            PlayerPassedCounted = false;
            if (Last == null)
            {
                Idle++; // CPU が石を置かなかった（パス・封じ・罠）
            }

            EndCpuTurn();
            // 待っていた手札の補充（奪った手がなかったとき）
            if (HandPending && !ExtraTurn)
            {
                HandPending = false;
                RefreshHand(null);
            }

            Slot++;
            if (Slot >= 3)
            {
                NewPattern();
            }

            UpdateBlocked3();
            if (CheckEnd())
            {
                return;
            }

            PlayerTurnStart();
        }

        /// <summary>CPU の手番の終わり（種まき・分裂の石が増える）</summary>
        void EndCpuTurn()
        {
            CTurn++;
            int t = CTurn, grown = 0;
            string note = "";
            foreach (int p in Meta.Points())
            {
                var rec = Meta.Get(p);
                if (rec == null || rec.CGrow == null || Board[p] != Colors.C)
                {
                    continue;
                }

                var g = rec.CGrow;
                bool due = g.Type == "tane" ? t == g.At : g.Left > 0 && t >= g.Next;
                if (!due)
                {
                    continue;
                }

                var ban = CpuBan();
                if (CpuTurnBan != null)
                {
                    ban.UnionWith(CpuTurnBan);
                }

                var empt = Neighbors(p).Where(q => Board[q] == Colors.Empty && !ban.Contains(q)).ToList();
                if (g.Type == "tane")
                {
                    rec.CGrow = null;
                    rec.Label = "";
                }
                else
                {
                    g.Next = t + 3;
                    g.Left--;
                    if (g.Left == 0)
                    {
                        rec.Label = "";
                    }
                }

                if (empt.Count == 0)
                {
                    continue;
                }

                int q0 = empt[(int)(Rng.Next() * empt.Count)];
                var res = Capture.MutateAndResolve(Board, Colors.C, (nb, m) =>
                {
                    nb[q0] = Colors.C;
                    return new[] { q0 };
                }, Meta);
                if (res.Lost.Contains(q0) || History.Contains(res.Board.Key()))
                {
                    continue;
                }

                Board = res.Board;
                Meta = res.Meta;
                History.Add(Board.Key());
                grown++;
                FxGrow(q0, p, g.Type == "tane" ? "CPU：種まき" : "CPU：分裂", Colors.C);
                if (res.Captured.Count > 0)
                {
                    note += $"あなたの石が{res.Captured.Count}つ取られた。";
                }

                note += HandleEvents(res.Events, Colors.C);
            }

            if (grown > 0)
            {
                Msg += $" CPUの石が{grown}つ増えた（種まき・分裂）。" + note;
            }
        }

        /// <summary>偽の石（逆オレオ）に CPU の石がつながっていれば、その連（4つ以下）を自分の色に変える</summary>
        string ConvertFakes()
        {
            var b = Board;
            string note = "";
            bool any = false;
            var g = new List<int>();
            foreach (int p in Meta.Points())
            {
                var rec = Meta.Get(p);
                if (rec == null || !rec.Fake)
                {
                    continue;
                }

                if (b[p] != Colors.C)
                {
                    Meta.Remove(p);
                    continue;
                }

                b.Group(p, g);
                var real = g.Where(s => !(Meta.Get(s)?.Fake ?? false)).ToList();
                if (real.Count == 0 || real.Any(MarkedAt))
                {
                    continue;
                }

                if (g.Count > 4)
                {
                    continue;
                }

                foreach (int s in g)
                {
                    b[s] = Colors.P;
                    var r = Meta.Get(s);
                    if (r != null && r.Fake)
                    {
                        Meta.Remove(s);
                    }
                }

                FxFlip(g);
                FxText(g[0], "偽の石", "you");
                note += $"偽の石：CPUの石{g.Count}つがあなたの色に変わった！";
                any = true;
            }

            if (any)
            {
                // 色が変わって呼吸点のなくなった CPU の連を取る
                var res = Capture.MutateAndResolve(b, Colors.P, (nb, m) => Enumerable.Range(0, nb.Area).Where(q => nb[q] == Colors.P).ToArray(), Meta);
                Board = res.Board;
                Meta = res.Meta;
                History.Add(Board.Key());
                note += HandleEvents(res.Events, Colors.P);
            }

            return note;
        }
    }
}
