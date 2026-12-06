using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>乱数（試作 core.js の makeRng と同じ xorshift。同じ種なら同じ並びになる）</summary>
    public sealed class Rng
    {
        uint s;

        public Rng(long seed)
        {
            s = (uint)seed;
            if (s == 0)
            {
                s = 1;
            }
        }

        /// <summary>0 以上 1 未満</summary>
        public double Next()
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s / 4294967296.0;
        }

        /// <summary>0 以上 n 未満の整数</summary>
        public int Int(int n) => (int)(Next() * n);

        public T Pick<T>(IReadOnlyList<T> a) => a[Int(a.Count)];

        /// <summary>その場で並べ替える（試作の shuffle と同じ手順）</summary>
        public void Shuffle<T>(IList<T> a)
        {
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = (int)(Next() * (i + 1));
                (a[i], a[j]) = (a[j], a[i]);
            }
        }
    }
}
