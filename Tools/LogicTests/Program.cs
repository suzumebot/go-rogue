using System.Text.Json;
using GoRogue.Game;

// ゲームロジックのテスト。dotnet run --project Tools/LogicTests -c Release で実行し、最後に「失敗 0」なら OK。
// 前半は手で書いたテスト、後半は試作（Prototype/core.js）と同じ結果になるかの照合（Tools/Vectors/core_vectors.json）。
int failed = 0;
int passed = 0;

void Check(string name, bool ok)
{
    if (ok)
    {
        passed++;
    }
    else
    {
        failed++;
        if (failed <= 30)
        {
            Console.WriteLine("失敗: " + name);
        }
    }
}

// 文字の盤（x プレイヤー、o CPU、. 空き）
RogueBoard FromRows(params string[] rows)
{
    var b = new RogueBoard(rows.Length);
    for (int r = 0; r < rows.Length; r++)
    {
        for (int c = 0; c < rows[r].Length; c++)
        {
            b[r * b.N + c] = rows[r][c] == 'x' ? Colors.P : rows[r][c] == 'o' ? Colors.C : Colors.Empty;
        }
    }

    return b;
}

int At(RogueBoard b, int r, int c) => r * b.N + c;

// ---- 形と向き
{
    Check("普通の石は1通り", Shapes.Orients("normal").Unique.Count == 1);
    Check("L石は8通り", Shapes.Orients("L").Unique.Count == 8);
    Check("十字石は1通り", Shapes.Orients("juji").Unique.Count == 1);
    Check("桂馬石は4通り", Shapes.Orients("keima").Unique.Count == 4);
    var pts = Shapes.PointsFor(5, "sanren", 0, 2, 2);
    Check("三連石は押した点が真ん中", pts != null && pts.SequenceEqual(new[] { 11, 12, 13 }));
    Check("盤の外にはみ出すと置けない", Shapes.PointsFor(5, "sanren", 0, 2, 0) == null);
    Check("対称石は天元の反対側", Shapes.PointsFor(5, "taisho", 0, 0, 0).SequenceEqual(new[] { 0, 24 }));
    Check("対称石を天元に置くと1つ", Shapes.PointsFor(5, "taisho", 0, 2, 2).Length == 1);
}

// ---- 取り
{
    var b = FromRows(
        ".x...",
        "xo...",
        ".x...",
        ".....",
        ".....");
    var res = Capture.PlaceStones(b, Colors.P, new[] { At(b, 1, 2) }, null);
    Check("アタリの石を取る", res.Captured.SequenceEqual(new[] { At(b, 1, 1) }) && res.Board[At(b, 1, 1)] == Colors.Empty);
    Check("元の盤は変わらない", b[At(b, 1, 1)] == Colors.C);

    var b3 = FromRows(
        ".x...",
        "x....",
        ".....",
        ".....",
        ".....");
    var r3 = Capture.PlaceStones(b3, Colors.C, new[] { 0 }, null);
    Check("自殺手は自分の石が取られる", r3.Lost.SequenceEqual(new[] { 0 }) && r3.Board[0] == Colors.Empty);

    // 取られない石
    var meta = new StoneMeta();
    meta.Set(At(b, 1, 1), new StoneRec { Perm = true });
    var r4 = Capture.PlaceStones(b, Colors.P, new[] { At(b, 1, 2) }, meta);
    Check("杭は取られない", r4.Captured.Count == 0 && r4.Board[At(b, 1, 1)] == Colors.C && r4.Events.Count == 1 && r4.Events[0].Type == BoardEventType.Guard);

    // 鎧は1回だけ守る
    var meta2 = new StoneMeta();
    meta2.Set(At(b, 1, 1), new StoneRec { Armor = true, Label = "鎧" });
    var r5 = Capture.PlaceStones(b, Colors.P, new[] { At(b, 1, 2) }, meta2);
    Check("鎧は1回守る", r5.Captured.Count == 0 && r5.Meta.Get(At(b, 1, 1)).Armor == false && r5.Meta.Get(At(b, 1, 1)).Label == "");
    Check("元の meta は変わらない", meta2.Get(At(b, 1, 1)).Armor);
}

