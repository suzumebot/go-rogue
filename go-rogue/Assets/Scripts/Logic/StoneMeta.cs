using System.Collections.Generic;

namespace GoRogue.Game
{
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
        public int KonjoUntil;
        /// <summary>期限つきで取られない（盾石。期限は ShieldUntil）</summary>
        public bool Shield;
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
        /// <summary>盤上の印（1文字）。なければ空</summary>
        public string Label = "";
        /// <summary>置いた順の番号</summary>
        public int Seq;

        public StoneRec Clone() => (StoneRec)MemberwiseClone();

        /// <summary>取られない状態（杭・根性・盾）</summary>
        public bool IsGuarded => Perm || Konjo || Shield;
    }

    /// <summary>点 → 石の状態</summary>
    public sealed class StoneMeta
    {
        readonly Dictionary<int, StoneRec> recs = new Dictionary<int, StoneRec>();

        public StoneRec Get(int p) => recs.TryGetValue(p, out var r) ? r : null;

        public void Set(int p, StoneRec rec) => recs[p] = rec;

        public bool Remove(int p) => recs.Remove(p);

        public int Count => recs.Count;

        public IEnumerable<KeyValuePair<int, StoneRec>> All => recs;

        public StoneMeta Clone()
        {
            var m = new StoneMeta();
            foreach (var kv in recs)
            {
                m.recs[kv.Key] = kv.Value.Clone();
            }

            return m;
        }
    }
}
