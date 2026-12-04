using System;
using System.Collections.Generic;
namespace GoSlot.GoCore.Battle
{
    public sealed class LiveSearchOptions
    {
        /// <summary>探索の回数（多いほど強い）。</summary>
        public int Iterations = 2000;

        /// <summary>UCT の探索の強さ。</summary>
        public double Exploration = 0.3;

        /// <summary>コミ（白に足す点数）。</summary>
        public double Komi = 7.5;

        /// <summary>プレイアウトの手数の上限は 盤の点の数 × この値。</summary>
        public int PlayoutLengthFactor = 2;

        /// <summary>プレイアウトで、直前の手の近くに打つ確率（形が自然になる）。</summary>
        public double LocalRate = 0.6;

        /// <summary>RAVE（同じ手が後で打たれた時の結果も使う）を、どれくらいの回数まで重く見るか。</summary>
        public double RaveEquivalence = 800;

        /// <summary>一番良い手を選ぶ時に「十分に調べた」とみなす、いちばん多く調べた手に対する割合。</summary>
        public double MinVisitShare = 0.5;

        /// <summary>最初に与える「形の良さ」の重み（仮の訪問回数）。</summary>
        public int PriorVisits = 12;
    }

    /// <summary>手ごとの探索の結果。</summary>
    public struct MoveStat
    {
        public int Move;
        public int Visits;

        /// <summary>その手を打った側から見た勝つ見込み（0〜1）。</summary>
        public double WinRate;
    }

    /// <summary>
    /// 自然な形で打つ CPU（モンテカルロ木探索）。GoCore の MctsSearch をもとに、自然な形になるよう手を加えた。
    /// go-reel（ハイパー囲碁スロ！）の最終対局の CPU を go-common 0.2.0 で取り込んだもの（中身は go-reel と同じ）。
    /// - プレイアウト: アタリから逃げる・取れる石を取る・直前の手の近くに打つ・自分からアタリになる手を避ける
    /// - 候補手: 序盤の1・2線や、まわりに石のない1線の手を外す
    /// - forbidden: この探索の根で打たない点（go-reel の最終対局で、黒の三択の印に白が打たないようにするのに使う。省いてよい）
    /// Run を少しずつ呼べば、何フレームかに分けて探索できる。
    /// </summary>
    public sealed class LiveSearch
    {
        private readonly LiveSearchOptions _options;
        private readonly Random _rng;
        private readonly Node _root;
        private readonly Board _playout;
        private readonly int[] _empty;
        private readonly int[] _local = new int[8];
        private readonly List<Node> _path = new List<Node>();
        private readonly List<int> _playoutMoves = new List<int>();
        private readonly List<Stone> _playoutColors = new List<Stone>();
        private readonly bool[] _playedBlack;
        private readonly bool[] _playedWhite;
        private readonly ICollection<int> _forbidden;
        private int _iterations;

        public LiveSearch(Board root, Stone toPlay, LiveSearchOptions options, Random rng, ICollection<int> forbidden = null)
        {
            _options = options ?? new LiveSearchOptions();
            _rng = rng ?? new Random();
            _forbidden = forbidden;
            _root = new Node(null, -1, toPlay, 0) { Board = root.Clone() };
            _playout = new Board(root.Size);
            _empty = new int[root.Area];
            _playedBlack = new bool[root.Area];
            _playedWhite = new bool[root.Area];
            Expand(_root);
        }

        public bool IsDone
        {
            get { return _iterations >= _options.Iterations; }
        }

        public int IterationsDone
        {
            get { return _iterations; }
        }

        public void Run(int steps)
        {
            for (int i = 0; i < steps && !IsDone; i++)
            {
                Iterate();
                _iterations++;
            }
        }

        public void RunAll()
        {
            Run(int.MaxValue);
        }

        /// <summary>一番良い手（-1 はパス）。RootStats の先頭。</summary>
        public int BestMove()
        {
            var best = Ranked();
            return best.Count == 0 ? -1 : best[0].Move;
        }

        /// <summary>今の局面で、手番の側が勝つ見込み（0〜1。一番良い手の見込み）。</summary>
        public double WinRate()
        {
            var best = Ranked();
            return best.Count == 0 || best[0].Visits == 0 ? 0.5 : best[0].Wins / best[0].Visits;
        }

