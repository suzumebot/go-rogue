using System;
using System.Collections.Generic;
using System.Linq;

namespace GoRogue.Game
{
    /// <summary>取った石・取られた石の跡（直前の手で消えた石。盤に印を出す）</summary>
    public sealed class GoneMarks
    {
        public List<int> Captured = new List<int>();
        public List<int> Lost = new List<int>();
    }

    /// <summary>
    /// 画面に出す説明の文（試作 ui.js の pointDesc・metaDesc・cardDesc・cpuSlotDesc・descLine）。
    /// 太字は TextMesh Pro の &lt;b&gt; で書く（試作の HTML と同じ）。
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>直前の手で取られて消えた石（なければ null）</summary>
        public GoneMarks Marks;

        public static readonly IReadOnlyDictionary<string, string> FxDesc = new Dictionary<string, string>
        {
            { "kui", "石を1つ置く。この石は取られない" },
            { "bomb", "石を1つ置く。取ると、その上下左右のあなたの石がすべて1つずつ取られる（取った石も。隣に爆弾石があれば連鎖する）" },
            { "negaeri", "石を1つ置き、隣のあなたの石を1つ白に変える" },
            { "shirokuro", "二子に置く。片方はあなたの色（不利な点に置かれる）" },
            { "matta", "石を1つ置く。あなたの次の1手は、この石の上下左右に置けない" },
            { "kinsoku", "石を1つ置く。あなたの次の1手は、この石の周り3×3に置けない" },
            { "tane", "石を1つ置く。2手後に隣に白い石が生える" },
            { "bun", "石を1つ置く。3手ごとに隣に白い石が増える（3回）" },
        };

        public string PlusNote => $"＋：形のまま置くと{ResName}が1つ貯まる";

        /// <summary>自分の石の効果の説明（なければ空）</summary>
        public string MetaDesc(StoneRec rec)
        {
            var parts = new List<string>();
            if (rec.Perm)
            {
                parts.Add(rec.Kusabi ? "楔石：ずっと取られない。終局時に消える" : rec.Label == "柱" ? "大黒柱：対局の終わりまで取られない" : "杭石：取られない");
            }

            if (rec.Konjo)
            {
                parts.Add($"根性石：あと{Math.Max(0, rec.KonjoUntil - PTurn + 1)}手（自分の手番）取られない");
            }

            if (rec.Shield)
            {
                parts.Add($"盾：あと{Math.Max(0, rec.ShieldUntil - PTurn + 1)}手（自分の手番）取られない");
            }

            if (rec.Armor)
            {
                parts.Add("鎧石：1回目に取られるときは残る");
            }

            if (rec.Doll)
            {
                parts.Add("身代わり人形：連が取られるとき、これだけが取られる");
            }

            if (rec.Seed)
            {
                parts.Add("復活石：取られると、その点に石が生える");
            }

            if (rec.Dodai)
            {
                parts.Add("土台石：普通の石を重ねて置くと、上下左右の空き点すべてに石が置かれる");
            }

            if (rec.Timer != null && rec.Timer.Type == "tanemaki")
            {
                parts.Add($"種まき石：あと{Math.Max(0, rec.Timer.Placed + 2 - PTurn)}手で隣に石が生える");
            }

            if (rec.Timer != null && rec.Timer.Type == "bunretsu")
            {
                parts.Add($"分裂石：3手ごとに隣に増える（あと{3 - rec.Timer.Times}回）");
            }

            if (rec.Grow != null && rec.Grow.Left > 0)
            {
                parts.Add($"{(rec.Grow.Type == "nobi" ? "伸び石" : "蔓石")}：あと{rec.Grow.Left}手番、伸びようとする");
            }

            if (!string.IsNullOrEmpty(rec.Trap))
            {
                var d = GameData.Card(rec.Trap);
                string desc = d.Desc.StartsWith("1つ置く。") ? d.Desc.Substring("1つ置く。".Length) : d.Desc;
                parts.Add(d.Name + "：" + desc);
            }

            if (rec.Kekkai)
            {
                parts.Add("聖域石：上下左右の空き点にCPUは置けない");
            }

            if (rec.Fake)
            {
                parts.Add("偽の石：CPUの石がつながると、すぐにその連（4つ以下）があなたの色に変わる");
            }

            return string.Join("　", parts);
        }