// ---- 取った手は自殺手にならない
{
    var b = FromRows(
        "...ox",
        "...xo",
        "...xo",
        "....x",
        ".....");
    // (1,4)杭-(2,4) の連の最後の呼吸点は (0,4)。そこに黒がある形で、(0,4) の黒を置いた直後を確かめる
    b[At(b, 0, 4)] = Colors.Empty;
    var meta = new StoneMeta();
    meta.Set(At(b, 1, 4), new StoneRec { Perm = true, Label = "杭" });
    var r = Capture.PlaceStones(b, Colors.P, new[] { At(b, 0, 4) }, meta);
    Check("連の端の杭の隣を埋めて取る: 杭以外は取られる", r.Captured.SequenceEqual(new[] { At(b, 2, 4) }));
    Check("連の端の杭の隣を埋めて取る: 置いた石は残る", r.Lost.Count == 0 && r.Board[At(b, 0, 4)] == Colors.P);
    var b2 = FromRows(
        "...o.",
        "...xo",
        "....x",
        ".....",
        ".....");
    var meta2 = new StoneMeta();
    meta2.Set(At(b2, 1, 4), new StoneRec { Perm = true, Label = "杭" });
    var r2 = Capture.PlaceStones(b2, Colors.P, new[] { At(b2, 0, 4) }, meta2);
    Check("何も取れない手は自殺手のまま", r2.Lost.SequenceEqual(new[] { At(b2, 0, 4) }));
}

// ---- 地の計算
{
    var b = FromRows(
        ".x.o.",
        ".x.o.",
        ".x.o.",
        ".x.o.",
        ".x.o.");
    var s = Capture.AreaScore(b);
    Check("地: プレイヤー 10", s.P == 10);
    Check("地: CPU 10", s.C == 10);
    b.Cursed = new HashSet<int> { At(b, 0, 2) };
    s = Capture.AreaScore(b);
    Check("呪われた点はプレイヤーの地", s.P == 11 && s.C == 10);
}

// ---- データ（GameData.Generated.cs は試作の data.js から自動で作る）
{
    Check("石は71種", GameData.CardList.Count == 71);
    Check("CPUは24体", GameData.CpuList.Count == 24);
    Check("章は4つ", GameData.Chapters.Count == 4);
    foreach (var c in GameData.CardList)
    {
        Check("石の形がある: " + c.Key, Shapes.Exists(c.Shape));
    }

    foreach (var cpu in GameData.CpuList)
    {
        var all = cpu.Patterns.SelectMany(p => p).ToList();
        if (cpu.Phase2 != null)
        {
            all.AddRange(cpu.Phase2.Patterns.SelectMany(p => p));
        }

        Check("CPUの形がある: " + cpu.Key, all.All(sl => sl.S == "mimic" || Shapes.Exists(sl.S)));
        Check("CPUのパターンは3手: " + cpu.Key, cpu.Patterns.All(p => p.Count == 3));
    }

    foreach (var ch in GameData.Chapters)
    {
        Check("章のCPUがいる: " + ch.Name, ch.Normals.Concat(ch.Elites).Concat(ch.Bosses).All(k => GameData.Cpu(k) != null));
        Check("章の報酬の石がある: " + ch.Name, ch.BossReward == null || GameData.Card(ch.BossReward) != null);
    }

    foreach (var ch in GameData.Characters)
    {
        Check("キャラの固定の石がある: " + ch.Key, GameData.Card(ch.FixedCard) != null && GameData.Card(ch.FixedCard).Fixed);
    }

    Check("杭打ちの③は杭", GameData.Cpu("kuiuchi").Patterns[0][2].Fx == "kui" && GameData.Cpu("kuiuchi").Patterns[0][2].Force);
    Check("歩石の説明（新しい効果）", GameData.Card("ayumi").Short.Contains("同じ行か列"));
}

