using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using RenderHeads.Media.AVProVideo;
using Game;

namespace WorldApartClearScreen
{
    /// <summary>
    /// 选择性隐藏 UI：保留当前动画/视频显示对象（AVPro DisplayUGUI 或大面积 RawImage）
    /// 及其父链/子树，隐藏其余所有 UI 分支。
    ///
    /// 关键点：不关闭 UICamera / RootCanvas。实测 HideAllUI 会关掉这两者，
    /// 而 CG/动画视频也挂在 UI 下，会导致整屏全黑。
    /// </summary>
    internal sealed class SelectiveUiHider
    {
        private sealed class GroupState
        {
            public CanvasGroup Group;
            public float Alpha;
            public bool Interactable;
            public bool BlocksRaycasts;
        }

        private sealed class CanvasState
        {
            public Canvas Canvas;
            public bool Enabled;
        }

        private sealed class GraphicState
        {
            public Graphic Graphic;
            public bool Enabled;
        }

        private readonly List<GroupState> _groups = new List<GroupState>();
        private readonly List<CanvasState> _canvases = new List<CanvasState>();
        private readonly List<GraphicState> _graphics = new List<GraphicState>();
        private readonly HashSet<Transform> _displaySet = new HashSet<Transform>();
        private bool _hidden;
        private int _lastDisplayCount;

        public bool Hidden => _hidden;
        public int LastDisplayCount => _lastDisplayCount;

        /// <summary>当前 UI 根下是否有正在显示的视频/动画对象。</summary>
        public static bool HasActiveDisplay(Transform root)
        {
            if (root == null) return false;
            var list = new List<Transform>(4);
            CollectDisplays(root, list);
            return list.Count > 0;
        }

        public bool Hide(UIManager ui)
        {
            if (_hidden) return true;
            if (ui == null) return false;

            var roots = new List<Transform>(2);
            _lastDisplayCount = 0;
            try { if (ui.uiRoot != null) roots.Add(ui.uiRoot); } catch { }
            try
            {
                var sceneRoot = ui._uiSceneRoot;
                if (sceneRoot != null && !roots.Contains(sceneRoot)) roots.Add(sceneRoot);
            }
            catch { }

            if (roots.Count == 0)
            {
                Plugin.Warn("[ClearScreen] selective hide: uiRoot 为空。");
                return false;
            }

            var displays = new List<Transform>();
            foreach (var root in roots) CollectDisplays(root, displays);
            _lastDisplayCount = displays.Count;
            _displaySet.Clear();
            foreach (var d in displays) _displaySet.Add(d);

            var path = new HashSet<Transform>();
            var keepAll = new HashSet<Transform>();

            foreach (var display in displays)
            {
                var t = display;
                while (t != null)
                {
                    path.Add(t);
                    t = t.parent;
                }

                foreach (var sub in display.GetComponentsInChildren<Transform>(true))
                    keepAll.Add(sub);
            }

            foreach (var root in roots)
                HideNode(root, path, keepAll);

            _hidden = true;
            Plugin.Info($"[ClearScreen] selective hide: roots={roots.Count} displays={displays.Count} " +
                        $"groups={_groups.Count} canvases={_canvases.Count} graphics={_graphics.Count}");

            if (displays.Count > 0)
            {
                foreach (var d in displays)
                    Plugin.Info("[ClearScreen]   keep display: " + PathOf(d));
            }

            return true;
        }

        public void Restore()
        {
            if (!_hidden) return;

            for (int i = _graphics.Count - 1; i >= 0; i--)
            {
                var s = _graphics[i];
                try { if (s.Graphic != null) s.Graphic.enabled = s.Enabled; } catch { }
            }

            for (int i = _canvases.Count - 1; i >= 0; i--)
            {
                var s = _canvases[i];
                try { if (s.Canvas != null) s.Canvas.enabled = s.Enabled; } catch { }
            }

            for (int i = _groups.Count - 1; i >= 0; i--)
            {
                var s = _groups[i];
                try
                {
                    if (s.Group == null) continue;
                    s.Group.alpha = s.Alpha;
                    s.Group.interactable = s.Interactable;
                    s.Group.blocksRaycasts = s.BlocksRaycasts;
                }
                catch { }
            }

            Plugin.Info($"[ClearScreen] selective restore: groups={_groups.Count} " +
                        $"canvases={_canvases.Count} graphics={_graphics.Count}");

            _groups.Clear();
            _canvases.Clear();
            _graphics.Clear();
            _displaySet.Clear();
            _hidden = false;
        }

