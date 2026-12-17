using System.Globalization;
using System.Text;
using System.Text.Json;
using GoRogue.Game;

// 試作のプレイヤーの手番と同じ状態になるか（Tools/Vectors/match_vectors.json。gen_match.py で作る）
static class MatchVectorTests
{
    public static void Run(string path, Action<string, bool> check)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int k = 0;
        foreach (var sc in doc.RootElement.EnumerateArray())
        {
            var m = Build(sc.GetProperty("init"), sc.GetProperty("before"));
            string why = Diff(m, sc.GetProperty("before"));
            if (why != "")
            {
                check($"対局の状態（試作と同じ） #{k} 打つ前: {why}", false);
                k++;
                continue;
            }

            int j = 0;
            foreach (var st in sc.GetProperty("steps").EnumerateArray())
            {
                var a = st.GetProperty("a");
                string t = a.GetProperty("t").GetString();
                string act = t;
                try
                {
                    Apply(m, a);
                    why = Diff(m, st.GetProperty("after"));
                }
                catch (Exception e)
                {
                    why = "エラー " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault();
                }

                if (why != "")
                {
                    break;
                }

                j++;
            }

            if (why == "" && m.Rng.Next() != sc.GetProperty("rngAfter").GetDouble())
            {
                why = "乱数の使い方";
            }

            check($"対局の状態（試作と同じ） #{k} 手{j + 1}: {why}", why == "");
            k++;
        }
    }

    static void Apply(Match m, JsonElement a)
    {
        string t = a.GetProperty("t").GetString();
        int I(string name) => a.GetProperty(name).GetInt32();
        Card ById(int id) => m.Hand.FirstOrDefault(c => c.Id == id);
        switch (t)
        {
            case "play":
                m.Busy = false;
                m.Sel = I("i");
                m.Oi = I("oi");
                m.Cursor = I("p");
                m.PlayerPlace();
                break;
            case "pass":
                m.Busy = false;
                m.Sel = I("i");
                m.PlayerPass();
                break;
            case "kasane":
                m.Busy = false;
                m.Sel = I("i");
                m.ToggleKasane();
                break;
            case "swap":
                m.Busy = false;
                m.Sel = I("i");
                m.UseSwap();
                break;
            case "saku":
                m.Busy = false;
                m.UseSaku(I("d"));
                break;
            case "kumotsu":
                m.Busy = false;
                m.Sel = I("i");
                if (I("id") >= 0)
                {
                    m.UseKumotsu(ById(I("id")));
                }

                break;
            case "cpu":
                m.CpuTurn();
                break;
            case "keep":
                m.ChooseKeep(I("id") >= 0 ? ById(I("id")) : null);
                break;
            default:
                throw new Exception("試作でエラー: " + a.GetRawText());
        }
    }

    // ---- 状態を作る

    static Card ParseCard(string s)
    {
        int c = s.IndexOf(':');
        string key = s.Substring(c + 1);
        bool plus = key.EndsWith("+");
        return new Card { Id = int.Parse(s.Substring(0, c)), Key = plus ? key.Substring(0, key.Length - 1) : key, Plus = plus };
    }

    static List<Card> Cards(JsonElement e) => e.EnumerateArray().Select(x => ParseCard(x.GetString())).ToList();

    static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    static BoardRange Range(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var a = Ints(e);
        return new BoardRange(a[0], a[1], a[2], a[3]);
    }

    static StoneRec Rec(JsonElement r)
    {
        bool F(string name) => r.TryGetProperty(name, out var x) && x.GetBoolean();
        int I(string name) => r.TryGetProperty(name, out var x) ? x.GetInt32() : 0;
        var rec = new StoneRec
        {
            Perm = F("perm"),
            Kusabi = F("kusabi"),
            Armor = F("armor"),
            Konjo = F("konjo"),
            Shield = F("shield"),
            Doll = F("doll"),
            Seed = F("seed"),
            Bomb = F("bomb"),
            Kekkai = F("kekkai"),
            Dodai = F("dodai"),
            Fake = F("fake"),
            ArmorBroken = F("armorBroken"),
            Trap = r.TryGetProperty("trap", out var tr) ? tr.GetString() : null,
            Label = r.TryGetProperty("label", out var lb) ? lb.GetString() : "",
            Seq = I("seq"),
            KonjoUntil = I("konjoUntil"),
            ShieldUntil = I("shieldUntil"),
        };
        if (r.TryGetProperty("timer", out var tm))
        {
            var a = tm.EnumerateArray().ToArray();
            rec.Timer = new TimerRec { Type = a[0].GetString(), Placed = a[1].GetInt32(), Times = a[2].GetInt32() };
        }

        if (r.TryGetProperty("grow", out var gr))
        {
            var a = gr.EnumerateArray().ToArray();
            rec.Grow = new GrowRec { Type = a[0].GetString(), Dir = a[1].GetInt32(), Tip = a[2].GetInt32(), Left = a[3].GetInt32() };
        }

        if (r.TryGetProperty("cgrow", out var cg))
        {
            var a = cg.EnumerateArray().ToArray();
            rec.CGrow = new CGrowRec { Type = a[0].GetString(), At = a[1].GetInt32(), Next = a[2].GetInt32(), Left = a[3].GetInt32() };
        }

        return rec;
    }

    static Match Build(JsonElement init, JsonElement b)
    {
        int n = b.GetProperty("n").GetInt32();
        var m = new Match
        {
            CpuKey = init.GetProperty("cpuKey").GetString(),
            Chara = init.GetProperty("chara").GetString(),
            Komi = init.GetProperty("komi").GetDouble(),
            Rng = new Rng(init.GetProperty("seed").GetInt64()),
            CpuLastKey = init.GetProperty("cpuLastKey").GetString() is var lk && lk != "" ? lk : null,
            N = n,
            Board = new RogueBoard(n),
        };
        m.Cpu = GameData.Cpu(m.CpuKey);
        string cells = b.GetProperty("board").GetString();
        for (int i = 0; i < cells.Length; i++)
        {
            m.Board[i] = cells[i] - '0';
        }

        var cursed = Ints(b.GetProperty("cursed"));
        if (cursed.Length > 0)
        {
            m.Board.Cursed = new HashSet<int>(cursed);
        }

        foreach (var e in b.GetProperty("meta").EnumerateArray())
        {
            m.Meta.Set(e[0].GetInt32(), Rec(e[1]));
        }

        m.History = new HashSet<string>(b.GetProperty("history").EnumerateArray().Select(x => x.GetString()));
        m.Pending = b.GetProperty("pending").EnumerateArray().Select(x => new PendingStone { P = x[0].GetInt32(), At = x[1].GetInt32(), Rsv = x[2].GetInt32() == 1 }).ToList();
        m.NoEntry = new HashSet<int>(Ints(b.GetProperty("noEntry")));
        m.BanNext = new HashSet<int>(Ints(b.GetProperty("banNext")));
        m.PBanNext = b.GetProperty("pBanNext").ValueKind == JsonValueKind.Null ? null : new HashSet<int>(Ints(b.GetProperty("pBanNext")));
        m.PBanPattern = b.GetProperty("pBanPattern").GetInt32();
        m.SkipCpu = b.GetProperty("skipCpu").GetInt32();
        m.Hand = Cards(b.GetProperty("hand"));
        m.Draw = Cards(b.GetProperty("draw"));
        m.Discard = Cards(b.GetProperty("discard"));
        m.Exile = Cards(b.GetProperty("exile"));
        int I(string name) => b.GetProperty(name).GetInt32();
        bool B(string name) => b.GetProperty(name).GetBoolean();
        string S(string name) => b.GetProperty(name).GetString();
        m.Reserve = I("reserve");
        m.ReserveStepCount = I("reserveStep");
        m.ActionsLeft = I("actionsLeft");
        m.PTurn = I("pTurn");
        m.CTurn = I("cTurn");
        m.Tsumi = I("tsumi");
        m.SeqN = I("seqN");
        m.Rendan = S("rendan") == "" ? null : S("rendan");
        m.FujiExtra = B("fujiExtra");
        m.KeepN = I("keepN");
        m.Kept = b.GetProperty("kept").EnumerateArray().Select(x => m.Hand.First(c => c.Id == x.GetInt32())).ToList();
        m.HayauchiCont = B("hayauchiCont");
        m.ExtraTurn = B("extraTurn");
        m.HandPending = B("handPending");
        m.NerfNext = B("nerfNext");
        m.Hijack = B("hijack");
        m.Sealed = B("sealed");
        m.NoRoom3 = B("noRoom3");
        m.MimicKey = S("mimicKey") == "" ? null : S("mimicKey");
        m.Range3 = Range(b.GetProperty("range3"));
        m.Range3V = Range(b.GetProperty("range3V"));
        m.Blocked3 = B("blocked3");
        m.LastPts[Colors.P] = Ints(b.GetProperty("lastP"));
        m.LastPts[Colors.C] = Ints(b.GetProperty("lastC"));
        m.Msg = S("msg");
        m.MoveFrom = I("moveFrom");
        m.Sel = I("sel");
        m.Oi = I("oi");
        m.Kasane = B("kasane");
        m.Cursor = I("cursor");
        foreach (var e in b.GetProperty("uses").EnumerateArray())
        {
            m.Uses[e[0].GetInt32()] = e[1].GetInt32();
        }

        m.PassCount = I("passCount");
        m.PlayerPassedCounted = B("passed");
        m.Idle = I("idle");
        m.Moves = I("moves");
        var mk = b.GetProperty("marks");
        m.Marks = mk.ValueKind == JsonValueKind.Null ? null : new GoneMarks { Captured = Ints(mk[0]).ToList(), Lost = Ints(mk[1]).ToList() };
        m.Over = B("over");
        m.Busy = B("busy");
        m.InkyoNote = S("inkyoNote");
        m.Slot = I("slot");
        m.PatIdx = I("patIdx");
        m.Phase2 = B("phase2");
        m.Diff = init.GetProperty("diff").GetInt32();
        m.PatCount = I("patCount");
        m.OrderPos = I("orderPos");
        if (b.GetProperty("last").ValueKind != JsonValueKind.Null)
        {
            var la = Ints(b.GetProperty("last"));
            m.Last = new LastMove { Color = la[0], Pts = la.Skip(1).ToArray() };
        }

        return m;
    }

    // ---- 状態を書き出して比べる（試作の JSON.stringify と同じ書き方）

    static string Str(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '"')
            {
                sb.Append("\\\"");
            }
            else if (c == '\\')
            {
                sb.Append("\\\\");
            }
            else if (c == '\n')
            {
                sb.Append("\\n");
            }
            else if (c < 0x20)
            {
                sb.Append("\\u").Append(((int)c).ToString("x4"));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.Append('"').ToString();
    }

    static string Arr(IEnumerable<string> items) => "[" + string.Join(",", items) + "]";

    static string IntArr(IEnumerable<int> a) => Arr(a.Select(x => x.ToString(CultureInfo.InvariantCulture)));

    static string Bool(bool b) => b ? "true" : "false";

    static string RangeOut(BoardRange r) => r == null ? "null" : IntArr(new[] { r.R0, r.C0, r.H, r.W });

    static string CardOut(Card c) => Str($"{c.Id}:{c.Key}{(c.Plus ? "+" : "")}");

    static string RecOut(StoneRec r)
    {
        var f = new List<string>();
        void Flag(string name, bool v)
        {
            if (v)
            {
                f.Add(Str(name) + ":true");
            }
        }

        Flag("perm", r.Perm);
        Flag("kusabi", r.Kusabi);
        Flag("armor", r.Armor);
        Flag("konjo", r.Konjo);
        Flag("shield", r.Shield);
        Flag("doll", r.Doll);
        Flag("seed", r.Seed);
        Flag("bomb", r.Bomb);
        Flag("kekkai", r.Kekkai);
        Flag("dodai", r.Dodai);
        Flag("fake", r.Fake);
        Flag("armorBroken", r.ArmorBroken);
        if (!string.IsNullOrEmpty(r.Trap))
        {
            f.Add("\"trap\":" + Str(r.Trap));
        }

        if (!string.IsNullOrEmpty(r.Label))
        {
            f.Add("\"label\":" + Str(r.Label));
        }

        if (r.Seq != 0)
        {
            f.Add("\"seq\":" + r.Seq);
        }

        if (r.KonjoUntil != 0)
        {
            f.Add("\"konjoUntil\":" + r.KonjoUntil);
        }

        if (r.ShieldUntil != 0)
        {
            f.Add("\"shieldUntil\":" + r.ShieldUntil);
        }

        if (r.Timer != null)
        {
            f.Add("\"timer\":" + Arr(new[] { Str(r.Timer.Type), r.Timer.Placed.ToString(), r.Timer.Times.ToString() }));
        }

        if (r.Grow != null)
        {
            f.Add("\"grow\":" + Arr(new[] { Str(r.Grow.Type), r.Grow.Dir.ToString(), r.Grow.Tip.ToString(), r.Grow.Left.ToString() }));
        }

        if (r.CGrow != null)
        {
            f.Add("\"cgrow\":" + Arr(new[] { Str(r.CGrow.Type), r.CGrow.At.ToString(), r.CGrow.Next.ToString(), r.CGrow.Left.ToString() }));
        }

        return "{" + string.Join(",", f) + "}";
    }

    static List<(string key, string value)> Dump(Match m)
    {
        var d = new List<(string, string)>
        {
            ("n", m.N.ToString()),
            ("board", Str(m.Board.Key())),
            ("cursed", IntArr(m.Board.Cursed == null ? Enumerable.Empty<int>() : m.Board.Cursed.OrderBy(x => x))),
            ("meta", Arr(m.Meta.All.Select(kv => "[" + kv.Key + "," + RecOut(kv.Value) + "]"))),
            ("history", Arr(m.History.OrderBy(x => x, StringComparer.Ordinal).Select(Str))),
            ("pending", Arr(m.Pending.Select(s => IntArr(new[] { s.P, s.At, s.Rsv ? 1 : 0 })))),
            ("noEntry", IntArr(m.NoEntry.OrderBy(x => x))),
            ("banNext", IntArr(m.BanNext.OrderBy(x => x))),
            ("pBanNext", m.PBanNext == null ? "null" : IntArr(m.PBanNext.OrderBy(x => x))),
            ("pBanPattern", m.PBanPattern.ToString()),
            ("skipCpu", m.SkipCpu.ToString()),
            ("hand", Arr(m.Hand.Select(CardOut))),
            ("draw", Arr(m.Draw.Select(CardOut))),
            ("discard", Arr(m.Discard.Select(CardOut))),
            ("exile", Arr(m.Exile.Select(CardOut))),
            ("reserve", m.Reserve.ToString()),
            ("reserveStep", m.ReserveStepCount.ToString()),
            ("actionsLeft", m.ActionsLeft.ToString()),
            ("pTurn", m.PTurn.ToString()),
            ("cTurn", m.CTurn.ToString()),
            ("tsumi", m.Tsumi.ToString()),
            ("seqN", m.SeqN.ToString()),
            ("rendan", Str(m.Rendan ?? "")),
            ("fujiExtra", Bool(m.FujiExtra)),
            ("keepN", m.KeepN.ToString()),
            ("kept", IntArr(m.Kept.Select(c => c.Id))),
            ("hayauchiCont", Bool(m.HayauchiCont)),
            ("extraTurn", Bool(m.ExtraTurn)),
            ("handPending", Bool(m.HandPending)),
            ("nerfNext", Bool(m.NerfNext)),
            ("hijack", Bool(m.Hijack)),
            ("sealed", Bool(m.Sealed)),
            ("noRoom3", Bool(m.NoRoom3)),
            ("mimicKey", Str(m.MimicKey ?? "")),
            ("range3", RangeOut(m.Range3)),
            ("range3V", RangeOut(m.Range3V)),
            ("blocked3", Bool(m.Blocked3)),
            ("lastP", IntArr(m.LastPts[Colors.P])),
            ("lastC", IntArr(m.LastPts[Colors.C])),
            ("msg", Str(m.Msg)),
            ("moveFrom", m.MoveFrom.ToString()),
            ("sel", m.Sel.ToString()),
            ("oi", m.Oi.ToString()),
            ("kasane", Bool(m.Kasane)),
            ("cursor", m.Cursor.ToString()),
            ("uses", Arr(m.Uses.OrderBy(kv => kv.Key).Select(kv => IntArr(new[] { kv.Key, kv.Value })))),
            ("logSealed", m.LogSealed.ToString()),
            ("logPasses", m.LogPasses.ToString()),
            ("logResUsed", m.LogResUsed.ToString()),
            ("logUsed", Arr(m.LogUsed.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => Arr(new[] { Str(kv.Key), kv.Value.ToString() })))),
            ("passCount", m.PassCount.ToString()),
            ("passed", Bool(m.PlayerPassedCounted)),
            ("idle", m.Idle.ToString()),
            ("moves", m.Moves.ToString()),
            ("over", Bool(m.Over)),
            ("busy", Bool(m.Busy)),
            ("keepModal", Bool(m.Next == NextStep.ChooseKeep)),
            ("inkyoNote", Str(m.InkyoNote)),
            ("slot", m.Slot.ToString()),
            ("patIdx", m.PatIdx.ToString()),
            ("phase2", Bool(m.Phase2)),
            ("last", m.Last == null ? "null" : IntArr(new[] { m.Last.Color }.Concat(m.Last.Pts))),
            ("patCount", m.PatCount.ToString()),
            ("orderPos", m.OrderPos.ToString()),
            ("cpuLastKey", Str(m.CpuLastKey ?? "")),
            ("marks", m.Marks == null ? "null" : Arr(new[] { IntArr(m.Marks.Captured), IntArr(m.Marks.Lost) })),
        };
        return d;
    }

    static string Diff(Match m, JsonElement want)
    {
        foreach (var (key, value) in Dump(m))
        {
            string w = want.GetProperty(key).GetRawText();
            if (w != value)
            {
                string Short(string s) => s.Length > 300 ? s.Substring(0, 300) + "…" : s;
                return $"{key}: C# {Short(value)} ／ 試作 {Short(w)}";
            }
        }

        return DiffTexts(m, want.GetProperty("text"));
    }

    // ---- 画面に出す説明の文（2026-12-10 に足した。作者の判断：グループ1で移した説明の文が、試作と同じになるか確かめる）
    // 試作（gen_match.js の texts）と同じ順・同じ鍵で C# 版の文を並べ、鍵ごとに比べる。試作の側が null（試作で失敗）のものは比べない

    static string Safe(Func<string> f)
    {
        try
        {
            return f() ?? "";
        }
        catch (Exception e)
        {
            return "エラー " + e.GetType().Name + ": " + e.Message;
        }
    }

    static List<(string key, string[] values)> Texts(Match m)
    {
        var t = new List<(string, string[])>();
        int nn = m.N * m.N;
        t.Add(("desc", new[] { Safe(m.DescLine) }));
        for (int p = 0; p < nn; p++)
        {
            string d = Safe(() => m.PointDesc(p));
            if (d != "")
            {
                t.Add(("pt:" + p, new[] { d }));
            }
        }

        for (int i = 0; i < m.Hand.Count; i++)
        {
            var c = m.Hand[i];
            bool sel = i == m.Sel;
            t.Add(("card:" + i, new[] { Safe(() => m.CardDesc(c, sel)) }));
        }

        for (int i = 0; i < 3; i++)
        {
            int k = i;
            t.Add(("slot:" + i, new[] { Safe(() => m.CpuSlotDesc(k)) }));
        }

        for (int i = 0; i < 3; i++)
        {
            int k = i;
            t.Add(("note:" + i, new[] { Safe(() => m.SlotNote(k)) }));
        }

        for (int i = 0; i < m.Hand.Count; i++)
        {
            var c = m.Hand[i];
            bool sel = i == m.Sel;
            t.Add(("sub:" + i, new[] { Safe(() => m.CardSub(c, sel)), Safe(() => m.CardBlock(c)) }));
        }

        t.Add(("res:0", new[] { Safe(m.ResLine) })); // 貯めるものの目盛り（2026-12-14 に足した。作者の判断）

        bool rendan = !string.IsNullOrEmpty(m.Rendan);
        if (!m.Busy && !m.Over && ((m.Sel >= 0 && m.Sel < m.Hand.Count) || rendan))
        {
            var qs = new List<int>();
            if (m.Cursor >= 0)
            {
                qs.Add(m.Cursor);
            }

            for (int k = 0; k < 6; k++)
            {
                int q = (k * nn / 6 + m.Moves) % nn;
                if (!qs.Contains(q))
                {
                    qs.Add(q);
                }
            }

            int cursor = m.Cursor;
            foreach (int q in qs)
            {
                m.Cursor = q;
                t.Add(("pv:" + q, new[] { Safe(() => m.PreviewInfo(m.Preview(q))) }));
            }

            m.Cursor = cursor;
        }

        return t;
    }

    static string DiffTexts(Match m, JsonElement want)
    {
        var w = new Dictionary<string, JsonElement[]>();
        foreach (var e in want.EnumerateArray())
        {
            var a = e.EnumerateArray().ToArray();
            string kind = a[0].GetString();
            string key = kind == "desc" ? kind : kind + ":" + a[1].GetInt32();
            w[key] = a.Skip(kind == "desc" ? 1 : 2).ToArray();
        }

        var got = Texts(m);
        foreach (var (key, values) in got)
        {
            if (!w.TryGetValue(key, out var wv))
            {
                return $"文 {key}: C# 「{values[0]}」／ 試作 なし";
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (wv[i].ValueKind == JsonValueKind.Null)
                {
                    continue;
                }

                if (wv[i].GetString() != values[i])
                {
                    return $"文 {key}: C# 「{values[i]}」／ 試作 「{wv[i].GetString()}」";
                }
            }

            w.Remove(key);
        }

        foreach (var kv in w)
        {
            if (kv.Value.Length > 0 && kv.Value[0].ValueKind != JsonValueKind.Null)
            {
                return $"文 {kv.Key}: C# なし ／ 試作 「{kv.Value[0].GetString()}」";
            }
        }

        return "";
    }
}
