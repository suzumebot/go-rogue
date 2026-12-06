using System.Text.Json;
using GoRogue.Game;

// 試作（Prototype/core.js）の範囲・置き方・評価・CPU の1手・乱数と同じ結果になるか（Tools/Vectors/cpu_vectors.json）
static class CpuVectorTests
{
    public static void Run(string path, Action<string, bool> check)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var v = doc.RootElement;

        foreach (var c in v.GetProperty("rng").EnumerateArray())
        {
            var rng = new Rng(c.GetProperty("seed").GetInt64());
            bool ok = c.GetProperty("values").EnumerateArray().All(x => rng.Next() == x.GetDouble());
            check("乱数（試作と同じ） 種 " + c.GetProperty("seed").GetInt64(), ok);
        }

        int k = 0;
        foreach (var c in v.GetProperty("shuffle").EnumerateArray())
        {
            var a = Enumerable.Range(0, c.GetProperty("len").GetInt32()).ToList();
            new Rng(c.GetProperty("seed").GetInt64()).Shuffle(a);
            check($"並べ替え（試作と同じ） #{k++}", a.SequenceEqual(Ints(c.GetProperty("result"))));
        }

        k = 0;
        foreach (var c in v.GetProperty("placements").EnumerateArray())
        {
            var b = Parse(c.GetProperty("n").GetInt32(), c.GetProperty("board").GetString());
            var got = CpuCore.PlacementsIn(b, c.GetProperty("key").GetString(), Range(c.GetProperty("range")))
                .Select(m => string.Join(",", new[] { m.Oi, m.R, m.C }.Concat(m.Pts)));
            var want = c.GetProperty("result").EnumerateArray().Select(x => string.Join(",", Ints(x)));
            check($"置き方の一覧（試作と同じ） #{k++}", got.SequenceEqual(want));
        }

