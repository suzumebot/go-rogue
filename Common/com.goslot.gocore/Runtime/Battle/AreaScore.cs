namespace GoSlot.GoCore.Battle
{
    /// <summary>
    /// 盤上の石と、自分の石だけで囲んだ空き点を数える勝敗判定（Tromp-Taylor ルールに近い数え方）。
    /// 死に石の判定はしない。盤上に残っている石はすべて生きているものとして数える。
    /// </summary>
    public readonly struct AreaScore
    {
        public readonly int Black;
        public readonly int White;
        public readonly double Komi;

        public AreaScore(int black, int white, double komi)
        {
            Black = black;
            White = white;
            Komi = komi;
        }

        /// <summary>黒から見た差（黒 − 白 − コミ）。正なら黒の勝ち。</summary>
        public double Margin
        {
            get { return Black - White - Komi; }
        }

        public Stone Winner
        {
            get { return Margin > 0 ? Stone.Black : Stone.White; }
        }

        /// <summary>
        /// 盤面を数える。owner には各点の持ち主（石の色、またはどちらか一方だけに囲まれた空き点の色）が入る。
        /// どちらの地でもない空き点は Empty。owner は null でもよい。
        /// </summary>
        public static AreaScore Count(Board board, double komi, Stone[] owner)
        {
            int area = board.Area;
            var result = owner ?? new Stone[area];
            var visited = new bool[area];
            var stack = new int[area];
            var region = new int[area];
            int black = 0;
            int white = 0;

            for (int i = 0; i < area; i++)
            {
                var stone = board[i];
                if (stone != Stone.Empty)
                {
                    result[i] = stone;
                    if (stone == Stone.Black) black++;
                    else white++;
                    continue;
                }

                if (visited[i])
                {
                    continue;
                }

                // 空き点のまとまりを調べ、接している石の色を確かめる
                bool touchesBlack = false;
                bool touchesWhite = false;
                int size = 0;
                int top = 0;
                stack[top++] = i;
                visited[i] = true;
                while (top > 0)
                {
                    int p = stack[--top];
                    region[size++] = p;
                    var neighbors = board.Neighbors(p);
                    for (int k = 0; k < neighbors.Length; k++)
                    {
                        int n = neighbors[k];
                        var c = board[n];
                        if (c == Stone.Black)
                        {
                            touchesBlack = true;
                        }
                        else if (c == Stone.White)
                        {
                            touchesWhite = true;
                        }
                        else if (!visited[n])
                        {
                            visited[n] = true;
                            stack[top++] = n;
                        }
                    }
                }

                var regionOwner = touchesBlack && !touchesWhite ? Stone.Black
                    : touchesWhite && !touchesBlack ? Stone.White
                    : Stone.Empty;
                for (int k = 0; k < size; k++)
                {
                    result[region[k]] = regionOwner;
                }

                if (regionOwner == Stone.Black) black += size;
                else if (regionOwner == Stone.White) white += size;
            }

            return new AreaScore(black, white, komi);
        }
    }
}