        private void HideNode(Transform node, HashSet<Transform> path, HashSet<Transform> keepAll)
        {
            if (node == null) return;

            if (keepAll.Contains(node)) return;

            if (path.Contains(node))
            {
                for (int i = 0; i < node.childCount; i++)
                    HideNode(node.GetChild(i), path, keepAll);
                return;
            }

            HideBranch(node);
        }

        private void HideBranch(Transform node)
        {
            if (node == null) return;

            try
            {
                var group = node.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    _groups.Add(new GroupState
                    {
                        Group = group,
                        Alpha = group.alpha,
                        Interactable = group.interactable,
                        BlocksRaycasts = group.blocksRaycasts
                    });
                    group.alpha = 0f;
                    group.interactable = false;
                    group.blocksRaycasts = false;
                }

                var canvas = node.GetComponent<Canvas>();
                if (canvas != null)
                {
                    _canvases.Add(new CanvasState { Canvas = canvas, Enabled = canvas.enabled });
                    canvas.enabled = false;
                }

                var graphics = node.GetComponents<Graphic>();
                for (int i = 0; i < graphics.Length; i++)
                {
                    var graphic = graphics[i];
                    if (graphic == null || !graphic.enabled) continue;
                    _graphics.Add(new GraphicState { Graphic = graphic, Enabled = true });
                    graphic.enabled = false;
                }
            }
            catch (Exception ex)
            {
                Plugin.Debug("[ClearScreen] hide branch 异常: " + ex.Message);
            }

            for (int i = 0; i < node.childCount; i++)
                HideBranch(node.GetChild(i));
        }

        private static void CollectDisplays(Transform root, List<Transform> displays)
        {
            try
            {
                var avPro = root.GetComponentsInChildren<DisplayUGUI>(true);
                for (int i = 0; i < avPro.Length; i++)
                {
                    var display = avPro[i];
                    if (display == null || !display.enabled || !display.gameObject.activeInHierarchy) continue;
                    if (display.Player == null) continue;
                    AddDisplay(displays, display.transform);
                }
            }
            catch (Exception ex)
            {
                Plugin.Debug("[ClearScreen] 扫描 DisplayUGUI 异常: " + ex.Message);
            }

            try
            {
                var raws = root.GetComponentsInChildren<RawImage>(true);
                float screenArea = Mathf.Max(1f, Screen.width * (float)Screen.height);
                for (int i = 0; i < raws.Length; i++)
                {
                    var raw = raws[i];
                    if (raw == null || !raw.enabled || !raw.gameObject.activeInHierarchy) continue;
                    if (raw.texture == null) continue;

                    var rect = raw.rectTransform != null ? raw.rectTransform.rect : default(Rect);
                    float area = Mathf.Abs(rect.width * rect.height);
                    if (area < screenArea * 0.08f) continue;
                    AddDisplay(displays, raw.transform);
                }
            }
            catch (Exception ex)
            {
                Plugin.Debug("[ClearScreen] 扫描 RawImage 异常: " + ex.Message);
            }
        }

        private static void AddDisplay(List<Transform> displays, Transform transform)
        {
            if (transform == null) return;
            if (displays.Contains(transform)) return;
            displays.Add(transform);
        }

        private static string PathOf(Transform t)
        {
            try
            {
                var parts = new List<string>(8);
                while (t != null)
                {
                    parts.Add(t.name);
                    t = t.parent;
                }
                parts.Reverse();
                return string.Join("/", parts);
            }
            catch { return "?"; }
        }
    }
}