        /// <summary>
        /// 根の手を良い順に並べる: 十分に調べた手（いちばん多く調べた手の MinVisitShare 以上）を勝つ見込みの高い順に、そのあとに残りを調べた回数の順に。
        /// 調べた回数だけで選ぶと、RAVE（同じ点が後で打たれた時の結果）の影響で、今は悪い手（例: 自分からアタリになる手）を選ぶことがあるため（2026-10-29）。
        /// </summary>
        private List<Node> Ranked()
        {
            int max = 0;
            foreach (var child in _root.Children)
            {
                max = Math.Max(max, child.RealVisits);
            }

            double threshold = max * _options.MinVisitShare;
            var enough = new List<Node>();
            var rest = new List<Node>();
            foreach (var child in _root.Children)
            {
                (child.RealVisits >= threshold && child.RealVisits > 0 ? enough : rest).Add(child);
            }

            enough.Sort((a, b) => (b.Wins / b.Visits).CompareTo(a.Wins / a.Visits));
            rest.Sort((a, b) => b.Visits.CompareTo(a.Visits));
            enough.AddRange(rest);
            return enough;
        }

        /// <summary>根の手ごとの結果（良い順。Ranked と同じ並び）。</summary>
        public List<MoveStat> RootStats()
        {
            var list = new List<MoveStat>();
            foreach (var child in Ranked())
            {
                list.Add(new MoveStat
                {
                    Move = child.Move,
                    Visits = child.RealVisits,
                    WinRate = child.Visits == 0 ? 0.0 : child.Wins / child.Visits,
                });
            }

            return list;
        }

        // ---------------------------------------------------------------- 候補手

        /// <summary>
        /// 探索で調べる手。打てて自分の眼を埋めない手のうち、
        /// まわりに石のない1線の手と、序盤（盤の石が少ない時）の2線以下の手を外す。外した結果なくなれば、外さない。
        /// </summary>
        public static List<int> CandidateMoves(Board board, Stone toPlay)
        {
            var all = new List<int>();
            var good = new List<int>();
            int stones = board.CountStones(Stone.Black) + board.CountStones(Stone.White);
            int size = board.Size;
            for (int i = 0; i < board.Area; i++)
            {
                if (board[i] != Stone.Empty || !board.IsLegal(toPlay, i) || MctsSearch.IsOwnEye(board, i, toPlay))
                {
                    continue;
                }

                all.Add(i);
                int line = Line(board, i);
                if (line == 1 && !HasStoneNear(board, i, 1))
                {
                    continue;
                }

                if (stones < size + 3 && line <= 2 && !HasStoneNear(board, i, 1))
                {
                    continue;
                }

                good.Add(i);
            }

            return good.Count > 0 ? good : all;
        }

        /// <summary>何線か（1 が盤の端）。</summary>
        public static int Line(Board board, int point)
        {
            int x = board.X(point);
            int y = board.Y(point);
            int size = board.Size;
            return 1 + Math.Min(Math.Min(x, size - 1 - x), Math.Min(y, size - 1 - y));
        }