// ---- 対局を始める・最後まで打つ（エラーなく終局するか）
{
    var deck = Enumerable.Range(1, 10).Select(i => new Card { Id = i, Key = i <= 8 ? "normal" : "kui" }).ToList();
    var m = Match.Create("kuiuchi", "mason", 5, deck, new Rng(1));
    m.Start();
    Check("始め: 手札は5枚", m.Hand.Count == 5 && m.ActionsLeft == 3 && m.Next == NextStep.Player);
    Check("始め: ③の範囲を予告する（杭打ちの③は杭石）", m.Range3 != null);
    Check("始め: コミの文", m.Msg.Contains("コミ 6.5"));

    var keys = GameData.CardList.Where(c => c.Acquire == null || c.Acquire == "migawari").Select(c => c.Key).ToList();
    int games = 0, ended = 0;
    foreach (var cpu in GameData.CpuList)
    {
        foreach (var chara in new[] { "mason", "acro", "tact" })
        {
            var rng = new Rng((uint)(games * 7919 + 13));
            var d = Enumerable.Range(1, 14).Select(i => new Card { Id = i, Key = i <= 8 ? "normal" : keys[rng.Int(keys.Count)] }).ToList();
            int size = GameData.Chapters.First(ch => ch.Normals.Concat(ch.Elites).Concat(ch.Bosses).Contains(cpu.Key)).Size;
            var g = Match.Create(cpu.Key, chara, size, d, new Rng((uint)(games + 1)));
            g.Start();
            games++;
            for (int step = 0; step < 3000 && !g.Over; step++)
            {
                if (g.Next == NextStep.ChooseKeep)
                {
                    g.ChooseKeep(null);
                }
                else if (g.Next == NextStep.Cpu)
                {
                    g.CpuTurn();
                }
                else if (g.Rendan != null)
                {
                    var pts = Enumerable.Range(0, g.Board.Area).Where(q => g.PreviewSimple(q).Bad == null).ToList();
                    g.Cursor = pts.Count > 0 ? pts[rng.Int(pts.Count)] : 0;
                    g.PlayerPlace();
                    if (g.Rendan != null)
                    {
                        g.Rendan = null; // 置けないときは打ち切る（試作のボットと同じ）
                    }
                }
                else
                {
                    bool done = false;
                    for (int t = 0; t < 30 && !done && g.Hand.Count > 0; t++)
                    {
                        g.Sel = rng.Int(g.Hand.Count);
                        g.Oi = rng.Int(8);
                        int p = rng.Int(g.Board.Area);
                        var pv = g.Preview(p);
                        if (pv != null && pv.Bad == null && g.Hand[g.Sel].Def.Action != "kumotsu")
                        {
                            g.Cursor = p;
                            g.PlayerPlace();
                            done = true;
                        }
                    }

                    if (!done)
                    {
                        if (g.Hand.Count == 0)
                        {
                            g.PlayerTurnStart();
                        }
                        else
                        {
                            g.Sel = 0;
                            g.MoveFrom = -1;
                            g.PlayerPass();
                        }
                    }
                }
            }

            if (g.Over && g.Result != null)
            {
                ended++;
            }
            else
            {
                Check($"最後まで打てる: {cpu.Key}・{chara}", false);
            }
        }
    }

    Check($"最後まで打てる（{games}局のうち {ended}局が終局）", ended == games);
}

