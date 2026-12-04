using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    /// <summary>
    /// 「白石を取れ！」（黒先・3手）の総当たりソルバー。
    /// 黒1手目 → 白2手目 → 黒3手目 で取れる白石の数を、黒は最大に、白は最小にするとして読む。
    /// 取れる石の数には、1手目と3手目で取った白石の合計を使う。
    /// </summary>
    public sealed class CaptureSolver
    {
        private readonly int _size;
        private readonly int _area;
        private readonly Board _b1;
        private readonly Board _b2;
        private readonly Board _b3;

        public CaptureSolver(int size)
        {
            _size = size;
            _area = size * size;
            _b1 = new Board(size);
            _b2 = new Board(size);
            _b3 = new Board(size);
        }

        /// <summary>黒が1手で取れる白石の最大数。</summary>
        public int MaxImmediateCapture(Board board)
        {
            return BestBlackCapture(board, board.CountStones(Stone.White));
        }

        /// <summary>
        /// 黒1手目 first を打った時の値（白が最善に応じた場合に、3手目までで取れる白石の数）。
        /// 打てない手なら -1。
        /// </summary>
        public int FirstMoveValue(Board root, int first)
        {
            CheckRoot(root);
            _b1.CopyFrom(root);
            var r1 = _b1.Play(Stone.Black, first);
            if (!r1.IsLegal)
            {
                return -1;
            }

            return MinOverReplies(_b1, r1.Captured, null);
        }

        /// <summary>全ての点について FirstMoveValue を求める（打てない点は -1）。</summary>
        public int[] AllFirstMoveValues(Board root)
        {
            var values = new int[_area];
            for (int i = 0; i < _area; i++)
            {
                values[i] = root[i] == Stone.Empty ? FirstMoveValue(root, i) : -1;
            }

            return values;
        }

        /// <summary>黒1手目 first に対して、白が結果を最小にできる応手の一覧と、その値。</summary>
        public int BestReplies(Board root, int first, List<int> replies)
        {
            CheckRoot(root);
            replies.Clear();
            _b1.CopyFrom(root);
            var r1 = _b1.Play(Stone.Black, first);
            if (!r1.IsLegal)
            {
                return -1;
            }

            return MinOverReplies(_b1, r1.Captured, replies);
        }

        /// <summary>
        /// 黒 first → 白 reply と進んだあと、取れる白石が合計で最大になる黒3手目の一覧と、その合計。
        /// reply が打てない場合は -1。
        /// </summary>
        public int BestThirds(Board root, int first, int reply, List<int> thirds)
        {
            CheckRoot(root);
            thirds.Clear();
            _b1.CopyFrom(root);
            var r1 = _b1.Play(Stone.Black, first);
            if (!r1.IsLegal)
            {
                return -1;
            }

            _b2.CopyFrom(_b1);
            var r2 = _b2.Play(Stone.White, reply);
            if (!r2.IsLegal)
            {
                return -1;
            }

            int best = BestBlackCapture(_b2, int.MaxValue);
            if (best <= 0)
            {
                return r1.Captured;
            }

            for (int i = 0; i < _area; i++)
            {
                if (_b2[i] != Stone.Empty)
                {
                    continue;
                }

                _b3.CopyFrom(_b2);
                var r3 = _b3.Play(Stone.Black, i);
                if (r3.IsLegal && r3.Captured == best)
                {
                    thirds.Add(i);
                }
            }

            return r1.Captured + best;
        }

        /// <summary>
        /// 黒 first → 白 reply と進んだあと、黒が3手目で追加で取れる白石の最大数を含めた合計。
        /// reply が打てない場合は -1。
        /// </summary>
        public int ValueAfterReply(Board root, int first, int reply)
        {
            CheckRoot(root);
            _b1.CopyFrom(root);
            var r1 = _b1.Play(Stone.Black, first);
            if (!r1.IsLegal)
            {
                return -1;
            }

            _b2.CopyFrom(_b1);
            var r2 = _b2.Play(Stone.White, reply);
            if (!r2.IsLegal)
            {
                return -1;
            }

            return r1.Captured + BestBlackCapture(_b2, _b2.CountStones(Stone.White));
        }

        /// <summary>
        /// 3手で白石を取れる見込みがあるかの事前チェック。
        /// 白の連がすべて呼吸点3以上なら、白は安全な手を打てるので3手目までに取られない。
        /// </summary>
        public static bool HasVulnerableWhiteGroup(Board board)
        {
            for (int i = 0; i < board.Area; i++)
            {
                if (board[i] == Stone.White && board.CountLiberties(i) <= 2)
                {
                    return true;
                }
            }

            return false;
        }

        private int MinOverReplies(Board afterFirst, int capturedByFirst, List<int> replies)
        {
            int min = int.MaxValue;
            bool anyLegal = false;
            for (int w = 0; w < _area; w++)
            {
                if (afterFirst[w] != Stone.Empty)
                {
                    continue;
                }

                _b2.CopyFrom(afterFirst);
                var r2 = _b2.Play(Stone.White, w);
                if (!r2.IsLegal)
                {
                    continue;
                }

                anyLegal = true;
                int value = capturedByFirst + BestBlackCapture(_b2, _b2.CountStones(Stone.White));
                if (value < min)
                {
                    min = value;
                    if (replies != null)
                    {
                        replies.Clear();
                        replies.Add(w);
                    }
                    else if (min <= capturedByFirst)
                    {
                        // これより小さくはならない
                        break;
                    }
                }
                else if (value == min && replies != null)
                {
                    replies.Add(w);
                }
            }

            if (!anyLegal)
            {
                // 白に打てる手がない場合はパス扱い
                _b2.CopyFrom(afterFirst);
                _b2.Pass();
                min = capturedByFirst + BestBlackCapture(_b2, _b2.CountStones(Stone.White));
            }

            return min;
        }

        private int BestBlackCapture(Board board, int upperBound)
        {
            int best = 0;
            if (upperBound <= 0)
            {
                return 0;
            }

            for (int i = 0; i < _area; i++)
            {
                if (board[i] != Stone.Empty)
                {
                    continue;
                }

                // 白石に隣接しない点では石を取れない
                if (!TouchesWhite(board, i))
                {
                    continue;
                }

                _b3.CopyFrom(board);
                var r = _b3.Play(Stone.Black, i);
                if (r.IsLegal && r.Captured > best)
                {
                    best = r.Captured;
                    if (best >= upperBound)
                    {
                        break;
                    }
                }
            }

            return best;
        }

        private static bool TouchesWhite(Board board, int index)
        {
            var neighbors = board.Neighbors(index);
            for (int i = 0; i < neighbors.Length; i++)
            {
                if (board[neighbors[i]] == Stone.White)
                {
                    return true;
                }
            }

            return false;
        }

        private void CheckRoot(Board root)
        {
            if (root.Size != _size)
            {
                throw new ArgumentException("盤のサイズがソルバーと違います。", nameof(root));
            }
        }
    }
}
