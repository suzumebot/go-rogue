using System;
using System.Collections.Generic;
using System.Text;

namespace GoSlot.GoCore
{
    /// <summary>
    /// 正方形の碁盤。点は index = y * Size + x で表す（x: 左から、y: 上から、0始まり）。
    /// 着手（石取り、自殺手、単純なコウ）を扱う。
    /// </summary>
    public sealed class Board
    {
        public const int MinSize = 2;
        public const int MaxSize = 19;

        private static readonly Dictionary<int, int[][]> NeighborCache = new Dictionary<int, int[][]>();

        private readonly Stone[] _cells;
        private readonly int[][] _neighbors;

        // 探索用の作業領域（このインスタンス専用。スレッドセーフではない）
        private readonly int[] _stoneMark;
        private readonly int[] _libertyMark;
        private readonly int[] _stack;
        private int _markGeneration;

        private int _koPoint = -1;

        public int Size { get; }

        /// <summary>点の総数（Size * Size）。</summary>
        public int Area { get; }

        /// <summary>次の手番の人が打てないコウの点。なければ -1。</summary>
        public int KoPoint
        {
            get { return _koPoint; }
        }

        public Board(int size)
        {
            if (size < MinSize || size > MaxSize)
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            Size = size;
            Area = size * size;
            _cells = new Stone[Area];
            _neighbors = GetNeighbors(size);
            _stoneMark = new int[Area];
            _libertyMark = new int[Area];
            _stack = new int[Area];
        }

        public Stone this[int index]
        {
            get { return _cells[index]; }
        }

        public Stone this[int x, int y]
        {
            get { return _cells[Index(x, y)]; }
        }

        public int Index(int x, int y)
        {
            return y * Size + x;
        }

        public int X(int index)
        {
            return index % Size;
        }

        public int Y(int index)
        {
            return index / Size;
        }

        public bool IsOnBoard(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Size && y < Size;
        }

        /// <summary>隣接点（上下左右）の一覧。</summary>
        public int[] Neighbors(int index)
        {
            return _neighbors[index];
        }

        /// <summary>着手の規則を通さずに石を置く・消す（初期配置用）。コウは解除される。</summary>
        public void SetStone(int index, Stone stone)
        {
            _cells[index] = stone;
            _koPoint = -1;
        }

        public void SetStone(int x, int y, Stone stone)
        {
            SetStone(Index(x, y), stone);
        }

        public void Clear()
        {
            Array.Clear(_cells, 0, _cells.Length);
            _koPoint = -1;
        }

        /// <summary>同じサイズの盤の内容を写す（メモリ確保なし）。</summary>
        public void CopyFrom(Board other)
        {
            if (other.Size != Size)
            {
                throw new ArgumentException("盤のサイズが違います。", nameof(other));
            }

            Array.Copy(other._cells, _cells, Area);
            _koPoint = other._koPoint;
        }

        public Board Clone()
        {
            var board = new Board(Size);
            board.CopyFrom(this);
            return board;
        }

        /// <summary>パス。コウの制限が解除される。</summary>
        public void Pass()
        {
            _koPoint = -1;
        }

        /// <summary>
        /// 石を打つ。違法な手なら盤は変わらない。
        /// </summary>
        public MoveResult Play(Stone color, int index)
        {
            if (color == Stone.Empty)
            {
                throw new ArgumentException("空点は打てません。", nameof(color));
            }

            if (index < 0 || index >= Area)
            {
                return MoveResult.Illegal(IllegalMoveReason.OutOfBoard);
            }

            if (_cells[index] != Stone.Empty)
            {
                return MoveResult.Illegal(IllegalMoveReason.Occupied);
            }

            if (index == _koPoint)
            {
                return MoveResult.Illegal(IllegalMoveReason.Ko);
            }

            _cells[index] = color;
            var opponent = color.Opponent();
            int captured = 0;
            int lastCaptured = -1;
            var neighbors = _neighbors[index];
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (_cells[n] == opponent && !HasLiberty(n))
                {
                    captured += RemoveGroup(n, ref lastCaptured);
                }
            }

