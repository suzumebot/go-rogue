using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    /// <summary>
    /// 問題から「解くのに関係ない石」を取り除き、必要な石だけの局面にする。
    /// 石を1つ取り除いても、問題として成立し、正解の1手目と獲得目数が変わらなければ、その石は関係ないとみなす。
    /// 取り除ける石がなくなるまで繰り返す。
    /// </summary>
    public sealed class ProblemSimplifier
    {
        private readonly CaptureProblemAnalyzer _analyzer;
        private readonly List<int> _stones = new List<int>();

        public ProblemSimplifier(CaptureProblemAnalyzer analyzer)
        {
            _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
        }

        /// <summary>
        /// 必要な石だけを残した問題を返す。元の盤面が問題として成立しない場合は null。
        /// rng を渡すと、取り除く順番をランダムにする（同じ局面から違う形が得られることがある）。
        /// </summary>
        public ProblemData Simplify(Board root, Random rng)
        {
            RejectReason reason;
            var problem = _analyzer.Analyze(root, out reason);
            if (problem == null)
            {
                return null;
            }

            int size = root.Size;
            int first = problem.first.ToIndex(size);
            int reward = problem.reward;
            var board = root.Clone();

            bool removedAny = true;
            while (removedAny)
            {
                removedAny = false;
                _stones.Clear();
                for (int i = 0; i < board.Area; i++)
                {
                    if (board[i] != Stone.Empty)
                    {
                        _stones.Add(i);
                    }
                }

                if (rng != null)
                {
                    Shuffle(_stones, rng);
                }

                for (int k = 0; k < _stones.Count; k++)
                {
                    int point = _stones[k];
                    var stone = board[point];
                    board.SetStone(point, Stone.Empty);
                    var candidate = _analyzer.Analyze(board, out reason);
                    if (candidate != null
                        && candidate.first.ToIndex(size) == first
                        && candidate.reward == reward)
                    {
                        problem = candidate;
                        removedAny = true;
                    }
                    else
                    {
                        board.SetStone(point, stone);
                    }
                }
            }

            return problem;
        }

        private static void Shuffle(List<int> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
