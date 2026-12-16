using System.Text.Json;
using GoRogue.Game;

/// <summary>
/// プレイ記録（β版）の中身のテスト（2026-12-16 作者の判断：項目が仕様書の表と同じ名前・同じ形かを確かめる）。
/// 仕様書は Docs/spec_v1.0.md の「プレイ記録（β版）」。送れるかどうかは、テスト用の受け口に向けて手で確かめる。
/// </summary>
static class PlayLogTests
{
    // 仕様書の表の項目（共通の項目のあとに、記録ごとの項目）
    static readonly string[] Common = { "kind", "ver", "pid", "device", "sent_at" };
    static readonly string[] BattleKeys = { "run_id", "chara", "diff", "ch", "floor", "node", "cpu", "size", "komi", "phase2", "result", "margin", "p_score", "c_score", "p_moves", "c_moves", "hp_before", "hp_after", "sealed", "passes", "res_used", "secs", "deck", "used" };
    static readonly string[] RunKeys = { "run_id", "chara", "diff", "result", "reach_ch", "reach_floor", "bosses", "wins", "hp_end", "deck_end", "rewards", "rests", "mins" };
    static readonly string[] ConsentKeys = { "choice", "when" };

    public static void Run(Action<string, bool> check)
    {
        var t0 = new DateTime(2026, 11, 30, 13, 7, 0, 123, DateTimeKind.Utc);
        var run = GoRogue.Game.Run.Start(GameData.Characters[0], 1, 0, new Rng(1));
        run.Log = RunLog.Begin("p7f3k9q2", t0);
        check("記録：run_id は pid＋始めた時刻（世界標準時、ミリ秒まで）", run.Log.RunId == "p7f3k9q2_20261130T130700123Z");

        // 1局：テスト用に勝ちにする
        var m = run.EnterNode("battle");
        m.FinishBattle(false, true, false);
        var sum = run.ApplyResult();
        var battle = Parse(PlayLog.Body("tok", "battle", "editor", "p7f3k9q2", "pc", t0.AddSeconds(30), PlayLog.Battle(run, sum, 29.6)));
        check("記録：本文は token・kind・from・data", Keys(battle).SequenceEqual(new[] { "token", "kind", "from", "data" }));
        var bd = battle.GetProperty("data");
        check("記録 battle：項目が仕様書の表と同じ（名前と順番）", Keys(bd).SequenceEqual(Common.Concat(BattleKeys)));
        check("記録 battle：ver は unity-0.1", bd.GetProperty("ver").GetString() == "unity-0.1");
        check("記録 battle：sent_at は世界標準時の ISO 形式", bd.GetProperty("sent_at").GetString() == "2026-11-30T13:07:30.123Z");
        check("記録 battle：テスト用に勝ちにした局は test_win", bd.GetProperty("result").GetString() == "test_win");
        check("記録 battle：階は数（1階は 1）", bd.GetProperty("floor").ValueKind == JsonValueKind.Number && bd.GetProperty("floor").GetInt32() == 1);
        check("記録 battle：第2形態は真偽値", bd.GetProperty("phase2").ValueKind == JsonValueKind.False);
        check("記録 battle：目数差・コミは数", bd.GetProperty("margin").ValueKind == JsonValueKind.Number && bd.GetProperty("komi").ValueKind == JsonValueKind.Number);
        check("記録 battle：秒は整数に丸める", bd.GetProperty("secs").GetRawText() == "30");
        check("記録 battle：デッキは石ごとの枚数（JSON の組）", bd.GetProperty("deck").ValueKind == JsonValueKind.Object && bd.GetProperty("deck").GetProperty("normal").GetInt32() == 8);
        check("記録 battle：使った石は JSON の組", bd.GetProperty("used").ValueKind == JsonValueKind.Object);
        check("記録 battle：勝つと挑戦の記録の勝った数が増える", run.Log.Wins == 1 && run.Log.LastNode == "battle");

        // 報酬と修行場の記録
        run.Log.AddReward("battle", new[] { "a", "b", "c" }, null);
        run.Log.AddRestSkip();
        run.Log.AddCombine(new[] { "normal", "niko" }, new[] { "x", "y", "z" }, "y");

        // 挑戦：途中でやめた
        var rr = Parse(PlayLog.Body("tok", "run", "editor", "p7f3k9q2", "pc", t0.AddSeconds(90), PlayLog.RunRecord(run, "abandoned", t0.AddSeconds(90))));
        var rd = rr.GetProperty("data");
        check("記録 run：項目が仕様書の表と同じ（名前と順番）", Keys(rd).SequenceEqual(Common.Concat(RunKeys)));
        check("記録 run：最後に戦ったのが1階なら、届いた階は 1", rd.GetProperty("reach_floor").GetInt32() == 1);
        check("記録 run：分は小数2けた（90秒は 1.5）", rd.GetProperty("mins").GetDouble() == 1.5);
        check("記録 run：ボスは JSON の組、報酬・修行場は JSON の並び", rd.GetProperty("bosses").ValueKind == JsonValueKind.Object
            && rd.GetProperty("rewards").ValueKind == JsonValueKind.Array && rd.GetProperty("rests").ValueKind == JsonValueKind.Array);
        var reward = rd.GetProperty("rewards")[0];
        check("記録 run：受け取らなかった報酬は pick が null", reward.GetProperty("pick").ValueKind == JsonValueKind.Null && reward.GetProperty("offer").GetArrayLength() == 3);
        check("記録 run：修行場の記録（skip・combine）", rd.GetProperty("rests")[0].GetProperty("act").GetString() == "skip"
            && rd.GetProperty("rests")[1].GetProperty("pick").GetString() == "y" && rd.GetProperty("rests")[1].GetProperty("gave").GetArrayLength() == 2);

        // 途中で閉じた挑戦：保存しておいた記録の文字を、次に始めたときにそのまま送る
        string saved = PlayLog.Json(PlayLog.RunRecord(run, "abandoned", t0.AddSeconds(90)));
        var again = Parse(PlayLog.Body("tok", "run", "editor", "p7f3k9q2", "pc", t0.AddDays(1), saved)).GetProperty("data");
        check("記録 run：保存しておいた記録をあとで送っても、項目は同じ（中身は保存したときのまま）", Keys(again).SequenceEqual(Common.Concat(RunKeys))
            && again.GetProperty("mins").GetDouble() == 1.5 && again.GetProperty("result").GetString() == "abandoned");

        // 同意
        var cd = Parse(PlayLog.Body("tok", "consent", "editor", "p7f3k9q2", "mobile", t0, PlayLog.Consent("nosend", "first"))).GetProperty("data");
        check("記録 consent：項目が仕様書の表と同じ（名前と順番）", Keys(cd).SequenceEqual(Common.Concat(ConsentKeys)));

        // 文字の書き方（引用符・改行・制御文字が JSON として正しく読める）
        string odd = "a\"b\\c\nd\u0001e日本";
        check("記録：文字の中の引用符・改行なども JSON として読める", JsonDocument.Parse(PlayLog.Json(new[] { odd })).RootElement[0].GetString() == odd);
        check("記録：整数の値の数は小数点なし、半端は小数で書く", PlayLog.Json(new object[] { 6.0, -2.5, 0.1 }) == "[6,-2.5,0.1]");
    }

    static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    static IEnumerable<string> Keys(JsonElement e) => e.EnumerateObject().Select(p => p.Name);
}
