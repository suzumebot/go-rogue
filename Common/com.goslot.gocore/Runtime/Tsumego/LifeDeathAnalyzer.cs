using System;
using System.Collections.Generic;
using System.Linq;

namespace GoSlot.GoCore.Tsumego
{
    public enum LifeDeathReject
    {
        None = 0,
        /// <summary>前提を満たさない局面（外壁が取られうる、など）。</summary>
        InvalidPosition,
        /// <summary>最初からもう活き・死にが決まっている。</summary>
        AlreadyDecided,
        /// <summary>手数・局面数の上限までに読み切れなかった。</summary>
        Aborted,
        /// <summary>コウを取れる側によって結論が変わる。</summary>
        KoDependent,
        /// <summary>黒先・白先の結論の組み合わせが4択のどれにも当てはまらない（黒先活き・白先セキなど）。</summary>
        Mixed,
        /// <summary>セキだが、先に打つと負ける手順（打ち込んで取られる手）がない。</summary>
        SekiNoDemo,
        /// <summary>先に打つ側の1手目がパスになる（打つ意味のある手がない）。</summary>
        FirstMoveIsPass,
        /// <summary>手順が長すぎる（後半の取り切り・二眼まで含めて）。</summary>
        LineTooLong,
        /// <summary>手順を作れなかった、または手順の結末が読みの結論と合わない。</summary>
        LineFailed,
    }

    /// <summary>
    /// 盤面を「生死判断」（4択）の問題として分析する。
    /// 黒先・白先それぞれの結論を、コウを取れる側を変えた3通りの規則（どちらも取れない／黒だけ／白だけ）で読み、
    /// どれでも同じ結論になる（コウに左右されない）ものだけを問題にする。
    ///
    /// 答え:
    /// - 黒先活き・白先死に → 先に打ったほうが勝つ
    /// - 黒先活き・白先活き → 黒の勝ち
    /// - 黒先死に・白先死に → 白の勝ち
    /// - 黒先セキ・白先セキ → セキ（先に打ったほうが負ける）
    ///
    /// 手順（リプレイ）:
    /// - 勝つ側はいちばん早く決める手、負ける側はいちばん長く粘る手（LifeDeathSolver.Line）
    /// - 決着の後も、死には黒石を取り切るまで、活きは二眼ができるまで続ける。活きで終わる手順には、眼の点（eyes）を記録する
    /// - 手順の途中のパスは、詰碁の外（領域にも外壁にも接しない空点）への手抜きにする（tenuki に手の番号を記録）
    /// - 「自分で打ってみる」用に、黒先・白先それぞれ、打てる1手目すべての手順も作る（blackFirstTries・whiteFirstTries。最善の手に best）
    /// - セキは、先に打つ側があえて打ち込んで負ける手順（打ち込んだ後の結末が、打ち込んだ側の負けになる手のうち、いちばん早く決まる手）
    /// </summary>
    public sealed class LifeDeathAnalyzer
    {
        private static readonly KoCapture[] KoRules = { KoCapture.BlackOnly, KoCapture.WhiteOnly, KoCapture.None };

        private readonly int _size;
        private readonly LifeDeathSolver _solver;
        private readonly int _maxLineLength;

        public LifeDeathAnalyzer(int size, LifeDeathOptions options, int maxLineLength)
        {
            _size = size;
            _solver = new LifeDeathSolver(size, options);
            _maxLineLength = maxLineLength;
        }

        public LifeDeathSolver Solver
        {
            get { return _solver; }
        }

        /// <summary>
        /// 直前の Analyze の、記録の手順（黒先・白先）だけで決めた見せる部分の広さ（幅×高さ）。
        /// 問題の window は1手目ごとの手順の手抜きも入れて広がることがあるので、問題を選ぶ時の広さの判定にはこちらを使う。
        /// </summary>
        public int MainWindowArea { get; private set; }

        /// <summary>直前の Analyze で読んだ局面の数。</summary>
        public long Nodes { get; private set; }

