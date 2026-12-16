using System;
using System.Collections.Generic;
using System.Linq;

namespace GoRogue.Game
{
    /// <summary>石を手に入れたときに、画面がすること</summary>
    public enum AddCardResult
    {
        /// <summary>そのまま加えた</summary>
        Added,
        /// <summary>合体した（普通の石2枚 → 二子石）</summary>
        Gattai,
        /// <summary>三位一体（普通の石3枚 → 三連石）</summary>
        Sanmi,
        /// <summary>隠居石（普通の石を1枚削除）</summary>
        Inkyo,
        /// <summary>錬成石：二子石2枚を団子石か十字石に変える（ChooseRensei で選ぶ）</summary>
        ChooseRensei,
        /// <summary>捨て石：削除する石を1つ選ぶ（RemoveCard、または選ばない）</summary>
        ChooseDelete,
    }

    /// <summary>対局のあとに進む先</summary>
    public enum AfterBattleStep
    {
        Map,
        /// <summary>報酬を選ぶ（RewardType の種類）</summary>
        Reward,
        /// <summary>ボスに負けたので、もう一度ボスと対局する</summary>
        RetryBoss,
        /// <summary>ボスの報酬を選んだあと、次の章へ（AdvanceChapter）</summary>
        BossReward,
        GameOver,
        Clear,
    }

    /// <summary>対局の結果を挑戦に反映したもの</summary>
    public sealed class BattleSummary
    {
        public bool Win;
        public bool IsBoss;
        public int HpBefore;
        public int HpAfter;
        public bool Grown;
        public string Line;
    }

    /// <summary>
    /// 1回の挑戦（試作 ui.js の run と、マップ・報酬・修行場・HP の関数）。
    /// 章ごとに階を下から1つずつ選んで進み、最後にボス。勝つと報酬の石、負けると HP が減る。HP が 0 でゲームオーバー、最終章のボスに勝てば踏破。
    /// </summary>
    public sealed class Run
    {
        public const int StartMaxHp = 10;

        public CharacterDef Chara;
        public int Diff;
        public int Hp = StartMaxHp;
        public int MaxHp = StartMaxHp;
        /// <summary>今の章（0 から）</summary>
        public int Ch;
        /// <summary>今の階（0 から。階の数と同じならボス）</summary>
        public int Floor;
        public List<Card> Deck = new List<Card>();
        public int NextId = 1;
        public HashSet<string> Seen = new HashSet<string>();
        /// <summary>階ごとに選んだマス</summary>
        public Dictionary<int, string> NodeDone = new Dictionary<int, string>();
        /// <summary>章ごとのボス（最初にその章のマップを見たときに決まる）</summary>
        public Dictionary<int, string> Bosses = new Dictionary<int, string>();
        public Rng Rng;
        /// <summary>プレイ記録（β版）のための数（試作の run.log）。送らないときも作る。ゲームの進み方には使わない</summary>
        public RunLog Log;

        /// <summary>今の対局と、そのマスの種類（battle・elite・boss）</summary>
        public Match Match;
        public string NodeType;
        /// <summary>報酬の種類（battle・elite・boss）</summary>
        public string RewardType;

        public ChapterDef Chapter => GameData.Chapters[Ch];

        public bool AtBoss => Floor >= Chapter.Floors.Count;

        public bool Over => Hp <= 0;

        /// <summary>挑戦を始める（普通の石8枚と、キャラの固定の石）。最初の専用石は Starters から選んで AddCard する</summary>
        public static Run Start(CharacterDef chara, int diff, int ch, Rng rng)
        {
            var run = new Run { Chara = chara, Diff = diff, Ch = ch, Rng = rng };
            for (int i = 0; i < 8; i++)
            {
                run.Deck.Add(new Card { Id = run.NextId++, Key = "normal" });
            }

            run.Deck.Add(new Card { Id = run.NextId++, Key = chara.FixedCard });
            return run;
        }

        /// <summary>最初の専用石の3択（そのキャラの「普通」の石で、第1章から出るもの）</summary>
        public List<string> Starters()
        {
            var keys = GameData.CardList.Where(c => c.Owner == Chara.Key && c.Rar == 1 && c.Ch == 0).Select(c => c.Key).ToList();
            Rng.Shuffle(keys);
            return keys.Take(3).ToList();
        }

        int Count(string key) => Deck.Count(c => c.Key == key);

        void RemoveFirst(string key, int n)
        {
            for (int k = 0; k < n; k++)
            {
                int i = Deck.FindIndex(d => d.Key == key);
                if (i >= 0)
                {
                    Deck.RemoveAt(i);
                }
            }
        }

