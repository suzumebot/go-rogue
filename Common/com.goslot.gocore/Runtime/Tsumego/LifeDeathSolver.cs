using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    /// <summary>黒の石（守る側）の結末。黒にとって良い順に大きい。</summary>
    public enum LifeStatus : byte
    {
        Dead = 0,
        Seki = 1,
        Alive = 2,
    }

    /// <summary>コウを取ってよい側。結論がコウに左右されないかを調べるために、規則を変えて何度か読む。</summary>
    public enum KoCapture : byte
    {
        /// <summary>どちらもコウを取れない（コウを取る手を打てない手とする）。</summary>
        None = 0,
        /// <summary>黒だけがコウを取れる。</summary>
        BlackOnly = 1,
        /// <summary>白だけがコウを取れる。</summary>
        WhiteOnly = 2,
    }

    public sealed class LifeDeathOptions
    {
        /// <summary>読む手数の上限（パスを含む）。超えたら読み切れなかったとする。</summary>
        public int MaxDepth = 300;

        /// <summary>1回の読み（Solve）で調べる局面の数の上限。超えたら読み切れなかったとする。</summary>
        public int MaxNodes = 3000000;

        /// <summary>手順の後半（決着の後、取り切る・二眼を作るまで）で調べる局面の数の上限。</summary>
        public int MaxFinishNodes = 200000;

        /// <summary>手順の後半の手数の上限（パスを含む）。</summary>
        public int MaxFinishDepth = 30;

        /// <summary>眼として印を出す場所の大きさ（空点の数）の上限。</summary>
        public int MaxEyeSize = 6;
    }

    /// <summary>
    /// 生死の読み切り。黒の一団（守る側）が活きるか、死ぬか、セキになるかを、最善の手順で読む。
    ///
    /// 前提:
    /// - 打てるのは「領域」（region）の空点だけ。領域の外にある白石は外壁で、取られない
    ///   （外壁の連は、領域の外に呼吸点を持っていなければならない。Setup で確かめる）
    /// - 領域の中の白石は取られうる（眼の中に打ち込まれた石など）
    ///
    /// 結末の判定:
    /// - 領域の中の黒石がなくなった → 死（Dead）
    /// - 領域の中の黒の連が無条件活き（Benson。相手の石を含む領域も眼として数える）になった → 活き（Alive）
    /// - パスが続いて終わった時に、どちらでもない → セキ（Seki）
    ///   （白は殺せるなら打つので、白がパスを選んだ時は殺せない。黒は無条件活きにできるなら打つので、黒がパスを選んだ時は活ききれない）
    ///
    /// 同じ盤面の繰り返しは打てない手とする（今の手順の中で同じ盤面になる手。ポジショナルスーパーコウ）。
    /// 読んだ結果は盤面ごとに覚える（置換表）。繰り返しの禁止は手順によって変わるため、ごくまれに置換表の結果が厳密でないことがある
    /// （コウを取れない規則で読むので、実際にはほぼ起きない）。
    /// </summary>
    public sealed class LifeDeathSolver
    {
        public const int Pass = -1;

        private readonly int _size;
        private readonly int _area;
        private readonly LifeDeathOptions _options;
        private readonly UnconditionalLife _life;
        private readonly bool[] _alive;
        private readonly int[] _mark;
        private readonly int[] _stack;
        private readonly int[] _component;
        private readonly bool[] _closed;
        private int _componentCount;
        private int _markGeneration;
        private readonly Dictionary<ulong, int> _finishDistance = new Dictionary<ulong, int>();
        private long _finishNodes;
        private readonly ulong[] _zobristBlack;
        private readonly ulong[] _zobristWhite;
        private readonly ulong[] _zobristKo;
        private readonly ulong _zobristWhiteToMove;
        private readonly ulong _zobristAfterPass;
        private readonly List<Board> _boards = new List<Board>();
        private readonly HashSet<ulong> _path = new HashSet<ulong>();
        private readonly Dictionary<ulong, LifeStatus> _table = new Dictionary<ulong, LifeStatus>();
        private readonly Dictionary<ulong, int> _distance = new Dictionary<ulong, int>();

        private Board _root;
        private int[] _region = new int[0];
        private bool[] _inRegion;
        private KoCapture _ko;
        private long _nodes;
        private bool _aborted;

        public LifeDeathSolver(int size, LifeDeathOptions options)
        {
            _size = size;
            _area = size * size;
            _options = options ?? new LifeDeathOptions();
            _life = new UnconditionalLife(size);
            _alive = new bool[_area];
            _mark = new int[_area];
            _stack = new int[_area];
            _component = new int[_area];
            _closed = new bool[_area];
            _inRegion = new bool[_area];
            _zobristBlack = new ulong[_area];
            _zobristWhite = new ulong[_area];
            _zobristKo = new ulong[_area];

            ulong state = 0x2545F4914F6CDD1DUL ^ (ulong)size;
            for (int i = 0; i < _area; i++)
            {
                _zobristBlack[i] = SplitMix64(ref state);
                _zobristWhite[i] = SplitMix64(ref state);
                _zobristKo[i] = SplitMix64(ref state);
            }

            _zobristWhiteToMove = SplitMix64(ref state);
            _zobristAfterPass = SplitMix64(ref state);
        }

        /// <summary>直前の Solve で調べた局面の数。</summary>
        public long Nodes
        {
            get { return _nodes; }
        }

        /// <summary>直前の Solve が上限（手数・局面数）に達して読み切れなかったか。</summary>
        public bool Aborted
        {
            get { return _aborted; }
        }

        /// <summary>領域の点（Setup で渡したもの）。</summary>
        public IList<int> Region
        {
            get { return _region; }
        }

        /// <summary>
        /// 問題の局面と領域を設定する。前提を満たさなければ false と理由を返す。
        /// region: 打ってよい点（と、取られうる石の点）。黒石はすべて領域の中にあること。
        /// </summary>
        public bool Setup(Board root, IEnumerable<int> region, out string error)
        {
            if (root.Size != _size)
            {
                throw new ArgumentException("盤のサイズが違います。", nameof(root));
            }

            _root = root.Clone();
            _root.Pass(); // コウの制限は持ち込まない
            Array.Clear(_inRegion, 0, _area);
            var list = new List<int>();
            foreach (int p in region)
            {
                if (p >= 0 && p < _area && !_inRegion[p])
                {
                    _inRegion[p] = true;
                    list.Add(p);
                }
            }

            _region = list.ToArray();
            _table.Clear();
            _distance.Clear();

            if (!_root.AllGroupsHaveLiberties())
            {
                error = "呼吸点のない連がある";
                return false;
            }

            int blackInRegion = 0;
            for (int p = 0; p < _area; p++)
            {
                if (_root[p] == Stone.Black)
                {
                    if (!_inRegion[p])
                    {
                        error = "領域の外に黒石がある";
                        return false;
                    }

                    blackInRegion++;
                }
            }

            if (blackInRegion == 0)
            {
                error = "黒石がない";
                return false;
            }

            // 外壁（領域の外の石を含む白の連）は、領域の外に呼吸点を持つこと（取られない前提）
            var group = new List<int>();
            var checkedPoints = new bool[_area];
            for (int p = 0; p < _area; p++)
            {
                if (_root[p] != Stone.White || checkedPoints[p])
                {
                    continue;
                }

                _root.GetGroup(p, group);
                bool isWall = false;
                bool outsideLiberty = false;
                foreach (int q in group)
                {
                    checkedPoints[q] = true;
                    if (!_inRegion[q])
                    {
                        isWall = true;
                    }

                    foreach (int n in _root.Neighbors(q))
                    {
                        if (_root[n] == Stone.Empty && !_inRegion[n])
                        {
                            outsideLiberty = true;
                        }
                    }
                }

                if (isWall && !outsideLiberty)
                {
                    error = "外壁の白の連が、領域の外に呼吸点を持っていない";
                    return false;
                }
            }

            error = null;
            return true;
        }

        /// <summary>最初の局面ですでに結末が決まっているか（決まっていれば status に入れる）。</summary>
        public bool IsDecided(out LifeStatus status)
        {
            return Terminal(_root, out status);
        }

        /// <summary>toMove が先に打った時の結末（最善の手順）。読み切れなければ Aborted が true になる（結果は Seki を返す）。</summary>
        public LifeStatus Solve(Stone toMove, KoCapture ko)
        {
            Prepare(ko);
            var result = Search(_root, toMove, false, 0);
            return _aborted ? LifeStatus.Seki : result;
        }

        /// <summary>
        /// toMove が先に打った時の手順（Pass は -1）。
        /// 前半（決着まで）: 勝つ側はいちばん早く決着する手、負ける側はいちばん長く粘る手（同じ手数なら、相手に打たれると困る点を優先）。
        /// 「決着」は、どちらが次に打っても結末が同じになった局面。
        /// 後半（決着の後）: 結末がはっきり分かる形まで続ける。死には黒石を取り切るまで、活きは二眼（無条件活き）ができるまで。
        /// 勝つ側はいちばん早く仕上げる手、負ける側は意味のある抵抗（石を取る手、眼の場所に打つ手）か、なければパス。
        /// セキで決着した時は、そこで止める。
        /// firstMove を指定すると、1手目をその手に決める（セキに打ち込む手順など）。
        /// 結末は final に入れる。読み切れなければ null。
        /// </summary>
        public List<int> Line(Stone toMove, KoCapture ko, int firstMove, out LifeStatus final)
        {
            if (_ko != ko || _root == null)
            {
                Prepare(ko);
            }

            _aborted = false;
            _nodes = 0;
            _path.Clear();
            var moves = new List<int>();
            var board = _root.Clone();
            var color = toMove;
            bool lastPass = false;
            final = LifeStatus.Seki;
            var finishing = LifeStatus.Seki; // 後半に入ったら、その結末（Alive / Dead）
            _path.Add(BoardHash(board));

            for (int ply = 0; ply < _options.MaxDepth; ply++)
            {
                LifeStatus status;
                if (Terminal(board, out status))
                {
                    final = status;
                    return moves;
                }

                if (finishing == LifeStatus.Seki && ply > 0 && Settled(board, 0, out status))
                {
                    if (status == LifeStatus.Seki)
                    {
                        final = status;
                        return _aborted ? null : moves;
                    }

                    finishing = status; // ここから後半（取り切る・二眼を作る）
                    _finishDistance.Clear();
                    _finishNodes = 0;
                }

                if (_aborted)
                {
                    return null;
                }

                int chosen = ply == 0 && firstMove != -2 ? firstMove
                    : finishing != LifeStatus.Seki ? FinishMove(board, color, lastPass, finishing)
                    : BestMove(board, color, lastPass);
                if (_aborted || chosen == -2)
                {
                    return null;
                }

                moves.Add(chosen);
                if (chosen == Pass)
                {
                    if (lastPass)
                    {
                        final = LifeStatus.Seki;
                        return moves;
                    }

                    board.Pass();
                    lastPass = true;
                }
                else
                {
                    if (!TryPlay(board, color, chosen, board))
                    {
                        return null;
                    }

                    lastPass = false;
                    _path.Add(BoardHash(board));
                }

                color = color.Opponent();
            }

            return null;
        }

        /// <summary>
        /// toMove の、パス以外の打てる手と、その手を打った後の結末（相手の手番から最善）を返す。
        /// セキに打ち込む手を選ぶ時などに使う。
        /// </summary>
        public List<KeyValuePair<int, LifeStatus>> EvaluateFirstMoves(Stone toMove, KoCapture ko)
        {
            return EvaluateMovesAfter(toMove, ko, new int[0]);
        }

        /// <summary>
        /// first から始めて prefix の手（Pass は -1）を打った後、次に打つ側のパス以外の打てる手と、その手を打った後の結末を返す。
        /// 難しさの目安（最善の手がいくつあるか）を数えるのに使う。読み切れなければ null。
        /// </summary>
        public List<KeyValuePair<int, LifeStatus>> EvaluateMovesAfter(Stone first, KoCapture ko, IList<int> prefix)
        {
            Prepare(ko);
            var board = _root.Clone();
            var color = first;
            _path.Add(BoardHash(board));
            foreach (int m in prefix)
            {
                if (m == Pass)
                {
                    board.Pass();
                }
                else
                {
                    if (!TryPlay(board, color, m, board))
                    {
                        return null;
                    }

                    _path.Add(BoardHash(board));
                }

                color = color.Opponent();
            }

            var result = new List<KeyValuePair<int, LifeStatus>>();
            var child = new Board(_size);
            foreach (int p in _region)
            {
                if (!TryPlay(board, color, p, child))
                {
                    continue;
                }

                ulong h = BoardHash(child);
                if (_path.Contains(h))
                {
                    continue;
                }

                _path.Add(h);
                var v = Search(child, color.Opponent(), false, 1);
                _path.Remove(h);
                if (_aborted)
                {
                    return null;
                }

                result.Add(new KeyValuePair<int, LifeStatus>(p, v));
            }

            return result;
        }

        /// <summary>toMove が firstMove を打った後、結末までにかかる手数（短く決める側・長く粘る側の最善）。</summary>
        public int DistanceAfter(Stone toMove, KoCapture ko, int firstMove)
        {
            if (_ko != ko || _root == null)
            {
                Prepare(ko);
            }

            var child = new Board(_size);
            if (!TryPlay(_root, toMove, firstMove, child))
            {
                return int.MaxValue;
            }

            _path.Clear();
            _path.Add(BoardHash(_root));
            _path.Add(BoardHash(child));
            return Distance(child, toMove.Opponent(), false, 1);
        }

        private void Prepare(KoCapture ko)
        {
            if (_ko != ko)
            {
                _table.Clear();
                _distance.Clear();
            }

            _ko = ko;
            _nodes = 0;
            _aborted = false;
            _path.Clear();
        }

        // ---- 読み ----

        private LifeStatus Search(Board board, Stone toMove, bool lastPass, int depth)
        {
            LifeStatus status;
            if (Terminal(board, out status))
            {
                return status;
            }

            ulong key = NodeKey(board, toMove, lastPass);
            if (_table.TryGetValue(key, out status))
            {
                return status;
            }

            if (++_nodes > _options.MaxNodes || depth >= _options.MaxDepth)
            {
                _aborted = true;
                return LifeStatus.Seki;
            }

            var goal = toMove == Stone.Black ? LifeStatus.Alive : LifeStatus.Dead;
            var best = toMove == Stone.Black ? LifeStatus.Dead : LifeStatus.Alive;
            var child = WorkBoard(depth);

            foreach (int p in _region)
            {
                if (!TryPlay(board, toMove, p, child))
                {
                    continue;
                }

                ulong h = BoardHash(child);
                if (_path.Contains(h))
                {
                    continue;
                }

                _path.Add(h);
                var v = Search(child, toMove.Opponent(), false, depth + 1);
                _path.Remove(h);
                if (_aborted)
                {
                    return LifeStatus.Seki;
                }

                if (Better(toMove, v, best))
                {
                    best = v;
                    if (best == goal)
                    {
                        break;
                    }
                }
            }

            if (best != goal)
            {
                var v = PassValue(board, toMove, lastPass, depth, child);
                if (_aborted)
                {
                    return LifeStatus.Seki;
                }

                if (Better(toMove, v, best))
                {
                    best = v;
                }
            }

            _table[key] = best;
            return best;
        }

        private LifeStatus PassValue(Board board, Stone toMove, bool lastPass, int depth, Board child)
        {
            if (lastPass)
            {
                return LifeStatus.Seki;
            }

            child.CopyFrom(board);
            child.Pass();
            return Search(child, toMove.Opponent(), true, depth + 1);
        }

        /// <summary>
        /// 決着（結末が決まる、または、どちらが次に打っても結末が同じになる）までの手数。
        /// 勝つ側（その局面の結末が自分の狙いどおり）は短く、負ける側は長く。
        /// </summary>
        private int Distance(Board board, Stone toMove, bool lastPass, int depth)
        {
            LifeStatus status;
            if (Terminal(board, out status))
            {
                return 0;
            }

            ulong key = NodeKey(board, toMove, lastPass);
            int cached;
            if (_distance.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (depth >= _options.MaxDepth)
            {
                _aborted = true;
                return 0;
            }

            if (Settled(board, depth, out status))
            {
                _distance[key] = 0;
                return 0;
            }

            var value = Search(board, toMove, lastPass, depth);
            bool winning = IsWinning(toMove, value);
            int best = winning ? int.MaxValue : -1;
            bool any = false;
            var child = WorkBoard(depth);

            foreach (int p in _region)
            {
                if (!TryPlay(board, toMove, p, child))
                {
                    continue;
                }

                ulong h = BoardHash(child);
                if (_path.Contains(h))
                {
                    continue;
                }

                _path.Add(h);
                var v = Search(child, toMove.Opponent(), false, depth + 1);
                if (v == value)
                {
                    int d = 1 + Distance(child, toMove.Opponent(), false, depth + 1);
                    any = true;
                    best = winning ? Math.Min(best, d) : Math.Max(best, d);
                }

                _path.Remove(h);
                if (_aborted)
                {
                    return 0;
                }
            }

            if (!any)
            {
                // パスしか最善の手がない
                if (lastPass)
                {
                    best = 1;
                }
                else
                {
                    child.CopyFrom(board);
                    child.Pass();
                    best = 1 + Distance(child, toMove.Opponent(), true, depth + 1);
                }
            }

            _distance[key] = best;
            return best;
        }

        /// <summary>どちらが次に打っても結末が同じか（その結末を status に入れる）。</summary>
        private bool Settled(Board board, int depth, out LifeStatus status)
        {
            var black = Search(board, Stone.Black, false, depth);
            var white = Search(board, Stone.White, false, depth);
            status = black;
            return black == white;
        }

        /// <summary>
        /// 手順を作る時の1手。最善の手のうち、勝つ側は早く決着する手、負ける側は長く粘る手。
        /// 同じ手数なら、相手にその点を打たれた時に困る（結末が悪くなる・決着が遠くなる）点を選ぶ。パスは最後の手段。
        /// </summary>
        private int BestMove(Board board, Stone toMove, bool lastPass)
        {
            var value = Search(board, toMove, lastPass, 0);
            if (_aborted)
            {
                return -2;
            }

            bool winning = IsWinning(toMove, value);
            var candidates = new List<int>();
            int bestDistance = winning ? int.MaxValue : -1;
            var child = new Board(_size);
            foreach (int p in _region)
            {
                if (!TryPlay(board, toMove, p, child))
                {
                    continue;
                }

                ulong h = BoardHash(child);
                if (_path.Contains(h))
                {
                    continue;
                }

                _path.Add(h);
                var v = Search(child, toMove.Opponent(), false, 1);
                if (v == value)
                {
                    int d = Distance(child, toMove.Opponent(), false, 1);
                    if (d == bestDistance)
                    {
                        candidates.Add(p);
                    }
                    else if (winning ? d < bestDistance : d > bestDistance)
                    {
                        bestDistance = d;
                        candidates.Clear();
                        candidates.Add(p);
                    }
                }

                _path.Remove(h);
                if (_aborted)
                {
                    return -2;
                }
            }

            if (candidates.Count == 0)
            {
                return Pass;
            }

            if (candidates.Count == 1)
            {
                return candidates[0];
            }

            int chosen = candidates[0];
            int bestScore = int.MinValue;
            foreach (int p in candidates)
            {
                int score = DenyScore(board, toMove, value, p);
                if (_aborted)
                {
                    return -2;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    chosen = p;
                }
            }

            return chosen;
        }

        /// <summary>相手が先に p に打った時に、toMove がどれだけ困るか（結末が悪くなれば大きく、決着が遠くなるほど大きい）。</summary>
        private int DenyScore(Board board, Stone toMove, LifeStatus value, int p)
        {
            var opponent = toMove.Opponent();
            var after = new Board(_size);
            if (!TryPlay(board, opponent, p, after))
            {
                return 0;
            }

            ulong h = BoardHash(after);
            if (_path.Contains(h))
            {
                return 0;
            }

            _path.Add(h);
            var v = Search(after, toMove, false, 1);
            int score = Better(toMove, value, v) ? 1000 : 0;
            score += Math.Min(999, Distance(after, toMove, false, 1));
            _path.Remove(h);
            return score;
        }

        // ---- 後半（決着の後、取り切る・二眼を作るまで） ----

        /// <summary>後半の1手。勝つ側は仕上げまでの手数が少ない手、負ける側は多い手（同じなら、取る手・眼の場所の手を優先、パスは最後）。</summary>
        private int FinishMove(Board board, Stone toMove, bool lastPass, LifeStatus value)
        {
            bool winner = IsWinner(toMove, value);
            var options = FinishOptions(board, toMove, value, 0);
            if (_aborted)
            {
                return -2;
            }

            int chosen = -2;
            int bestDistance = winner ? int.MaxValue : -1;
            int bestPriority = int.MinValue;
            var child = new Board(_size);
            foreach (int p in options)
            {
                int d;
                int priority = 0;
                if (p == Pass)
                {
                    if (lastPass)
                    {
                        continue;
                    }

                    child.CopyFrom(board);
                    child.Pass();
                    d = 1 + FinishDistance(child, toMove.Opponent(), true, value, 1);
                    priority = -1;
                }
                else
                {
                    TryPlay(board, toMove, p, child);
                    ulong h = BoardHash(child);
                    _path.Add(h);
                    d = 1 + FinishDistance(child, toMove.Opponent(), false, value, 1);
                    _path.Remove(h);
                    priority = MovePriority(board, toMove, p);
                }

                if (_aborted)
                {
                    return -2;
                }

                bool better = winner ? d < bestDistance : d > bestDistance;
                if (better || (d == bestDistance && priority > bestPriority))
                {
                    bestDistance = d;
                    bestPriority = priority;
                    chosen = p;
                }
            }

            return chosen == -2 ? Pass : chosen;
        }

        /// <summary>後半の、仕上げ（取り切る・無条件活き）までの手数。</summary>
        private int FinishDistance(Board board, Stone toMove, bool lastPass, LifeStatus value, int depth)
        {
            LifeStatus status;
            if (Terminal(board, out status))
            {
                return 0;
            }

            ulong key = NodeKey(board, toMove, lastPass);
            int cached;
            if (_finishDistance.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (++_finishNodes > _options.MaxFinishNodes || depth >= _options.MaxFinishDepth)
            {
                _aborted = true;
                return 0;
            }

            bool winner = IsWinner(toMove, value);
            var options = FinishOptions(board, toMove, value, depth);
            if (_aborted)
            {
                return 0;
            }

            int best = winner ? int.MaxValue : -1;
            var child = WorkBoard(depth);
            foreach (int p in options)
            {
                int d;
                if (p == Pass)
                {
                    if (lastPass)
                    {
                        continue; // 続けてパスはしない（勝つ側は必ず打てる手がある前提）
                    }

                    child.CopyFrom(board);
                    child.Pass();
                    d = 1 + FinishDistance(child, toMove.Opponent(), true, value, depth + 1);
                }
                else
                {
                    TryPlay(board, toMove, p, child);
                    ulong h = BoardHash(child);
                    _path.Add(h);
                    d = 1 + FinishDistance(child, toMove.Opponent(), false, value, depth + 1);
                    _path.Remove(h);
                }

                if (_aborted)
                {
                    return 0;
                }

                best = winner ? Math.Min(best, d) : Math.Max(best, d);
            }

            if (best == int.MaxValue || best < 0)
            {
                // 打てる手がない（ふつうは起きない）。仕上げられないので、とても遠いとする
                best = 999;
            }

            _finishDistance[key] = best;
            return best;
        }

        /// <summary>
        /// 後半に考える手。勝つ側: 結末を変えない手すべて（なければパス）。
        /// 負ける側: 石を取る手と、黒に囲まれた場所（眼の場所）に打つ手、それとパス。
        /// </summary>
        private List<int> FinishOptions(Board board, Stone toMove, LifeStatus value, int depth)
        {
            var options = new List<int>();
            bool winner = IsWinner(toMove, value);
            if (!winner)
            {
                MarkClosedAreas(board);
            }

            var child = new Board(_size);
            foreach (int p in _region)
            {
                if (!TryPlay(board, toMove, p, child))
                {
                    continue;
                }

                ulong h = BoardHash(child);
                if (_path.Contains(h))
                {
                    continue;
                }

                if (winner)
                {
                    _path.Add(h);
                    var v = Search(child, toMove.Opponent(), false, depth + 1);
                    _path.Remove(h);
                    if (_aborted)
                    {
                        return options;
                    }

                    if (v == value)
                    {
                        options.Add(p);
                    }
                }
                else if (_closed[p] || CountStones(child, toMove.Opponent()) < CountStones(board, toMove.Opponent()))
                {
                    options.Add(p);
                }
            }

            if (!winner || options.Count == 0)
            {
                options.Add(Pass);
            }

            return options;
        }

        /// <summary>同じ手数の時の好み: たくさん取る手、眼の場所に打つ手の順。</summary>
        private int MovePriority(Board board, Stone toMove, int p)
        {
            var child = new Board(_size);
            child.CopyFrom(board);
            int captured = child.Play(toMove, p).Captured;
            MarkClosedAreas(board);
            return captured * 10 + (_closed[p] ? 1 : 0);
        }

        private int CountStones(Board board, Stone color)
        {
            int count = 0;
            foreach (int p in _region)
            {
                if (board[p] == color)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>toMove にとって、その結末が勝ちか（黒は活き、白は死に）。</summary>
        private static bool IsWinner(Stone toMove, LifeStatus value)
        {
            return toMove == Stone.Black ? value == LifeStatus.Alive : value == LifeStatus.Dead;
        }

        /// <summary>
        /// 黒が無条件活きの時、その眼（活きた連の急所になっている、黒に囲まれた場所）を返す。眼ごとに、その中の空点。
        /// 活きていなければ空。
        /// </summary>
        public List<List<int>> EyesOf(Board board)
        {
            var eyes = new List<List<int>>();
            _life.Compute(board, Stone.Black, false, _alive);
            var regions = new List<List<int>>();
            _life.CollectVitalRegions(regions);
            foreach (var region in regions)
            {
                var points = new List<int>();
                foreach (int p in region)
                {
                    if (board[p] == Stone.Empty)
                    {
                        points.Add(p);
                    }
                }

                if (points.Count > 0 && points.Count <= _options.MaxEyeSize)
                {
                    eyes.Add(points);
                }
            }

            return eyes;
        }

        private static bool IsWinning(Stone toMove, LifeStatus value)
        {
            if (value == LifeStatus.Seki)
            {
                return true;
            }

            return toMove == Stone.Black ? value == LifeStatus.Alive : value == LifeStatus.Dead;
        }

        private static bool Better(Stone toMove, LifeStatus a, LifeStatus b)
        {
            return toMove == Stone.Black ? a > b : a < b;
        }

        /// <summary>結末が決まった局面か。</summary>
        private bool Terminal(Board board, out LifeStatus status)
        {
            bool anyBlack = false;
            foreach (int p in _region)
            {
                if (board[p] == Stone.Black)
                {
                    anyBlack = true;
                    break;
                }
            }

            if (!anyBlack)
            {
                status = LifeStatus.Dead;
                return true;
            }

            // 無条件活きには、黒に囲まれた（領域の外に抜けない）場所が2つ以上いる。なければ重い判定を省く
            if (CountClosedAreas(board) < 2)
            {
                status = LifeStatus.Seki;
                return false;
            }

            _life.Compute(board, Stone.Black, false, _alive);
            foreach (int p in _region)
            {
                if (_alive[p])
                {
                    status = LifeStatus.Alive;
                    return true;
                }
            }

            status = LifeStatus.Seki;
            return false;
        }

        /// <summary>黒石以外の点のつながりのうち、領域の中で閉じているもの（黒石と盤の端だけに囲まれる）の数。</summary>
        private int CountClosedAreas(Board board)
        {
            return MarkClosedAreas(board);
        }

        /// <summary>
        /// 黒石以外の点のつながりのうち、領域の中で閉じているもの（黒石と盤の端だけに囲まれる。眼の場所）の点に _closed を立て、その数を返す。
        /// </summary>
        private int MarkClosedAreas(Board board)
        {
            int generation = ++_markGeneration;
            int closed = 0;
            foreach (int p in _region)
            {
                _closed[p] = false;
            }

            foreach (int start in _region)
            {
                if (board[start] == Stone.Black || _mark[start] == generation)
                {
                    continue;
                }

                bool open = false;
                int top = 0;
                _componentCount = 0;
                _stack[top++] = start;
                _mark[start] = generation;
                _component[_componentCount++] = start;
                while (top > 0)
                {
                    int p = _stack[--top];
                    foreach (int n in board.Neighbors(p))
                    {
                        if (board[n] == Stone.Black || _mark[n] == generation)
                        {
                            continue;
                        }

                        if (!_inRegion[n])
                        {
                            open = true;
                            continue;
                        }

                        _mark[n] = generation;
                        _stack[top++] = n;
                        _component[_componentCount++] = n;
                    }
                }

                if (!open)
                {
                    closed++;
                    for (int i = 0; i < _componentCount; i++)
                    {
                        _closed[_component[i]] = true;
                    }
                }
            }

            return closed;
        }

        /// <summary>board に color が p を打った盤を result に作る（result は board と同じでもよい）。打てなければ false。</summary>
        private bool TryPlay(Board board, Stone color, int p, Board result)
        {
            if (board[p] != Stone.Empty || !board.IsLegal(color, p))
            {
                return false;
            }

            if (!ReferenceEquals(board, result))
            {
                result.CopyFrom(board);
            }

            var saved = ReferenceEquals(board, result) ? board.Clone() : null;
            var r = result.Play(color, p);
            if (!r.IsLegal)
            {
                return false;
            }

            // コウを取る手（取り返しが禁止される形）を、規則で許された側だけが打てる
            if (result.KoPoint >= 0)
            {
                bool allowed = (_ko == KoCapture.BlackOnly && color == Stone.Black)
                               || (_ko == KoCapture.WhiteOnly && color == Stone.White);
                if (!allowed)
                {
                    if (saved != null)
                    {
                        result.CopyFrom(saved);
                    }

                    return false;
                }
            }

            return true;
        }

        private Board WorkBoard(int depth)
        {
            while (_boards.Count <= depth)
            {
                _boards.Add(new Board(_size));
            }

            return _boards[depth];
        }

        private ulong BoardHash(Board board)
        {
            ulong h = 0;
            foreach (int p in _region)
            {
                var s = board[p];
                if (s == Stone.Black)
                {
                    h ^= _zobristBlack[p];
                }
                else if (s == Stone.White)
                {
                    h ^= _zobristWhite[p];
                }
            }

            return h;
        }

        private ulong NodeKey(Board board, Stone toMove, bool lastPass)
        {
            ulong h = BoardHash(board);
            if (toMove == Stone.White)
            {
                h ^= _zobristWhiteToMove;
            }

            if (lastPass)
            {
                h ^= _zobristAfterPass;
            }

            if (board.KoPoint >= 0)
            {
                h ^= _zobristKo[board.KoPoint];
            }

            return h;
        }

        private static ulong SplitMix64(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
