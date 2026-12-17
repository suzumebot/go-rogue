using System;
using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>手札・山・捨て札の1枚</summary>
    public sealed class Card
    {
        public int Id;
        public string Key;
        /// <summary>鍛えた石（置くと貯めるものが1つ増える）</summary>
        public bool Plus;

        public CardDef Def => GameData.Card(Key);

        public string Label => Def.Name + (Plus ? "＋" : "");
    }

    /// <summary>生える予定の点（復活石の種・予約石）</summary>
    public sealed class PendingStone
    {
        public int P;
        /// <summary>この自分の手番の終わりに生える</summary>
        public int At;
        /// <summary>予約石</summary>
        public bool Rsv;
    }

    /// <summary>盤の演出（画面が見せる。ロジックは使わない）</summary>
    public sealed class FxEvent
    {
        /// <summary>text・ring・flip・grow・callout・reshuffle・overflow</summary>
        public string Type;
        public int P = -1;
        public int Src = -1;
        public string Text;
        public string Sub;
        /// <summary>you・cpu・sub・boom・curse など（色の種類）</summary>
        public string Kind;
        public int Color;
        public int[] Pts;
        public Card Card;
    }

    /// <summary>プレイヤーの手のあと、次に何をするか</summary>
    public enum NextStep
    {
        /// <summary>まだプレイヤーの番（手札を選んで打つ）</summary>
        Player,
        /// <summary>CPU の番</summary>
        Cpu,
        /// <summary>先送り石：次の手札に持ち越す石を選ぶ（ChooseKeep）</summary>
        ChooseKeep,
        /// <summary>終局</summary>
        Over,
    }

    public sealed class BattleResult
    {
        public bool Win;
        public double Margin;
        public int ScoreP;
        public int ScoreC;
        public bool Resigned;
        public bool CpuResigned;
        public bool ForceWin;
    }

    /// <summary>
    /// 1局の状態とルール（試作 ui.js の game と、その中のルールの関数）。画面はこの状態を見て描く。
    /// 文の言い回し（Msg）も試作と同じにしてある（試作と照合するため）
    /// </summary>
    public sealed partial class Match
    {
        public const int ReserveMax = 3;
        public const int ReserveStep = 2;
        public const int HandMax = 7;

        static readonly CpuSlot NormalSlot = new CpuSlot { S = Shapes.Normal, R = "全" };

        // ---- 対局の設定
        public string CpuKey;
        public CpuDef Cpu;
        /// <summary>キャラ（mason・acro・tact）</summary>
        public string Chara = "mason";
        public string NodeType = "battle";
        public double Komi;
        public Rng Rng;

        // ---- 盤
        public int N;
        public RogueBoard Board;
        public StoneMeta Meta = new StoneMeta();
        public HashSet<string> History = new HashSet<string>();
        /// <summary>色ごとの最後に置いた点</summary>
        public int[][] LastPts = { Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>() };

        // ---- 手札
        public List<Card> Draw = new List<Card>();
        public List<Card> Discard = new List<Card>();
        public List<Card> Exile = new List<Card>();
        public List<Card> Hand = new List<Card>();
        public int ActionsLeft = 3;
        public int Reserve = 1;
        public int ReserveStepCount;
        public int Tsumi;
        /// <summary>成長石を使った回数（札の Id → 回数）</summary>
        public Dictionary<int, int> Uses = new Dictionary<int, int>();

        // ---- 手番と進み
        public int PTurn;
        public int CTurn;
        public int SeqN;
        public int Moves;
        public int PassCount;
        public bool PlayerPassedCounted;
        public int Idle;
        public bool Over;
        public bool Busy;
        public BattleResult Result;

        // ---- 選んでいる手
        public int Sel = -1;
        public int Oi;
        /// <summary>石工の重ね置き（自分の石と重なる点を飛ばして置く。気合を1つ使う。2026-12-17 から。前は「1つだけ」）</summary>
        public bool Kasane;
        public int Cursor = -1;
        public int MoveFrom = -1;
        /// <summary>続けてもう1か所に置く途中（rendan・fuji・yoyaku）。なければ null</summary>
        public string Rendan;

        // ---- 効果の状態
        public List<PendingStone> Pending = new List<PendingStone>();
        /// <summary>立入禁止石の点（この局の間 CPU が置けない）</summary>
        public HashSet<int> NoEntry = new HashSet<int>();
        /// <summary>CPU の次の手で置けない点（待った石・通行止め石）</summary>
        public HashSet<int> BanNext = new HashSet<int>();
        /// <summary>CPU がこの手番で置けなかった点（CPU の手番の終わりの増える石に使う）</summary>
        public HashSet<int> CpuTurnBan;
        /// <summary>あなたの次の手で置けない点（CPU の待った石・通行止め石）。なければ null</summary>
        public HashSet<int> PBanNext;
        /// <summary>結界師の結界の点（-1: なし）</summary>
        public int PBanPattern = -1;
        public int SkipCpu;
        public bool NerfNext;
        public bool Sealed;
        public bool Hijack;
        public bool FujiExtra;
        /// <summary>先送り石：この手札の終わりに持ち越せる枚数（使った先送り石の数。2026-12-15 から）</summary>
        public int KeepN;
        /// <summary>先送り石：持ち越すと選んだ石（選んでいる途中）</summary>
        public List<Card> Kept = new List<Card>();
        public bool HayauchiCont;
        public bool ExtraTurn;
        public bool HandPending;
        public string CpuLastKey;

        // ---- CPU の模様と③
        public bool Phase2;
        public int PatIdx;
        public int OrderPos;
        public int PatCount;
        public int Slot;
        public BoardRange Range3;
        /// <summary>③の範囲の本当の位置（盤からはみ出してよい）</summary>
        public BoardRange Range3V;
        public bool Blocked3;
        public bool NoRoom3;
        public string MimicKey;

        // ---- 文と演出
        public string Msg = "";
        public string InkyoNote = "";
        public string FullNote = "";
        public string AutoNote = "";
        public List<int> AutoPts = new List<int>();
        public readonly List<FxEvent> Fx = new List<FxEvent>();

        /// <summary>プレイ記録（β版）の数（試作の game.log）：③を封じた回数・パスの回数・貯めるものを使った回数・使った石。ゲームの進み方には使わない</summary>
        public int LogSealed, LogPasses, LogResUsed;
        public readonly Dictionary<string, int> LogUsed = new Dictionary<string, int>();

        /// <summary>
        /// 最後に手札から使った札と、置いた点（試作の animUse）。画面が「手札から盤へ札が飛ぶ」演出に使い、見せたら画面が消す。
        /// 見た目のためだけの値で、ゲームの進み方には使わない。
        /// </summary>
        public int AnimUseId = -1;
        public int[] AnimUsePts;
        public NextStep Next = NextStep.Player;

        /// <summary>空の盤の対局を作る（山は deck を並べ替えたもの。手札はまだ引かない）</summary>
        public static Match Create(string cpuKey, string chara, int n, IEnumerable<Card> deck, Rng rng)
        {
            var m = new Match
            {
                CpuKey = cpuKey,
                Cpu = GameData.Cpu(cpuKey),
                Chara = chara,
                N = n,
                Board = new RogueBoard(n),
                Rng = rng,
            };
            m.Komi = m.Cpu.Komi;
            m.History.Add(m.Board.Key());
            foreach (var c in deck)
            {
                m.Draw.Add(new Card { Id = c.Id, Key = c.Key, Plus = c.Plus });
            }

            rng.Shuffle(m.Draw);
            return m;
        }

        // ---- 小さな道具

        public int[] Neighbors(int p) => Board.Neighbors(p);

        /// <summary>貯めるものの名前（キャラごと）</summary>
        public string ResName => Chara == "acro" ? "持ち替え" : Chara == "tact" ? "策" : "気合";

        static readonly int[][] Dirs = { new[] { -1, 0 }, new[] { 0, 1 }, new[] { 1, 0 }, new[] { 0, -1 } };

        /// <summary>p から向き d（0 上・1 右・2 下・3 左）に1つ進んだ点。盤の外なら -1</summary>
        public int Step(int p, int d)
        {
            int r = p / N + Dirs[d][0], c = p % N + Dirs[d][1];
            return r >= 0 && r < N && c >= 0 && c < N ? r * N + c : -1;
        }

        bool SameLine(int a, int p) => a != p && (a / N == p / N || a % N == p % N);

        public static string CardName(string key) => GameData.Card(key).Name;

        void FxText(int p, string text, string kind) => Fx.Add(new FxEvent { Type = "text", P = p, Text = text, Kind = kind });

        void FxRing(int p, string kind) => Fx.Add(new FxEvent { Type = "ring", P = p, Kind = kind });

        void FxFlip(IEnumerable<int> pts) => Fx.Add(new FxEvent { Type = "flip", Pts = new List<int>(pts).ToArray() });

        void FxGrow(int p, int src, string label, int color) => Fx.Add(new FxEvent { Type = "grow", P = p, Src = src, Text = label, Color = color });

        void Callout(string text, string sub, string kind) => Fx.Add(new FxEvent { Type = "callout", Text = text, Sub = sub, Kind = kind });

        // ---- 手札と山

        /// <summary>山から1枚引く。山がなければ捨て札を混ぜて山にする。隠居石は除外して引き直す</summary>
        public Card DrawOne()
        {
            for (int guard = 0; guard < 200; guard++)
            {
                if (Draw.Count == 0)
                {
                    if (Discard.Count == 0)
                    {
                        return null;
                    }

                    Rng.Shuffle(Discard);
                    Draw = Discard;
                    Discard = new List<Card>();
                    Fx.Add(new FxEvent { Type = "reshuffle" });
                }

                var c = Draw[Draw.Count - 1];
                Draw.RemoveAt(Draw.Count - 1);
                if (c.Key == "inkyo")
                {
                    Exile.Add(c);
                    InkyoNote = "隠居石が除外されて、代わりに引いた。";
                    continue;
                }

                return c;
            }

            return null;
        }

        /// <summary>手札に1枚加える。上限を超える分は捨て札へ（加えられたら true）</summary>
        public bool AddToHand(Card c)
        {
            if (Hand.Count >= HandMax)
            {
                Discard.Add(c);
                Fx.Add(new FxEvent { Type = "overflow", Card = c });
                FullNote = $"手札が上限（{HandMax}枚）なので、{CardName(c.Key)}は捨て札へ。";
                return false;
            }

            Hand.Add(c);
            return true;
        }

        /// <summary>手札を n 枚まで引く（手数は変えない）</summary>
        public void RefillTo(int n)
        {
            while (Hand.Count < n)
            {
                var c = DrawOne();
                if (c == null)
                {
                    break;
                }

                Hand.Add(c);
            }
        }

        public void DrawHand(List<Card> kept)
        {
            RefillTo(5);
            if (kept != null)
            {
                foreach (var c in kept)
                {
                    AddToHand(c); // 先送り石で持ち越した石（7枚を超える分は捨て札へ）
                }
            }

            ActionsLeft = 3;
            Sel = -1;
            Kasane = false;
        }

        void RefreshHand(List<Card> kept)
        {
            var keep = kept != null ? new List<Card>(kept) : new List<Card>();
            KeepN = 0;
            Kept = new List<Card>();
            foreach (var h in Hand)
            {
                if (!keep.Contains(h))
                {
                    Discard.Add(h);
                }
            }

            Hand = new List<Card>();
            DrawHand(keep);
            if (InkyoNote != "")
            {
                Msg += " " + InkyoNote;
                InkyoNote = "";
            }
        }

        /// <summary>引いた1枚の文（引けたら「…：○○を1枚引いた。」、上限なら上限の文）</summary>
        string DrawNote(string who)
        {
            var c = DrawOne();
            if (c == null)
            {
                return "";
            }

            if (AddToHand(c))
            {
                return $"{who}：{CardName(c.Key)}を1枚引いた。";
            }

            string s = FullNote;
            FullNote = "";
            return s;
        }

        // ---- CPU の模様と③

        public IReadOnlyList<IReadOnlyList<CpuSlot>> Patterns => Phase2 ? Cpu.Phase2.Patterns : Cpu.Patterns;

        /// <summary>③の手（封じられた・置き場所がない・縛り石のあとは普通の石）</summary>
        public CpuSlot Slot3()
        {
            if (NoRoom3 || Sealed)
            {
                return NormalSlot;
            }

            var s = Patterns[PatIdx][2];
            if (s.S == "mimic")
            {
                return MimicKey != null ? new CpuSlot { S = MimicKey, R = "自" } : NormalSlot;
            }

            return s;
        }

        public CpuSlot SlotAt(int i) => i == 2 ? Slot3() : Patterns[PatIdx][i];

        public BoardRange ClipRange(BoardRange v)
        {
            if (v == null)
            {
                return null;
            }

            int r0 = Math.Max(0, v.R0), c0 = Math.Max(0, v.C0), r1 = Math.Min(N, v.R0 + v.H), c1 = Math.Min(N, v.C0 + v.W);
            return r1 > r0 && c1 > c0 ? new BoardRange(r0, c0, r1 - r0, c1 - c0) : null;
        }

        public void SetRange3(BoardRange v)
        {
            Range3V = v == null ? null : new BoardRange(v.R0, v.C0, v.H, v.W);
            Range3 = ClipRange(Range3V);
        }

        /// <summary>③の範囲にあと何通り置けるか。範囲がなければ null</summary>
        public int? Remaining3(RogueBoard board)
        {
            var s = Slot3();
            if (Range3 == null)
            {
                return null;
            }

            var ban = CpuBan();
            int k = 0;
            foreach (var m in CpuCore.PlacementsIn(board, s.S, Range3))
            {
                bool hit = false;
                foreach (int q in m.Pts)
                {
                    if (ban.Contains(q))
                    {
                        hit = true;
                        break;
                    }
                }

                if (!hit)
                {
                    k++;
                }
            }

            return k;
        }

        void UpdateBlocked3() => Blocked3 = Range3 != null && Remaining3(Board) == 0;

        /// <summary>策士の読み：普通の石の③に k×k の範囲を付ける（CPU が最後に打った石の近く。なければ中央に近い置ける場所）</summary>
        public BoardRange ReadRange(int k)
        {
            return CpuCore.ComputeRange(Board, new CpuSlot { S = Shapes.Normal, R = "自", H = k, W = k, Force = true }, LastPts, Rng)
                ?? CpuCore.ComputeRange(Board, new CpuSlot { S = Shapes.Normal, R = "中", H = k, W = k, Force = true }, LastPts, Rng);
        }

        // ---- 置けない点

        /// <summary>CPU が今置けない点（待った石・通行止め石、聖域石の隣、呪われた点、立入禁止の点）</summary>
        public HashSet<int> CpuBan()
        {
            var ban = new HashSet<int>(BanNext);
            foreach (var kv in Meta.All)
            {
                if (kv.Value.Kekkai && Board[kv.Key] == Colors.P)
                {
                    foreach (int q in Neighbors(kv.Key))
                    {
                        ban.Add(q);
                    }
                }
            }

            if (Board.Cursed != null)
            {
                ban.UnionWith(Board.Cursed);
            }

            ban.UnionWith(NoEntry);
            return ban;
        }

        /// <summary>あなたが今置けない点（CPU の待った石・通行止め石、結界）</summary>
        public HashSet<int> PBan()
        {
            var s = PBanNext != null ? new HashSet<int>(PBanNext) : new HashSet<int>();
            if (PBanPattern >= 0)
            {
                s.Add(PBanPattern);
            }

            return s;
        }

        public string PBanWhy(int p) => PBanPattern == p ? "結界で、CPUの次の③まで、この点には置けない" : "CPUの待った石・通行止め石で、次の1手はこの点に置けない";

        /// <summary>盤の印の文字（数字は残りの手番）</summary>
        public string MetaLabel(StoneRec rec)
        {
            int t = PTurn;
            if (rec.Perm)
            {
                return string.IsNullOrEmpty(rec.Label) ? "杭" : rec.Label;
            }

            if (rec.Konjo)
            {
                return "根" + Math.Max(0, rec.KonjoUntil - t + 1);
            }

            if (rec.Armor)
            {
                return "鎧";
            }

            if (rec.Doll)
            {
                return "身";
            }

            if (rec.Seed)
            {
                return "復";
            }

            if (rec.Dodai)
            {
                return "土";
            }

            if (rec.Timer != null && rec.Timer.Type == "tanemaki")
            {
                return "種" + Math.Max(0, rec.Timer.Placed + 2 - t);
            }

            if (rec.Timer != null && rec.Timer.Type == "bunretsu" && rec.Timer.Times < 3)
            {
                int m = (t - rec.Timer.Placed) % 3;
                return "分" + (3 - m);
            }

            if (rec.Grow != null && rec.Grow.Left > 0)
            {
                return rec.Grow.Type == "nobi" ? "↑→↓←".Substring(rec.Grow.Dir, 1) : "蔓";
            }

            if (rec.Shield)
            {
                return "盾" + Math.Max(0, rec.ShieldUntil - t + 1);
            }

            return rec.Label ?? "";
        }

        /// <summary>盤上で印のついている石（特殊石）か。色を変える・入れ替える効果の対象にならない</summary>
        public bool MarkedAt(int q)
        {
            var rec = Meta.Get(q);
            if (rec == null)
            {
                return false;
            }

            if (Board[q] == Colors.C)
            {
                return rec.Fake || !string.IsNullOrEmpty(rec.Label) || rec.Bomb || rec.Perm || rec.CGrow != null;
            }

            return MetaLabel(rec) != "" || rec.Shield || rec.Armor || rec.Perm;
        }

        public AreaResult ScoreNow() => Capture.AreaScore(Board);
    }
}
