using System;
using UnityEngine;
using Game;

namespace WorldApartClearScreen
{
    /// <summary>
    /// 维护“手动清屏 / 空闲自动清屏”两个独立状态。
    ///
    /// 实测结论（2026-12-08）：
    ///   UIManager.HideAllUI() 会关闭 UICamera 和 RootCanvas，而本作的 CG/动画视频
    ///   也挂在 UI 层级下，结果整屏全黑。因此改为 SelectiveUiHider：保留当前动画
    ///   显示对象的父链/子树，只隐藏其余 UI 分支，UICamera/RootCanvas 保持开启。
    /// </summary>
    internal sealed class ClearScreenController
    {
        private readonly SelectiveUiHider _selective = new SelectiveUiHider();
        private bool _applied;

        public bool ManualHidden { get; private set; }
        public bool AutoHidden { get; private set; }
        public bool Hidden => ManualHidden || AutoHidden;

        public void ToggleManual()
        {
            // 自动清屏状态下点按钮，语义应该是“恢复”，而不是切成手动清屏。
            if (AutoHidden)
            {
                AutoHidden = false;
                ManualHidden = false;
                Apply();
                return;
            }

            ManualHidden = !ManualHidden;
            Apply();
        }

        public void SetAuto()
        {
            if (Hidden) return;
            AutoHidden = true;
            Apply();
        }

        public void ClearAuto()
        {
            if (!AutoHidden) return;
            AutoHidden = false;
            Apply();
        }

        public void Reset()
        {
            if (!ManualHidden && !AutoHidden && !_applied) return;
            ManualHidden = false;
            AutoHidden = false;
            Apply();
        }

        private void Apply()
        {
            if (Hidden == _applied) return;

            var ui = Plugin.Ui;
            if (ui == null)
            {
                if (!Hidden) _applied = false;
                return;
            }

            try
            {
                if (Hidden)
                {
                    if (_selective.Hide(ui))
                    {
                        // 安全阀：过场/剧情里没识别到任何动画显示对象时，宁可不隐藏，
                        // 也不要重演“动画被一起藏掉、整屏全黑”的问题。
                        // 普通文字对话不取消：只隐藏文字，游戏世界仍然保留。
                        bool cinematicContext = Plugin.IsCinematicPlaying;
                        if (_selective.LastDisplayCount == 0 && cinematicContext)
                        {
                            _selective.Restore();
                            ManualHidden = false;
                            AutoHidden = false;
                            Plugin.Warn("[ClearScreen] 过场中未识别到动画/视频显示对象，已取消本次清屏（避免误藏动画）。");
                            return;
                        }

                        _applied = true;
                        Plugin.Info("[ClearScreen] 已进入清屏（保留动画/视频，隐藏其余 UI）。");
                    }
                    else
                    {
                        Plugin.Warn("[ClearScreen] 清屏失败：uiRoot 为空，UI 保持原样。");
                    }
                }
                else
                {
                    _selective.Restore();
                    _applied = false;
                    Plugin.Info("[ClearScreen] 已恢复 UI。");
                }
            }
            catch (Exception ex)
            {
                _applied = false;
                Plugin.Warn("[ClearScreen] 切换清屏失败: " + ex);
            }
        }

        /// <summary>
        /// 目前不做自动校正：选择性隐藏保存了原始状态，游戏自己重开 UI 时
        /// 再次隐藏会重复记录 alpha=0，恢复时反而出错。需要时由用户再点一次。
        /// </summary>
        public void Reconcile()
        {
        }

        public bool HideSelectiveForTest()
        {
            var ui = Plugin.Ui;
            return ui != null && _selective.Hide(ui);
        }

        public void RestoreSelectiveForTest()
        {
            _selective.Restore();
        }
    }
}