        /// <summary>盤の点の説明（あなたの石・CPU の石・置けない点）。説明がなければ空</summary>
        public string PointDesc(int p)
        {
            int v = Board[p];
            var rec = Meta.Get(p);
            if (v == Colors.P && rec != null)
            {
                string md = MetaDesc(rec);
                if (md != "")
                {
                    return "<b>あなたの石</b>　" + md;
                }
            }

            if (v == Colors.C && rec != null)
            {
                var parts = new List<string>();
                if (rec.Fake)
                {
                    parts.Add("偽の石：CPUの石がつながると、すぐにその連（4つ以下）があなたの色に変わる");
                }

                if (rec.Perm)
                {
                    parts.Add("杭：この石は取られない");
                }

                if (rec.Bomb)
                {
                    parts.Add("爆弾石：取ると、その上下左右のあなたの石がすべて1つずつ取られる（取った石も。隣に爆弾石があれば連鎖する）");
                }

                if (rec.CGrow != null && rec.CGrow.Type == "tane")
                {
                    parts.Add($"種まき石：あと{Math.Max(0, rec.CGrow.At - CTurn)}手（CPUの手番）で隣に白い石が生える");
                }

                if (rec.CGrow != null && rec.CGrow.Type == "bun" && rec.CGrow.Left > 0)
                {
                    parts.Add($"分裂石：あと{rec.CGrow.Left}回、3手ごとに隣に白い石が増える（次はCPUの手番であと{Math.Max(0, rec.CGrow.Next - CTurn)}手）");
                }

                if (parts.Count > 0)
                {
                    return "<b>CPUの石</b>　" + string.Join("　", parts);
                }
            }

            if (v == Colors.Empty)
            {
                if (Board.Cursed != null && Board.Cursed.Contains(p))
                {
                    return "<b>呪われた点</b>　終局までCPUは置けず、あなたの地として数える";
                }

                if (NoEntry.Contains(p))
                {
                    return "<b>立入禁止の点</b>　この局の間、CPUは置けない（あなたは置ける。地としては数えない）";
                }

                if (Pending.Any(s => s.Rsv && s.P == p))
                {
                    return "<b>予約した点</b>　次の自分の手番の終わりに、空いていれば石が置かれる";
                }

                if (PBanPattern == p)
                {
                    return "<b>結界</b>　CPUの次の③まで、あなたはこの点に置けない（CPUは置ける）";
                }

                if (PBan().Contains(p))
                {
                    return "<b>置けない点</b>　CPUの待った石・通行止め石の効果で、あなたの次の1手はこの点に置けない";
                }

                if (!Over && CpuBan().Contains(p))
                {
                    return "<b>CPUが置けない点</b>　待った石・通行止め石・聖域石・立入禁止石の効果で、CPUはここに置けない";
                }
            }

            return "";
        }

        /// <summary>手札の札の説明。sel は選んでいる札か（1つだけの説明が付く）</summary>
        public string CardDesc(Card card, bool sel)
        {
            var def = card.Def;
            if (card.Plus && !(sel && Single))
            {
                return $"<b>{def.Name}＋</b>：{def.Short}。{PlusNote.Replace("＋：", "")}";
            }

            string single = sel && Single ? "（1つだけ：普通の石として打つ。予備の石を1つ使う）" : "";
            return $"<b>{def.Name}</b>：{(single != "" ? single : def.Short)}";
        }

        /// <summary>CPU の①②③を押したときの説明（石の効果と範囲）</summary>
        public string CpuSlotDesc(int i)
        {
            var s = SlotAt(i);
            string name = SlotName(s);
            string r = "";
            if (s.S == Shapes.Normal && !s.Force && i == 2 && Range3 != null)
            {
                r = $"　範囲：策士の読み（CPUが最後に打った石の近く） {Range3.H}×{Range3.W}";
            }
            else if (s.S != Shapes.Normal || s.Force)
            {
                string rd = GameData.RangeDesc.TryGetValue(s.R ?? "全", out var t) ? t : "";
                r = i == 2 && Range3 != null ? $"　範囲：{rd} {Range3.H}×{Range3.W}" : $"　範囲：{rd}（予告なし）";
            }

            string desc = s.Fx != null ? FxDesc[s.Fx] : GameData.ShapeDesc[s.S]; // 試作と同じく、形の説明の表から（2026-12-10 に表へ4つ足し、名前で代える作りはやめた）
            return $"<b>CPU{"①②③".Substring(i, 1)} {name}</b>：{desc}{r}";
        }

        /// <summary>①②③の欄の状態の文字（罠で休み・足止め・縛り・乗っ取り予約・③の残り など）。なければ空</summary>
        public string SlotNote(int i)
        {
            bool now = i == Slot;
            if (now && SkipCpu > 0)
            {
                return "罠で休み";
            }

            if (now && NerfNext)
            {
                return "足止め";
            }

            if (i != 2)
            {
                return "";
            }

            if (Sealed && Range3 == null)
            {
                return "縛り";
            }

            if (Hijack)
            {
                return "乗っ取り予約";
            }

            if (Patterns[PatIdx][2].S == "mimic" && MimicKey == null)
            {
                return "特殊石を使うと、その形を写す";
            }

            if (NoRoom3 && Range3 == null)
            {
                return "大技なし（置き場所なし）";
            }

            if (Slot3().S == Shapes.Normal && Range3 == null)
            {
                return "大技なし";
            }

            if (Over)
            {
                return "";
            }

            return Blocked3 ? "封じた！" : $"残り{Remaining3(Board)}通り";
        }