        public LifeDeathProblem Analyze(Board root, IList<int> region, out LifeDeathReject reason)
        {
            Nodes = 0;
            string error;
            if (!_solver.Setup(root, region, out error))
            {
                reason = LifeDeathReject.InvalidPosition;
                return null;
            }

            LifeStatus decided;
            if (_solver.IsDecided(out decided))
            {
                reason = LifeDeathReject.AlreadyDecided;
                return null;
            }

            var blackFirst = new LifeStatus[KoRules.Length];
            var whiteFirst = new LifeStatus[KoRules.Length];
            for (int i = 0; i < KoRules.Length; i++)
            {
                blackFirst[i] = _solver.Solve(Stone.Black, KoRules[i]);
                Nodes += _solver.Nodes;
                if (_solver.Aborted)
                {
                    reason = LifeDeathReject.Aborted;
                    return null;
                }

                whiteFirst[i] = _solver.Solve(Stone.White, KoRules[i]);
                Nodes += _solver.Nodes;
                if (_solver.Aborted)
                {
                    reason = LifeDeathReject.Aborted;
                    return null;
                }

                if (blackFirst[i] != blackFirst[0] || whiteFirst[i] != whiteFirst[0])
                {
                    reason = LifeDeathReject.KoDependent;
                    return null;
                }
            }

            var b = blackFirst[0];
            var w = whiteFirst[0];
            string answer;
            if (b == LifeStatus.Alive && w == LifeStatus.Dead)
            {
                answer = LifeDeathAnswers.FirstWins;
            }
            else if (b == LifeStatus.Alive && w == LifeStatus.Alive)
            {
                answer = LifeDeathAnswers.BlackWins;
            }
            else if (b == LifeStatus.Dead && w == LifeStatus.Dead)
            {
                answer = LifeDeathAnswers.WhiteWins;
            }
            else if (b == LifeStatus.Seki && w == LifeStatus.Seki)
            {
                answer = LifeDeathAnswers.Seki;
            }
            else
            {
                reason = LifeDeathReject.Mixed;
                return null;
            }

            // 手順はコウを取れない規則で作る（どの規則でも結論は同じなので、コウを取らない手順を見せる）
            const KoCapture ko = KoCapture.None;
            int blackStart = -2;
            int whiteStart = -2;
            if (answer == LifeDeathAnswers.Seki)
            {
                blackStart = LosingMove(Stone.Black, ko, LifeStatus.Dead);
                whiteStart = LosingMove(Stone.White, ko, LifeStatus.Alive);
                if (blackStart == -2 || whiteStart == -2)
                {
                    reason = _solver.Aborted ? LifeDeathReject.Aborted : LifeDeathReject.SekiNoDemo;
                    return null;
                }
            }

            bool seki = answer == LifeDeathAnswers.Seki;
            LifeStatus blackFinal;
            var blackLine = _solver.Line(Stone.Black, ko, blackStart, out blackFinal);
            LifeStatus whiteFinal;
            var whiteLine = _solver.Line(Stone.White, ko, whiteStart, out whiteFinal);
            if (blackLine == null || whiteLine == null)
            {
                reason = LifeDeathReject.LineFailed;
                return null;
            }

            // 手順の結末が読みの結論と合っているか（セキは、打ち込んだ側の負け）
            var blackExpected = seki ? LifeStatus.Dead : b;
            var whiteExpected = seki ? LifeStatus.Alive : w;
            if (blackFinal != blackExpected || whiteFinal != whiteExpected)
            {
                reason = LifeDeathReject.LineFailed;
                return null;
            }

            if (blackLine.Count == 0 || whiteLine.Count == 0
                || blackLine[0] == LifeDeathSolver.Pass || whiteLine[0] == LifeDeathSolver.Pass)
            {
                reason = LifeDeathReject.FirstMoveIsPass;
                return null;
            }

            // 難しさの目安: 最善の1手目の数と、手順の1手目のあとに最善を保てる2手目の数
            int blackGood = CountGood(Stone.Black, ko, new int[0], seki ? LifeStatus.Seki : b);
            int whiteGood = CountGood(Stone.White, ko, new int[0], seki ? LifeStatus.Seki : w);
            int blackReplies = blackLine.Count < 2 ? 0 : CountGood(Stone.Black, ko, new[] { blackLine[0] }, blackFinal);
            int whiteReplies = whiteLine.Count < 2 ? 0 : CountGood(Stone.White, ko, new[] { whiteLine[0] }, whiteFinal);
            if (blackGood < 0 || whiteGood < 0 || blackReplies < 0 || whiteReplies < 0)
            {
                reason = LifeDeathReject.Aborted;
                return null;
            }

            // 1手目ごとの手順（「自分で打ってみる」用）。読み切れない手があれば、その手は入れない（TriesFailed に数える）
            var blackTries = Tries(Stone.Black, ko, seki ? LifeStatus.Seki : b);
            var whiteTries = Tries(Stone.White, ko, seki ? LifeStatus.Seki : w);
            if (blackTries == null || whiteTries == null)
            {
                reason = LifeDeathReject.Aborted;
                return null;
            }

            // パスは「詰碁の外への手抜き」にする（再生のリズムを保つ）。手抜きの石は、領域にも外壁にも接しない空点に置く
            var tenukiPoints = TenukiCandidates(root);
            var blackTenuki = new List<int>();
            var whiteTenuki = new List<int>();
            if (!ReplacePasses(blackLine, tenukiPoints, blackTenuki) || !ReplacePasses(whiteLine, tenukiPoints, whiteTenuki))
            {
                reason = LifeDeathReject.LineFailed;
                return null;
            }

            var shown = new List<int>(blackTenuki.Select(i => blackLine[i]));
            shown.AddRange(whiteTenuki.Select(i => whiteLine[i]));

            // 見せる部分は、まず記録の手順（黒先・白先）だけで決める（問題を選ぶ時の広さの判定もこれを使う。0.5.0 と同じ）。
            // 1手目ごとの手順の手抜きは、なるべくその中の空点に置き、足りない時だけ外の空点を使って、見せる部分を広げる
            var mainWindow = WindowOf(root, _solver.Region, shown);
            MainWindowArea = mainWindow.width * mainWindow.height;
            var inside = new List<int>();
            var outside = new List<int>();
            foreach (int p in tenukiPoints)
            {
                int x = root.X(p);
                int y = root.Y(p);
                bool inWindow = x >= mainWindow.x && x < mainWindow.x + mainWindow.width && y >= mainWindow.y && y < mainWindow.y + mainWindow.height;
                (inWindow ? inside : outside).Add(p);
            }

            var tryTenukiPoints = new List<int>(inside);
            tryTenukiPoints.AddRange(outside);
            var tryLines = new List<LifeDeathLine>[] { new List<LifeDeathLine>(), new List<LifeDeathLine>() };
            for (int k = 0; k < 2; k++)
            {
                var color = k == 0 ? Stone.Black : Stone.White;
                foreach (var t in k == 0 ? blackTries : whiteTries)
                {
                    var tenuki = new List<int>();
                    if (!ReplacePasses(t.Moves, tryTenukiPoints, tenuki))
                    {
                        continue;
                    }

                    shown.AddRange(tenuki.Select(i => t.Moves[i]));
                    var line = ToLine(root, color, t.Moves, t.Final, tenuki);
                    line.best = t.Best;
                    tryLines[k].Add(line);
                }
            }

            if (blackLine.Count > _maxLineLength || whiteLine.Count > _maxLineLength)
            {
                reason = LifeDeathReject.LineTooLong;
                return null;
            }

            var problem = new LifeDeathProblem
            {
                size = _size,
                answer = answer,
            };
            problem.board.AddRange(root.ToRows());
            foreach (int p in _solver.Region)
            {
                problem.region.Add(PointData.FromIndex(p, _size));
            }

            problem.window = WindowOf(root, _solver.Region, shown);
            problem.blackFirst = ToLine(root, Stone.Black, blackLine, blackFinal, blackTenuki);
            problem.whiteFirst = ToLine(root, Stone.White, whiteLine, whiteFinal, whiteTenuki);
            problem.blackFirstTries = tryLines[0];
            problem.whiteFirstTries = tryLines[1];

            int empty = 0;
            foreach (int p in _solver.Region)
            {
                if (root[p] == Stone.Empty)
                {
                    empty++;
                }
            }

            problem.stats.regionSize = _solver.Region.Count;
            problem.stats.emptyPoints = empty;
            problem.stats.blackStones = root.CountStones(Stone.Black);
            problem.stats.whiteStones = root.CountStones(Stone.White);
            problem.stats.nodes = Nodes;
            problem.stats.blackFirstGoodMoves = blackGood;
            problem.stats.whiteFirstGoodMoves = whiteGood;
            problem.stats.blackFirstGoodReplies = blackReplies;
            problem.stats.whiteFirstGoodReplies = whiteReplies;

            reason = LifeDeathReject.None;
            return problem;
        }