            if (captured == 0 && !HasLiberty(index))
            {
                _cells[index] = Stone.Empty;
                return MoveResult.Illegal(IllegalMoveReason.Suicide);
            }

            // 単純なコウ: 1子を取り、打った石が1子のまま呼吸点1つ（＝取った点）なら、直後の取り返しを禁止する
            if (captured == 1 && IsSingleStone(index) && CountEmptyNeighbors(index) == 1)
            {
                _koPoint = lastCaptured;
            }
            else
            {
                _koPoint = -1;
            }

            return MoveResult.Legal(captured);
        }

        public MoveResult Play(Stone color, int x, int y)
        {
            if (!IsOnBoard(x, y))
            {
                return MoveResult.Illegal(IllegalMoveReason.OutOfBoard);
            }

            return Play(color, Index(x, y));
        }

        /// <summary>盤を変えずに、その手が打てるかを調べる。</summary>
        public bool IsLegal(Stone color, int index)
        {
            if (index < 0 || index >= Area || _cells[index] != Stone.Empty || index == _koPoint)
            {
                return false;
            }

            _cells[index] = color;
            bool legal = HasLiberty(index);
            if (!legal)
            {
                var opponent = color.Opponent();
                var neighbors = _neighbors[index];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    int n = neighbors[i];
                    if (_cells[n] == opponent && !HasLiberty(n))
                    {
                        legal = true;
                        break;
                    }
                }
            }

