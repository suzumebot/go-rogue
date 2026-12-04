using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    /// <summary>
    /// 無条件活き（相手にどう打たれても、自分が一手も打たなくても取られない連）の判定。
    /// Benson のアルゴリズムを使う。
    ///
    /// - 領域: 判定する色の石を含まない点の、つながった集まり（盤の端と判定する色の石で囲まれる）
    /// - 領域が連にとって「急所」: 領域の空点がすべて、その連の呼吸点
    /// - 急所の領域が2つ以上ある連だけを残し、残らなかった連に接する領域を外す、を繰り返す
    ///
    /// strictEyes が true の時は、相手の石を含む領域を眼として数えない（初心者に分かりやすい「空っぽの眼」だけを数える）。
    /// 眼として数える領域が減るだけなので、判定は安全側になる（活きと判定した連は必ず活きている）。
    /// </summary>
    public sealed class UnconditionalLife
    {
        private readonly int _size;
        private readonly int _area;
        private readonly int[] _chainOf;
        private readonly int[] _regionOf;
        private readonly int[] _stack;
        private readonly List<List<int>> _chainPoints = new List<List<int>>();
        private readonly List<RegionInfo> _regions = new List<RegionInfo>();
        private readonly List<bool> _chainAlive = new List<bool>();
        private readonly List<int> _chainVital = new List<int>();

        private sealed class RegionInfo
        {
            public readonly List<int> Points = new List<int>();
            public readonly HashSet<int> Chains = new HashSet<int>();
            public readonly HashSet<int> VitalTo = new HashSet<int>();
            public bool HasOpponent;
            public bool Removed;
        }

        public UnconditionalLife(int size)
        {
            _size = size;
            _area = size * size;
            _chainOf = new int[_area];
            _regionOf = new int[_area];
            _stack = new int[_area];
        }

        /// <summary>
        /// color の石のうち、無条件活きの石に true を入れる（alive は長さ Area 以上）。
        /// </summary>
        public void Compute(Board board, Stone color, bool strictEyes, bool[] alive)
        {
            if (board.Size != _size)
            {
                throw new ArgumentException("盤のサイズが違います。", nameof(board));
            }

            LabelChains(board, color);
            LabelRegions(board, color);

            int chainCount = _chainPoints.Count;
            _chainAlive.Clear();
            _chainVital.Clear();
            for (int c = 0; c < chainCount; c++)
            {
                _chainAlive.Add(true);
                _chainVital.Add(0);
            }

            // どの領域がどの連の急所か
            foreach (var region in _regions)
            {
                region.Removed = strictEyes && region.HasOpponent;
                foreach (int c in region.Chains)
                {
                    if (IsVital(board, region, c))
                    {
                        region.VitalTo.Add(c);
                    }
                }
            }

            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int c = 0; c < chainCount; c++)
                {
                    _chainVital[c] = 0;
                }

                foreach (var region in _regions)
                {
                    if (region.Removed)
                    {
                        continue;
                    }

                    foreach (int c in region.VitalTo)
                    {
                        _chainVital[c]++;
                    }
                }

                for (int c = 0; c < chainCount; c++)
                {
                    if (_chainAlive[c] && _chainVital[c] < 2)
                    {
                        _chainAlive[c] = false;
                        changed = true;
                    }
                }

                foreach (var region in _regions)
                {
                    if (region.Removed)
                    {
                        continue;
                    }

                    foreach (int c in region.Chains)
                    {
                        if (!_chainAlive[c])
                        {
                            region.Removed = true;
                            changed = true;
                            break;
                        }
                    }
                }
            }

            for (int p = 0; p < _area; p++)
            {
                int c = _chainOf[p];
                alive[p] = c >= 0 && _chainAlive[c];
            }
        }

        /// <summary>
        /// Compute のあとに呼ぶ。活きと判定した連の急所になっている、空点だけの小さな領域（眼）の点を eyes に入れる。
        /// maxEyeSize より大きい領域（大きく囲んだ陣地）は眼として扱わない。
        /// </summary>
        public void CollectEyes(int maxEyeSize, List<int> eyes)
        {
            eyes.Clear();
            foreach (var region in _regions)
            {
                if (region.Removed || region.HasOpponent || region.Points.Count > maxEyeSize)
                {
                    continue;
                }

                foreach (int c in region.VitalTo)
                {
                    if (c < _chainAlive.Count && _chainAlive[c])
                    {
                        eyes.AddRange(region.Points);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Compute のあとに呼ぶ。活きと判定した連の急所になっている領域（相手の石を含むものも）を、領域ごとの点の一覧で regions に入れる。
        /// 大きさで絞らないので、大きく囲んだ陣地も入る（使う側で大きさを見て選ぶ）。
        /// </summary>
        public void CollectVitalRegions(List<List<int>> regions)
        {
            regions.Clear();
            foreach (var region in _regions)
            {
                if (region.Removed)
                {
                    continue;
                }

                foreach (int c in region.VitalTo)
                {
                    if (c < _chainAlive.Count && _chainAlive[c])
                    {
                        regions.Add(new List<int>(region.Points));
                        break;
                    }
                }
            }
        }

        private bool IsVital(Board board, RegionInfo region, int chain)
        {
            foreach (int p in region.Points)
            {
                if (board[p] != Stone.Empty)
                {
                    continue;
                }

                bool touches = false;
                foreach (int n in board.Neighbors(p))
                {
                    if (_chainOf[n] == chain)
                    {
                        touches = true;
                        break;
                    }
                }

                if (!touches)
                {
                    return false;
                }
            }

            return true;
        }

        private void LabelChains(Board board, Stone color)
        {
            _chainPoints.Clear();
            for (int p = 0; p < _area; p++)
            {
                _chainOf[p] = -1;
            }

            for (int p = 0; p < _area; p++)
            {
                if (board[p] != color || _chainOf[p] >= 0)
                {
                    continue;
                }

                int id = _chainPoints.Count;
                var points = new List<int>();
                _chainPoints.Add(points);
                int top = 0;
                _stack[top++] = p;
                _chainOf[p] = id;
                while (top > 0)
                {
                    int q = _stack[--top];
                    points.Add(q);
                    foreach (int n in board.Neighbors(q))
                    {
                        if (board[n] == color && _chainOf[n] < 0)
                        {
                            _chainOf[n] = id;
                            _stack[top++] = n;
                        }
                    }
                }
            }
        }

        private void LabelRegions(Board board, Stone color)
        {
            _regions.Clear();
            for (int p = 0; p < _area; p++)
            {
                _regionOf[p] = -1;
            }

            var opponent = color.Opponent();
            for (int p = 0; p < _area; p++)
            {
                if (board[p] == color || _regionOf[p] >= 0)
                {
                    continue;
                }

                int id = _regions.Count;
                var region = new RegionInfo();
                _regions.Add(region);
                int top = 0;
                _stack[top++] = p;
                _regionOf[p] = id;
                while (top > 0)
                {
                    int q = _stack[--top];
                    region.Points.Add(q);
                    if (board[q] == opponent)
                    {
                        region.HasOpponent = true;
                    }

                    foreach (int n in board.Neighbors(q))
                    {
                        if (board[n] == color)
                        {
                            region.Chains.Add(_chainOf[n]);
                        }
                        else if (_regionOf[n] < 0)
                        {
                            _regionOf[n] = id;
                            _stack[top++] = n;
                        }
                    }
                }
            }
        }
    }
}