        /// <summary>point のまわり（縦横斜めに distance 以内）に石があるか。</summary>
        public static bool HasStoneNear(Board board, int point, int distance)
        {
            int x = board.X(point);
            int y = board.Y(point);
            for (int dy = -distance; dy <= distance; dy++)
            {
                for (int dx = -distance; dx <= distance; dx++)
                {
                    if ((dx != 0 || dy != 0) && board.IsOnBoard(x + dx, y + dy) && board[x + dx, y + dy] != Stone.Empty)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // ---------------------------------------------------------------- 探索

        /// <summary>node の子をすべて作る（盤は選ばれた時に作る）。子には形の良さで仮の勝ち数を与える。</summary>
        private void Expand(Node node)
        {
            node.Children = new List<Node>();
            if (node.IsTerminal)
            {
                return;
            }

            var board = node.Board;
            var moves = CandidateMoves(board, node.ToPlay);
            if (node == _root && _forbidden != null)
            {
                moves.RemoveAll(_forbidden.Contains);
            }

            int stones = board.CountStones(Stone.Black) + board.CountStones(Stone.White);
            foreach (int move in moves)
            {
                var child = new Node(node, move, node.ToPlay.Opponent(), 0);
                double prior = Prior(board, node.ToPlay, move, node.Move, stones);
                child.Visits = _options.PriorVisits;
                child.Wins = _options.PriorVisits * prior;
                node.Children.Add(child);
            }

            // 打つ手がない時（または終盤）のためにパスも入れる。形の良さは低くしておく
            var pass = new Node(node, -1, node.ToPlay.Opponent(), node.ConsecutivePasses + 1);
            pass.Visits = _options.PriorVisits;
            pass.Wins = _options.PriorVisits * (moves.Count == 0 ? 0.5 : 0.1);
            node.Children.Add(pass);
        }

        /// <summary>形の良さ（0〜1、0.5 がふつう）。木の探索の最初の見込みに使う。</summary>
        private static double Prior(Board board, Stone color, int move, int last, int stones)
        {
            double p = 0.5;
            int line = Line(board, move);
            if (stones < board.Size + 3)
            {
                // 序盤: 3・4線（9路では 3〜5線）を好む
                if (line >= 3)
                {
                    p += 0.15;
                }
                else if (line == 1)
                {
                    p -= 0.25;
                }
            }
            else if (line == 1 && !HasStoneNear(board, move, 1))
            {
                p -= 0.2;
            }

            if (last >= 0 && Distance(board, move, last) <= 2)
            {
                p += 0.05;
            }

            if (Captures(board, color, move))
            {
                p += 0.25;
            }
            else if (SelfAtari(board, color, move))
            {
                p -= 0.3;
            }

            // 相手の石がアタリになる手、自分のアタリの石を助ける手
            var neighbors = board.Neighbors(move);
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (board[n] == color && board.CountLiberties(n) == 1 && LibertiesAfter(board, color, move) >= 2)
                {
                    p += 0.2;
                    break;
                }
            }

            return Math.Max(0.05, Math.Min(0.95, p));
        }

        private static int Distance(Board board, int a, int b)
        {
            return Math.Max(Math.Abs(board.X(a) - board.X(b)), Math.Abs(board.Y(a) - board.Y(b)));
        }

        private void Iterate()
        {
            // 選択: 一度も調べていない子に着いたら止まる
            _path.Clear();
            var node = _root;
            _path.Add(node);
            while (!node.IsTerminal)
            {
                if (node.Children == null)
                {
                    Expand(node);
                }

                if (node.Children.Count == 0)
                {
                    break;
                }

                var child = SelectChild(node);
                if (child.Board == null)
                {
                    child.Board = node.Board.Clone();
                    if (child.Move < 0)
                    {
                        child.Board.Pass();
                    }
                    else
                    {
                        child.Board.Play(node.ToPlay, child.Move);
                    }
                }

                node = child;
                _path.Add(node);
                if (child.RealVisits == 0)
                {
                    break;
                }
            }

            // プレイアウト
            _playoutMoves.Clear();
            _playoutColors.Clear();
            Stone winner;
            if (node.IsTerminal)
            {
                winner = AreaScore.Count(node.Board, _options.Komi, null).Winner;
            }
            else
            {
                RunPlayout(node.Board, node.ToPlay, node.ConsecutivePasses, node.Move);
                winner = AreaScore.Count(_playout, _options.Komi, null).Winner;
            }

            // 逆伝播と RAVE: その局面より後に、同じ手番の側が同じ点に打っていれば、その子の RAVE に数える
            Array.Clear(_playedBlack, 0, _playedBlack.Length);
            Array.Clear(_playedWhite, 0, _playedWhite.Length);
            for (int i = 0; i < _playoutMoves.Count; i++)
            {
                int m = _playoutMoves[i];
                if (m >= 0)
                {
                    (_playoutColors[i] == Stone.Black ? _playedBlack : _playedWhite)[m] = true;
                }
            }

            for (int d = _path.Count - 1; d >= 0; d--)
            {
                var n = _path[d];
                n.Visits++;
                n.RealVisits++;
                if (n.Parent != null && winner == n.Parent.ToPlay)
                {
                    n.Wins++;
                }

                if (n.Children != null)
                {
                    var played = n.ToPlay == Stone.Black ? _playedBlack : _playedWhite;
                    bool win = winner == n.ToPlay;
                    foreach (var c in n.Children)
                    {
                        if (c.Move >= 0 && played[c.Move])
                        {
                            c.RaveVisits++;
                            if (win)
                            {
                                c.RaveWins++;
                            }
                        }
                    }
                }

                if (n.Parent != null && n.Move >= 0)
                {
                    (n.Parent.ToPlay == Stone.Black ? _playedBlack : _playedWhite)[n.Move] = true;
                }
            }
        }

        private Node SelectChild(Node node)
        {
            Node best = null;
            double bestValue = double.MinValue;
            double logParent = Math.Log(node.Visits + 1);
            double k = _options.RaveEquivalence;
            foreach (var child in node.Children)
            {
                double q = child.Wins / child.Visits;
                double value = q;
                if (child.RaveVisits > 0)
                {
                    double beta = Math.Sqrt(k / (3.0 * child.Visits + k));
                    value = (1 - beta) * q + beta * (child.RaveWins / child.RaveVisits);
                }

                value += _options.Exploration * Math.Sqrt(logParent / child.Visits);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = child;
                }
            }

            return best;
        }

        /// <summary>
        /// 地の見込み: 今の局面から playouts 回打ち切り、各点が黒（+1）・白（-1）のどちらのものになったかの平均。
        /// 終局の死に石の判定と、地の境目が決まったかの判定に使う。
        /// </summary>
        public double[] Ownership(int playouts)
        {
            var root = _root.Board;
            var own = new double[root.Area];
            var owner = new Stone[root.Area];
            for (int k = 0; k < playouts; k++)
            {
                _playoutMoves.Clear();
                _playoutColors.Clear();
                RunPlayout(root, _root.ToPlay, 0, -1);
                AreaScore.Count(_playout, _options.Komi, owner);
                for (int i = 0; i < own.Length; i++)
                {
                    own[i] += owner[i] == Stone.Black ? 1.0 : owner[i] == Stone.White ? -1.0 : 0.0;
                }
            }

            for (int i = 0; i < own.Length; i++)
            {
                own[i] /= Math.Max(1, playouts);
            }

            return own;
        }

        private Stone Playout(Board start, Stone toPlay, int consecutivePasses, int lastMove)
        {
            RunPlayout(start, toPlay, consecutivePasses, lastMove);
            return AreaScore.Count(_playout, _options.Komi, null).Winner;
        }

        private void RunPlayout(Board start, Stone toPlay, int consecutivePasses, int lastMove)
        {
            _playout.CopyFrom(start);
            int limit = start.Area * _options.PlayoutLengthFactor;
            int passes = consecutivePasses;
            var color = toPlay;
            int last = lastMove;
            for (int n = 0; n < limit && passes < 2; n++)
            {
                int move = PolicyMove(_playout, color, last);
                if (move < 0)
                {
                    _playout.Pass();
                    passes++;
                }
                else
                {
                    _playout.Play(color, move);
                    passes = 0;
                }

                _playoutMoves.Add(move);
                _playoutColors.Add(color);
                last = move;
                color = color.Opponent();
            }
        }

        /// <summary>プレイアウトの1手。</summary>
        private int PolicyMove(Board board, Stone color, int last)
        {
            if (last >= 0)
            {
                int urgent = UrgentMove(board, color, last);
                if (urgent >= 0)
                {
                    return urgent;
                }

                if (_rng.NextDouble() < _options.LocalRate)
                {
                    int local = LocalMove(board, color, last);
                    if (local >= 0)
                    {
                        return local;
                    }
                }
            }

            return RandomMove(board, color);
        }

        /// <summary>直前の手で生まれたアタリへの対応: 相手の石を取る、自分の石を逃がす。</summary>
        private int UrgentMove(Board board, Stone color, int last)
        {
            var opponent = color.Opponent();
            // 直前の手の石がアタリなら取る
            if (board[last] == opponent && board.CountLiberties(last) == 1)
            {
                int lib = OneLiberty(board, last);
                if (lib >= 0 && board.IsLegal(color, lib))
                {
                    return lib;
                }
            }

            // 直前の手の隣の自分の石がアタリなら、逃げる（逃げて呼吸点が2つ以上になる時だけ）
            var neighbors = board.Neighbors(last);
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (board[n] == color && board.CountLiberties(n) == 1)
                {
                    int lib = OneLiberty(board, n);
                    if (lib >= 0 && board.IsLegal(color, lib) && LibertiesAfter(board, color, lib) >= 2)
                    {
                        return lib;
                    }
                }
            }

            return -1;
        }