        private sealed class TryLine
        {
            public List<int> Moves;
            public LifeStatus Final;
            public bool Best;
        }

        /// <summary>
        /// toMove のパス以外の打てる1手目すべてについて、その手から始まる手順（2手目からは Line と同じ決まり）。
        /// best は、結末が最善（optimal）と同じ手。読み切れない手は入れない。全体が読み切れなければ null。
        /// </summary>
        private List<TryLine> Tries(Stone toMove, KoCapture ko, LifeStatus optimal)
        {
            var moves = _solver.EvaluateFirstMoves(toMove, ko);
            if (moves == null)
            {
                return null;
            }

            var result = new List<TryLine>();
            foreach (var m in moves)
            {
                LifeStatus final;
                var line = _solver.Line(toMove, ko, m.Key, out final);
                if (line == null || line.Count == 0 || final != m.Value)
                {
                    TriesFailed++;
                    continue;
                }

                result.Add(new TryLine { Moves = line, Final = final, Best = m.Value == optimal });
            }

            return result;
        }

        /// <summary>1手目ごとの手順のうち、作れなかった（読み切れない・結末が合わない）ものの数（これまでの合計）。</summary>
        public int TriesFailed { get; private set; }

        /// <summary>first から prefix を打った後、次に打つ側の手のうち、結末が value になる手の数。読み切れなければ -1。</summary>
        private int CountGood(Stone first, KoCapture ko, IList<int> prefix, LifeStatus value)
        {
            var moves = _solver.EvaluateMovesAfter(first, ko, prefix);
            if (moves == null)
            {
                return -1;
            }

            int count = 0;
            foreach (var m in moves)
            {
                if (m.Value == value)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>打つと結末が losing になる手のうち、いちばん早く決まる手。なければ -2。</summary>
        private int LosingMove(Stone toMove, KoCapture ko, LifeStatus losing)
        {
            var moves = _solver.EvaluateFirstMoves(toMove, ko);
            if (moves == null)
            {
                return -2;
            }

            int best = -2;
            int bestDistance = int.MaxValue;
            foreach (var m in moves)
            {
                if (m.Value != losing)
                {
                    continue;
                }

                int d = _solver.DistanceAfter(toMove, ko, m.Key);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = m.Key;
                }
            }

            return best;
        }

        private LifeDeathLine ToLine(Board root, Stone first, List<int> moves, LifeStatus final, List<int> tenuki)
        {
            var line = new LifeDeathLine
            {
                first = first == Stone.Black ? "Black" : "White",
                result = LifeDeathResults.From(final),
            };
            line.tenuki.AddRange(tenuki);
            var board = root.Clone();
            var color = first;
            foreach (int m in moves)
            {
                line.moves.Add(PointData.FromIndex(m, _size));
                if (m == LifeDeathSolver.Pass)
                {
                    board.Pass();
                }
                else
                {
                    board.Play(color, m);
                }

                color = color.Opponent();
            }

            // 活きで終わる手順は、最後の局面の眼（二眼）の点を記録する
            if (final == LifeStatus.Alive)
            {
                foreach (var eye in _solver.EyesOf(board))
                {
                    var data = new LifeDeathEye();
                    foreach (int p in eye)
                    {
                        data.points.Add(PointData.FromIndex(p, _size));
                    }

                    line.eyes.Add(data);
                }
            }

            return line;
        }

        /// <summary>
        /// 手抜きの石を置ける点。空点で、縦横の隣がすべて空点（外壁にも、領域にも、ほかの石にも接しない）。
        /// 領域に近い順（同じなら上から、左から）。
        /// </summary>
        private List<int> TenukiCandidates(Board root)
        {
            int area = _size * _size;
            var distance = new int[area];
            for (int i = 0; i < area; i++)
            {
                distance[i] = -1;
            }

            var queue = new Queue<int>();
            foreach (int p in _solver.Region)
            {
                distance[p] = 0;
                queue.Enqueue(p);
            }

            while (queue.Count > 0)
            {
                int p = queue.Dequeue();
                foreach (int n in root.Neighbors(p))
                {
                    if (distance[n] < 0)
                    {
                        distance[n] = distance[p] + 1;
                        queue.Enqueue(n);
                    }
                }
            }

            var result = new List<int>();
            for (int p = 0; p < area; p++)
            {
                if (root[p] != Stone.Empty || distance[p] <= 0)
                {
                    continue;
                }

                bool clear = true;
                foreach (int n in root.Neighbors(p))
                {
                    if (root[n] != Stone.Empty || distance[n] == 0)
                    {
                        clear = false;
                        break;
                    }
                }

                if (clear)
                {
                    result.Add(p);
                }
            }

            result.Sort((a, b) => distance[a] != distance[b] ? distance[a].CompareTo(distance[b]) : a.CompareTo(b));
            return result;
        }

        /// <summary>手順のパスを、手抜きの点（順に使う）に置き換える。置き換えた手の番号を tenuki に入れる。点が足りなければ false。</summary>
        private static bool ReplacePasses(List<int> line, List<int> candidates, List<int> tenuki)
        {
            int next = 0;
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i] != LifeDeathSolver.Pass)
                {
                    continue;
                }