            _cells[index] = Stone.Empty;
            return legal;
        }

        public int CountStones(Stone color)
        {
            int count = 0;
            for (int i = 0; i < Area; i++)
            {
                if (_cells[i] == color)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>index の石を含む連の呼吸点の数。空点なら 0。</summary>
        public int CountLiberties(int index)
        {
            var color = _cells[index];
            if (color == Stone.Empty)
            {
                return 0;
            }

            int generation = NextGeneration();
            int liberties = 0;
            int top = 0;
            _stack[top++] = index;
            _stoneMark[index] = generation;
            while (top > 0)
            {
                int p = _stack[--top];
                var neighbors = _neighbors[p];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    int n = neighbors[i];
                    var c = _cells[n];
                    if (c == Stone.Empty)
                    {
                        if (_libertyMark[n] != generation)
                        {
                            _libertyMark[n] = generation;
                            liberties++;
                        }
                    }
                    else if (c == color && _stoneMark[n] != generation)
                    {
                        _stoneMark[n] = generation;
                        _stack[top++] = n;
                    }
                }
            }

            return liberties;
        }

        /// <summary>index の石を含む連の石を result に入れる（result は先にクリアされる）。</summary>
        public void GetGroup(int index, List<int> result)
        {
            result.Clear();
            var color = _cells[index];
            if (color == Stone.Empty)
            {
                return;
            }

            int generation = NextGeneration();
            int top = 0;
            _stack[top++] = index;
            _stoneMark[index] = generation;
            while (top > 0)
            {
                int p = _stack[--top];
                result.Add(p);
                var neighbors = _neighbors[p];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    int n = neighbors[i];
                    if (_cells[n] == color && _stoneMark[n] != generation)
                    {
                        _stoneMark[n] = generation;
                        _stack[top++] = n;
                    }
                }
            }
        }

        /// <summary>呼吸点が0の連が盤上にないか（初期配置の検証用）。</summary>
        public bool AllGroupsHaveLiberties()
        {
            for (int i = 0; i < Area; i++)
            {
                if (_cells[i] != Stone.Empty && !HasLiberty(i))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>回転・反転した新しい盤を返す（symmetry: 0〜7。Symmetry クラス参照）。コウは解除される。</summary>
        public Board Transformed(int symmetry)
        {
            var board = new Board(Size);
            for (int i = 0; i < Area; i++)
            {
                board._cells[Symmetry.Transform(i, Size, symmetry)] = _cells[i];
            }

            return board;
        }

        /// <summary>盤面を行ごとの文字列にする（黒 X、白 O、空点 .）。</summary>
        public string[] ToRows()
        {
            var rows = new string[Size];
            var sb = new StringBuilder(Size);
            for (int y = 0; y < Size; y++)
            {
                sb.Length = 0;
                for (int x = 0; x < Size; x++)
                {
                    sb.Append(_cells[Index(x, y)].ToChar());
                }

                rows[y] = sb.ToString();
            }

            return rows;
        }

        /// <summary>盤面全体を1つの文字列にする（比較・重複判定用）。</summary>
        public string ToKey()
        {
            var chars = new char[Area];
            for (int i = 0; i < Area; i++)
            {
                chars[i] = _cells[i].ToChar();
            }

            return new string(chars);
        }

        public static Board FromRows(IList<string> rows)
        {
            int size = rows.Count;
            var board = new Board(size);
            for (int y = 0; y < size; y++)
            {
                var row = rows[y];
                if (row.Length != size)
                {
                    throw new FormatException("行 " + y + " の長さが盤のサイズと違います: \"" + row + "\"");
                }

                for (int x = 0; x < size; x++)
                {
                    board._cells[board.Index(x, y)] = StoneExtensions.FromChar(row[x]);
                }
            }

            return board;
        }

        public override string ToString()
        {
            return string.Join("\n", ToRows());
        }

        private bool HasLiberty(int index)
        {
            var color = _cells[index];
            int generation = NextGeneration();
            int top = 0;
            _stack[top++] = index;
            _stoneMark[index] = generation;
            while (top > 0)
            {
                int p = _stack[--top];
                var neighbors = _neighbors[p];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    int n = neighbors[i];
                    var c = _cells[n];
                    if (c == Stone.Empty)
                    {
                        return true;
                    }

                    if (c == color && _stoneMark[n] != generation)
                    {
                        _stoneMark[n] = generation;
                        _stack[top++] = n;
                    }
                }
            }

            return false;
        }

        private int RemoveGroup(int index, ref int lastRemoved)
        {
            var color = _cells[index];
            int removed = 0;
            int top = 0;
            _stack[top++] = index;
            _cells[index] = Stone.Empty;
            while (top > 0)
            {
                int p = _stack[--top];
                removed++;
                lastRemoved = p;
                var neighbors = _neighbors[p];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    int n = neighbors[i];
                    if (_cells[n] == color)
                    {
                        _cells[n] = Stone.Empty;
                        _stack[top++] = n;
                    }
                }
            }

            return removed;
        }

        private bool IsSingleStone(int index)
        {
            var color = _cells[index];
            var neighbors = _neighbors[index];
            for (int i = 0; i < neighbors.Length; i++)
            {
                if (_cells[neighbors[i]] == color)
                {
                    return false;
                }
            }

            return true;
        }

        private int CountEmptyNeighbors(int index)
        {
            int count = 0;
            var neighbors = _neighbors[index];
            for (int i = 0; i < neighbors.Length; i++)
            {
                if (_cells[neighbors[i]] == Stone.Empty)
                {
                    count++;
                }
            }

            return count;
        }

        private int NextGeneration()
        {
            _markGeneration++;
            if (_markGeneration == int.MaxValue)
            {
                Array.Clear(_stoneMark, 0, _stoneMark.Length);
                Array.Clear(_libertyMark, 0, _libertyMark.Length);
                _markGeneration = 1;
            }

            return _markGeneration;
        }

        private static int[][] GetNeighbors(int size)
        {
            lock (NeighborCache)
            {
                int[][] neighbors;
                if (NeighborCache.TryGetValue(size, out neighbors))
                {
                    return neighbors;
                }

                neighbors = new int[size * size][];
                var list = new List<int>(4);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        list.Clear();
                        if (y > 0) list.Add((y - 1) * size + x);
                        if (x > 0) list.Add(y * size + x - 1);
                        if (x < size - 1) list.Add(y * size + x + 1);
                        if (y < size - 1) list.Add((y + 1) * size + x);
                        neighbors[y * size + x] = list.ToArray();
                    }
                }

                NeighborCache[size] = neighbors;
                return neighbors;
            }
        }
    }
}
