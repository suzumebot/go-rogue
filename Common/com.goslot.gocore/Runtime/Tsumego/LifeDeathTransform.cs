using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    /// <summary>
    /// 生死判断の問題の見た目を変える（白黒の入れ替え、回転・反転）。答えと手順も合わせて変える。
    /// 元の問題は変えず、新しい問題を返す。ゲームで出題のたびに使えば、同じ問題でも見た目が変わる。
    /// </summary>
    public static class LifeDeathTransform
    {
        /// <summary>
        /// 白黒を入れ替える。守る側（defender）も入れ替わり、答えの「黒の勝ち」と「白の勝ち」が入れ替わる。
        /// 黒先の手順は白先の手順になる（中身は同じ手）。手順の結末（守る側の活き・死に）は変わらない。
        /// </summary>
        public static LifeDeathProblem SwapColors(LifeDeathProblem source)
        {
            var p = Copy(source);
            p.board.Clear();
            foreach (string row in source.board)
            {
                var chars = row.ToCharArray();
                for (int i = 0; i < chars.Length; i++)
                {
                    if (chars[i] == 'X')
                    {
                        chars[i] = 'O';
                    }
                    else if (chars[i] == 'O')
                    {
                        chars[i] = 'X';
                    }
                }

                p.board.Add(new string(chars));
            }

            p.defender = Other(source.defender);
            if (source.answer == LifeDeathAnswers.BlackWins)
            {
                p.answer = LifeDeathAnswers.WhiteWins;
            }
            else if (source.answer == LifeDeathAnswers.WhiteWins)
            {
                p.answer = LifeDeathAnswers.BlackWins;
            }

            p.blackFirst = CopyLine(source.whiteFirst);
            p.blackFirst.first = "Black";
            p.whiteFirst = CopyLine(source.blackFirst);
            p.whiteFirst.first = "White";
            p.blackFirstTries = CopyLines(source.whiteFirstTries, "Black");
            p.whiteFirstTries = CopyLines(source.blackFirstTries, "White");

            p.stats.blackStones = source.stats.whiteStones;
            p.stats.whiteStones = source.stats.blackStones;
            p.stats.blackFirstGoodMoves = source.stats.whiteFirstGoodMoves;
            p.stats.whiteFirstGoodMoves = source.stats.blackFirstGoodMoves;
            p.stats.blackFirstGoodReplies = source.stats.whiteFirstGoodReplies;
            p.stats.whiteFirstGoodReplies = source.stats.blackFirstGoodReplies;
            return p;
        }

        /// <summary>回転・反転する（symmetry は Symmetry と同じ 0〜7。0 はそのまま）。</summary>
        public static LifeDeathProblem Transform(LifeDeathProblem source, int symmetry)
        {
            var p = Copy(source);
            int n = source.size;
            var cells = new char[n, n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int tx, ty;
                    Symmetry.Transform(x, y, n, symmetry, out tx, out ty);
                    cells[ty, tx] = source.board[y][x];
                }
            }

            p.board.Clear();
            for (int y = 0; y < n; y++)
            {
                var row = new char[n];
                for (int x = 0; x < n; x++)
                {
                    row[x] = cells[y, x];
                }

                p.board.Add(new string(row));
            }

            p.region = MapPoints(source.region, n, symmetry);
            p.blackFirst = MapLine(source.blackFirst, n, symmetry);
            p.whiteFirst = MapLine(source.whiteFirst, n, symmetry);
            p.blackFirstTries = MapLines(source.blackFirstTries, n, symmetry);
            p.whiteFirstTries = MapLines(source.whiteFirstTries, n, symmetry);

            // 見せる部分: 四隅を変換して、囲む四角を取り直す
            var w = source.window;
            int x0, y0, x1, y1;
            Symmetry.Transform(w.x, w.y, n, symmetry, out x0, out y0);
            Symmetry.Transform(w.x + w.width - 1, w.y + w.height - 1, n, symmetry, out x1, out y1);
            p.window = new LifeDeathWindow
            {
                x = x0 < x1 ? x0 : x1,
                y = y0 < y1 ? y0 : y1,
                width = (x0 < x1 ? x1 - x0 : x0 - x1) + 1,
                height = (y0 < y1 ? y1 - y0 : y0 - y1) + 1,
            };
            return p;
        }

        private static string Other(string color)
        {
            return color == "White" ? "Black" : "White";
        }

        private static List<LifeDeathLine> MapLines(List<LifeDeathLine> source, int size, int symmetry)
        {
            var result = new List<LifeDeathLine>();
            if (source != null)
            {
                foreach (var line in source)
                {
                    result.Add(MapLine(line, size, symmetry));
                }
            }

            return result;
        }

        /// <summary>手順の一覧を写す（first を書き換える。白黒の入れ替え用）。</summary>
        private static List<LifeDeathLine> CopyLines(List<LifeDeathLine> source, string first)
        {
            var result = new List<LifeDeathLine>();
            if (source != null)
            {
                foreach (var line in source)
                {
                    var copy = CopyLine(line);
                    copy.first = first;
                    result.Add(copy);
                }
            }

            return result;
        }

        private static LifeDeathLine MapLine(LifeDeathLine source, int size, int symmetry)
        {
            var line = CopyLine(source);
            line.moves = MapPoints(source.moves, size, symmetry);
            foreach (var eye in line.eyes)
            {
                eye.points = MapPoints(eye.points, size, symmetry);
            }

            return line;
        }

        private static List<PointData> MapPoints(List<PointData> points, int size, int symmetry)
        {
            var result = new List<PointData>(points.Count);
            foreach (var q in points)
            {
                if (q.IsNone)
                {
                    result.Add(PointData.None());
                    continue;
                }

                int tx, ty;
                Symmetry.Transform(q.x, q.y, size, symmetry, out tx, out ty);
                result.Add(new PointData(tx, ty));
            }

            return result;
        }

        private static LifeDeathProblem Copy(LifeDeathProblem s)
        {
            var p = new LifeDeathProblem
            {
                id = s.id,
                size = s.size,
                window = new LifeDeathWindow { x = s.window.x, y = s.window.y, width = s.window.width, height = s.window.height },
                defender = s.defender,
                answer = s.answer,
                blackFirst = CopyLine(s.blackFirst),
                whiteFirst = CopyLine(s.whiteFirst),
                blackFirstTries = CopyLines(s.blackFirstTries, "Black"),
                whiteFirstTries = CopyLines(s.whiteFirstTries, "White"),
                stats = new LifeDeathStats
                {
                    regionSize = s.stats.regionSize,
                    emptyPoints = s.stats.emptyPoints,
                    blackStones = s.stats.blackStones,
                    whiteStones = s.stats.whiteStones,
                    nodes = s.stats.nodes,
                    blackFirstGoodMoves = s.stats.blackFirstGoodMoves,
                    whiteFirstGoodMoves = s.stats.whiteFirstGoodMoves,
                    blackFirstGoodReplies = s.stats.blackFirstGoodReplies,
                    whiteFirstGoodReplies = s.stats.whiteFirstGoodReplies,
                },
            };
            p.board.AddRange(s.board);
            p.region.AddRange(CopyPoints(s.region));
            p.tags.AddRange(s.tags);
            return p;
        }

        private static List<PointData> CopyPoints(List<PointData> points)
        {
            var result = new List<PointData>(points.Count);
            foreach (var q in points)
            {
                result.Add(new PointData(q.x, q.y));
            }

            return result;
        }

        private static LifeDeathLine CopyLine(LifeDeathLine s)
        {
            var line = new LifeDeathLine { first = s.first, result = s.result, best = s.best };
            line.moves.AddRange(CopyPoints(s.moves));
            line.tenuki.AddRange(s.tenuki);
            foreach (var eye in s.eyes)
            {
                var e = new LifeDeathEye();
                e.points.AddRange(CopyPoints(eye.points));
                line.eyes.Add(e);
            }

            return line;
        }
    }
}
