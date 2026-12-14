using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>時間で効く石の記録（種まき石・分裂石）</summary>
    public sealed class TimerRec
    {
        /// <summary>tanemaki・bunretsu</summary>
        public string Type;
        /// <summary>置いた自分の手番</summary>
        public int Placed;
        /// <summary>増えた回数（分裂石）</summary>
        public int Times;

        public TimerRec Clone() => (TimerRec)MemberwiseClone();
    }

    /// <summary>伸びる石の記録（伸び石・蔓石）</summary>
    public sealed class GrowRec
    {
        /// <summary>nobi・tsuru</summary>
        public string Type;
        /// <summary>伸びる向き（0 上・1 右・2 下・3 左。伸び石）</summary>
        public int Dir;
        /// <summary>一番先の石の点</summary>
        public int Tip;
        /// <summary>残りの回数</summary>
        public int Left;

        public GrowRec Clone() => (GrowRec)MemberwiseClone();
    }

    /// <summary>CPU の時間で効く石の記録（種まき・分裂）</summary>
    public sealed class CGrowRec
    {
        /// <summary>tane・bun</summary>
        public string Type;
        /// <summary>生える CPU の手番（種まき）</summary>
        public int At;
        /// <summary>次に増える CPU の手番（分裂）</summary>
        public int Next;
        /// <summary>残りの回数（分裂）</summary>
        public int Left;

        public CGrowRec Clone() => (CGrowRec)MemberwiseClone();
    }

    /// <summary>
    /// 盤上の1つの石の状態（試作の meta の記録）。
    /// 書き換えるときは、盤ごとに複製した StoneMeta の中の記録だけを書き換える（StoneMeta.Clone は記録も複製する）
    /// </summary>
    public sealed class StoneRec
    {
        /// <summary>取られない（杭石・楔石・大黒柱）</summary>
        public bool Perm;
        /// <summary>終局時に消える（楔石）</summary>
        public bool Kusabi;
        /// <summary>1回だけ取られずに残る（鎧石）</summary>
        public bool Armor;
        /// <summary>期限つきで取られない（根性石。期限は KonjoUntil）</summary>
        public bool Konjo;
        /// <summary>根性の期限の自分の手番（0: なし）</summary>
        public int KonjoUntil;
        /// <summary>期限つきで取られない（盾石。期限は ShieldUntil）</summary>
        public bool Shield;
        /// <summary>盾の期限の自分の手番（0: なし）</summary>
        public int ShieldUntil;
        /// <summary>身代わり人形</summary>
        public bool Doll;
        /// <summary>復活石</summary>
        public bool Seed;
        /// <summary>取られたときに発動する罠の種類（wana・jirai・noroi・hofuku）。なければ null</summary>
        public string Trap;
        /// <summary>爆弾（取られると上下左右を消す）</summary>
        public bool Bomb;
        /// <summary>聖域石</summary>
        public bool Kekkai;
        /// <summary>土台石</summary>
        public bool Dodai;
        /// <summary>偽の石（逆オレオ。CPU の色だが、CPU の石がつながるとその連があなたの色に変わる）</summary>
        public bool Fake;
        /// <summary>鎧が外れた（次の自分の手番の終わりに呼吸点がなければ取られる。2026-12-14 から）</summary>
        public bool ArmorBroken;
        public TimerRec Timer;
        public GrowRec Grow;
        public CGrowRec CGrow;
        /// <summary>盤上の印（1文字）。なければ空</summary>
        public string Label = "";
        /// <summary>置いた順の番号</summary>
        public int Seq;

        public StoneRec Clone()
        {
            var r = (StoneRec)MemberwiseClone();
            r.Timer = Timer?.Clone();
            r.Grow = Grow?.Clone();
            r.CGrow = CGrow?.Clone();
            return r;
        }

        /// <summary>取られない状態（杭・根性・盾）</summary>
        public bool IsGuarded => Perm || Konjo || Shield;
    }

    /// <summary>点 → 石の状態。並びは試作の Map と同じ（足した順。書き換えても順は変わらず、消すと抜ける）</summary>
    public sealed class StoneMeta
    {
        readonly Dictionary<int, StoneRec> recs = new Dictionary<int, StoneRec>();
        readonly List<int> order = new List<int>();

        public StoneRec Get(int p) => recs.TryGetValue(p, out var r) ? r : null;

        public void Set(int p, StoneRec rec)
        {
            if (!recs.ContainsKey(p))
            {
                order.Add(p);
            }

            recs[p] = rec;
        }

        public bool Remove(int p)
        {
            if (!recs.Remove(p))
            {
                return false;
            }

            order.Remove(p);
            return true;
        }

        public int Count => recs.Count;

        public IEnumerable<KeyValuePair<int, StoneRec>> All
        {
            get
            {
                foreach (int p in order)
                {
                    yield return new KeyValuePair<int, StoneRec>(p, recs[p]);
                }
            }
        }

        /// <summary>点の一覧（足した順。今の時点の写しなので、回しながら書き換えてよい）</summary>
        public List<int> Points() => new List<int>(order);

        public bool Has(int p) => recs.ContainsKey(p);

        public StoneMeta Clone()
        {
            var m = new StoneMeta();
            foreach (int p in order)
            {
                m.recs[p] = recs[p].Clone();
                m.order.Add(p);
            }

            return m;
        }
    }
}
