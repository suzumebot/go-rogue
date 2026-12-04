using System.Collections.Generic;

namespace GoSlot.GoCore.Tactics
{
    /// <summary>
    /// シチョウを読む。go-reel の問題生成ツール（Tools/OrderTsumego/LadderReader）を、黒白どちらでも読めるようにしたもの。
    ///
    /// 逃げる側（stone の連の色）の番で、アタリになっている連が逃げる（のびる、またはまわりのアタリの相手の石を取る）。
    /// のびて呼吸点が2つなら、攻める側がどちらかからアタリにする、をくり返す。呼吸点が3つ以上になれば逃げ切り、1つなら攻める側が取る。
    /// 攻める側は、打った石がすぐ取られる（呼吸点1つ）アタリは打たない。超コウは見ない（盤の単純なコウだけ）。
    /// </summary>
    public static class LadderReader
    {
        private const int MaxDepth = 40;

        /// <summary>
        /// stone の連（アタリ）の側の番の盤で、その連をシチョウで取れるか。
        /// 取れれば取れる石の数を返し、pv に手順（逃げる側・攻める側・逃げる側…）を入れる。逃げられれば 0（pv は空）。
        /// </summary>
        public static int Read(Board board, int stone, List<int> pv)
        {
            pv.Clear();
            if (board[stone] == Stone.Empty)
            {
                return 0;
            }

            return Read(board, stone, board[stone], pv, 0);
        }

        private static int Read(Board board, int stone, Stone defender, List<int> pv, int depth)
        {
            if (depth > MaxDepth || board[stone] != defender || board.CountLiberties(stone) != 1)
            {
                return 0;
            }

            var attacker = defender.Opponent();

            // 逃げ方: アタリの連の呼吸点にのびる、または連のとなりのアタリの相手の石を取る
            var options = new List<int>();
            options.Add(OneLiberty(board, stone));
            var group = new List<int>();
            board.GetGroup(stone, group);
            foreach (int s in group)
            {
                foreach (int n in board.Neighbors(s))
                {
                    if (board[n] == attacker && board.CountLiberties(n) == 1)
                    {
                        int lib = OneLiberty(board, n);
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
                if (w < 0)
                {
                    continue;
                }

                var b = board.Clone();
                if (!b.Play(defender, w).IsLegal)
                {
                    continue;
                }

                var line = new List<int> { w };
                int value = AfterDefender(b, stone, defender, line, depth);
                if (value < worst)
                {
                    worst = value;
                    worstLine = line;
                }

                if (worst == 0)
                {
                    break; // 逃げられる
                }
            }

            if (worstLine == null || worst == int.MaxValue || worst == 0)
            {
                return 0;
            }

            pv.AddRange(worstLine);
            return worst;
        }

        // 逃げた後: 呼吸点が1つなら攻める側が取る、2つならアタリにして続ける、3つ以上なら逃げ切り
        private static int AfterDefender(Board b, int stone, Stone defender, List<int> line, int depth)
        {
            var attacker = defender.Opponent();
            int libs = b.CountLiberties(stone);
            if (libs >= 3)
            {
                return 0;
            }

            if (libs == 1)
            {
                int lib = OneLiberty(b, stone);
                var c = b.Clone();
                var r = c.Play(attacker, lib);
                if (!r.IsLegal || r.Captured == 0)
                {
                    return 0;
                }

                line.Add(lib);
                return r.Captured;
            }

            // 呼吸点2つ: 攻める側はどちらかからアタリにする（取れるほうを選ぶ）
            int best = 0;
            List<int> bestLine = null;
            foreach (int lib in Liberties(b, stone))
            {
                var c = b.Clone();
                if (!c.Play(attacker, lib).IsLegal)
                {
                    continue;
                }

                // 打った石がすぐ取られる（呼吸点1つ）なら、シチョウにならない
                if (c.CountLiberties(lib) < 2 || c.CountLiberties(stone) != 1)
                {
                    continue;
                }

                var sub = new List<int>();
                int value = Read(c, stone, defender, sub, depth + 1);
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

        private static int OneLiberty(Board board, int stone)
        {
            var libs = Liberties(board, stone);
            return libs.Count > 0 ? libs[0] : -1;
        }

        internal static List<int> Liberties(Board board, int stone)
        {
            var result = new List<int>();
            var group = new List<int>();
            board.GetGroup(stone, group);
            foreach (int s in group)
            {
                foreach (int n in board.Neighbors(s))
                {
                    if (board[n] == Stone.Empty && !result.Contains(n))
                    {
                        result.Add(n);
                    }
                }
            }

            result.Sort();
            return result;
        }
    }
}
