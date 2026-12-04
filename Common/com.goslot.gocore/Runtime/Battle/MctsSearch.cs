using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Battle
{
    public sealed class MctsOptions
    {
        /// <summary>探索の回数（多いほど強い）。</summary>
        public int Iterations = 1000;

        /// <summary>UCT の探索の強さ。</summary>
        public double Exploration = 1.0;

        /// <summary>コミ（白に足す点数）。</summary>
        public double Komi = 0.5;

        /// <summary>プレイアウト（最後まで打つシミュレーション）の手数の上限は 盤の点の数 × この値。</summary>
        public int PlayoutLengthFactor = 3;
    }

    /// <summary>
    /// モンテカルロ木探索。toPlay の番の最善手を探す。
    /// 候補手は「打てる手のうち、自分の眼を埋めない手」。候補がなければパス。
    /// Run を少しずつ呼べば、何フレームかに分けて探索できる。
    /// </summary>
    public sealed class MctsSearch
    {
        private readonly MctsOptions _options;
        private readonly Random _rng;
        private readonly Node _root;
        private readonly Board _playout;
        private readonly List<int> _moves = new List<int>();
        private int _iterations;

        public MctsSearch(Board root, Stone toPlay, MctsOptions options, Random rng)
        {
            _options = options ?? new MctsOptions();
            _rng = rng ?? new Random();
            _root = new Node(null, -1, root.Clone(), toPlay, 0);
            _root.Untried = CandidateMoves(_root.Board, toPlay);
            _playout = new Board(root.Size);
        }

        public bool IsDone
        {
            get { return _iterations >= _options.Iterations; }
        }

        public int IterationsDone
        {
            get { return _iterations; }
        }

        /// <summary>探索を最大 steps 回進める。</summary>
        public void Run(int steps)
        {
            for (int i = 0; i < steps && !IsDone; i++)
            {
                Iterate();
                _iterations++;
            }
        }

        /// <summary>最後まで探索する。</summary>
        public void RunAll()
        {
            Run(int.MaxValue);
        }

        /// <summary>一番多く調べた手（-1 はパス）。</summary>
        public int BestMove()
        {
            Node best = null;
            foreach (var child in _root.Children)
            {
                if (best == null || child.Visits > best.Visits)
                {
                    best = child;
                }
            }

            if (best != null)
            {
                return best.Move;
            }

            return _root.Untried.Count > 0 ? _root.Untried[0] : -1;
        }

        /// <summary>今の局面で toPlay が勝つ見込み（0〜1。探索後に使う）。</summary>
        public double WinRate()
        {
            if (_root.Visits == 0)
            {
                return 0.5;
            }

            // 子ノードの勝ち数は「その手を打った側」から見た値
            double wins = 0;
            int visits = 0;
            foreach (var child in _root.Children)
            {
                wins += child.Wins;
                visits += child.Visits;
            }

            return visits == 0 ? 0.5 : wins / visits;
        }

        /// <summary>打てる手のうち、自分の眼を埋めない手。</summary>
        public static List<int> CandidateMoves(Board board, Stone toPlay)
        {
            var moves = new List<int>();
            for (int i = 0; i < board.Area; i++)
            {
                if (board[i] == Stone.Empty && board.IsLegal(toPlay, i) && !IsOwnEye(board, i, toPlay))
                {
                    moves.Add(i);
                }
            }

            return moves;
        }

        /// <summary>color にとっての眼（上下左右がすべて自分の石で、斜めも概ね自分の石）か。</summary>
        public static bool IsOwnEye(Board board, int point, Stone color)
        {
            var neighbors = board.Neighbors(point);
            for (int i = 0; i < neighbors.Length; i++)
            {
                if (board[neighbors[i]] != color)
                {
                    return false;
                }
            }

            int size = board.Size;
            int x = point % size;
            int y = point / size;
            int opponentDiagonals = 0;
            int diagonals = 0;
            for (int dy = -1; dy <= 1; dy += 2)
            {
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                    {
                        continue;
                    }

                    diagonals++;
                    if (board[ny * size + nx] == color.Opponent())
                    {
                        opponentDiagonals++;
                    }
                }
            }

            // 辺や隅（斜めが4つない）では相手の斜めが1つでもあれば眼ではない。中央では2つ以上で眼ではない
            return diagonals < 4 ? opponentDiagonals == 0 : opponentDiagonals < 2;
        }

        private void Iterate()
        {
            // 選択
            var node = _root;
            while (node.Untried.Count == 0 && node.Children.Count > 0 && !node.IsTerminal)
            {
                node = SelectChild(node);
            }

            // 展開
            if (!node.IsTerminal && node.Untried.Count > 0)
            {
                int index = _rng.Next(node.Untried.Count);
                int move = node.Untried[index];
                node.Untried.RemoveAt(index);
                var board = node.Board.Clone();
                int passes = 0;
                if (move < 0)
                {
                    board.Pass();
                    passes = node.ConsecutivePasses + 1;
                }
                else
                {
                    board.Play(node.ToPlay, move);
                }

                var child = new Node(node, move, board, node.ToPlay.Opponent(), passes);
                if (!child.IsTerminal)
                {
                    child.Untried = CandidateMoves(board, child.ToPlay);
                    if (child.Untried.Count == 0)
                    {
                        child.Untried.Add(-1); // 打つ手がなければパスだけ
                    }
                }

                node.Children.Add(child);
                node = child;
            }

            // プレイアウト
            var winner = node.IsTerminal ? Score(node.Board) : Playout(node.Board, node.ToPlay, node.ConsecutivePasses);

            // 逆伝播（Wins はそのノードの手を打った側から見た勝ち数）
            while (node != null)
            {
                node.Visits++;
                if (node.Parent != null && winner == node.Parent.ToPlay)
                {
                    node.Wins++;
                }

                node = node.Parent;
            }
        }

        private Node SelectChild(Node node)
        {
            Node best = null;
            double bestValue = double.MinValue;
            double logParent = Math.Log(node.Visits + 1);
            foreach (var child in node.Children)
            {
                double value = child.Wins / (child.Visits + 1e-9)
                               + _options.Exploration * Math.Sqrt(logParent / (child.Visits + 1e-9));
                if (value > bestValue)
                {
                    bestValue = value;
                    best = child;
                }
            }

            return best;
        }

        private Stone Playout(Board start, Stone toPlay, int consecutivePasses)
        {
            _playout.CopyFrom(start);
            int limit = start.Area * _options.PlayoutLengthFactor;
            int passes = consecutivePasses;
            var color = toPlay;
            for (int n = 0; n < limit && passes < 2; n++)
            {
                int move = RandomMove(_playout, color);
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

                color = color.Opponent();
            }

            return Score(_playout);
        }

        private int RandomMove(Board board, Stone color)
        {
            _moves.Clear();
            for (int i = 0; i < board.Area; i++)
            {
                if (board[i] == Stone.Empty)
                {
                    _moves.Add(i);
                }
            }

            // ランダムな順に調べ、最初に見つかった「打てて、眼を埋めない手」を打つ
            for (int k = _moves.Count - 1; k >= 0; k--)
            {
                int j = _rng.Next(k + 1);
                int move = _moves[j];
                _moves[j] = _moves[k];
                if (board.IsLegal(color, move) && !IsOwnEye(board, move, color))
                {
                    return move;
                }
            }

            return -1;
        }

        private Stone Score(Board board)
        {
            return AreaScore.Count(board, _options.Komi, null).Winner;
        }

        private sealed class Node
        {
            public readonly Node Parent;
            public readonly int Move;
            public readonly Board Board;
            public readonly Stone ToPlay;
            public readonly int ConsecutivePasses;
            public readonly List<Node> Children = new List<Node>();
            public List<int> Untried = new List<int>();
            public int Visits;
            public double Wins;

            public Node(Node parent, int move, Board board, Stone toPlay, int consecutivePasses)
            {
                Parent = parent;
                Move = move;
                Board = board;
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
