using System.Collections.Generic;

namespace GoSlot.GoCore.Tactics
{
    /// <summary>
    /// 呼吸点が1〜2つの連が逃げられるかを読む（ゲタなど、短い手順の取り）。
    /// go-reel の問題生成ツール（Tools/OrderTsumego/CaptureReader）を、黒白どちらでも読めるようにしたもの。
    ///
    /// 逃げる側は、連の呼吸点にのびるか、連のとなりのアタリの相手の石を取って逃げようとする。
    /// のびたあと呼吸点が3つ以上なら逃げ切り、1つなら攻める側が取る、
    /// 2つなら攻める側がどちらかの呼吸点に打って（打った石は呼吸点2つ以上か、相手の石を取る）続ける。
    /// シチョウ（LadderReader）と違い、最初の連はアタリでなくてもよく、攻める側はアタリにする手だけでなく、ふさぐ手も打てる。
    /// 攻める側が打つのは連の呼吸点だけ（離れた点に打つゲタの1手目そのものは読まない。ゲタが打たれた後の局面なら読める）。
    /// 超コウは見ない（盤の単純なコウだけ）。
    /// </summary>
    public static class CaptureReader
    {
        private const int MaxDepth = 24;

        /// <summary>
        /// 逃げる側（stone の連の色）の番の盤で、stone の連（呼吸点1〜2つ）を取れるか。
        /// 取れれば取れる石の数を返し、pv に手順（逃げる側・攻める側・逃げる側…）を入れる。逃げられれば 0。
        /// </summary>
        public static int Read(Board board, int stone, List<int> pv)
        {
            pv.Clear();
            if (board[stone] == Stone.Empty)
            {
                return 0;
            }

            int libs = board.CountLiberties(stone);
            if (libs < 1 || libs > 2)
            {
                return 0;
            }

            int value = DefenderTurn(board, stone, pv, 0);
            if (value == 0)
            {
                pv.Clear();
            }

            return value;
        }

        /// <summary>
        /// 攻める側（stone の連の相手）の番で、stone の連（呼吸点1〜2つ）を取れるか。取れれば取れる石の数、逃げられれば 0。
        /// pv に手順（攻める側・逃げる側…）を入れる。
        /// </summary>
        public static int ReadAttackerFirst(Board board, int stone, List<int> pv)
        {
            pv.Clear();
            if (board[stone] == Stone.Empty)
            {
                return 0;
            }

            int libs = board.CountLiberties(stone);
            if (libs < 1 || libs > 2)
            {
                return 0;
            }

            int value = AttackerTurn(board, stone, pv, 0);
            if (value == 0)
            {
                pv.Clear();
            }

            return value;
        }

        // 逃げる側の番: 逃げ方のうち一番良いもの（取られる数が一番少ない）。どれか1つでも逃げられれば 0
        private static int DefenderTurn(Board board, int stone, List<int> pv, int depth)
        {
            if (depth > MaxDepth || board[stone] == Stone.Empty)
            {
                return 0;
            }

            var defender = board[stone];
            var attacker = defender.Opponent();

            var options = new List<int>(LadderReader.Liberties(board, stone));
            var group = new List<int>();
            board.GetGroup(stone, group);
            foreach (int s in group)
            {
                foreach (int n in board.Neighbors(s))
                {
                    if (board[n] == attacker && board.CountLiberties(n) == 1)
                    {
                        var nlibs = LadderReader.Liberties(board, n);
                        int lib = nlibs.Count > 0 ? nlibs[0] : -1;
                        if (lib >= 0 && !options.Contains(lib))
                        {
                            options.Add(lib);
                        }
                    }
                }
            }

            int worst = int.MaxValue;
            List<int> worstLine = null;
            foreach (int w in options)
            {
                var b = board.Clone();
                if (!b.Play(defender, w).IsLegal)
                {
                    continue;
                }

                var line = new List<int> { w };
                int value = AttackerTurn(b, stone, line, depth + 1);
                if (value < worst)
                {
                    worst = value;
                    worstLine = line;
                }

                if (worst == 0)
                {
                    return 0;
                }
            }

            if (worstLine == null)
            {
                return 0;
            }

            pv.AddRange(worstLine);
            return worst;
        }

        // 攻める側の番: 呼吸点1つなら取る、2つなら呼吸点のどちらかに打って続ける、3つ以上なら逃げ切り
        private static int AttackerTurn(Board b, int stone, List<int> line, int depth)
        {
            if (b[stone] == Stone.Empty)
            {
                return 0;
            }

            var attacker = b[stone].Opponent();
            int libs = b.CountLiberties(stone);
            if (libs >= 3)
            {
                return 0;
            }

            if (libs == 1)
            {
                int lib = LadderReader.Liberties(b, stone)[0];
                var c = b.Clone();
                var r = c.Play(attacker, lib);
                if (!r.IsLegal || r.Captured == 0)
                {
                    return 0;
                }

                line.Add(lib);
                return r.Captured;
            }

            int best = 0;
            List<int> bestLine = null;
            foreach (int lib in LadderReader.Liberties(b, stone))
            {
                var c = b.Clone();
                var r = c.Play(attacker, lib);
                if (!r.IsLegal)
                {
                    continue;
                }

                // 打った石がすぐ取られる形（呼吸点1つで、何も取っていない）は使わない
                if (r.Captured == 0 && c.CountLiberties(lib) < 2)
                {
                    continue;
                }

                var sub = new List<int>();
                int value = DefenderTurn(c, stone, sub, depth + 1);
                if (value > best)
                {
                    best = value;
                    bestLine = new List<int> { lib };
                    bestLine.AddRange(sub);
                }
            }

            if (bestLine != null)
            {
                line.AddRange(bestLine);
            }

            return best;
        }
    }
}