// ---- 1回の挑戦（マップ・報酬・修行場・HP）を最後まで進める
{
    int runs = 0, clears = 0, overs = 0;
    bool rewardsOk = true, deckOk = true;
    foreach (var chara in GameData.Characters)
    {
        for (int k = 0; k < 6; k++)
        {
            var rng = new Rng((uint)(runs * 31 + 7));
            var run = Run.Start(chara, k % 3, 0, rng);
            var st = run.Starters();
            rewardsOk &= st.Count == 3;
            run.AddCard(st[0]);
            runs++;
            for (int guard = 0; guard < 200; guard++)
            {
                string node = run.AtBoss ? "boss" : run.Chapter.Floors[run.Floor][rng.Int(run.Chapter.Floors[run.Floor].Count)];
                var m = run.EnterNode(node);
                if (m == null)
                {
                    if (run.CanForge && rng.Next() < 0.5)
                    {
                        run.Forge(run.ForgeCandidates()[0].Id);
                    }
                    else if (run.CanCombine)
                    {
                        var c = run.CombineCandidates();
                        var offer = run.CombineOffer(new[] { c[0].Id, c[1].Id });
                        if (offer.Count != 3)
                        {
                            Console.WriteLine($"組むの候補: {run.Chara.Key} 章{run.Ch} [{string.Join(",", offer)}]");
                        }

                        rewardsOk &= offer.Count == 3;
                        if (run.AddCard(offer[0]) == AddCardResult.ChooseRensei)
                        {
                            run.ChooseRensei("dango");
                        }
                    }

                    run.LeaveRest();
                    continue;
                }

                // 数手だけ打ってから、勝ち・負けを決める（挑戦の流れのテストなので）
                for (int step = 0; step < 6 && !m.Over; step++)
                {
                    if (m.Next == NextStep.Cpu)
                    {
                        m.CpuTurn();
                    }
                    else if (m.Next == NextStep.ChooseKeep)
                    {
                        m.ChooseKeep(null);
                    }
                    else if (m.Hand.Count > 0 && m.Rendan == null && step % 2 == 0)
                    {
                        // 置ける点に1つ置く
                        m.Sel = 0;
                        int p = Enumerable.Range(0, m.Board.Area).FirstOrDefault(q => m.Preview(q)?.Bad == null && m.Preview(q) != null, -1);
                        if (p < 0)
                        {
                            break;
                        }

                        m.Cursor = p;
                        m.PlayerPlace();
                    }
                    else
                    {
                        break;
                    }
                }

                if (!m.Over)
                {
                    bool win = rng.Next() < 0.85;
                    m.FinishBattle(!win, win, false);
                }

                var sum = run.ApplyResult();
                var next = run.AfterBattle(sum.Win, sum.IsBoss);
                if (next == AfterBattleStep.GameOver)
                {
                    overs++;
                    break;
                }

                if (next == AfterBattleStep.Clear)
                {
                    clears++;
                    break;
                }

                if (next == AfterBattleStep.Reward || next == AfterBattleStep.BossReward)
                {
                    var cands = run.RewardCands(run.RewardType);
                    if (!(cands.Count == 3 && cands.Distinct().Count() == 3))
                    {
                        Console.WriteLine($"報酬の候補: {run.Chara.Key} 章{run.Ch} {run.RewardType} [{string.Join(",", cands)}]");
                    }

                    rewardsOk &= cands.Count == 3 && cands.Distinct().Count() == 3;
                    var r = run.AddCard(cands[rng.Int(3)]);
                    if (r == AddCardResult.ChooseRensei)
                    {
                        run.ChooseRensei("juji");
                    }
                    else if (r == AddCardResult.ChooseDelete)
                    {
                        run.RemoveCard(run.DeleteCandidates()[0].Id);
                    }

                    if (next == AfterBattleStep.BossReward)
                    {
                        run.AdvanceChapter();
                    }
                }

                deckOk &= run.Deck.Select(d => d.Id).Distinct().Count() == run.Deck.Count && run.Deck.All(d => GameData.Card(d.Key) != null);
            }
        }
    }

    Check($"挑戦を最後まで進められる（{runs}回: 踏破 {clears}・ゲームオーバー {overs}）", clears + overs == runs && clears > 0);
    Check("報酬と組むの候補は3つ（重複なし）", rewardsOk);
    Check("デッキの札の番号が重ならない", deckOk);
    var r0 = Run.Start(GameData.Characters[0], 1, 0, new Rng(5));
    // HP の始めは 3（2026-12-20 作者の判断で 10 → 3 に仕様を変えたので、期待も直した）
    Check("挑戦の始め: 普通の石8枚と固定の石", r0.Deck.Count == 9 && r0.Deck.Count(d => d.Key == "normal") == 8 && r0.Hp == 3);
    Check("合体石: 普通の石2枚が二子石に", r0.AddCard("gattai") == AddCardResult.Gattai && r0.Deck.Count(d => d.Key == "normal") == 6 && r0.Deck.Count(d => d.Key == "niko") == 1);
    Check("組むの候補のレア度", Run.CombineTier(0) == 1 && Run.CombineTier(2) == 2 && Run.CombineTier(5) == 3 && Run.CombineTier(6) == 4);
}

// ---- 試作と同じ結果になるか
string FindVectors(string name = "core_vectors.json")
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    for (; dir != null; dir = dir.Parent)
    {
        var f = Path.Combine(dir.FullName, "Tools", "Vectors", name);
        if (File.Exists(f))
        {
            return f;
        }
    }

    var cwd = Path.Combine(Directory.GetCurrentDirectory(), "Tools", "Vectors", name);
    return File.Exists(cwd) ? cwd : null;
}

