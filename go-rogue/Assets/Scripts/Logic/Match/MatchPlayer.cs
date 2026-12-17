using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GoRogue.Game
{
    /// <summary>プレイヤーの手番（試作 ui.js の playerPlace・afterPlayer・endPlayerTurn など）</summary>
    public sealed partial class Match
    {
        static readonly Dictionary<string, string> TrapLabel = new Dictionary<string, string> { { "wana", "罠" }, { "jirai", "爆" }, { "noroi", "呪" }, { "hofuku", "報" } };

        // ---- 手札を選ぶ・回す

        public void SelectCard(int i)
        {
            if (Busy || Over || i >= Hand.Count || Rendan != null)
            {
                return;
            }

            MoveFrom = -1;
            if (Sel == i)
            {
                Rotate();
            }
            else
            {
                Sel = i;
                Oi = 0;
                Kasane = false;
                Cursor = -1;
            }
        }

        public void Rotate() => Oi = (Oi % 4 + 1) % 4 + (Oi >= 4 ? 4 : 0);

        public void Flip() => Oi ^= 4;

        // ---- 置く

        /// <summary>選んでいる石を Cursor に置く</summary>
        public void PlayerPlace()
        {
            if (Busy || Over || Cursor < 0)
            {
                return;
            }

            if (Rendan != null)
            {
                RendanSecond();
                return;
            }

            if (Sel < 0)
            {
                return;
            }

            var pv0 = Preview(Cursor);
            if (pv0 != null && pv0.Pick >= 0)
            {
                MoveFrom = pv0.Pick;
                Cursor = -1;
                Msg = "歩石：動かす先（同じ行か列の空き点）を押す。ほかの自分の石を押すと選び直せる";
                return;
            }

            // 散弾石：3×3の空き点からランダムに3つ
            var pv = pv0;
            if (pv != null && pv.Sandan != null)
            {
                var ban = PBan();
                var list = pv.Sandan.Where(q => !ban.Contains(q)).ToList();
                Rng.Shuffle(list);
                var chosen = list.Take(3).ToArray();
                var res0 = Capture.PlaceStones(Board, Colors.P, chosen, Meta);
                pv = History.Contains(res0.Board.Key()) ? MovePreview.Fail("同じ盤面に戻るので打てない（コウ）") : new MovePreview { Pts = chosen, Placed = chosen, Res = res0 };
            }

            if (pv == null || pv.Bad != null)
            {
                Msg = pv != null ? pv.Bad : "";
                return;
            }

            var card = Hand[Sel];
            var def = card.Def;
            Hand.RemoveAt(Sel);
            string note = "";
            if (def.NeedNormal)
            {
                int i = Hand.FindIndex(h => h.Key == "normal");
                Exile.Add(Hand[i]);
                Hand.RemoveAt(i);
                note += "普通の石1枚を生贄にした。";
            }

            if (card.Key == "souji")
            {
                var from = Draw;
                int i = Draw.FindIndex(d => d.Key == "normal");
                if (i < 0)
                {
                    i = Discard.FindIndex(d => d.Key == "normal");
                    from = Discard;
                }

                if (i < 0)
                {
                    // 山にも捨て札にもなければ、手札から（2026-12-15 作者の判断）
                    i = Hand.FindIndex(d => d.Key == "normal");
                    from = Hand;
                }

                if (i >= 0)
                {
                    Exile.Add(from[i]);
                    from.RemoveAt(i);
                    note += from == Hand ? "手札の普通の石を1枚除外した。" : "普通の石を1枚除外した。";
                }
            }

            if (card.Key == "seicho")
            {
                Uses[card.Id] = (Uses.TryGetValue(card.Id, out var u) ? u : 0) + 1;
            }

            // プレイ記録：使った石（重ね置きで打ったものは別に数える）
            string usedKey = card.Key + (Kasane ? "(重ね置き)" : "");
            LogUsed[usedKey] = (LogUsed.TryGetValue(usedKey, out var used) ? used : 0) + 1;
            if (Kasane)
            {
                LogResUsed++;
            }

            if (Kasane)
            {
                Reserve--;
                note += "気合を1つ使って、重ね置きした。";
            }
            else if (card.Key == "normal" && Reserve < ReserveMax)
            {
                ReserveStepCount++;
                if (ReserveStepCount >= ReserveStep)
                {
                    ReserveStepCount = 0;
                    Reserve++;
                    note += $"{ResName}が1つ貯まった。";
                }
            }

            if (def.Exile)
            {
                Exile.Add(card);
            }
            else
            {
                Discard.Add(card);
            }

            AnimUseId = card.Id; // 試作の animUse（札が盤へ飛ぶ演出だけに使う）
            AnimUsePts = pv.Placed ?? pv.Pts;
            ApplyPlace(Colors.P, pv.Placed ?? pv.Pts, pv.Res);
            note += HandleEvents(pv.Res.Events, Colors.P);
            note += ApplyAcroEffect(card, pv);
            note += ApplyEffect(card, pv.Pts, pv.Res);

            if (card.Plus && Reserve < ReserveMax)
            {
                Reserve++;
                note += $"＋：{ResName}が1つ貯まった。";
            }

            Msg = (pv.Res.Captured.Count > 0 ? $"石を{pv.Res.Captured.Count}つ取った。" : "") + (pv.Res.Lost.Count > 0 ? $"自分の石が{pv.Res.Lost.Count}つ取られた。" : "") + note;
            if (Cpu.Trait == "mimic" && card.Key != "normal")
            {
                string k = ShapeOfCard(card);
                if (k != Shapes.Normal && Shapes.Exists(k))
                {
                    MimicKey = k;
                    NoRoom3 = false;
                    SetRange3(CpuCore.ComputeRange(Board, new CpuSlot { S = k, R = "自" }, LastPts, Rng));
                    if (Range3 == null)
                    {
                        NoRoom3 = true;
                    }

                    UpdateBlocked3();
                    Msg += $" 鏡写し：CPUの③が{ShapeNames.Of(k)}になった！";
                }
            }

            Sel = -1;
            Kasane = false;
            Cursor = -1;
            Oi = 0;
            MoveFrom = -1;
            // 連打石：続けて2か所目を置く（手数はまだ減らさない）
            if (def.Effect == "rendan")
            {
                Rendan = "rendan";
                if (AnySimple())
                {
                    Msg += " 連打石：もう1か所に置く";
                    return;
                }

                Rendan = null;
                Msg += " 連打石：2か所目に置ける点がない。";
            }

            // 封じ石：③の範囲の中に置いたら、範囲の中にもう1つ
            if (def.Effect == "fuji" && FujiExtra)
            {
                FujiExtra = false;
                Rendan = "fuji";
                if (AnySimple())
                {
                    Msg += " 封じ石：③の範囲の中に、もう1つ置ける";
                    return;
                }

                Rendan = null;
                Msg += " 封じ石：範囲の中にもう置ける点がない。";
            }

            // 予約石：続けて予約する点を選ぶ（手数はまだ減らさない）
            if (def.Effect == "yoyaku" && Board[pv.Placed[0]] == Colors.P)
            {
                Rendan = "yoyaku";
                if (AnySimple())
                {
                    Msg += " 予約石：予約する点（空き点）を押す";
                    return;
                }

                Rendan = null;
                Msg += " 予約石：予約できる点がない。";
            }

            if (!(def.Effect == "hayauchi" || def.Action == "ayumi"))
            {
                ActionsLeft--;
            }

            AfterPlayer();
        }

        bool AnySimple()
        {
            for (int q = 0; q < Board.Area; q++)
            {
                if (Board[q] == Colors.Empty && PreviewSimple(q).Bad == null)
                {
                    return true;
                }
            }

            return false;
        }

        void RendanSecond()
        {
            var pv = PreviewSimple(Cursor);
            if (pv.Bad != null)
            {
                Msg = pv.Bad;
                return;
            }

            if (Rendan == "yoyaku")
            {
                int c = Cursor;
                if (Pending.Any(s => s.P == c))
                {
                    Msg = "その点はもう予約してある";
                    return;
                }

                Pending.Add(new PendingStone { P = Cursor, At = PTurn + 1, Rsv = true });
                Msg = "予約石：予約した。次の自分の手番の終わりに、空いていれば石が置かれる。";
                Rendan = null;
                Cursor = -1;
                ActionsLeft--;
                AfterPlayer();
                return;
            }

            ApplyPlace(Colors.P, pv.Placed, pv.Res);
            string ev = HandleEvents(pv.Res.Events, Colors.P);
            LastPts[Colors.P] = LastPts[Colors.P].Concat(pv.Placed).ToArray();
            Msg = (Rendan == "fuji" ? "封じ石：範囲の中にもう1つ置いた。" : "連打石：2か所目を置いた。") + (Blocked3 ? "③を封じた！" : "") + (pv.Res.Captured.Count > 0 ? $"石を{pv.Res.Captured.Count}つ取った。" : "") + ev;
            Rendan = null;
            Cursor = -1;
            ActionsLeft--;
            AfterPlayer();
        }

        public void ApplyPlace(int color, int[] pts, ResolveResult res)
        {
            Board = res.Board;
            if (res.Meta != null)
            {
                Meta = res.Meta;
            }

            History.Add(res.Board.Key());
            LastPts[color] = pts;
            Last = new LastMove { Color = color, Pts = pts };
            Marks = new GoneMarks { Captured = new List<int>(res.Captured), Lost = new List<int>(res.Lost) };
            PassCount = 0;
            Idle = 0;
            Moves++;
            UpdateBlocked3();
        }

        /// <summary>軽業師の石の、置いたあとの効果</summary>
        string ApplyAcroEffect(Card card, MovePreview pv)
        {
            var def = card.Def;
            string note = "";
            if (def.Effect == "tobiishi" && Reserve < 2)
            {
                Reserve++;
                note += $"身軽石：{ResName}が1つ増えた。";
            }

            if (def.Effect == "draw1")
            {
                note += DrawNote(def.Name);
            }

            if (def.Effect == "hayauchi")
            {
                HayauchiCont = true;
                note += "早打ち石：CPUの手番を挟まず、続けてもう1手打てる（この手は3手に数えない）。";
            }

            if (def.Effect == "sakiokuri")
            {
                KeepN++;
                note += KeepN > 1 ? $"先送り石：この手札の終わりに{KeepN}枚まで持ち越せる。" : "先送り石：この手札の終わりに1枚を持ち越せる。";
            }

            if (pv.Extra.Count > 0)
            {
                note += "跳ね石：壁を飛び越えて、もう1つ置いた。";
            }

            if (pv.Conv.Count > 0)
            {
                FxFlip(pv.Conv);
                note += def.Effect == "irekae" ? "相手の石と入れ替えた。" : $"相手の石を{pv.Conv.Count}つ自分の色に変えた。";
            }

            if (def.Effect == "sandan")
            {
                note += $"散弾石：{pv.Placed.Length}か所に置いた。";
            }

            if (def.Action == "ayumi")
            {
                HayauchiCont = true;
                note += "歩石：石を動かした（3手に数えない。続けて打てる）。";
            }

            if (pv.Kuzushi >= 0)
            {
                note += "崩し石：自分の石を1つ取り除いた。";
            }

            if (pv.Kinshi >= 0)
            {
                NoEntry.Add(pv.Kinshi);
                note += "立入禁止石：この局の間、CPUはその点に置けない。";
            }

            if (pv.DodaiAt >= 0)
            {
                note += $"土台石：上下左右に{pv.Placed.Length}つ置いた。";
            }

            if (InkyoNote != "")
            {
                note += InkyoNote;
                InkyoNote = "";
            }

            note += ApplyTactEffect(card, pv);
            return note;
        }

        /// <summary>策士の石の、置いたあとの効果</summary>
        string ApplyTactEffect(Card card, MovePreview pv)
        {
            var def = card.Def;
            var alive = (pv.Placed ?? pv.Pts).Where(q => Board[q] == Colors.P).ToList();
            int p = alive.Count > 0 ? alive[0] : -1;
            bool in3 = alive.Any(q => Range3 != null && CpuCore.InRange(N, Range3, q));
            string note = "";
            switch (def.Effect)
            {
                case "fuji":
                    if (in3)
                    {
                        FujiExtra = true;
                    }

                    break;
                case "yomisuji":
                    if (in3)
                    {
                        note += DrawNote("読み筋石");
                    }

                    break;
                case "ashidome":
                    NerfNext = true;
                    note += "足止め石：CPUの次の1手は普通の石1つになる。";
                    break;
                case "matta":
                    if (p >= 0)
                    {
                        foreach (int q in Neighbors(p))
                        {
                            BanNext.Add(q);
                        }
                    }

                    note += "待った石：CPUの次の手は、この石の上下左右に置けない。";
                    break;
                case "kinsoku":
                    if (p >= 0)
                    {
                        int r = p / N, c = p % N;
                        for (int dr = -1; dr <= 1; dr++)
                        {
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                int rr = r + dr, cc = c + dc;
                                if (rr >= 0 && rr < N && cc >= 0 && cc < N)
                                {
                                    BanNext.Add(rr * N + cc);
                                }
                            }
                        }
                    }

                    note += "通行止め石：CPUの次の手は、この周り3×3に置けない。";
                    break;
                case "yudo":
                    if (p >= 0 && Range3 != null)
                    {
                        var rv = Range3V ?? Range3;
                        int r = p / N, c = p % N;
                        // この石を中心にする。盤からはみ出す分は範囲から削る（5×5を隅に寄せると3×3になる）
                        SetRange3(new BoardRange(r - FloorDiv(rv.H - 1, 2), c - FloorDiv(rv.W - 1, 2), rv.H, rv.W));
                        Blocked3 = Remaining3(Board) == 0;
                        note += "誘導石：③の範囲を動かした。" + (Blocked3 ? "③はもう置けない！" : "");
                    }
                    else
                    {
                        note += "誘導石：動かす③の範囲がない。";
                    }

                    break;
                case "trap":
                    if (p >= 0)
                    {
                        var r = Meta.Get(p)?.Clone() ?? new StoneRec();
                        r.Trap = def.Trap;
                        r.Label = TrapLabel[def.Trap];
                        r.Seq = SeqN++;
                        Meta.Set(p, r);
                    }

                    break;
                case "kekkai":
                    if (p >= 0)
                    {
                        var r = Meta.Get(p)?.Clone() ?? new StoneRec();
                        r.Kekkai = true;
                        r.Label = "聖";
                        r.Seq = SeqN++;
                        Meta.Set(p, r);
                    }

                    break;
                case "fuin":
                    Sealed = true;
                    NoRoom3 = false;
                    SetRange3(ReadRange(1));
                    UpdateBlocked3();
                    note += "縛り石：この局の間、CPUの③は普通の石になり、範囲は1点だけになる。";
                    break;
                case "nottori":
                    Hijack = true;
                    note += "乗っ取り石：CPUの次の③は、あなたの色で置かれる。";
                    break;
                case "kagami":
                    note += $"鏡写し石：{(ShapeOfCard(card) == Shapes.Normal ? "普通の石" : ShapeNames.Of(ShapeOfCard(card)))}として置いた。";
                    break;
            }

            return note;
        }

        static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

        /// <summary>置いた石に効果を付ける</summary>
        string ApplyEffect(Card card, int[] pts, ResolveResult res)
        {
            var def = card.Def;
            var alive = pts.Where(q => Board[q] == Colors.P).ToList();
            string note = "";

            void Set(int q, Action<StoneRec> f)
            {
                var r = Meta.Get(q)?.Clone() ?? new StoneRec();
                f(r);
                r.Seq = SeqN++;
                Meta.Set(q, r);
            }

            if (card.Key == "tsumi")
            {
                Tsumi++;
                note += $"積み石：次は{new[] { "1つ", "二子", "団子" }[Math.Min(Tsumi, 2)]}。";
            }

            if (alive.Count == 0)
            {
                return note;
            }

            int p = alive[0];
            switch (def.Effect)
            {
                case "perm":
                    foreach (int q in alive)
                    {
                        Set(q, r =>
                        {
                            r.Perm = true;
                            r.Label = card.Key == "daikoku" ? "柱" : "杭";
                        });
                    }

                    break;
                case "kusabi":
                    Set(p, r =>
                    {
                        r.Perm = true;
                        r.Kusabi = true;
                        r.Label = "楔";
                    });
                    break;
                case "yoroi":
                    Set(p, r =>
                    {
                        r.Armor = true;
                        r.Label = "鎧";
                    });
                    break;
                case "konjo":
                    Set(p, r =>
                    {
                        r.Konjo = true;
                        r.KonjoUntil = PTurn + 1;
                        r.Label = "根";
                    });
                    break;
                case "tate":
                {
                    var targets = new List<int> { p };
                    targets.AddRange(Neighbors(p).Where(q => Board[q] == Colors.P));
                    foreach (int q in targets)
                    {
                        Set(q, r =>
                        {
                            r.Shield = true;
                            r.ShieldUntil = PTurn + 1;
                        });
                    }

                    note += $"盾石：{targets.Count}つの石を守る。";
                    break;
                }

                case "doll":
                    Set(p, r =>
                    {
                        r.Doll = true;
                        r.Label = "身";
                    });
                    break;
                case "tane":
                    Set(p, r =>
                    {
                        r.Seed = true;
                        r.Label = "復";
                    });
                    break;
                case "tanemaki":
                    Set(p, r => r.Timer = new TimerRec { Type = "tanemaki", Placed = PTurn });
                    break;
                case "dodai":
                    Set(p, r =>
                    {
                        r.Dodai = true;
                        r.Label = "土";
                    });
                    break;
                case "bunretsu":
                    Set(p, r => r.Timer = new TimerRec { Type = "bunretsu", Placed = PTurn, Times = 0 });
                    break;
                case "nobi":
                    Set(p, r => r.Grow = new GrowRec { Type = "nobi", Dir = Oi % 4, Tip = p, Left = 4 });
                    break;
                case "tsuru":
                    Set(p, r => r.Grow = new GrowRec { Type = "tsuru", Tip = p, Left = 4 });
                    break;
                case "ishizue":
                {
                    var g = new List<int>();
                    Board.Group(p, g);
                    if (g.Count >= 4)
                    {
                        note += DrawNote("礎石");
                    }

                    break;
                }
            }

            return note;
        }

        // ---- 取りの判定で起きたこと

        /// <summary>取りの判定で起きたこと（守った、鎧が外れた、人形、罠、爆弾、種）。mover は手を打った側</summary>
        public string HandleEvents(List<BoardEvent> events, int mover)
        {
            string note = "";
            if (events == null)
            {
                return note;
            }

            foreach (var e in events)
            {
                switch (e.Type)
                {
                    case BoardEventType.Guard:
                        note += "守った！";
                        FxText(e.P, "守った", mover == Colors.C ? "you" : "cpu");
                        break;
                    case BoardEventType.Armor:
                        note += "鎧が外れた！";
                        FxText(e.P, "鎧が外れた", "you");
                        FxRing(e.P, "you");
                        {
                            // 2026-12-14：鎧が外れた石は、次の自分の手番の終わりに呼吸点がなければ取られる（囲まれたまま残り続けないように）
                            var ar = Meta.Get(e.P);
                            if (ar != null)
                            {
                                ar = ar.Clone();
                                ar.ArmorBroken = true;
                                Meta.Set(e.P, ar);
                            }
                        }

                        break;
                    case BoardEventType.Doll:
                        note += "身代わり人形が身代わりになった！";
                        FxText(e.P, "身代わり", "you");
                        FxRing(e.P, "you");
                        break;
                    // 罠・爆弾は、誰に取られても（自分の白黒二子石などで取らせても）発動する
                    case BoardEventType.Trap:
                        note += SpringTrap(e);
                        break;
                    case BoardEventType.Bomb:
                        note += Explode(e.P, Colors.P);
                        break;
                    case BoardEventType.Seed:
                        Pending.Add(new PendingStone { P = e.P, At = mover == Colors.P ? PTurn + 1 : PTurn });
                        note += "種が残った。";
                        FxText(e.P, "復活の種が残った", "you");
                        break;
                }
            }

            if (events.Any(e => e.Type == BoardEventType.Trap))
            {
                History.Add(Board.Key());
            }

            var parts = note.Split('！');
            var distinct = new List<string>();
            foreach (var s in parts)
            {
                if (!distinct.Contains(s))
                {
                    distinct.Add(s);
                }
            }

            return Regex.Replace(string.Join("！", distinct), "！！+", "！");
        }

        /// <summary>爆弾石の爆発：取られた点 p の上下左右にある victim の色の石を、1つずつすべて取る（連鎖する）</summary>
        string Explode(int p, int victim)
        {
            var b = Board;
            var ev = new List<BoardEvent>();
            var removed = new List<int>();
            var targets = Neighbors(p).Where(q => b[q] == victim).ToList();
            string who = victim == Colors.P ? "あなた" : "CPU";
            if (targets.Count == 0)
            {
                return $"爆弾石が爆発したが、隣に{who}の石がなかった。";
            }

            bool dollUsed = false;
            var g = new List<int>();
            foreach (int q in targets)
            {
                if (b[q] != victim)
                {
                    continue;
                }

                int target = q;
                // 身代わり人形のある連なら、人形が身代わりになる（1回の爆発で1回まで）
                if (!dollUsed && !(Meta.Get(q)?.IsGuarded ?? false))
                {
                    b.Group(q, g);
                    int doll = -1;
                    foreach (int s in g)
                    {
                        var r = Meta.Get(s);
                        if (s != q && r != null && r.Doll && !r.IsGuarded)
                        {
                            doll = s;
                            break;
                        }
                    }

                    if (doll >= 0)
                    {
                        target = doll;
                        dollUsed = true;
                    }
                }

                removed.AddRange(Capture.RemoveGroup(b, new List<int> { target }, Meta, ev));
            }

            History.Add(b.Key());
            if (Marks != null)
            {
                (victim == Colors.P ? Marks.Lost : Marks.Captured).AddRange(removed);
            }

            FxRing(p, "boom");
            Callout("爆発！", removed.Count > 0 ? $"{who}の石が{removed.Count}つ取られた" : "", victim == Colors.P ? "cpu" : "you");
            return "爆弾石が爆発！" + (removed.Count > 0 ? $"{who}の石が{removed.Count}つ取られた。" : "") + HandleEvents(ev, victim == Colors.P ? Colors.C : Colors.P);
        }

        /// <summary>罠の石が取られたとき</summary>
        string SpringTrap(BoardEvent e)
        {
            var b = Board;
            if (e.Kind == "wana")
            {
                SkipCpu++;
                FxRing(e.P, "you");
                FxText(e.P, "罠", "you");
                return "罠石にかかった！ CPUの次の1手が飛ぶ。";
            }

            if (e.Kind == "noroi")
            {
                var cur = b.Cursed != null ? new HashSet<int>(b.Cursed) : new HashSet<int>();
                cur.Add(e.P);
                b.Cursed = cur;
                FxRing(e.P, "curse");
                Callout("呪い！", "その点はあなたの地になった", "you");
                return "呪い石：その点は終局までCPUが置けない、あなたの地になった。";
            }

            if (e.Kind == "jirai")
            {
                return Explode(e.P, Colors.C);
            }

            if (e.Kind == "hofuku")
            {
                List<int> best = null;
                int bestLibs = 0;
                var seen = new HashSet<int>();
                for (int q = 0; q < b.Area; q++)
                {
                    if (b[q] != Colors.C || seen.Contains(q))
                    {
                        continue;
                    }

                    var g = new List<int>();
                    int libs = b.Group(q, g);
                    seen.UnionWith(g);
                    if (best == null || libs < bestLibs || (libs == bestLibs && g.Count > best.Count))
                    {
                        best = g;
                        bestLibs = libs;
                    }
                }

                string after = "";
                int k = 0;
                if (best != null)
                {
                    var ev = new List<BoardEvent>();
                    var removed = new List<int>();
                    foreach (int q in best)
                    {
                        if (b[q] == Colors.C)
                        {
                            removed.AddRange(Capture.RemoveGroup(b, new List<int> { q }, Meta, ev));
                        }
                    }

                    History.Add(b.Key());
                    after = HandleEvents(ev, Colors.P);
                    k = removed.Count;
                }

                FxRing(e.P, "you");
                Callout("報復！", k > 0 ? $"CPUの石を{k}つ取った" : "取れる石がなかった", "you");
                return (k > 0 ? $"報復石！ CPUの石を{k}つ取った。" : "報復石：取れるCPUの石がなかった。") + after;
            }

            return "";
        }

        // ---- 手番の終わり

        /// <summary>自動で石を置く（伸び石など）。置けたら true</summary>
        bool AutoPlace(int p, int src, string label)
        {
            if (Board[p] != Colors.Empty)
            {
                return false;
            }

            var res = Capture.PlaceStones(Board, Colors.P, new[] { p }, Meta);
            if (res.Lost.Contains(p) || History.Contains(res.Board.Key()))
            {
                return false;
            }

            Board = res.Board;
            Meta = res.Meta;
            History.Add(res.Board.Key());
            AutoPts.Add(p);
            FxGrow(p, src, label ?? "", Colors.P);
            if (res.Captured.Count > 0)
            {
                AutoNote += $"石を{res.Captured.Count}つ取った。";
            }

            AutoNote += HandleEvents(res.Events, Colors.P);
            return true;
        }

        /// <summary>自分の手番の終わりの処理（復活・予約・種まき・分裂・伸び・蔓、根性と盾の期限）</summary>
        void EndPlayerTurn()
        {
            PBanNext = null;
            int t = PTurn;
            AutoPts = new List<int>();
            AutoNote = "";
            // 復活石の芽と予約石
            var keep = new List<PendingStone>();
            foreach (var s in Pending.ToList())
            {
                if (s.At > t)
                {
                    keep.Add(s);
                    continue;
                }

                if (AutoPlace(s.P, -1, s.Rsv ? "予約" : "復活"))
                {
                    AutoNote += s.Rsv ? "予約した点に石が置かれた。" : "復活石から石が生えた。";
                }
                else if (s.Rsv)
                {
                    AutoNote += "予約した点に置けなかった。";
                }
            }

            // 試作の filter と同じく、この間に足された種（生えた石が取った復活石）は残らない
            Pending = keep;

            var entries = Meta.All.Select((kv, i) => (kv.Key, kv.Value.Seq, i)).OrderBy(x => x.Seq).ThenBy(x => x.i).Select(x => x.Key).ToList();
            foreach (int p in entries)
            {
                var rec = Meta.Get(p);
                if (rec == null || Board[p] != Colors.P)
                {
                    continue;
                }

                if (rec.Timer != null && rec.Timer.Type == "tanemaki" && t == rec.Timer.Placed + 2)
                {
                    var cand = Neighbors(p).Where(q => Board[q] == Colors.Empty).ToList();
                    if (cand.Count > 0 && AutoPlace(Rng.Pick(cand), p, "種まき"))
                    {
                        AutoNote += "種まき石から石が生えた。";
                    }

                    var r1 = Meta.Get(p)?.Clone() ?? new StoneRec();
                    r1.Timer = null;
                    Meta.Set(p, r1);
                }

                if (rec.Timer != null && rec.Timer.Type == "bunretsu" && t > rec.Timer.Placed && (t - rec.Timer.Placed) % 3 == 0 && rec.Timer.Times < 3)
                {
                    var cand = Neighbors(p).Where(q => Board[q] == Colors.Empty).ToList();
                    bool ok = false;
                    if (cand.Count > 0)
                    {
                        ok = AutoPlace(Rng.Pick(cand), p, "分裂");
                    }

                    if (ok)
                    {
                        AutoNote += "分裂石が増えた。";
                    }

                    var r2 = Meta.Get(p);
                    if (r2 != null)
                    {
                        r2 = r2.Clone();
                        r2.Timer = new TimerRec { Type = rec.Timer.Type, Placed = rec.Timer.Placed, Times = rec.Timer.Times + 1 };
                        Meta.Set(p, r2);
                    }
                }

                if (rec.Grow != null && rec.Grow.Left > 0)
                {
                    var g = rec.Grow;
                    // 一番先の石が取られていたら、元の石から自分の石がつながっている先から伸びる（取られた跡に置かれた相手の石を飛び越えない）
                    int tip = g.Tip;
                    if (Board[tip] != Colors.P)
                    {
                        tip = p;
                        if (g.Type == "nobi")
                        {
                            for (int q = Step(p, g.Dir); q >= 0 && Board[q] == Colors.P; q = Step(q, g.Dir))
                            {
                                tip = q;
                            }
                        }
                    }

                    int next = -1;
                    if (g.Type == "nobi")
                    {
                        int r = tip / N, c = tip % N;
                        int rr = r + Dirs[g.Dir][0], cc = c + Dirs[g.Dir][1];
                        if (rr >= 0 && rr < N && cc >= 0 && cc < N)
                        {
                            next = rr * N + cc;
                        }
                    }
                    else
                    {
                        var cand = Neighbors(tip).Where(q => Board[q] == Colors.Empty).ToList();
                        if (cand.Count > 0)
                        {
                            next = Rng.Pick(cand);
                        }
                    }

                    // 2026-12-14：回数は「伸びようとした回数」で数える（伸びられなかった手番も1回。4回試したら終わり、矢印も消える）
                    bool placed = next >= 0 && AutoPlace(next, tip, g.Type == "nobi" ? "伸び石" : "蔓石");
                    var r2 = Meta.Get(p);
                    if (r2 != null)
                    {
                        r2 = r2.Clone();
                        r2.Grow = new GrowRec { Type = g.Type, Dir = g.Dir, Tip = placed ? next : g.Tip, Left = g.Left - 1 };
                        Meta.Set(p, r2);
                    }

                    if (placed)
                    {
                        AutoNote += g.Type == "nobi" ? "伸び石が伸びた。" : "蔓石が伸びた。";
                    }
                }
            }

            // 根性石と盾の期限（どちらも、置いた次の自分の手番の終わりまで）
            foreach (int p in Meta.Points())
            {
                var rec = Meta.Get(p);
                if (rec.Konjo && rec.KonjoUntil <= t)
                {
                    var r = rec.Clone();
                    r.Konjo = false;
                    r.Label = "";
                    Meta.Set(p, r);
                    rec = r;
                }

                if (rec.Shield && rec.ShieldUntil <= t)
                {
                    var r = Meta.Get(p).Clone();
                    r.Shield = false;
                    Meta.Set(p, r);
                }
            }

            foreach (int p in Meta.Points())
            {
                var rec = Meta.Get(p);
                if (rec == null)
                {
                    continue;
                }

                // 鎧が外れた石も、ここで呼吸点がなければ取られる（2026-12-14）
                bool broken = rec.ArmorBroken;
                if (broken)
                {
                    var cleared = rec.Clone();
                    cleared.ArmorBroken = false;
                    Meta.Set(p, cleared);
                }

                if (((rec.KonjoUntil != 0 && rec.KonjoUntil == t) || (rec.ShieldUntil != 0 && rec.ShieldUntil == t) || broken) && Board[p] == Colors.P)
                {
                    var r = Capture.CaptureIfDead(Board, Meta, p);
                    Board = r.Board;
                    Meta = r.Meta;
                    if (r.Captured.Count > 0)
                    {
                        AutoNote += "守りが切れて取られた。" + HandleEvents(r.Events, Colors.C);
                        FxText(p, "守りが切れた", "cpu");
                    }
                }
            }

            PTurn++;
            if (AutoNote != "")
            {
                Msg = (Msg != "" ? Msg + " " : "") + AutoNote;
            }

            if (AutoPts.Count > 0)
            {
                var prev = Last != null && Last.Color == Colors.P ? Last.Pts : Array.Empty<int>();
                Last = new LastMove { Color = Colors.P, Pts = prev.Concat(AutoPts).ToArray() };
            }

            UpdateBlocked3();
        }

        // ---- 手のあと

        /// <summary>プレイヤーの1手のあと（早打ち・手札の補充・CPU の番へ）</summary>
        void AfterPlayer()
        {
            // 早打ち石：CPU の手番を挟まずに続けて打つ（早打ち石とその次の1手で、自分の手番1回分）
            if (HayauchiCont)
            {
                HayauchiCont = false;
                if (Hand.Count > 0 && ActionsLeft > 0 && !Over)
                {
                    Busy = false;
                    Sel = -1;
                    Cursor = -1;
                    Next = NextStep.Player;
                    return;
                }
            }

            EndPlayerTurn();
            if (ActionsLeft <= 0)
            {
                // 奪った手（策士）：残りの手札で打った1手のあと、手札を補充して、続けてあなたの番
                if (ExtraTurn)
                {
                    ExtraTurn = false;
                    HandPending = false;
                    RefreshHand(null);
                    if (CheckEnd())
                    {
                        return;
                    }

                    Msg = (Msg != "" ? Msg + " " : "") + "手札を補充した。続けてあなたの番。";
                    PlayerTurnStart();
                    return;
                }

                // 策士：CPU の次が③なら、手札の補充を③のあとまで待つ（封じたら残りの手札でもう1手打つため）
                if (Chara == "tact" && Slot == 2 && Range3 != null && Hand.Count > 0)
                {
                    HandPending = true;
                    ToCpu();
                    return;
                }

                if (KeepN > 0 && Hand.Count > 0)
                {
                    Kept = new List<Card>();
                    Busy = true;
                    Next = NextStep.ChooseKeep;
                    return;
                }

                EndHand(null);
                return;
            }

            ToCpu();
        }

        /// <summary>
        /// 先送り石：次の手札に持ち越す石を1つ選ぶ（null: これ以上持ち越さない）。
        /// 使った先送り石の数まで、1つずつ選べる。選べる数がなくなるか、残りの石がなくなったら手札を補充する（2026-12-15 作者の判断）
        /// </summary>
        public void ChooseKeep(Card kept)
        {
            if (Next != NextStep.ChooseKeep)
            {
                return;
            }

            if (kept != null && Hand.Contains(kept) && !Kept.Contains(kept))
            {
                Kept.Add(kept);
                KeepN--;
                if (KeepN > 0 && Hand.Exists(h => !Kept.Contains(h)))
                {
                    return; // もう1つ選ぶ
                }
            }

            EndHand(Kept);
        }

        /// <summary>先送り石：まだ持ち越すと選んでいない手札（選ぶ窓に出す石）</summary>
        public List<Card> KeepChoices()
        {
            return Hand.FindAll(h => !Kept.Contains(h));
        }

        void EndHand(List<Card> kept)
        {
            RefreshHand(kept);
            ToCpu();
        }

        void ToCpu()
        {
            if (CheckEnd())
            {
                return;
            }

            Busy = true;
            Next = NextStep.Cpu;
        }

        /// <summary>自分の手番の始め（手札がなければ強制パス）</summary>
        public void PlayerTurnStart()
        {
            if (Over)
            {
                return;
            }

            Busy = false;
            Next = NextStep.Player;
            if (Hand.Count == 0 && ActionsLeft > 0)
            {
                Msg = "手札がないので強制パス（終局の判定には数えない）";
                Callout("強制パス", "手札がない", "sub");
                ActionsLeft--;
                Idle++;
                AfterPlayer();
            }
        }

        /// <summary>終局か（パスが2回続いた・手数が多すぎる・どちらも石を置かない手番が6回続いた）。終局なら勝敗を決める</summary>
        public bool CheckEnd()
        {
            if (PassCount >= 2 || Moves >= N * N * 3 || Idle >= 6)
            {
                FinishBattle(false, false, false);
                return true;
            }

            return false;
        }

        /// <summary>終局（楔石を消してから地を数える）</summary>
        public void FinishBattle(bool resigned, bool forceWin, bool cpuResigned)
        {
            Over = true;
            Busy = true;
            Next = NextStep.Over;
            foreach (var kv in Meta.All.ToList())
            {
                if (kv.Value.Kusabi && Board[kv.Key] == Colors.P)
                {
                    FxText(kv.Key, "楔石が消えた", "sub");
                    FxRing(kv.Key, "sub");
                }
            }

            foreach (int p in Meta.Points())
            {
                if (Meta.Get(p).Kusabi)
                {
                    Board[p] = Colors.Empty;
                    Meta.Remove(p);
                }
            }

            var s = ScoreNow();
            double margin = s.P - (s.C + Komi);
            Result = new BattleResult
            {
                Win = forceWin || cpuResigned || (!resigned && margin > 0),
                Margin = margin,
                ScoreP = s.P,
                ScoreC = s.C,
                Resigned = resigned,
                CpuResigned = cpuResigned,
                ForceWin = forceWin,
            };
        }

        // ---- パス・持ち替え・策・重ね置き・仕切り直し

        /// <summary>パス（選んだ手札を捨てる）</summary>
        public void PlayerPass()
        {
            if (Busy || Over || Rendan != null)
            {
                return;
            }

            if (Sel < 0)
            {
                Msg = "パスするときは、捨てる手札を選んでから押す";
                return;
            }

            var card = Hand[Sel];
            Hand.RemoveAt(Sel);
            Discard.Add(card);
            PassCount++;
            PlayerPassedCounted = true;
            LogPasses++;
            Idle++;
            Msg = $"パス（{CardName(card.Key)}を捨てた）";
            ActionsLeft--;
            Sel = -1;
            Cursor = -1;
            Last = null;
            Marks = null;
            AfterPlayer();
        }

        /// <summary>石工の重ね置きに使えない石なら、その理由（使えるなら ""）。試作の kasaneBlock（2026-12-17 作者の判断）</summary>
        public string KasaneBlock(Card card)
        {
            var def = card.Def;
            if (def.Action != null)
            {
                return "置かない石は重ね置きできない";
            }

            if (card.Key == "tsumi" || def.Effect == "sandan")
            {
                return "積み石・散弾石は重ね置きできない";
            }

            if (def.Effect == "mixed" || card.Key == "shirokuro")
            {
                return "白と黒の混ざった石は重ね置きできない";
            }

            if (ShapeOfCard(card) == Shapes.Normal)
            {
                return "この石は今は1つ置く石";
            }

            return "";
        }

        /// <summary>重ね置きなら置ける形があるか（盤の中に収まり、相手の石と重ならず、空いている点が1つはある。石の有無だけで見る）。試作の canKasaneAnywhere</summary>
        public bool CanKasaneAnywhere(Card card)
        {
            if (KasaneBlock(card) != "")
            {
                return false;
            }

            string key = ShapeOfCard(card);
            int nOi = key == "taisho" ? 1 : Shapes.Orients(key).All.Count;
            for (int oi = 0; oi < nOi; oi++)
            {
                for (int p = 0; p < N * N; p++)
                {
                    var pts = Shapes.PointsFor(N, key, oi, p / N, p % N);
                    if (pts == null || pts.Any(q => Board[q] != Colors.Empty && Board[q] != Colors.P))
                    {
                        continue;
                    }

                    if (pts.Any(q => Board[q] == Colors.Empty))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>石工：「重ね置き」の切り替え（試作の pressGauge の石工の分）</summary>
        public void ToggleKasane()
        {
            if (Busy || Over || Rendan != null)
            {
                return;
            }

            if (Sel < 0)
            {
                Msg = "先に手札を選ぶ";
                return;
            }

            if (!Kasane)
            {
                string why = KasaneBlock(Hand[Sel]);
                if (why != "")
                {
                    Msg = why;
                    return;
                }

                if (Reserve <= 0)
                {
                    Msg = "気合がない（普通の石を2回打つと1つ貯まる）";
                    return;
                }
            }

            Kasane = !Kasane;
        }

        /// <summary>軽業師：持ち替え（選んだ手札を捨てて1枚引く。手数は使わない）</summary>
        public void UseSwap()
        {
            if (Busy || Over || Rendan != null)
            {
                return;
            }

            if (Sel < 0)
            {
                Msg = "持ち替え：捨てる手札を選んでから押す";
                return;
            }

            if (Reserve <= 0)
            {
                Msg = "持ち替えがない（普通の石を2回打つと1つ貯まる）";
                return;
            }

            var card = Hand[Sel];
            Hand.RemoveAt(Sel);
            Discard.Add(card);
            Reserve--;
            LogResUsed++;
            var c = DrawOne();
            string got = "引ける石がなかった。";
            if (c != null)
            {
                AddToHand(c);
                got = $"{CardName(c.Key)}を引いた。";
            }

            Msg = $"持ち替え：{CardName(card.Key)}を捨てて、" + got + InkyoNote;
            InkyoNote = "";
            Sel = -1;
            Cursor = -1;
            Oi = 0;
            MoveFrom = -1;
        }

        /// <summary>策士の策で、③の範囲を向き d（0 上・1 右・2 下・3 左）に1マス動かした範囲。動かせなければ null</summary>
        public BoardRange SakuMoved(int d)
        {
            if (Range3 == null)
            {
                return null;
            }

            var r = Range3V ?? Range3;
            var moved = new BoardRange(r.R0 + Dirs[d][0], r.C0 + Dirs[d][1], r.H, r.W);
            return ClipRange(moved) != null ? moved : null;
        }

        /// <summary>策士：策（CPU の③の範囲を上下左右に1マスずらす）。d は 0 上・1 右・2 下・3 左</summary>
        public void UseSaku(int d)
        {
            if (Busy || Over || Rendan != null)
            {
                return;
            }

            if (Reserve <= 0)
            {
                Msg = "策がない（普通の石を2回打つと1つ貯まる）";
                return;
            }

            if (Range3 == null)
            {
                Msg = "策：ずらす③の範囲がない";
                return;
            }

            var moved = SakuMoved(d);
            if (moved == null)
            {
                return;
            }

            SetRange3(moved);
            Reserve--;
            LogResUsed++;
            Blocked3 = Remaining3(Board) == 0;
            Msg = $"策：③の範囲を{new[] { "上", "右", "下", "左" }[d]}へ1マスずらした。" + (Blocked3 ? "③を封じた！" : "");
        }

        /// <summary>仕切り直し石：手札の石 victim を除外し、残りを捨てて5枚引き直す（3手に数えない）</summary>
        public void UseKumotsu(Card victim)
        {
            if (Busy || Over || Sel < 0 || Hand[Sel].Def.Action != "kumotsu" || victim == null || victim == Hand[Sel] || !Hand.Contains(victim))
            {
                return;
            }

            var card = Hand[Sel];
            Hand = Hand.Where(h => h != victim && h != card).ToList();
            Exile.Add(victim);
            Discard.Add(card);
            Discard.AddRange(Hand);
            Hand = new List<Card>();
            RefillTo(5);
            Msg = $"仕切り直し石：{victim.Label}を除外して、手札を引き直した。" + InkyoNote;
            InkyoNote = "";
            Sel = -1;
            Cursor = -1;
            Last = null;
            Marks = null;
            // 3手のうちに数えず、CPU も応じない（そのままあなたの番が続く）
            Msg += " この手は3手に数えない。";
        }
    }
}
