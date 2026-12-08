using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldApartClearScreen
{
    /// <summary>
    /// 按钮下方的无形 uGUI 遮挡层，阻止 EventSystem 把点击传给游戏 UI。
    /// 尺寸/位置与 IMGUI 按钮保持同步。
    /// </summary>
    internal static class InputShield
    {
        private static GameObject _root;
        private static GameObject _shield;
        private static RectTransform _rect;

        public static void Sync(Rect guiRect, bool block)
        {
            if (!block)
            {
                Hide();
                return;
            }

            Ensure();
            if (_shield == null) return;

            if (!_shield.activeSelf) _shield.SetActive(true);
            if (_rect != null)
            {
                _rect.anchoredPosition = new Vector2(guiRect.x, -guiRect.y);
                _rect.sizeDelta = new Vector2(guiRect.width, guiRect.height);
            }
        }

        public static void Hide()
        {
            try
            {
                if (_shield != null && _shield.activeSelf) _shield.SetActive(false);
            }
            catch { }
        }

        private static void Ensure()
        {
            if (_root != null && _shield != null) return;

            try
            {
                if (EventSystem.current == null) return;

                int uiLayer = LayerMask.NameToLayer("UI");

                if (_root == null)
                {
                    _root = new GameObject("WorldApartClearScreen_Shield");
                    UnityEngine.Object.DontDestroyOnLoad(_root);
                    _root.hideFlags = HideFlags.HideAndDontSave;
                    if (uiLayer >= 0) _root.layer = uiLayer;

                    var canvas = _root.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 32001;

                    _root.AddComponent<GraphicRaycaster>();
                }

                if (_shield == null)
                {
                    _shield = new GameObject("ButtonShield");
                    _shield.transform.SetParent(_root.transform, false);
                    _shield.hideFlags = HideFlags.HideAndDontSave;
                    if (uiLayer >= 0) _shield.layer = uiLayer;

                    var image = _shield.AddComponent<Image>();
                    image.raycastTarget = true;
                    image.color = new Color(0f, 0f, 0f, 0.002f);

                    _rect = _shield.GetComponent<RectTransform>();
                    _rect.anchorMin = new Vector2(0f, 1f);
                    _rect.anchorMax = new Vector2(0f, 1f);
                    _rect.pivot = new Vector2(0f, 1f);
                    _shield.SetActive(false);
                }
            }
            catch (Exception ex)
            {
                Plugin.Warn("[InputShield] 创建失败: " + ex.Message);
            }
        }

        public static void Destroy()
        {
            try { if (_root != null) UnityEngine.Object.Destroy(_root); } catch { }
            _root = null;
            _shield = null;
            _rect = null;
        }
    }
}