        /// <summary>石を1枚手に入れる（手に入れたときの効果も）</summary>
        public AddCardResult AddCard(string key)
        {
            var c = new Card { Id = NextId++, Key = key };
            var def = GameData.Card(key);
            switch (def.Acquire)
            {
                case "gattai":
                    RemoveFirst("normal", 2);
                    c.Key = "niko";
                    Deck.Add(c);
                    return AddCardResult.Gattai;
                case "inkyo":
                    RemoveFirst("normal", 1);
                    Deck.Add(c);
                    return AddCardResult.Inkyo;
                case "sanmi":
                    RemoveFirst("normal", 3);
                    c.Key = "sanren";
                    Deck.Add(c);
                    return AddCardResult.Sanmi;
                case "rensei":
                    RemoveFirst("niko", 2);
                    _renseiCard = c;
                    return AddCardResult.ChooseRensei;
                case "migawari":
                    Deck.Add(c);
                    _migawariId = c.Id;
                    return AddCardResult.ChooseDelete;
            }

            Deck.Add(c);
            return AddCardResult.Added;
        }

        Card _renseiCard;
        int _migawariId;

        /// <summary>錬成石：dango か juji を選ぶ</summary>
        public void ChooseRensei(string key)
        {
            if (_renseiCard == null)
            {
                return;
            }

            _renseiCard.Key = key;
            Deck.Add(_renseiCard);
            _renseiCard = null;
        }

        /// <summary>捨て石で削除できる石（捨て石そのもの以外）</summary>
        public List<Card> DeleteCandidates() => Deck.Where(d => d.Id != _migawariId).ToList();

        public void RemoveCard(int id) => Deck.RemoveAll(d => d.Id == id);

        // ---- マップ

        public string CurBoss()
        {
            if (!Bosses.TryGetValue(Ch, out var key))
            {
                key = Rng.Pick(Chapter.Bosses);
                Bosses[Ch] = key;
            }

            return key;
        }

        /// <summary>マスに入る。対局のマスなら対局を作って返す（修行場なら null）</summary>
        public Match EnterNode(string t)
        {
            if (t == "rest")
            {
                return null;
            }

            string key;
            if (t == "boss")
            {
                key = CurBoss();
            }
            else
            {
                var all = t == "elite" ? Chapter.Elites : Chapter.Normals;
                var pool = all.Where(k => !Seen.Contains(k)).ToList();
                key = pool.Count > 0 ? Rng.Pick(pool) : Rng.Pick(all);
                Seen.Add(key);
            }

            return StartBattle(key, t);
        }

        public Match StartBattle(string cpuKey, string nodeType)
        {
            NodeType = nodeType;
            Match = Match.Create(cpuKey, Chara.Key, Chapter.Size, Deck, Rng);
            Match.NodeType = nodeType;
            Match.Diff = Diff;
            Match.Start();
            return Match;
        }

        /// <summary>修行場を出て次の階へ</summary>
        public void LeaveRest()
        {
            NodeDone[Floor] = "rest";
            Floor++;
        }

        // ---- 対局のあと

        /// <summary>終局した対局の結果を挑戦に反映する（HP、成長石）</summary>
        public BattleSummary ApplyResult()
        {
            var m = Match;
            var r = m.Result;
            int n2 = m.N * m.N;
            var sum = new BattleSummary { Win = r.Win, IsBoss = NodeType == "boss", HpBefore = Hp };
            if (r.Win)
            {
                if (r.Margin >= n2 * 0.25)
                {
                    Hp = Math.Min(MaxHp, Hp + 1);
                }
            }
            else
            {
                double diff = r.Resigned ? double.PositiveInfinity : -r.Margin;
                int dmg = diff < n2 * 0.1 ? 1 : diff < n2 * 0.25 ? 2 : 3;
                Hp -= dmg;
            }

            foreach (var d in Deck)
            {
                if (d.Key == "seicho" && m.Uses.TryGetValue(d.Id, out var u) && u >= 3)
                {
                    d.Key = "niko";
                    sum.Grown = true;
                }
            }

            sum.HpAfter = Hp;
            string margin = Math.Abs(r.Margin).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            sum.Line = (r.Resigned ? "あきらめた。" : r.ForceWin && r.Margin <= 0 ? "テスト用に勝ちにした。" : r.CpuResigned ? $"CPUが投了した。{margin}目差で勝ち！" : r.Win ? $"{margin}目差で勝ち！" : $"{margin}目差で負け…")
                + $" HP {sum.HpBefore} → {Hp}" + (sum.Grown ? "\n成長石が二子石に成長した！" : "");
            return sum;
        }

        /// <summary>対局のあとに進む先を決める（マップの階も進める）</summary>
        public AfterBattleStep AfterBattle(bool win, bool isBoss)
        {
            if (Hp <= 0)
            {
                return AfterBattleStep.GameOver;
            }

            if (!win)
            {
                if (isBoss)
                {
                    return AfterBattleStep.RetryBoss;
                }

                NodeDone[Floor] = NodeType;
                Floor++;
                return AfterBattleStep.Map;
            }

            if (isBoss)
            {
                if (Ch + 1 >= GameData.Chapters.Count)
                {
                    return AfterBattleStep.Clear;
                }

                RewardType = "boss";
                return AfterBattleStep.BossReward;
            }

            NodeDone[Floor] = NodeType;
            Floor++;
            RewardType = NodeType;
            return AfterBattleStep.Reward;
        }

        /// <summary>ボスの報酬のあと、次の章へ（HP は全回復）</summary>
        public void AdvanceChapter()
        {
            Ch++;
            Floor = 0;
            NodeDone.Clear();
            Hp = MaxHp;
        }

