using System.Collections;
using UnityEngine;

namespace GoRogue.Game
{
    /// <summary>
    /// テスト用：CPU の手を、プレイヤーが代わりに打つモード（2026-12-14 に作者の判断で足した。試作にはない。公開のときにまとめて隠す）。
    /// メニューで切り替える。CPU の番になると自動では打たず、CPU の今の石（①②③の形や効果）の置く前の予告を出して待つ。
    /// 盤を押して置く（スマホは同じ点をもう一度押す）、R で回転、P でパス。置いたあとの処理は、ふつうの CPU の手と同じ。
    /// </summary>
    public sealed partial class GameController
    {
        private bool _cpuManual;           // モードが入っているか（対局をまたいで残る）
        private bool _manualWaiting;       // 今、CPU の手を待っているか
        private int _manualOi;             // CPU の石の向き
        private CpuDecision _manualDecision; // 選んだ手（決まるまで null）

        /// <summary>CPU の手番を、プレイヤーが手を選ぶまで待つ。モードが切れたら CPU が自分で決める。</summary>
        private IEnumerator WaitManualCpu()
        {
            _manualDecision = null;
            _manualOi = 0;
            _touchPending = -1;
            _manualWaiting = true;
            Refresh();
            while (_m != null && !_m.Over && _manualDecision == null && _cpuManual)
            {
                yield return null;
            }

            _manualWaiting = false;
            if (_m != null)
            {
                _m.ManualCpu = _manualDecision;
            }
        }

        /// <summary>CPU の手を待っている間に、盤の点を押した（PC はすぐ置く。スマホは同じ点をもう一度押すと置く）。</summary>
        private void ManualPress(int p, bool mouse)
        {
            if (p < 0)
            {
                return;
            }

            if (mouse || _touchPending == p)
            {
                _touchPending = -1;
                var d = _m.ManualPlace(p, _manualOi);
                if (d == null)
                {
                    var pv = _m.ManualPreview(p, _manualOi);
                    _m.Msg = pv != null && pv.Bad != null ? pv.Bad : "置けない";
                    Refresh();
                    return;
                }

                _manualDecision = d;
                return;
            }

            _touchPending = p;
            _hover = p;
            Refresh();
        }

        private void ManualRotate()
        {
            _manualOi++;
            Refresh();
        }

        private void ManualPass()
        {
            _manualDecision = Match.ManualPass();
        }

        /// <summary>CPU の手を待っている間の、下段の案内</summary>
        private string ManualGuide()
        {
            var s = _m.ManualSlot();
            return $"テスト用：CPUの{"①②③"[_m.Slot]}（{Match.SlotName(s)}）を打つ。盤を押して置く・R で回転・P でパス";
        }

        private void ToggleCpuManual()
        {
            _cpuManual = !_cpuManual;
            CloseOverlay();
            Refresh();
        }
    }
}
