namespace GoSlot.GoCore
{
    /// <summary>
    /// 盤の回転・反転（8通り）。
    /// symmetry の値: 下位2ビット = 時計回りに90度回す回数、4以上 = そのあと左右反転。
    /// 0 は変換なし。
    /// </summary>
    public static class Symmetry
    {
        public const int Count = 8;

        public static void Transform(int x, int y, int size, int symmetry, out int tx, out int ty)
        {
            int rotations = symmetry & 3;
            for (int i = 0; i < rotations; i++)
            {
                // 時計回り90度: (x, y) -> (size - 1 - y, x)
                int nx = size - 1 - y;
                int ny = x;
                x = nx;
                y = ny;
            }

            if ((symmetry & 4) != 0)
            {
                x = size - 1 - x;
            }

            tx = x;
            ty = y;
        }

        public static int Transform(int index, int size, int symmetry)
        {
            if (index < 0)
            {
                return index;
            }

            int tx;
            int ty;
            Transform(index % size, index / size, size, symmetry, out tx, out ty);
            return ty * size + tx;
        }

        /// <summary>Transform の逆変換になる symmetry の値。</summary>
        public static int Inverse(int symmetry)
        {
            // 反転を含むものは自分自身が逆。回転のみは 4 - 回転数。
            if ((symmetry & 4) != 0)
            {
                return symmetry;
            }

            return (4 - (symmetry & 3)) & 3;
        }

        /// <summary>8通りの変換のうち、文字列として最小になる盤面を代表とした重複判定用のキー。</summary>
        public static string CanonicalKey(Board board)
        {
            string best = null;
            for (int s = 0; s < Count; s++)
            {
                var key = board.Transformed(s).ToKey();
                if (best == null || string.CompareOrdinal(key, best) < 0)
                {
                    best = key;
                }
            }

            return best;
        }
    }
}