        k = 0;
        foreach (var c in v.GetProperty("ranges").EnumerateArray())
        {
            var b = Parse(c.GetProperty("n").GetInt32(), c.GetProperty("board").GetString());
            var slot = Slot(c.GetProperty("slot"));
            var last = LastPts(c.GetProperty("lastPts"));
            var cands = CpuCore.RangeCandidates(b, slot, last).Select(r => r == null ? "null" : r.ToString());
            var wantC = c.GetProperty("cands").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? "null" : string.Join(",", Ints(x)));
            check($"範囲の候補（試作と同じ） #{k}", cands.SequenceEqual(wantC));
            var rng = new Rng(c.GetProperty("seed").GetInt64());
            var r = CpuCore.ComputeRange(b, slot, last, rng);
            var want = c.GetProperty("result");
            bool same = want.ValueKind == JsonValueKind.Null ? r == null : r != null && r.ToString() == string.Join(",", Ints(want));
            check($"③の範囲（試作と同じ） #{k}", same && rng.Next() == c.GetProperty("after").GetDouble());
            k++;
        }

        k = 0;
        foreach (var c in v.GetProperty("evaluate").EnumerateArray())
        {
            var b = Parse(c.GetProperty("n").GetInt32(), c.GetProperty("board").GetString());
            check($"評価（試作と同じ） #{k++}", CpuCore.Evaluate(b, Colors.P) == c.GetProperty("p").GetDouble() && CpuCore.Evaluate(b, Colors.C) == c.GetProperty("c").GetDouble());
        }

        k = 0;
        foreach (var c in v.GetProperty("decide").EnumerateArray())
        {
            var b = Parse(c.GetProperty("n").GetInt32(), c.GetProperty("board").GetString());
            var view = new CpuView
            {
                Board = b,
                History = new HashSet<string> { b.Key() },
                LastPts = LastPts(c.GetProperty("lastPts")),
                Meta = Meta(c.GetProperty("meta")),
                Range3 = Range(c.GetProperty("range3")),
                Komi = c.GetProperty("komi").GetDouble(),
                PlayerPassedCounted = c.GetProperty("passed").GetBoolean(),
            };
            var o = c.GetProperty("opts");
            var opts = new CpuOptions
            {
                Ban = o.GetProperty("ban").ValueKind == JsonValueKind.Null ? null : new HashSet<int>(Ints(o.GetProperty("ban"))),
                Slot3 = o.GetProperty("slot3").ValueKind == JsonValueKind.Null ? null : o.GetProperty("slot3").GetString(),
                TrapAvoid = o.GetProperty("trapAvoid").GetBoolean(),
                HuntBlockers = o.GetProperty("huntBlockers").GetBoolean(),
            };
            var rng = new Rng(c.GetProperty("seed").GetInt64());
            var d = CpuCore.Decide(view, Slot(c.GetProperty("slot")), c.GetProperty("slotIndex").GetInt32(), c.GetProperty("noise").GetDouble(), rng, opts);
            var w = c.GetProperty("result");
            string why = "";
            if (d.Type != w.GetProperty("type").GetString())
            {
                why = "種類 " + d.Type;
            }
            else if (d.Counted != w.GetProperty("counted").GetBoolean() || d.Blocked != w.GetProperty("blocked").GetBoolean())
            {
                why = "パスの扱い";
            }
            else if (d.Why != Str(w.GetProperty("why")))
            {
                why = "理由 " + d.Why;
            }
            else if (d.Key != Str(w.GetProperty("key")) || d.FallbackFrom != Str(w.GetProperty("fallbackFrom")))
            {
                why = "形";
            }
            else if (!(d.Pts ?? Array.Empty<int>()).SequenceEqual(w.GetProperty("pts").ValueKind == JsonValueKind.Null ? Array.Empty<int>() : Ints(w.GetProperty("pts"))))
            {
                why = "置く点";
            }
            else if ((d.Res == null ? null : d.Res.Board.Key()) != Str(w.GetProperty("board")))
            {
                why = "盤";
            }
            else if ((d.Range == null ? null : d.Range.ToString()) != (w.GetProperty("range").ValueKind == JsonValueKind.Null ? null : string.Join(",", Ints(w.GetProperty("range")))))
            {
                why = "範囲";
            }
            else if (d.ForcedSelfBlock != w.GetProperty("forced").GetBoolean())
            {
                why = "自分で封じる";
            }
            else if (rng.Next() != w.GetProperty("after").GetDouble())
            {
                why = "乱数の使い方";
            }

            check($"CPUの1手（試作と同じ） #{k++}: {why}", why == "");
        }
    }

    static string Str(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetString();

    static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    static RogueBoard Parse(int n, string cells)
    {
        var b = new RogueBoard(n);
        for (int i = 0; i < cells.Length; i++)
        {
            b[i] = cells[i] - '0';
        }

        return b;
    }

    static BoardRange Range(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (e.ValueKind == JsonValueKind.Array)
        {
            var a = Ints(e);
            return new BoardRange(a[0], a[1], a[2], a[3]);
        }

        return new BoardRange(e.GetProperty("r0").GetInt32(), e.GetProperty("c0").GetInt32(), e.GetProperty("h").GetInt32(), e.GetProperty("w").GetInt32());
    }

    static CpuSlot Slot(JsonElement e) => new CpuSlot
    {
        S = e.GetProperty("s").GetString(),
        R = e.GetProperty("r").GetString(),
        H = e.TryGetProperty("h", out var h) ? h.GetInt32() : 0,
        W = e.TryGetProperty("w", out var w) ? w.GetInt32() : 0,
        Force = e.TryGetProperty("force", out var f) && f.GetBoolean(),
    };

    static int[][] LastPts(JsonElement e) => e.EnumerateArray().Select(Ints).ToArray();

    static StoneMeta Meta(JsonElement e)
    {
        var m = new StoneMeta();
        foreach (var item in e.EnumerateArray())
        {
            var r = item.GetProperty("rec");
            bool F(string name) => r.TryGetProperty(name, out var x) && x.GetBoolean();
            m.Set(item.GetProperty("p").GetInt32(), new StoneRec
            {
                Perm = F("perm"),
                Armor = F("armor"),
                Doll = F("doll"),
                Bomb = F("bomb"),
                Fake = F("fake"),
                Trap = r.TryGetProperty("trap", out var t) ? t.GetString() : null,
            });
        }

        return m;
    }
}
