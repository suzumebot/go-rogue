using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace GoRogue.Game
{
    /// <summary>
    /// 1回の挑戦のプレイ記録のための数（試作 ui.js の run.log）。ゲームの進み方には使わない。
    /// </summary>
    public sealed class RunLog
    {
        /// <summary>pid＋挑戦を始めた時刻（世界標準時、ミリ秒まで）。例：p7f3k9q2_20261130T130700123Z</summary>
        public string RunId;
        public DateTime StartUtc;
        public int Wins;
        /// <summary>報酬：{type, offer, pick}（受け取らないは pick が null）</summary>
        public readonly List<Dictionary<string, object>> Rewards = new List<Dictionary<string, object>>();
        /// <summary>修行場：{act: skip} / {act: forge, card} / {act: combine, gave, offer, pick}</summary>
        public readonly List<Dictionary<string, object>> Rests = new List<Dictionary<string, object>>();
        /// <summary>最後に戦ったマスの種類（battle・elite・boss）</summary>
        public string LastNode = "";

        public static RunLog Begin(string pid, DateTime nowUtc)
        {
            return new RunLog { RunId = pid + "_" + nowUtc.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture), StartUtc = nowUtc };
        }

        public void AddReward(string type, IList<string> offer, string pick)
        {
            Rewards.Add(new Dictionary<string, object> { ["type"] = type, ["offer"] = offer.ToList(), ["pick"] = pick });
        }

        public void AddRestSkip()
        {
            Rests.Add(new Dictionary<string, object> { ["act"] = "skip" });
        }

        public void AddForge(string key)
        {
            Rests.Add(new Dictionary<string, object> { ["act"] = "forge", ["card"] = key });
        }

        public void AddCombine(IList<string> gave, IList<string> offer, string pick)
        {
            Rests.Add(new Dictionary<string, object> { ["act"] = "combine", ["gave"] = gave.ToList(), ["offer"] = offer.ToList(), ["pick"] = pick });
        }
    }

    /// <summary>
    /// プレイ記録（β版）の中身を作る（試作 ui.js の sendLog・runRecord と、終局の battle の記録）。
    /// 項目と形は仕様書（Docs/spec_v1.0.md の「プレイ記録（β版）」）のとおり。送るのは画面側（GameController.PlayLog.cs）。
    /// 時刻・プレイヤー番号・端末の種類は、画面側から渡す（ここはエンジンにも時計にも触らない）。
    /// </summary>
    public static class PlayLog
    {
        /// <summary>ゲームの版（試作は proto-0.2。Unity 版は unity-0.1。2026-12-16 作者の判断）</summary>
        public const string Ver = "unity-0.1";

        /// <summary>送る本文：{token, kind, from, data: {kind, ver, pid, device, sent_at, ...}}</summary>
        public static string Body(string token, string kind, string from, string pid, string device, DateTime sentUtc, IEnumerable<KeyValuePair<string, object>> fields)
        {
            return Body(token, kind, from, pid, device, sentUtc, Json(fields));
        }

        /// <summary>
        /// 送る本文。記録の項目は JSON の組の文字（fieldsJson）で渡す（途中で閉じた挑戦の記録を、保存しておいた文字のまま送るため）。
        /// 共通の項目（kind・ver・pid・device・sent_at）は送るときの値（試作の sendLog と同じ）
        /// </summary>
        public static string Body(string token, string kind, string from, string pid, string device, DateTime sentUtc, string fieldsJson)
        {
            var common = new List<KeyValuePair<string, object>>
            {
                Kv("kind", kind),
                Kv("ver", Ver),
                Kv("pid", pid),
                Kv("device", device),
                Kv("sent_at", sentUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)),
            };
            string data = Json(common);
            string inner = fieldsJson == null ? "" : fieldsJson.Trim();
            if (inner.Length > 2 && inner[0] == '{' && inner[inner.Length - 1] == '}')
            {
                data = data.Substring(0, data.Length - 1) + "," + inner.Substring(1);
            }

            var head = new List<KeyValuePair<string, object>> { Kv("token", token), Kv("kind", kind), Kv("from", from) };
            string h = Json(head);
            return h.Substring(0, h.Length - 1) + ",\"data\":" + data + "}";
        }

        /// <summary>consent：choice（send / nosend）、when（first / settings）</summary>
        public static List<KeyValuePair<string, object>> Consent(string choice, string when)
        {
            return new List<KeyValuePair<string, object>> { Kv("choice", choice), Kv("when", when) };
        }

        /// <summary>
        /// battle：1局が終わったときの記録。run.ApplyResult() のあと（HP が変わったあと）に呼ぶ。
        /// あわせて、挑戦の記録の勝った数と最後に戦ったマスを進める（試作と同じ）。
        /// </summary>
        public static List<KeyValuePair<string, object>> Battle(Run run, BattleSummary sum, double secs)
        {
            var m = run.Match;
            var r = m.Result;
            var log = run.Log;
            if (log != null)
            {
                if (r.Win)
                {
                    log.Wins++;
                }

                log.LastNode = run.NodeType;
            }

            string result = r.ForceWin ? "test_win" : r.CpuResigned ? "cpu_resign" : r.Resigned ? "resign" : r.Win ? "win" : "lose";
            return new List<KeyValuePair<string, object>>
            {
                Kv("run_id", log?.RunId ?? ""),
                Kv("chara", run.Chara.Key),
                Kv("diff", run.Diff),
                Kv("ch", run.Ch),
                Kv("floor", run.NodeType == "boss" ? (object)"boss" : run.Floor + 1),
                Kv("node", run.NodeType),
                Kv("cpu", m.CpuKey),
                Kv("size", m.N),
                Kv("komi", m.Komi),
                Kv("phase2", m.Phase2),
                Kv("result", result),
                Kv("margin", r.Margin),
                Kv("p_score", r.ScoreP),
                Kv("c_score", r.ScoreC),
                Kv("p_moves", m.PTurn),
                Kv("c_moves", m.CTurn),
                Kv("hp_before", sum.HpBefore),
                Kv("hp_after", sum.HpAfter),
                Kv("sealed", m.LogSealed),
                Kv("passes", m.LogPasses),
                Kv("res_used", m.LogResUsed),
                Kv("secs", Math.Round(secs, MidpointRounding.AwayFromZero)),
                Kv("deck", DeckSummary(run.Deck)),
                Kv("used", new Dictionary<string, object>(m.LogUsed.ToDictionary(kv => kv.Key, kv => (object)kv.Value))),
            };
        }

        /// <summary>run：result（clear / gameover / abandoned）。nowUtc は送る（保存する）ときの時刻</summary>
        public static List<KeyValuePair<string, object>> RunRecord(Run run, string result, DateTime nowUtc)
        {
            var log = run.Log;
            var bosses = new Dictionary<string, object>();
            foreach (var kv in run.Bosses.OrderBy(kv => kv.Key))
            {
                bosses[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;
            }

            // 分（小数2けた）。試作の Math.round((Date.now() - start) / 600) / 100
            double mins = Math.Round((nowUtc - log.StartUtc).TotalMilliseconds / 600.0, MidpointRounding.AwayFromZero) / 100.0;
            return new List<KeyValuePair<string, object>>
            {
                Kv("run_id", log.RunId),
                Kv("chara", run.Chara.Key),
                Kv("diff", run.Diff),
                Kv("result", result),
                Kv("reach_ch", run.Ch),
                Kv("reach_floor", log.LastNode == "boss" ? (object)"boss" : run.Floor + 1),
                Kv("bosses", bosses),
                Kv("wins", log.Wins),
                Kv("hp_end", run.Hp),
                Kv("deck_end", DeckSummary(run.Deck)),
                Kv("rewards", log.Rewards),
                Kv("rests", log.Rests),
                Kv("mins", mins),
            };
        }

        /// <summary>デッキの石の数（「石のキー」または「石のキー+」→ 枚数）</summary>
        public static Dictionary<string, object> DeckSummary(IEnumerable<Card> deck)
        {
            var o = new Dictionary<string, object>();
            foreach (var c in deck)
            {
                string k = c.Key + (c.Plus ? "+" : "");
                o[k] = (o.TryGetValue(k, out var n) ? (int)n : 0) + 1;
            }

            return o;
        }

        private static KeyValuePair<string, object> Kv(string k, object v)
        {
            return new KeyValuePair<string, object>(k, v);
        }

        // ---------------------------------------------------------------- JSON

        /// <summary>
        /// 値を JSON の文字にする。null・真偽値・数・文字・並び（IList）・名前つきの組（IDictionary の文字のキー、
        /// または KeyValuePair の並び。並べた順に書く）を扱う。
        /// </summary>
        public static string Json(object v)
        {
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null:
                    sb.Append("null");
                    break;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    break;
                case string s:
                    WriteString(sb, s);
                    break;
                case int i:
                    sb.Append(i.ToString(CultureInfo.InvariantCulture));
                    break;
                case long l:
                    sb.Append(l.ToString(CultureInfo.InvariantCulture));
                    break;
                case double d:
                    sb.Append(Number(d));
                    break;
                case IEnumerable<KeyValuePair<string, object>> pairs:
                    WriteObject(sb, pairs);
                    break;
                case IDictionary dict:
                    var list = new List<KeyValuePair<string, object>>();
                    foreach (DictionaryEntry e in dict)
                    {
                        list.Add(new KeyValuePair<string, object>(Convert.ToString(e.Key, CultureInfo.InvariantCulture), e.Value));
                    }

                    WriteObject(sb, list);
                    break;
                case IEnumerable seq:
                    sb.Append('[');
                    bool first = true;
                    foreach (var x in seq)
                    {
                        if (!first)
                        {
                            sb.Append(',');
                        }

                        first = false;
                        Write(sb, x);
                    }

                    sb.Append(']');
                    break;
                default:
                    WriteString(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
                    break;
            }
        }

        private static void WriteObject(StringBuilder sb, IEnumerable<KeyValuePair<string, object>> pairs)
        {
            sb.Append('{');
            bool first = true;
            foreach (var kv in pairs)
            {
                if (!first)
                {
                    sb.Append(',');
                }

                first = false;
                WriteString(sb, kv.Key);
                sb.Append(':');
                Write(sb, kv.Value);
            }

            sb.Append('}');
        }

        /// <summary>JavaScript の JSON.stringify と同じ書き方の数（整数は小数点なし。無限・非数は null）</summary>
        private static string Number(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                return "null";
            }

            if (d == Math.Floor(d) && Math.Abs(d) < 1e15)
            {
                return ((long)d).ToString(CultureInfo.InvariantCulture);
            }

            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            sb.Append('"');
        }
    }
}
