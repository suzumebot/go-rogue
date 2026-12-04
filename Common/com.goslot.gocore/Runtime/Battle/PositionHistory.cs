using System.Collections.Generic;

namespace GoSlot.GoCore.Battle
{
    /// <summary>
    /// 超コウ（ポジショナルスーパーコウ）の判定に使う、これまでの盤面の記録。
    /// 盤面ごとの番号（Zobrist ハッシュ。点ごと・色ごとの乱数の排他的論理和）を覚えておき、
    /// 打った後の盤面が過去のどれかと同じになる手を「打てない手」とする。手番は区別しない（ポジショナル）。
    ///
    /// Board の単純なコウ（KoPoint）の判定とは別に使う。Board 自体は変えない。
    /// 使い方: 対局の最初の盤面と、毎手（パスを除く）打った後の盤面を Add する。打つ前に IsLegal で確かめる。
    /// 番号が偶然一致する確率は 2^-64 程度で、実用上は無視できる。
    /// </summary>
    public sealed class PositionHistory
    {
        private readonly ulong[] _black;
        private readonly ulong[] _white;
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();
        private readonly List<ulong> _order = new List<ulong>();

        public PositionHistory(int size)
        {
            int area = size * size;
            _black = new ulong[area];
            _white = new ulong[area];

            // 決まった種から作る（どの環境でも同じ番号になるように、System.Random は使わない）
            ulong state = 0x9E3779B97F4A7C15UL ^ (ulong)size;
            for (int i = 0; i < area; i++)
            {
                _black[i] = SplitMix64(ref state);
                _white[i] = SplitMix64(ref state);
            }
        }

        /// <summary>覚えている盤面の数（同じ盤面を2回 Add しても1つ）。</summary>
        public int Count
        {
            get { return _seen.Count; }
        }

        /// <summary>盤面の番号。</summary>
        public ulong Hash(Board board)
        {
            ulong h = 0;
            for (int i = 0; i < board.Area; i++)
            {
                var s = board[i];
                if (s == Stone.Black)
                {
                    h ^= _black[i];
                }
                else if (s == Stone.White)
                {
                    h ^= _white[i];
                }
            }

            return h;
        }

        /// <summary>盤面を覚える。</summary>
        public void Add(Board board)
        {
            ulong h = Hash(board);
            _seen.Add(h);
            _order.Add(h);
        }

        /// <summary>盤面を過去に覚えたか。</summary>
        public bool Contains(Board board)
        {
            return _seen.Contains(Hash(board));
        }

        /// <summary>
        /// 最後に Add した盤面を忘れる（1手戻る用）。同じ盤面が前にも Add されていれば、そちらは覚えたまま。
        /// </summary>
        public void RemoveLast()
        {
            if (_order.Count == 0)
            {
                return;
            }

            ulong h = _order[_order.Count - 1];
            _order.RemoveAt(_order.Count - 1);
            if (!_order.Contains(h))
            {
                _seen.Remove(h);
            }
        }

        public void Clear()
        {
            _seen.Clear();
            _order.Clear();
        }

        /// <summary>color が index に打つと、過去と同じ盤面になる（超コウで打てない）か。打てない手（自殺手など）は false。</summary>
        public bool IsSuperkoViolation(Board board, Stone color, int index)
        {
            var b = board.Clone();
            if (!b.Play(color, index).IsLegal)
            {
                return false;
            }

            return Contains(b);
        }

        /// <summary>盤のルール（自殺手・単純なコウ）でも超コウでも打てる手か。</summary>
        public bool IsLegal(Board board, Stone color, int index)
        {
            return board.IsLegal(color, index) && !IsSuperkoViolation(board, color, index);
        }

        private static ulong SplitMix64(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