        /// <summary>メッセージ欄の上段の、ふだんの文</summary>
        /// <summary>
        /// 貯めるものの目盛り（試作の手札の上の行の .rsv）: 名前の略と、貯まった分は●、普通の石を1回打って半分貯まったら◐、空は○。
        /// 2026-12-14 に画面のコードからここへ移した（作者の判断で、試作との照合で確かめるため）。
        /// </summary>
        public string ResLine()
        {
            string name = Chara == "acro" ? "持替" : Chara == "tact" ? "策" : "予備";
            string dots = new string('●', Reserve);
            if (Reserve < ReserveMax)
            {
                dots += ReserveStepCount > 0 ? "◐" : "○";
                dots += new string('○', Math.Max(0, ReserveMax - Reserve - 1));
            }

            return name + " " + dots;
        }

        public string DescLine()
        {
            if (Sel >= 0 && Sel < Hand.Count)
            {
                return CardDesc(Hand[Sel], true);
            }

            return Over ? "終局" : "手札を選んで、盤に置く（CPUの①②③を押すと説明）";
        }

        /// <summary>手札の札の下の補足（積み石の次の形、鏡写し石の形、伸び石の向き）</summary>
        public string CardSub(Card card, bool selected)
        {
            if (card.Key == "tsumi")
            {
                return "（" + new[] { "1つ", "二子", "団子" }[Math.Min(Tsumi, 2)] + "）";
            }

            if (card.Key == "kagami")
            {
                // 試作と同じ：形の名前表の名前（普通の石は「普通」）から、最初の「石」を1つだけ消す（石垣石 → 垣石）
                string k = ShapeOfCard(card);
                string name = ShapeNames.Of(k);
                if (name == k)
                {
                    name = "普通の石"; // 名前表にない形（試作の SHAPE_NAME[k] || "普通の石"）
                }

                int at = name.IndexOf('石');
                return "（" + (at < 0 ? name : name.Remove(at, 1)) + "）";
            }

            var def = card.Def;
            if ((def.Effect == "nobi" || def.Dir) && selected && !Single)
            {
                return "↑→↓←".Substring(Oi % 4, 1);
            }

            return "";
        }

        /// <summary>置けない札の印: 「置けない」「使えない」（石工は「1つだけ可」）。置ける札は空</summary>
        public string CardBlock(Card card)
        {
            if (CanPlaceAnywhere(card))
            {
                return "";
            }

            bool dead = Chara != "mason" || Reserve <= 0 || ShapeOfCard(card) == Shapes.Normal;
            if (!dead)
            {
                return "1つだけ可";
            }

            return card.Def.Shape == Shapes.Normal ? "置けない" : "使えない";
        }

        /// <summary>置く前の予告の文（積み石・跳ね石・色が変わる石・取れる石・③の残り・散弾石・歩石）</summary>
        public string PreviewInfo(MovePreview pv)
        {
            if (pv == null)
            {
                return "";
            }

            if (pv.Res == null || pv.Bad != null)
            {
                if (pv.Sandan != null)
                {
                    return $"散弾石：この3×3の空き点（{pv.Sandan.Length}か所）からランダムに{Math.Min(3, pv.Sandan.Length)}つ置く";
                }

                if (pv.Pick >= 0)
                {
                    return "この石を動かす（押すと選ぶ）";
                }

                return pv.Bad ?? "";
            }

            var parts = new List<string>();
            var card = Sel >= 0 && Sel < Hand.Count ? Hand[Sel] : null;
            if (pv.Skip != null && pv.Skip.Length > 0)
            {
                parts.Add($"積み石：{pv.Pts.Length}つ置く（{pv.Skip.Length}か所は飛ばす）");
            }

            if (pv.Extra.Count > 0)
            {
                parts.Add("跳ねてもう1つ置く");
            }
            else if (card != null && !Single && card.Def.Effect == "hane")
            {
                parts.Add("矢印の向きに飛び越える相手の石がない（1つだけ置く）");
            }

            if (pv.Conv.Count > 0)
            {
                parts.Add(card != null && card.Def.Effect == "irekae" ? "相手の石と入れ替える" : $"自分の色に変わる石 {pv.Conv.Count}");
            }

            if (pv.Res.Captured.Count > 0)
            {
                parts.Add($"取れる石 {pv.Res.Captured.Count}");
            }

            if (pv.Res.Lost.Count > 0)
            {
                parts.Add($"取られる自分の石 {pv.Res.Lost.Count}");
            }

            if (pv.Rem != null && Range3 != null && !Blocked3)
            {
                parts.Add(pv.Rem == 0 ? "③を封じる！" : $"③の残り {Remaining3(Board)}通り → {pv.Rem}通り");
            }

            return string.Join(" ・ ", parts);
        }
    }
}