RogueBoard Parse(int n, string cells)
{
    var b = new RogueBoard(n);
    for (int i = 0; i < cells.Length; i++)
    {
        b[i] = cells[i] - '0';
    }

    return b;
}

bool Flag(JsonElement o, string name) => o.TryGetProperty(name, out var v) && v.GetBoolean();

StoneMeta ParseMeta(JsonElement e)
{
    if (e.ValueKind == JsonValueKind.Null)
    {
        return null;
    }

    var m = new StoneMeta();
    foreach (var item in e.EnumerateArray())
    {
        var r = item.GetProperty("rec");
        m.Set(item.GetProperty("p").GetInt32(), new StoneRec
        {
            Perm = Flag(r, "perm"),
            Kusabi = Flag(r, "kusabi"),
            Armor = Flag(r, "armor"),
            Konjo = Flag(r, "konjo"),
            Shield = Flag(r, "shield"),
            Doll = Flag(r, "doll"),
            Seed = Flag(r, "seed"),
            Bomb = Flag(r, "bomb"),
            Kekkai = Flag(r, "kekkai"),
            Dodai = Flag(r, "dodai"),
            Trap = r.TryGetProperty("trap", out var t) ? t.GetString() : null,
            Label = r.TryGetProperty("label", out var l) ? l.GetString() : "",
            Seq = r.GetProperty("seq").GetInt32(),
            KonjoUntil = r.GetProperty("konjoUntil").GetInt32(),
            ShieldUntil = r.GetProperty("shieldUntil").GetInt32(),
        });
    }

    return m;
}

string MetaKey(StoneMeta m)
{
    if (m == null)
    {
        return "null";
    }

    return string.Join(";", m.All.OrderBy(kv => kv.Key).Select(kv =>
    {
        var r = kv.Value;
        return $"{kv.Key}:{(r.Perm ? "P" : "")}{(r.Kusabi ? "K" : "")}{(r.Armor ? "A" : "")}{(r.Konjo ? "J" : "")}{(r.Shield ? "S" : "")}{(r.Doll ? "D" : "")}{(r.Seed ? "E" : "")}{(r.Bomb ? "B" : "")}{(r.Kekkai ? "Q" : "")}{(r.Dodai ? "T" : "")}/{r.Trap}/{r.Label}/{r.Seq}/{r.KonjoUntil}/{r.ShieldUntil}";
    }));
}

int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

bool SameResult(ResolveResult got, JsonElement want, out string why)
{
    why = "";
    if (got.Board.Key() != want.GetProperty("board").GetString())
    {
        why = "盤";
    }
    else if (!got.Captured.SequenceEqual(Ints(want.GetProperty("captured"))))
    {
        why = "取った石";
    }
    else if (!got.Lost.SequenceEqual(Ints(want.GetProperty("lost"))))
    {
        why = "取られた石";
    }
    else if (MetaKey(got.Meta) != MetaKey(ParseMeta(want.GetProperty("meta"))))
    {
        why = "石の状態";
    }
    else if (!got.Events.Select(e => e.ToString()).SequenceEqual(want.GetProperty("events").EnumerateArray().Select(x => x.GetString())))
    {
        why = "出来事";
    }

    return why == "";
}