                if (next >= candidates.Count)
                {
                    return false;
                }

                line[i] = candidates[next++];
                tenuki.Add(i);
            }

            return true;
        }

        /// <summary>領域と、それに接する石（外壁）と、手抜きの石（extra）が入る四角。</summary>
        private LifeDeathWindow WindowOf(Board root, IList<int> region, IList<int> extra)
        {
            int minX = _size, minY = _size, maxX = -1, maxY = -1;
            foreach (int p in extra)
            {
                Include(root, p, ref minX, ref minY, ref maxX, ref maxY);
            }

            foreach (int p in region)
            {
                Include(root, p, ref minX, ref minY, ref maxX, ref maxY);
                foreach (int n in root.Neighbors(p))
                {
                    if (root[n] != Stone.Empty)
                    {
                        Include(root, n, ref minX, ref minY, ref maxX, ref maxY);
                    }
                }
            }

            // 1路の余白（盤の端を越えない）
            minX = Math.Max(0, minX - 1);
            minY = Math.Max(0, minY - 1);
            maxX = Math.Min(_size - 1, maxX + 1);
            maxY = Math.Min(_size - 1, maxY + 1);
            return new LifeDeathWindow { x = minX, y = minY, width = maxX - minX + 1, height = maxY - minY + 1 };
        }

        private static void Include(Board board, int p, ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            int x = board.X(p);
            int y = board.Y(p);
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }
    }
}