        // ---- 報酬

        bool RewardOk(string k)
        {
            var d = GameData.Card(k);
            if (d.Fixed || d.Rar == 0 || d.Ch > Ch)
            {
                return false;
            }

            switch (d.Acquire)
            {
                case "gattai":
                    return Count("normal") >= 2;
                case "sanmi":
                    return Count("normal") >= 3;
                case "rensei":
                    return Count("niko") >= 2;
                case "inkyo":
                    return Count("normal") >= 1;
            }

            return true;
        }

        List<string> DrawFrom(List<string> pool, int n, List<string> outList)
        {
            var w = GameData.RarWeights[Math.Min(Ch, GameData.RarWeights.Count - 1)];
            var res = new List<string>();
            for (int guard = 0; res.Count < n && guard < 200; guard++)
            {
                var cand = pool.Where(k => !outList.Contains(k) && !res.Contains(k)).ToList();
                int tot = cand.Sum(k => w[GameData.Card(k).Rar]);
                if (tot <= 0)
                {
                    break;
                }

                double x = Rng.Next() * tot;
                foreach (var k in cand)
                {
                    x -= w[GameData.Card(k).Rar];
                    if (x <= 0)
                    {
                        res.Add(k);
                        break;
                    }
                }
            }

            return res;
        }

        /// <summary>報酬の3択：キャラの専用石2つ＋共有の石1つ（ボスの報酬が決まっていれば、共有の枠はそれ）</summary>
        public List<string> RewardCands(string type)
        {
            string br = type == "boss" ? Chapter.BossReward : null;
            // ボスの報酬の石（石垣石は石工の石）が専用の枠と重ならないようにする
            var own = GameData.CardList.Where(c => c.Owner == Chara.Key && RewardOk(c.Key) && c.Key != br).Select(c => c.Key).ToList();
            var shared = GameData.CardList.Where(c => c.Owner == "shared" && RewardOk(c.Key)).Select(c => c.Key).ToList();
            var outList = new List<string>();
            outList.AddRange(DrawFrom(own, 2, outList));
            if (br != null)
            {
                outList.Add(br);
            }
            else
            {
                outList.AddRange(DrawFrom(shared, 1, outList));
            }

            // 強敵は「上等」以上、ボスは「逸品」以上を1つ必ず含める（専用の枠を入れ替える）
            int need = type == "elite" ? 2 : type == "boss" ? 3 : 0;
            if (need > 0 && outList.Count > 0 && !outList.Any(k => GameData.Card(k).Rar >= need))
            {
                var rare = own.Where(k => GameData.Card(k).Rar >= need && !outList.Contains(k)).ToList();
                if (rare.Count > 0)
                {
                    outList[0] = Rng.Pick(rare);
                }
            }

            return outList;
        }

        // ---- 修行場

        public bool CanForge => Deck.Any(c => c.Key != "normal" && !c.Plus);

        public bool CanCombine => Deck.Count(c => !c.Def.Fixed) >= 2;

        public List<Card> ForgeCandidates() => Deck.Where(c => c.Key != "normal" && !c.Plus).ToList();

        public void Forge(int id)
        {
            var c = Deck.FirstOrDefault(d => d.Id == id);
            if (c != null)
            {
                c.Plus = true;
            }
        }

        public List<Card> CombineCandidates() => Deck.Where(c => !c.Def.Fixed).ToList();

        /// <summary>組む：差し出す2枚のレア度の合計で、候補のレア度が決まる（普通の石は0）</summary>
        public static int CombineTier(int sum) => sum >= 6 ? 4 : sum >= 3 ? 3 : sum >= 1 ? 2 : 1;

        /// <summary>組む：2枚を差し出して、新しい石の3択（専用2・共有1）を返す。選んだ石は AddCard する</summary>
        public List<string> CombineOffer(IList<int> ids)
        {
            int sum = ids.Sum(id => Deck.First(d => d.Id == id).Def.Rar);
            int tier = CombineTier(sum);
            Deck.RemoveAll(d => ids.Contains(d.Id));
            bool OkFor(CardDef d) => !d.Fixed && d.Acquire == null && d.Rar > 0 && d.Ch <= Ch;
            var outList = new List<string>();

            void PickFrom(string owner, int n)
            {
                // そのレア度が足りなければ、近いレア度から補う
                foreach (int r in new[] { tier, tier - 1, tier + 1, tier - 2, tier - 3 })
                {
                    var pool = GameData.CardList.Where(c => c.Owner == owner && OkFor(c) && c.Rar == r && !outList.Contains(c.Key)).Select(c => c.Key).ToList();
                    Rng.Shuffle(pool);
                    while (pool.Count > 0 && outList.Count(k => GameData.Card(k).Owner == owner) < n)
                    {
                        outList.Add(pool[pool.Count - 1]);
                        pool.RemoveAt(pool.Count - 1);
                    }
                }
            }

            PickFrom(Chara.Key, 2);
            PickFrom("shared", 1);
            return outList;
        }
    }
}