var vectorsPath = FindVectors();
Check("照合用のデータ（Tools/Vectors/core_vectors.json）がある", vectorsPath != null);
if (vectorsPath != null)
{
    using var doc = JsonDocument.Parse(File.ReadAllText(vectorsPath));
    var v = doc.RootElement;

    foreach (var kv in v.GetProperty("orients").EnumerateObject())
    {
        var set = Shapes.Orients(kv.Name);
        var all = kv.Value.GetProperty("all").EnumerateArray().ToArray();
        bool ok = set.Unique.Count == kv.Value.GetProperty("unique").GetInt32() && set.All.Count == all.Length;
        for (int i = 0; ok && i < all.Length; i++)
        {
            var o = set.All[i];
            var cells = all[i].GetProperty("cells").EnumerateArray().Select(c => (c[0].GetInt32(), c[1].GetInt32())).ToArray();
            ok = o.AnchorRow == all[i].GetProperty("ar").GetInt32() && o.AnchorCol == all[i].GetProperty("ac").GetInt32()
                && cells.SequenceEqual(Enumerable.Range(0, o.Count).Select(k => (o.Rows[k], o.Cols[k])));
        }

        Check("形の向き（試作と同じ）: " + kv.Name, ok);
    }

    int k = 0;
    foreach (var c in v.GetProperty("place").EnumerateArray())
    {
        int n = c.GetProperty("n").GetInt32();
        var pts = Shapes.PointsFor(n, c.GetProperty("key").GetString(), c.GetProperty("oi").GetInt32(), c.GetProperty("r").GetInt32(), c.GetProperty("c").GetInt32());
        Check($"置く点（試作と同じ） #{k}", pts != null && pts.SequenceEqual(Ints(c.GetProperty("pts"))));
        var res = Capture.PlaceStones(Parse(n, c.GetProperty("board").GetString()), c.GetProperty("color").GetInt32(), Ints(c.GetProperty("pts")), ParseMeta(c.GetProperty("meta")));
        Check($"石を置く（試作と同じ） #{k}: {(SameResult(res, c.GetProperty("result"), out var why) ? "" : why)}", why == "");
        k++;
    }

    k = 0;
    foreach (var c in v.GetProperty("mutate").EnumerateArray())
    {
        int n = c.GetProperty("n").GetInt32();
        var changes = c.GetProperty("changes").EnumerateArray().Select(x => (x[0].GetInt32(), x[1].GetInt32())).ToArray();
        var res = Capture.MutateAndResolve(Parse(n, c.GetProperty("board").GetString()), c.GetProperty("color").GetInt32(), (nb, m) =>
        {
            var t = new List<int>();
            foreach (var (p, val) in changes)
            {
                nb[p] = val;
                if (m != null && val == 0)
                {
                    m.Remove(p);
                }

                t.Add(p);
            }

            return t;
        }, ParseMeta(c.GetProperty("meta")));
        Check($"盤を書き換える（試作と同じ） #{k}: {(SameResult(res, c.GetProperty("result"), out var why) ? "" : why)}", why == "");
        k++;
    }

    k = 0;
    foreach (var c in v.GetProperty("dead").EnumerateArray())
    {
        int n = c.GetProperty("n").GetInt32();
        var res = Capture.CaptureIfDead(Parse(n, c.GetProperty("board").GetString()), ParseMeta(c.GetProperty("meta")), c.GetProperty("p").GetInt32());
        Check($"守りが切れた石を取る（試作と同じ） #{k}: {(SameResult(res, c.GetProperty("result"), out var why) ? "" : why)}", why == "");
        k++;
    }

    k = 0;
    foreach (var c in v.GetProperty("area").EnumerateArray())
    {
        var b = Parse(c.GetProperty("n").GetInt32(), c.GetProperty("board").GetString());
        var cursed = Ints(c.GetProperty("cursed"));
        if (cursed.Length > 0)
        {
            b.Cursed = new HashSet<int>(cursed);
        }

        var s = Capture.AreaScore(b);
        Check($"地の計算（試作と同じ） #{k}", s.P == c.GetProperty("p").GetInt32() && s.C == c.GetProperty("c").GetInt32()
            && string.Concat(s.Owner.Select(o => o.ToString())) == c.GetProperty("owner").GetString());
        k++;
    }
}

// プレイ記録（β版）の中身（2026-12-16 から）
PlayLogTests.Run(Check);

var cpuVectors = FindVectors("cpu_vectors.json");
Check("照合用のデータ（Tools/Vectors/cpu_vectors.json）がある", cpuVectors != null);
if (cpuVectors != null)
{
    CpuVectorTests.Run(cpuVectors, Check);
}

var matchVectors = FindVectors("match_vectors.json");
Check("照合用のデータ（Tools/Vectors/match_vectors.json）がある", matchVectors != null);
if (matchVectors != null)
{
    MatchVectorTests.Run(matchVectors, Check);
}

Console.WriteLine($"成功 {passed}、失敗 {failed}");
return failed == 0 ? 0 : 1;
