using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    public sealed class CaptureAnalyzerOptions
    {
        /// <summary>獲得目数（取れる最大数）の下限。</summary>
        public int MinReward = 1;

        /// <summary>獲得目数の上限。</summary>
        public int MaxReward = int.MaxValue;

        /// <summary>黒が1手目でいきなり石を取れる問題を除く（1手で解けてしまう問題を避ける）。</summary>
        public bool RejectImmediateCapture = true;

        /// <summary>最大数を取れる1手目が1つだけの問題に限る。</summary>
        public bool RequireUniqueFirst = true;
    }

    public enum RejectReason
    {
        None = 0,
        InvalidPosition,
        NoVulnerableGroup,
        ImmediateCapture,
        NothingToCapture,
        RewardOutOfRange,
        MultipleFirstMoves,
        NoDecoy,
    }

    /// <summary>
    /// 盤面を「白石を取れ！」の問題として分析し、条件に合えば ProblemData を作る。
    /// </summary>
    public sealed class CaptureProblemAnalyzer
    {
        private readonly int _size;
        private readonly CaptureSolver _solver;
        private readonly CaptureAnalyzerOptions _options;
        private readonly List<int> _work = new List<int>();

        public CaptureProblemAnalyzer(int size, CaptureAnalyzerOptions options)
        {
            _size = size;
            _solver = new CaptureSolver(size);
            _options = options ?? new CaptureAnalyzerOptions();
        }

        public CaptureSolver Solver
        {
            get { return _solver; }
        }

        public ProblemData Analyze(Board root, out RejectReason reason)
        {
            if (root.Size != _size)
            {
                throw new ArgumentException("盤のサイズが違います。", nameof(root));
            }

            if (!root.AllGroupsHaveLiberties())
            {
                reason = RejectReason.InvalidPosition;
                return null;
            }

            if (!CaptureSolver.HasVulnerableWhiteGroup(root))
            {
                reason = RejectReason.NoVulnerableGroup;
                return null;
            }

            if (_options.RejectImmediateCapture && _solver.MaxImmediateCapture(root) > 0)
            {
                reason = RejectReason.ImmediateCapture;
                return null;
            }

            var values = _solver.AllFirstMoveValues(root);
            int best = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] > best)
                {
                    best = values[i];
                }
            }

            if (best <= 0)
            {
                reason = RejectReason.NothingToCapture;
                return null;
            }

            if (best < _options.MinReward || best > _options.MaxReward)
            {
                reason = RejectReason.RewardOutOfRange;
                return null;
            }

            int first = -1;
            int bestCount = 0;
            int legalFirst = 0;
            int partial = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] < 0)
                {
                    continue;
                }

                legalFirst++;
                if (values[i] == best)
                {
                    bestCount++;
                    if (first < 0)
                    {
                        first = i;
                    }
                }
                else if (values[i] > 0)
                {
                    partial++;
                }
            }

            if (_options.RequireUniqueFirst && bestCount > 1)
            {
                reason = RejectReason.MultipleFirstMoves;
                return null;
            }

            // 正解手順の白2手目
            var replies = new List<int>();
            _solver.BestReplies(root, first, replies);
            int reply = PickNaturalReply(root, first, replies);

            // 正解の黒3手目（最大数を取れる手をすべて）
            var thirds = new List<int>();
            _solver.BestThirds(root, first, reply, thirds);

            // 誤答時の白の手
            int wrongReply = FindWrongReply(root, first, values, best);
            int wrongReplyAlt = FindWrongReplyAlt(root, first, wrongReply);

            int decoy = FindDecoy(root, first, reply, thirds, wrongReply, wrongReplyAlt, values);
            if (decoy < 0)
            {
                reason = RejectReason.NoDecoy;
                return null;
            }

            var problem = new ProblemData
            {
                type = ProblemTypes.Capture,
                size = _size,
                board = root.ToRows(),
                first = PointData.FromIndex(first, _size),
                reply = PointData.FromIndex(reply, _size),
                wrongReply = PointData.FromIndex(wrongReply, _size),
                wrongReplyAlt = PointData.FromIndex(wrongReplyAlt, _size),
                decoy = PointData.FromIndex(decoy, _size),
                reward = best,
            };

            for (int i = 0; i < thirds.Count; i++)
            {
                problem.thirds.Add(PointData.FromIndex(thirds[i], _size));
            }

            problem.stats.legalFirstMoves = legalFirst;
            problem.stats.partialFirstMoves = partial;
            problem.stats.replyOptions = replies.Count;
            problem.stats.blackStones = root.CountStones(Stone.Black);
            problem.stats.whiteStones = root.CountStones(Stone.White);

            reason = RejectReason.None;
            return problem;
        }

        /// <summary>
        /// 黒が1手目を間違えた時に白が打つ1箇所を選ぶ。
        /// 間違いの1手目すべてに対して、黒が3手目までに取れる石が少なくなる点を選ぶ。
        /// </summary>
        private int FindWrongReply(Board root, int first, int[] values, int best)
        {
            int bestPoint = -1;
            long bestFullCount = long.MaxValue;
            long bestSum = long.MaxValue;
            int bestDistance = int.MaxValue;
            int area = root.Area;

            for (int p = 0; p < area; p++)
            {
                if (root[p] != Stone.Empty)
                {
                    continue;
                }

                long sum = 0;
                long fullCount = 0;
                for (int b1 = 0; b1 < area; b1++)
                {
                    if (values[b1] < 0 || b1 == first || b1 == p)
                    {
                        continue;
                    }

                    int value = _solver.ValueAfterReply(root, b1, p);
                    if (value < 0)
                    {
                        // その間違いの後では白がこの点に打てない
                        value = best + 1;
                    }

                    sum += value;
                    if (value >= best)
                    {
                        fullCount++;
                    }
                }

                // 同じ効果なら、自分からアタリになる点は避け、1手目に近い点を選ぶ
                int distance = Distance(p, first) + (IsSelfAtari(root, p) ? 1000 : 0);
                bool better = fullCount < bestFullCount
                    || (fullCount == bestFullCount && sum < bestSum)
                    || (fullCount == bestFullCount && sum == bestSum && distance < bestDistance);
                if (better)
                {
                    bestPoint = p;
                    bestFullCount = fullCount;
                    bestSum = sum;
                    bestDistance = distance;
                }
            }

            return bestPoint;
        }

        /// <summary>黒が1手目に wrongReply の点へ打った時の白の手。</summary>
        private int FindWrongReplyAlt(Board root, int first, int wrongReply)
        {
            if (wrongReply < 0 || wrongReply == first || !root.IsLegal(Stone.Black, wrongReply))
            {
                return -1;
            }

            _solver.BestReplies(root, wrongReply, _work);
            return PickNaturalReply(root, wrongReply, _work);
        }

        /// <summary>
        /// 絞り込みナビのブラフ。基本は wrongReply、だめなら wrongReplyAlt、
        /// それもだめなら紛らわしい（取れる石が多い）間違いの1手目から選ぶ。
        /// </summary>
        private int FindDecoy(Board root, int first, int reply, List<int> thirds, int wrongReply, int wrongReplyAlt, int[] values)
        {
            if (IsValidDecoy(root, wrongReply, first, reply, thirds))
            {
                return wrongReply;
            }

            if (IsValidDecoy(root, wrongReplyAlt, first, reply, thirds))
            {
                return wrongReplyAlt;
            }

            int bestPoint = -1;
            int bestValue = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < values.Length; i++)
            {
                if (!IsValidDecoy(root, i, first, reply, thirds))
                {
                    continue;
                }

                int distance = Distance(i, first);
                if (values[i] > bestValue || (values[i] == bestValue && distance < bestDistance))
                {
                    bestPoint = i;
                    bestValue = values[i];
                    bestDistance = distance;
                }
            }

            return bestPoint;
        }

        private static bool IsValidDecoy(Board root, int point, int first, int reply, List<int> thirds)
        {
            return point >= 0
                && point != first
                && point != reply
                && !thirds.Contains(point)
                && root.IsLegal(Stone.Black, point);
        }

        /// <summary>
        /// 結果が同じになる白の応手の中から、囲碁として自然な手を選ぶ。
        /// 1. 自分からアタリになる手を避ける
        /// 2. 攻められている白石（呼吸点2以下）につながる手や、黒石を取る手を優先する
        /// 3. 黒の手に接する手（反撃）を優先する。盤上の石と関係ない所には打たない
        /// 4. 打った白石の呼吸点が多い手を優先する
        /// 5. 黒の手に近い手を優先する
        /// </summary>
        private int PickNaturalReply(Board root, int blackMove, List<int> replies)
        {
            var afterBlack = root.Clone();
            if (!afterBlack.Play(Stone.Black, blackMove).IsLegal)
            {
                return PickClosest(replies, blackMove);
            }

            int best = -1;
            long bestKey = long.MaxValue;
            foreach (int w in replies)
            {
                var board = afterBlack.Clone();
                var result = board.Play(Stone.White, w);
                if (!result.IsLegal)
                {
                    continue;
                }

                int liberties = board.CountLiberties(w);
                bool selfAtari = liberties <= 1;
                bool defends = result.Captured > 0 || TouchesThreatenedWhite(afterBlack, w);
                bool contact = Distance(w, blackMove) == 1;
                long key = (selfAtari ? 1L : 0L) * 1000000000000L
                           + (defends ? 0L : 1L) * 1000000000L
                           + (contact ? 0L : 1L) * 1000000L
                           + (100 - Math.Min(liberties, 99)) * 1000L
                           + Distance(w, blackMove);
                if (key < bestKey)
                {
                    bestKey = key;
                    best = w;
                }
            }

            return best >= 0 ? best : PickClosest(replies, blackMove);
        }

        private static bool TouchesThreatenedWhite(Board board, int point)
        {
            var neighbors = board.Neighbors(point);
            for (int i = 0; i < neighbors.Length; i++)
            {
                int n = neighbors[i];
                if (board[n] == Stone.White && board.CountLiberties(n) <= 2)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>白がその点に打つと、自分からアタリ（呼吸点1以下）になるか。</summary>
        private static bool IsSelfAtari(Board board, int point)
        {
            var test = board.Clone();
            if (!test.Play(Stone.White, point).IsLegal)
            {
                return true;
            }

            return test.CountLiberties(point) <= 1;
        }

        private int PickClosest(List<int> points, int target)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                int distance = Distance(points[i], target);
                if (distance < bestDistance)
                {
                    best = points[i];
                    bestDistance = distance;
                }
            }

            return best;
        }

        private int Distance(int a, int b)
        {
            int dx = Math.Abs(a % _size - b % _size);
            int dy = Math.Abs(a / _size - b / _size);
            return dx + dy;
        }
    }
}
