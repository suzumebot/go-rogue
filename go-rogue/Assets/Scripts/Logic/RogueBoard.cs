using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>石の色（試作と同じ値）。P: プレイヤー（黒・先手）、C: CPU（白）</summary>
    public static class Colors
    {
        public const int Empty = 0;
        public const int P = 1;
        public const int C = 2;

        public static int Opp(int color) => 3 - color;
    }

    /// <summary>n 路の盤（点の番号は 行 * n + 列）。試作 core.js の newBoard・group など</summary>
    public sealed class RogueBoard
    {
        public readonly int N;
        public readonly sbyte[] Cells;
        /// <summary>呪われた点（終局まで CPU は置けず、プレイヤーの地として数える）。なければ null</summary>
        public HashSet<int> Cursed;

        static readonly Dictionary<int, int[][]> NeighborCache = new Dictionary<int, int[][]>();

        public RogueBoard(int n)
        {
            N = n;
            Cells = new sbyte[n * n];
        }

        RogueBoard(int n, sbyte[] cells)
        {
            N = n;
            Cells = cells;
        }

        public int Area => N * N;

        public int this[int p]
        {
            get => Cells[p];
            set => Cells[p] = (sbyte)value;
        }

        /// <summary>複製。呪われた点の集合は試作と同じく共有する（書き換えるときは新しい集合にする）</summary>
        public RogueBoard Clone()
        {
            return new RogueBoard(N, (sbyte[])Cells.Clone()) { Cursed = Cursed };
        }

        public string Key()
        {
            var chars = new char[Cells.Length];
            for (int i = 0; i < Cells.Length; i++)
            {
                chars[i] = (char)('0' + Cells[i]);
            }

            return new string(chars);
        }

        /// <summary>上下左右の点（上・下・左・右の順。盤の外は除く）</summary>
        public static int[] Neighbors(int n, int p)
        {
            if (!NeighborCache.TryGetValue(n, out var table))
            {
                table = new int[n * n][];
                for (int q = 0; q < n * n; q++)
                {
                    int r = q / n, c = q % n;
                    var list = new List<int>(4);
                    if (r > 0)
                    {
                        list.Add(q - n);
                    }

                    if (r < n - 1)
                    {
                        list.Add(q + n);
                    }

                    if (c > 0)
                    {
                        list.Add(q - 1);
                    }

                    if (c < n - 1)
                    {
                        list.Add(q + 1);
                    }

                    table[q] = list.ToArray();
                }

                NeighborCache[n] = table;
            }

            return table[p];
        }

        public int[] Neighbors(int p) => Neighbors(N, p);

        /// <summary>p の連の石（見つけた順）を stones に入れ、呼吸点の数を返す</summary>
        public int Group(int p, List<int> stones)
        {
            stones.Clear();
            int color = Cells[p];
            var seen = new HashSet<int> { p };
            var libs = new HashSet<int>();
            stones.Add(p);
            for (int i = 0; i < stones.Count; i++)
            {
                foreach (int q in Neighbors(stones[i]))
                {
                    int v = Cells[q];
                    if (v == Colors.Empty)
                    {
                        libs.Add(q);
                    }
                    else if (v == color && seen.Add(q))
                    {
                        stones.Add(q);
                    }
                }
            }

            return libs.Count;
        }

        public bool AllEmpty(IEnumerable<int> pts)
        {
            foreach (int p in pts)
            {
                if (Cells[p] != Colors.Empty)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>自分の眼（上下左右がすべて自分の石か盤の端の空き点）</summary>
        public bool IsOwnEye(int p, int color)
        {
            if (Cells[p] != Colors.Empty)
            {
                return false;
            }

            foreach (int q in Neighbors(p))
            {
                if (Cells[q] != color)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
