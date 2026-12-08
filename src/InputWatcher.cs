using UnityEngine;

namespace WorldApartClearScreen
{
    internal static class InputWatcher
    {
        private static Vector3 _lastMouse;
        private static bool _hasLastMouse;

        /// <summary>
        /// 键盘/鼠标是否有输入。优先用 Unity 的即时状态（按住键也算输入），
        /// 再用系统空闲时间兜底（鼠标移动、点击、滚轮等）。
        /// </summary>
        public static bool AnyInputThisFrame()
        {
            try
            {
                if (Input.anyKey) return true;

                var mouse = Input.mousePosition;
                if (!_hasLastMouse)
                {
                    _lastMouse = mouse;
                    _hasLastMouse = true;
                }

                if ((mouse - _lastMouse).sqrMagnitude > 0.01f)
                {
                    _lastMouse = mouse;
                    return true;
                }

                if (Input.mouseScrollDelta.sqrMagnitude > 0.0001f) return true;
            }
            catch
            {
                // 旧输入系统不可用时忽略，走系统级判断。
            }

            if (!NativeInput.IsGameForeground()) return false;
            return NativeInput.IdleMilliseconds() < 150;
        }
    }
}
