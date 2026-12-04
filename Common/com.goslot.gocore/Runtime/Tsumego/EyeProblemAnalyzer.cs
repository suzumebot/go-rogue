using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    public sealed class EyeAnalyzerOptions
    {
        /// <summary>獲得目数（活かす黒石の数）の下限と上限。</summary>
        public int MinReward = 1;
        public int MaxReward = int.MaxValue;

        /// <summary>白の石を含む領域を眼として数えない（空っぽの眼だけで活きる問題にする）。</summary>
        public bool StrictEyes = true;

        /// <summary>探索する点: 目標の黒石からこの距離（縦横の歩数）以内の空点。それより遠い手はパスと同じとみなす。</summary>
        public int Reach = 2;
    }

    public enum EyeRejectReason
    {
        None = 0,
        InvalidPosition,
        NoTarget,
        AlreadyAlive,
        ImmediateLife,
        CannotLive,
        MultipleFirstMoves,
        ThirdNotNeeded,
        NoKillingReply,
        RewardOutOfRange,
        NoDecoy,
    }

    /// <summary>
    /// 盤面を「二眼を作れ！」の問題として分析する。
    /// 目標の黒石（target）が、黒1手目 → 白2手目 → 黒3手目 のあと無条件活き（UnconditionalLife）になれば成功。
    ///
    /// 条件:
    /// - 最初の局面と、黒1手目だけの局面では活きていない（1手では活きない）
    /// - 白がどう打っても3手目で活きられる1手目が、ちょうど1つ
    /// - 1手目を間違えた時は、白の決まった1手（wrongReply。黒がそこに打った時は wrongReplyAlt）で必ず活きられなくなる
    ///   （ゲーム中に白の手を探さなくてよいように、生成時に保証する）
    /// </summary>
    public sealed class EyeProblemAnalyzer
    {
        private const int Pass = -1;

        private readonly int _size;
        private readonly EyeAnalyzerOptions _options;
        private readonly UnconditionalLife _life;
        private readonly bool[] _alive;
        private readonly Board[] _work;
        private readonly List<int> _moves = new List<int>();
        private readonly List<int> _target = new List<int>();

        public EyeProblemAnalyzer(int size, EyeAnalyzerOptions options)
        {
            _size = size;
            _options = options ?? new EyeAnalyzerOptions();
            _life = new UnconditionalLife(size);
            _alive = new bool[size * size];
            _work = new[] { new Board(size), new Board(size), new Board(size) };
        }

        /// <summary>
        /// target は活かしたい黒石の点（最初の局面の黒石）。全部が無条件活きになれば成功。
        /// </summary>
        public ProblemData Analyze(Board root, IList<int> target, out EyeRejectReason reason)
        {
            if (root.Size != _size)
            {
                throw new ArgumentException("盤のサイズが違います。", nameof(root));
            }

            if (!root.AllGroupsHaveLiberties())
            {
                reason = EyeRejectReason.InvalidPosition;
                return null;
            }

            _target.Clear();
            foreach (int p in target)
            {
                if (root[p] == Stone.Black)
                {
                    _target.Add(p);
                }
            }

            if (_target.Count == 0)
            {
                reason = EyeRejectReason.NoTarget;
                return null;
            }

            if (_target.Count < _options.MinReward || _target.Count > _options.MaxReward)
            {
                reason = EyeRejectReason.RewardOutOfRange;
                return null;
            }

            if (IsAlive(root))
            {
                reason = EyeRejectReason.AlreadyAlive;
                return null;
            }

            CollectMoves(root);

            // 1手目の候補ごとに、白がどう打っても活きられるか
            int first = -2;
            int works = 0;
            int legalFirst = 0;
            foreach (int b1 in _moves)
            {
                var afterB1 = _work[0];
                afterB1.CopyFrom(root);
                if (!PlayOrPass(afterB1, Stone.Black, b1))
                {
                    continue;
                }

                if (b1 != Pass)
                {
                    legalFirst++;
                }

                if (IsAlive(afterB1))
                {
                    reason = EyeRejectReason.ImmediateLife;
                    return null;
                }

                if (LivesAgainstAllReplies(afterB1))
                {
                    works++;
                    first = b1;
                }
            }

            if (works == 0)
            {
                reason = EyeRejectReason.CannotLive;
                return null;
            }

            if (works > 1 || first == Pass)
            {
                reason = EyeRejectReason.MultipleFirstMoves;
                return null;
            }

            // 正解手順の白2手目: 白がパスした時に黒が活きられる点（急所）を奪う手か、活きる3手目を減らす手のうち、
            // 黒の活きる3手目がいちばん少なくなる手（いちばん抵抗する手）。そういう手がなければ、白の2手目に意味がない
            var afterFirst = root.Clone();
            afterFirst.Play(Stone.Black, first);
            var passThirds = new List<int>();
            var afterPass = afterFirst.Clone();
            afterPass.Pass();
            LivingThirds(afterPass, passThirds);
            if (passThirds.Contains(Pass))
            {
                reason = EyeRejectReason.ThirdNotNeeded;
                return null;
            }

            int reply = Pass;
            int fewest = int.MaxValue;
            int bestDistance = int.MaxValue;
            int replyOptions = 0;
            var thirds = new List<int>();
            var candidateThirds = new List<int>();
            foreach (int w in _moves)
            {
                if (w == Pass)
                {
                    continue;
                }

                var afterW = _work[1];
                afterW.CopyFrom(afterFirst);
                if (!PlayOrPass(afterW, Stone.White, w))
                {
                    continue;
                }

                LivingThirds(afterW, candidateThirds);
                bool meaningful = passThirds.Contains(w) || candidateThirds.Count < passThirds.Count;
                if (!meaningful || candidateThirds.Contains(Pass))
                {
                    continue;
                }

                int count = candidateThirds.Count;
                int distance = NearestTarget(w);
                if (count < fewest || (count == fewest && distance < bestDistance))
                {
                    if (count < fewest)
                    {
                        replyOptions = 0;
                    }

                    fewest = count;
                    bestDistance = distance;
                    reply = w;
                    thirds.Clear();
                    thirds.AddRange(candidateThirds);
                }

                if (count == fewest)
                {
                    replyOptions++;
                }
            }

            if (reply == Pass)
            {
                reason = EyeRejectReason.ThirdNotNeeded;
                return null;
            }

            // 誤答時の白の手: すべての間違いの1手目に対して活きられなくする1点
            int wrongReply = FindKillingReply(root, first, -3);
            if (wrongReply == -3)
            {
                reason = EyeRejectReason.NoKillingReply;
                return null;
            }

            int wrongReplyAlt = Pass;
            if (wrongReply != Pass && root.IsLegal(Stone.Black, wrongReply))
            {
                // 黒が wrongReply の点に打った時の白の手
                var afterWrong = root.Clone();
                afterWrong.Play(Stone.Black, wrongReply);
                wrongReplyAlt = KillingMove(afterWrong);
                if (wrongReplyAlt == -3)
                {
                    reason = EyeRejectReason.NoKillingReply;
                    return null;
                }
            }

            int decoy = FindDecoy(root, first, thirds);
            if (decoy < 0)
            {
                reason = EyeRejectReason.NoDecoy;
                return null;
            }

            var problem = new ProblemData
            {
                type = ProblemTypes.MakeTwoEyes,
                size = _size,
                board = root.ToRows(),
                first = PointData.FromIndex(first, _size),
                reply = PointData.FromIndex(reply, _size),
                wrongReply = PointData.FromIndex(wrongReply, _size),
                wrongReplyAlt = PointData.FromIndex(wrongReplyAlt, _size),
                decoy = PointData.FromIndex(decoy, _size),
                reward = _target.Count,
            };

            foreach (int t in thirds)
            {
                problem.thirds.Add(PointData.FromIndex(t, _size));
            }

            problem.stats.legalFirstMoves = legalFirst;
            problem.stats.replyOptions = replyOptions;
            problem.stats.blackStones = root.CountStones(Stone.Black);
            problem.stats.whiteStones = root.CountStones(Stone.White);
            reason = EyeRejectReason.None;
            return problem;
        }

        /// <summary>目標の黒石がすべて盤上に残り、無条件活きか。</summary>
        public bool IsAlive(Board board)
        {
            _life.Compute(board, Stone.Black, _options.StrictEyes, _alive);
            foreach (int p in _target)
            {
                if (!_alive[p])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>探索する手: 目標の黒石の近くの空点と、パス（遠くの手の代わり）。</summary>
        private void CollectMoves(Board root)
        {
            _moves.Clear();
            _moves.Add(Pass);
            for (int p = 0; p < root.Area; p++)
            {
                if (root[p] != Stone.Empty)
                {
                    continue;
                }

                foreach (int t in _target)
                {
                    if (Distance(p, t) <= _options.Reach)
                    {
                        _moves.Add(p);
                        break;
                    }
                }
            }
        }

        private static bool PlayOrPass(Board board, Stone color, int move)
        {
            if (move == Pass)
            {
                board.Pass();
                return true;
            }

            return board.IsLegal(color, move) && board.Play(color, move).IsLegal;
        }

        /// <summary>黒1手目のあと、白がどう打っても黒3手目で活きられるか。</summary>
        private bool LivesAgainstAllReplies(Board afterB1)
        {
            foreach (int w in _moves)
            {
                var afterW = _work[1];
                afterW.CopyFrom(afterB1);
                if (!PlayOrPass(afterW, Stone.White, w))
                {
                    continue;
                }

                if (!CanLive(afterW))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>黒が1手打って活きられるか（パスで活きている場合も含む）。</summary>
        private bool CanLive(Board afterW)
        {
            foreach (int b in _moves)
            {
                var afterB3 = _work[2];
                afterB3.CopyFrom(afterW);
                if (PlayOrPass(afterB3, Stone.Black, b) && IsAlive(afterB3))
                {
                    return true;
                }
            }

            return false;
        }

        private void LivingThirds(Board afterW, List<int> result)
        {
            result.Clear();
            foreach (int b in _moves)
            {
                var afterB3 = _work[2];
                afterB3.CopyFrom(afterW);
                if (PlayOrPass(afterB3, Stone.Black, b) && IsAlive(afterB3))
                {
                    result.Add(b);
                }
            }
        }

        /// <summary>この局面で白が打つと、黒が次の1手で活きられなくなる手（なければ -3）。</summary>
        private int KillingMove(Board afterB1)
        {
            int best = -3;
            int bestDistance = int.MaxValue;
            foreach (int w in _moves)
            {
                var afterW = _work[1];
                afterW.CopyFrom(afterB1);
                if (!PlayOrPass(afterW, Stone.White, w) || CanLive(afterW))
                {
                    continue;
                }

                int distance = w == Pass ? int.MaxValue - 1 : NearestTarget(w);
                if (distance < bestDistance)
                {
                    best = w;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// 正解以外のすべての1手目（パス・遠くの手を含む）に対して、黒を活きられなくする白の1点。
        /// 黒がその点自体に打った場合は除く（wrongReplyAlt で扱う）。見つからなければ fail を返す。
        /// </summary>
        private int FindKillingReply(Board root, int first, int fail)
        {
            int best = fail;
            int bestDistance = int.MaxValue;
            foreach (int w in _moves)
            {
                if (w == Pass)
                {
                    continue;
                }

                bool killsAll = true;
                foreach (int b1 in _moves)
                {
                    if (b1 == first || b1 == w)
                    {
                        continue;
                    }

                    var afterB1 = _work[0];
                    afterB1.CopyFrom(root);
                    if (!PlayOrPass(afterB1, Stone.Black, b1))
                    {
                        continue;
                    }

                    var afterW = _work[1];
                    afterW.CopyFrom(afterB1);
                    if (!PlayOrPass(afterW, Stone.White, w))
                    {
                        // 白がその点に打てない（黒の1手目で塞がれた等）なら、この方法では保証できない
                        killsAll = false;
                        break;
                    }

                    if (CanLive(afterW))
                    {
                        killsAll = false;
                        break;
                    }
                }

                if (!killsAll)
                {
                    continue;
                }

                int distance = NearestTarget(w);
                if (distance < bestDistance)
                {
                    best = w;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>絞り込みナビのブラフ: 1手目の近くの、正解でも3手目でもない空点。</summary>
        private int FindDecoy(Board root, int first, List<int> thirds)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            foreach (int p in _moves)
            {
                if (p == Pass || p == first || thirds.Contains(p) || !root.IsLegal(Stone.Black, p))
                {
                    continue;
                }

                int distance = Distance(p, first);
                if (distance < bestDistance)
                {
                    best = p;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private int NearestTarget(int p)
        {
            int best = int.MaxValue;
            foreach (int t in _target)
            {
                best = Math.Min(best, Distance(p, t));
            }

            return best;
        }

        private int Distance(int a, int b)
        {
            return Math.Abs(a % _size - b % _size) + Math.Abs(a / _size - b / _size);
        }
    }
}
