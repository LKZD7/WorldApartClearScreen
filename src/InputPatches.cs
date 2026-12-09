using System;
using HarmonyLib;
using UnityEngine;
using Game;

namespace WorldApartClearScreen
{
    /// <summary>
    /// 鼠标在眼睛按钮上/拖动时，拦截游戏的输入分发，避免“点眼睛同时推进对话”。
    /// 只拦鼠标类输入，键盘不受影响。
    /// </summary>
    internal static class InputPatches
    {
        internal static void Apply(Harmony harmony)
        {
            TryPatch(harmony, "DispatchBinding");
            TryPatch(harmony, "OnBindingPerformed");
        }

        private static void TryPatch(Harmony harmony, string methodName)
        {
            try
            {
                var target = AccessTools.Method(typeof(InputManager), methodName);
                if (target == null)
                {
                    Plugin.Warn($"[InputPatches] 找不到 InputManager.{methodName}，跳过。");
                    return;
                }

                var prefix = AccessTools.Method(typeof(InputPatches), nameof(Prefix));
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                Plugin.Debug($"[InputPatches] patched InputManager.{methodName}");
            }
            catch (Exception ex)
            {
                Plugin.Warn($"[InputPatches] patch InputManager.{methodName} 失败: {ex.Message}");
            }
        }

        public static bool Prefix()
        {
            return !ShouldSwallowMouse();
        }

        private static bool ShouldSwallowMouse()
        {
            try
            {
                // 设置窗口是模态的：打开期间吞掉所有游戏输入，避免打字/点击穿透。
                if (Plugin.DurationSettingsVisible) return true;

                var host = Plugin.Host;
                if (host == null || !Plugin.IsActive) return false;
                if (!host.PointerOverButtonOrDragging) return false;

                return Input.GetMouseButton(0)
                       || Input.GetMouseButton(1)
                       || Input.GetMouseButton(2)
                       || Input.GetMouseButtonUp(0)
                       || Input.GetMouseButtonUp(1)
                       || Input.GetMouseButtonUp(2);
            }
            catch
            {
                return false;
            }
        }
    }
}
