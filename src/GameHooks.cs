using System;
using HarmonyLib;
using Game;

namespace WorldApartClearScreen
{
    internal static class GameHooks
    {
        internal static void Apply(Harmony harmony)
        {
            TryPatch(harmony, typeof(UIManager), "OnInit", nameof(UiInitPostfix));
            TryPatch(harmony, typeof(UIManager), "OnBeforeDestroy", nameof(UiDestroyPostfix));
        }

        private static void TryPatch(Harmony harmony, Type type, string methodName, string postfixName)
        {
            try
            {
                var target = AccessTools.Method(type, methodName);
                if (target == null)
                {
                    Plugin.Warn($"[GameHooks] 找不到 {type.FullName}.{methodName}，跳过。");
                    return;
                }

                var postfix = AccessTools.Method(typeof(GameHooks), postfixName);
                if (postfix == null)
                {
                    Plugin.Warn($"[GameHooks] 找不到补丁方法 {postfixName}。");
                    return;
                }

                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                Plugin.Debug($"[GameHooks] patched {type.Name}.{methodName}");
            }
            catch (Exception ex)
            {
                Plugin.Warn($"[GameHooks] patch {type.Name}.{methodName} 失败: {ex.Message}");
            }
        }

        // UIManager 通过 Singleton<T>.Instance 懒加载；直接访问可能提前创建未初始化实例，
        // 所以这里在它真正初始化完成后捕获引用。
        public static void UiInitPostfix(UIManager __instance)
        {
            if (__instance == null) return;
            Plugin.Ui = __instance;
            Plugin.Info("[GameHooks] UIManager 已就绪。");
        }

        public static void UiDestroyPostfix(UIManager __instance)
        {
            Plugin.Ui = null;
        }
    }
}