        private int LocalMove(Board board, Stone color, int last)
        {
            int count = 0;
            int x = board.X(last);
            int y = board.Y(last);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dy == 0) || !board.IsOnBoard(x + dx, y + dy))
                    {
                        continue;
                    }

                    int p = board.Index(x + dx, y + dy);
                    if (board[p] == Stone.Empty)
                    {
                        _local[count++] = p;
                    }
                }
            }

            for (int k = count - 1; k >= 0; k--)
            {
                int j = _rng.Next(k + 1);
                int move = _local[j];
                _local[j] = _local[k];
                if (Playable(board, color, move))
                {
                    return move;
                }
            }

            return -1;
        }

        private int RandomMove(Board board, Stone color)
        {
            int count = 0;
            for (int i = 0; i < board.Area; i++)
            {
                if (board[i] == Stone.Empty)
                {
                    _empty[count++] = i;
                }
            }

            int fallback = -1;
            for (int k = count - 1; k >= 0; k--)
            {
                int j = _rng.Next(k + 1);
                int move = _empty[j];
                _empty[j] = _empty[k];
                if (!board.IsLegal(color, move) || MctsSearch.IsOwnEye(board, move, color))
                {
                    continue;
                }

                if (!SelfAtari(board, color, move))
                {
                    return move;
                }

                if (fallback < 0)
                {
                    fallback = move;
                }
            }

            return fallback;
        }

        /// <summary>打てて、自分の眼を埋めず、自分からアタリにならない手か。</summary>
        private static bool Playable(Board board, Stone color, int move)
        {
            return board.IsLegal(color, move) && !MctsSearch.IsOwnEye(board, move, color) && !SelfAtari(board, color, move);
        }

        /// <summary>打つと自分の石（2子以上）がアタリになるか（相手の石を取る時は除く）。おおまかな判定。</summary>
        private static bool SelfAtari(Board board, Stone color, int move)
        {
            return LibertiesAfter(board, color, move) <= 1 && !Captures(board, color, move) && JoinsGroup(board, color, move);
        }

        private static bool JoinsGroup(Board board, Stone color, int move)
        {
            var neighbors = board.Neighbors(move);
            for (int i = 0; i < neighbors.Length; i++)
            {
                if (board[neighbors[i]] == color)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Captures(Board board, Stone color, int move)
        {
            var opponent = color.Opponent();
            var neighbors = board.Neighbors(move);
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (board[n] == opponent && board.CountLiberties(n) == 1)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>打った後の呼吸点のおおまかな数（つながる連の呼吸点を足す。重なりは数え過ぎる）。</summary>
        private static int LibertiesAfter(Board board, Stone color, int move)
        {
            int libs = 0;
            var neighbors = board.Neighbors(move);
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (board[n] == Stone.Empty)
                {
                    libs++;
                }
                else if (board[n] == color)
                {
                    libs += board.CountLiberties(n) - 1;
                }
            }

            return libs;
        }

        /// <summary>呼吸点が1つの連の、その呼吸点。</summary>
        private static int OneLiberty(Board board, int stone)
        {
            var group = new List<int>();
            board.GetGroup(stone, group);
            foreach (int p in group)
            {
                var neighbors = board.Neighbors(p);
                for (int i = 0; i < neighbors.Length; i++)
                {
                    if (board[neighbors[i]] == Stone.Empty)
                    {
                        return neighbors[i];
                    }
                }
            }

            return -1;
        }

        private sealed class Node
        {
            public readonly Node Parent;
            public readonly int Move;
            public readonly Stone ToPlay;
            public readonly int ConsecutivePasses;

            /// <summary>この局面の盤（選ばれた時に作る）。</summary>
            public Board Board;

            /// <summary>子（初めて調べる時に作る）。</summary>
            public List<Node> Children;

            /// <summary>訪問回数と勝ち数（最初に与えた形の良さの分を含む）。勝ち数は、この手を打った側から見た値。</summary>
            public int Visits;
            public double Wins;

            /// <summary>実際に調べた回数。</summary>
            public int RealVisits;

            public int RaveVisits;
            public double RaveWins;

            public Node(Node parent, int move, Stone toPlay, int consecutivePasses)
            {
                Parent = parent;
                Move = move;
                ToPlay = toPlay;
                ConsecutivePasses = consecutivePasses;
            }

            public bool IsTerminal
            {
                get { return ConsecutivePasses >= 2; }
            }
        }
    }
}
