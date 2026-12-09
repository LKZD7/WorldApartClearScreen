using System;
using System.Text;
using UnityEngine;
using Game;

#if PROBE2
using SelfType = WorldApartClearScreen.ClearScreenProbe2Host;
#elif PROBE
using SelfType = WorldApartClearScreen.ClearScreenProbeHost;
#else
using SelfType = WorldApartClearScreen.ClearScreenHost;
#endif

namespace WorldApartClearScreen
{
    /// <summary>
    /// 常驻宿主：绘制左下角按钮、处理拖动/点击、维护空闲计时。
    /// 用 IMGUI 而不是游戏 Canvas，避免 HideAllUI 把按钮自己一起隐藏。
    /// </summary>
#if PROBE2
    public sealed class ClearScreenProbe2Host : MonoBehaviour
#elif PROBE
    public sealed class ClearScreenProbeHost : MonoBehaviour
#else
    public sealed class ClearScreenHost : MonoBehaviour
#endif
    {
        public static SelfType Instance { get; private set; }

        private readonly ClearScreenController _controller = new ClearScreenController();

        private bool _featureEnabled;
        private bool _shutdown;
        private bool _posReady;
        private Vector2 _pos;
        private Rect _rectGui;
        private float _scale = 1f;
        private float _idle;

        private bool _dragging;
        private bool _moved;
        private Vector2 _dragStartMouse;
        private Vector2 _dragStartPos;
        private int _dragCommitFrame = -1;

        private int _probeStage = -2;
        private float _probeAt;
        private bool _guiLogged;
        private bool _continueTried;
        private float _nextContinueTry;
        private int _continueNullLogs;
        private bool _wasInGame;
        private bool _armed;
        private float _ignoreClicksUntil;
        private int _clickLogs;
        private int _forceToggleStage = -1;
        private float _forceToggleAt;
        private float _nextVideoCheck;
        private bool _hasVideo;
        private int _recollectionStage;
        private float _recollectionAt;
        private bool _durationWindowInit;
        private bool _durationWasVisible;
        private bool _durationFocus;
        private Rect _durationWindowRect;
        private bool _probeSettingsOpened;
        private bool _durationDrawnLogged;

#if PROBE2
        public ClearScreenProbe2Host(IntPtr ptr) : base(ptr) { }
#elif PROBE
        public ClearScreenProbeHost(IntPtr ptr) : base(ptr) { }
#else
        public ClearScreenHost(IntPtr ptr) : base(ptr) { }
#endif

        private void Awake()
        {
            Instance = this;
            Plugin.Host = this;
        }

        public void SetFeatureEnabled(bool enabled)
        {
            _featureEnabled = enabled;
            if (!enabled)
            {
                try { _controller.Reset(); } catch { }
                InputShield.Hide();
            }
        }

        private void Update()
        {
            if (!Plugin.DurationSettingsVisible) _durationWasVisible = false;
            if (_shutdown) return;

            if (!_featureEnabled || Plugin.Ui == null)
            {
                InputShield.Hide();
                return;
            }

            if (Plugin.CfgProbeOpenDurationSettings.Value && !_probeSettingsOpened)
            {
                _probeSettingsOpened = true;
                Plugin.OpenDurationSettings();
            }

            if (Plugin.DurationSettingsVisible)
            {
                InputShield.Sync(new Rect(0f, 0f, Screen.width, Screen.height), true);
                return;
            }

            _durationWasVisible = false;

            _scale = Mathf.Clamp(Screen.height / 1080f, 0.8f, 2f)
                     * Mathf.Clamp(Plugin.CfgButtonScale.Value, 0.6f, 1.8f);

            if (!_posReady) LoadPosition();
            UpdateRect();

            if (Plugin.CfgProbeOpenRecollection.Value)
                RunRecollectionProbe();

            bool inGame = Plugin.IsInGame;
            if (!inGame) _wasInGame = false;

            bool menuProbe = !inGame
                             && Plugin.CfgProbeOnStart.Value
                             && Plugin.CfgProbeInMenu.Value;

            if (!inGame && !menuProbe)
            {
                if (Plugin.CfgProbeContinueGame.Value && !_continueTried
                    && Time.realtimeSinceStartup >= _nextContinueTry)
                {
                    _nextContinueTry = Time.realtimeSinceStartup + 1f;
                    if (TryContinueGame()) _continueTried = true;
                }
                if (_controller.Hidden) _controller.Reset();
                InputShield.Hide();
                return;
            }

            if (_probeStage == -2 && Plugin.CfgProbeOnStart.Value)
            {
                _probeStage = 0;
                _probeAt = Time.realtimeSinceStartup + Mathf.Max(1f, Plugin.CfgProbeDelaySeconds.Value);
                Plugin.Info(menuProbe
                    ? "[Probe] 已安排：主菜单探针，延迟后执行一次 HideAllUI/ShowAllUI 诊断。"
                    : "[Probe] 已安排：进入游戏世界后执行一次 HideAllUI/ShowAllUI 诊断。");
            }
            if (_probeStage >= 0) RunProbe();

            if (!inGame)
            {
                InputShield.Hide();
                return;
            }

            if (!_wasInGame)
            {
                _wasInGame = true;
                _armed = false;
                _ignoreClicksUntil = Time.realtimeSinceStartup + 0.8f;

                float force = Plugin.CfgProbeForceToggleSeconds.Value;
                _forceToggleStage = force > 0f ? 0 : -1;
                _forceToggleAt = Time.realtimeSinceStartup + force;

                Plugin.Info("[UI] 已进入游戏世界，按钮点击保险启用（先移出按钮再移入）。");

                if (Plugin.CfgDebug != null && Plugin.CfgDebug.Value)
                    ProbeLog("entered-game");
            }

            if (_forceToggleStage == 0 && Time.realtimeSinceStartup >= _forceToggleAt)
            {
                _controller.ToggleManual();
                _forceToggleStage = 1;
                _forceToggleAt = Time.realtimeSinceStartup + 6f;
            }
            else if (_forceToggleStage == 1 && Time.realtimeSinceStartup >= _forceToggleAt)
            {
                _controller.ToggleManual();
                _forceToggleStage = -1;
                Plugin.Info("[UI] 自动测试：已恢复 UI。");
            }

            if (!_dragging && !_rectGui.Contains(MouseGuiPosition()))
                _armed = true;

            UpdateDragState();
            HandleHotkey();

            bool hasInput = InputWatcher.AnyInputThisFrame();
            bool blocked = ShouldBlockAutoHide();

            if (!Plugin.CfgAutoHideEnabled.Value)
            {
                // 自动隐藏被关闭：停止计时，并把已自动隐藏的 UI 恢复。
                _idle = 0f;
                if (_controller.AutoHidden) _controller.ClearAuto();
            }
            else
            {
                if (hasInput)
                {
                    _idle = 0f;
                    if (_controller.AutoHidden) _controller.ClearAuto();
                }

                if (_controller.AutoHidden && blocked) _controller.ClearAuto();

                float idleLimit = Mathf.Max(1f, Plugin.CfgIdleSeconds.Value);
                if (!_controller.Hidden && !blocked)
                {
                    _idle += Time.unscaledDeltaTime;
                    if (_idle >= idleLimit)
                    {
                        _controller.SetAuto();
                        _idle = 0f;
                    }
                }
                else
                {
                    _idle = 0f;
                }
            }

            _controller.Reconcile();
            InputShield.Sync(_rectGui, !_controller.Hidden);
        }

        private void UpdateDragState()
        {
            if (!_dragging) return;

            bool held;
            try { held = Input.GetMouseButton(0); }
            catch { return; }

            if (held)
            {
                try
                {
                    Vector3 m = Input.mousePosition;
                    var gui = new Vector2(m.x, Screen.height - m.y);
                    if ((gui - _dragStartMouse).sqrMagnitude > 9f) _moved = true;
                }
                catch { }
                return;
            }

            _dragging = false;
            if (!_moved)
            {
                _controller.ToggleManual();
                _idle = 0f;
            }
            else
            {
                SavePosition();
            }

            _dragCommitFrame = Time.frameCount;
        }

        private void HandleHotkey()
        {
            if (!Plugin.CfgEnableHotkey.Value) return;

            try
            {
                if (Plugin.CfgHotkey.Value.IsDown())
                {
                    _controller.ToggleManual();
                    _idle = 0f;
                    UpdateRect();
                }
            }
            catch { }
        }

        private void RunProbe()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _probeAt) return;

            bool menuProbe = !Plugin.IsInGame
                             && Plugin.CfgProbeInMenu.Value
                             && Plugin.AnyMenuOpen;
            bool safe = menuProbe
                        || (!Plugin.IsDialoguePlaying
                            && !Plugin.IsCinematicPlaying
                            && !Plugin.AnyMenuOpen
                            && !Plugin.IsChangingSpace);

            if (!safe)
            {
                _probeAt = now + 2f;
                return;
            }

            var ui = Plugin.Ui;
            if (ui == null)
            {
                _probeStage = -1;
                return;
            }

            try
            {
                if (_probeStage == 0)
                {
                    ProbeLog("before");
                    ProbeVisual("before");
                    bool ok = _controller.HideSelectiveForTest();
                    Plugin.Info("[Probe] 选择性隐藏结果: " + ok);
                    _probeStage = 1;
                    _probeAt = now + 2f;
                }
                else if (_probeStage == 1)
                {
                    ProbeLog("after-selective-hide");
                    ProbeVisual("after-selective-hide");
                    _controller.RestoreSelectiveForTest();
                    Plugin.Info("[Probe] 选择性恢复完成。");
                    _probeStage = 2;
                    _probeAt = now + 2f;
                }
                else
                {
                    ProbeLog("after-selective-show");
                    ProbeVisual("after-selective-show");
                    _probeStage = -1;
                    Plugin.Info("[Probe] 诊断结束。");
                }
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] 失败: " + ex);
                _probeStage = -1;
            }
        }

        private static void ProbeVisual(string tag)
        {
            var ui = Plugin.Ui;
            if (ui == null) return;

            try
            {
                var cam = ui.UICamera;
                var canvas = ui.RootCanvas;
                var root = ui.uiRoot;

                var head = new StringBuilder("[Probe] visual ").Append(tag)
                    .Append(" uiCamera=").Append(cam == null ? "null" : cam.enabled.ToString())
                    .Append(" rootCanvas=").Append(canvas == null
                        ? "null"
                        : (canvas.enabled + "/active=" + canvas.gameObject.activeInHierarchy))
                    .Append(" uiRoot=").Append(root == null
                        ? "null"
                        : root.gameObject.activeInHierarchy.ToString());
                Plugin.Info(head.ToString());

                if (root == null) return;

                var groups = root.GetComponentsInChildren<CanvasGroup>(true);
                var sb = new StringBuilder("[Probe] canvasGroups(" + groups.Length + "):");
                int shown = 0;
                for (int i = 0; i < groups.Length && shown < 30; i++)
                {
                    var group = groups[i];
                    if (group == null) continue;
                    sb.Append(' ').Append(group.name).Append('=').Append(group.alpha.ToString("0.00"));
                    shown++;
                }
                Plugin.Info(sb.ToString());
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] 读取视觉状态失败: " + ex.Message);
            }
        }

        private static void ProbeLog(string tag)
        {
            var ui = Plugin.Ui;
            var head = new StringBuilder();
            head.Append("[Probe] ").Append(tag)
                .Append(" inGame=").Append(Plugin.IsInGame)
                .Append(" dialogue=").Append(Plugin.IsDialoguePlaying)
                .Append(" cinematic=").Append(Plugin.IsCinematicPlaying)
                .Append(" menu=").Append(Plugin.AnyMenuOpen)
                .Append(" changingSpace=").Append(Plugin.IsChangingSpace)
                .Append(" cursorVisible=").Append(Cursor.visible)
                .Append(" customCursor=").Append(Plugin.IsCustomCursorVisible)
                .Append(" lock=").Append(Cursor.lockState);
            Plugin.Info(head.ToString());

            if (ui == null)
            {
                Plugin.Info("[Probe] ui=null");
                return;
            }

            try
            {
                var layers = new StringBuilder("[Probe] layers:");
                layers.Append(" base=").Append(ui.IsLayerVisible(UILayer.BaseLayer));
                layers.Append(" main=").Append(ui.IsLayerVisible(UILayer.MainLayer));
                layers.Append(" feature=").Append(ui.IsLayerVisible(UILayer.FeatureLayer));
                layers.Append(" popup=").Append(ui.IsLayerVisible(UILayer.PopUpLayer));
                layers.Append(" top=").Append(ui.IsLayerVisible(UILayer.SystemTopLayer));
                Plugin.Info(layers.ToString());
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] 读取层状态失败: " + ex.Message);
            }

            try
            {
                int count = ui.OrderedPanelSlotCount;
                var details = new StringBuilder("[Probe] orderedPanels(" + count + "):");
                for (int i = 0; i < count; i++)
                {
                    BaseUI panel;
                    if (!ui.TryGetPanelAtOrder(i, out panel) || panel == null) continue;
                    details.Append(' ')
                        .Append(panel.ThisPanelId)
                        .Append('/').Append(panel.UILayer)
                        .Append(panel.IsShowing ? "+" : "-");
                }
                Plugin.Info(details.ToString());
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] 读取面板列表失败: " + ex.Message);
            }
        }

        private void RunRecollectionProbe()
        {
            var ui = Plugin.Ui;
            if (ui == null) return;

            float now = Time.realtimeSinceStartup;
            if (now < _recollectionAt) return;

            try
            {
                if (_recollectionStage == 0)
                {
                    if (!Plugin.AnyMenuOpen)
                    {
                        _recollectionAt = now + 2f;
                        return;
                    }

                    ui.ShowPanelById(PanelId.FemaleLeadRecollectionPanel, null, true, null, null);
                    Plugin.Info("[Probe] 已请求打开 CG 回廊。");
                    _recollectionStage = 1;
                    _recollectionAt = now + 5f;
                }
                else if (_recollectionStage == 1)
                {
                    var panel = ui.GetUI<FemaleLeadRecollectionPanel>(
                        PanelId.FemaleLeadRecollectionPanel, false);

                    if (panel == null)
                    {
                        Plugin.Info("[Probe] CG 回廊尚未实例化，稍后重试。");
                        _recollectionAt = now + 2f;
                        return;
                    }

                    Plugin.Info($"[Probe] CG 回廊 showing={panel.IsShowing}，尝试播放收藏视频。");
                    panel.StartPlayingVideos(false);
                    _recollectionStage = 2;
                    _recollectionAt = now + 5f;
                }
                else if (_recollectionStage == 2)
                {
                    bool ok = _controller.HideSelectiveForTest();
                    Plugin.Info("[Probe] CG 回廊选择性隐藏: " + ok);
                    _recollectionStage = 3;
                    _recollectionAt = now + 4f;
                }
                else if (_recollectionStage == 3)
                {
                    _controller.RestoreSelectiveForTest();
                    Plugin.Info("[Probe] CG 回廊恢复完成。");
                    _recollectionStage = 4;
                }
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] CG 回廊探针失败: " + ex);
                _recollectionStage = 4;
            }
        }

        private bool TryContinueGame()
        {
            try
            {
                var ui = Plugin.Ui;
                if (ui == null) return false;

                var panel = ui.GetUI<MainMenuPanel>(PanelId.MainMenuPanel, false);
                if (panel == null)
                {
                    if (_continueNullLogs < 5)
                    {
                        _continueNullLogs++;
                        Plugin.Info("[Probe] ContinueLastGame: MainMenuPanel 尚未实例化，稍后重试。");
                    }
                    return false;
                }

                Plugin.Info($"[Probe] ContinueLastGame: showing={panel.IsShowing}, invoking...");
                panel.ContinueLastGame();
                Plugin.Info("[Probe] ContinueLastGame returned.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Warn("[Probe] ContinueLastGame 失败: " + ex);
                return false;
            }
        }

        private bool ShouldBlockAutoHide()
        {
            if (_probeStage >= 0) return true;
            if (!Plugin.CfgProbeIgnoreForeground.Value && !NativeInput.IsGameForeground()) return true;
            if (Plugin.IsChangingSpace) return true;

            // 正在播放视频/动画时，优先允许自动清屏（保留动画，隐藏其余 UI）。
            // 这条要放在对话/面板判断之前，否则 CG 所在的 Feature/PopUp 层会把自动清屏挡掉。
            if (Plugin.CfgAutoHideDuringVideo.Value && HasActiveVideo())
                return false;

            if (!Plugin.CfgAutoHideInDialogue.Value)
            {
                if (Plugin.IsDialoguePlaying || Plugin.IsCinematicPlaying) return true;
            }

            if (Plugin.AnyMenuOpen) return true;
            return false;
        }

        private bool HasActiveVideo()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextVideoCheck) return _hasVideo;
            _nextVideoCheck = now + 0.5f;

            try
            {
                var ui = Plugin.Ui;
                if (ui == null)
                {
                    _hasVideo = false;
                }
                else
                {
                    _hasVideo = SelectiveUiHider.HasActiveDisplay(ui.uiRoot);
                    if (!_hasVideo)
                    {
                        try { _hasVideo = SelectiveUiHider.HasActiveDisplay(ui._uiSceneRoot); }
                        catch { }
                    }
                }
            }
            catch
            {
                _hasVideo = false;
            }
            return _hasVideo;
        }

        private void LoadPosition()
        {
            float size = 52f * _scale;
            float nx = Plugin.CfgButtonX.Value;
            float ny = Plugin.CfgButtonY.Value;

            if (nx < 0f || ny < 0f)
                _pos = new Vector2(24f * _scale, Screen.height - size - 24f * _scale);
            else
                _pos = new Vector2(nx * Screen.width, ny * Screen.height);

            _posReady = true;
            UpdateRect();
        }

        private void UpdateRect()
        {
            float size = 52f * _scale;
            float maxX = Mathf.Max(4f, Screen.width - size - 4f);
            float maxY = Mathf.Max(4f, Screen.height - size - 4f);

            _pos.x = Mathf.Clamp(_pos.x, 4f, maxX);
            _pos.y = Mathf.Clamp(_pos.y, 4f, maxY);
            _rectGui = new Rect(_pos.x, _pos.y, size, size);
        }

        private void SavePosition()
        {
            try
            {
                Plugin.CfgButtonX.Value = Mathf.Clamp01(_pos.x / Mathf.Max(1f, Screen.width));
                Plugin.CfgButtonY.Value = Mathf.Clamp01(_pos.y / Mathf.Max(1f, Screen.height));
                Plugin.Instance.Config.Save();
                Plugin.Debug($"[ClearScreen] saved position {Plugin.CfgButtonX.Value:0.###},{Plugin.CfgButtonY.Value:0.###}");
            }
            catch (Exception ex)
            {
                Plugin.Warn("[ClearScreen] 保存按钮位置失败: " + ex.Message);
            }
        }

        private static Vector2 MouseGuiPosition()
        {
            try
            {
                Vector3 m = Input.mousePosition;
                return new Vector2(m.x, Screen.height - m.y);
            }
            catch
            {
                return new Vector2(-1f, -1f);
            }
        }

        public bool PointerOverButtonOrDragging
        {
            get
            {
                if (Plugin.DurationSettingsVisible) return false;
                if (!_featureEnabled || _shutdown || Plugin.Ui == null) return false;
                if (!Plugin.IsInGame) return false;
                if (_dragging) return true;

                try
                {
                    Vector3 m = Input.mousePosition;
                    var gui = new Vector2(m.x, Screen.height - m.y);
                    return _rectGui.Contains(gui);
                }
                catch { return false; }
            }
        }

        private void OnGUI()
        {
            if (_shutdown || !_featureEnabled || Plugin.Ui == null) return;

            if (Plugin.DurationSettingsVisible)
            {
                DrawDurationSettings();
                return;
            }

            bool inGame = Plugin.IsInGame;
            bool drawInMenu = !inGame
                              && Plugin.CfgProbeInMenu.Value
                              && Plugin.CfgProbeOnStart.Value;
            if (!inGame && !drawInMenu) return;

            var texture = IconTexture.Button;
            if (texture == null) return;

            UpdateRect();

            if (!_guiLogged)
            {
                _guiLogged = true;
                Plugin.Info($"[UI] OnGUI active: texture={texture.width}x{texture.height} " +
                            $"screen={Screen.width}x{Screen.height} rect={_rectGui}");
            }
            var e = Event.current;
            if (e == null) return;

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (_clickLogs < 12)
                    {
                        _clickLogs++;
                        Plugin.Info($"[UI] MouseDown pos={e.mousePosition} button={e.button} " +
                                    $"inside={_rectGui.Contains(e.mousePosition)} armed={_armed} rect={_rectGui}");
                    }

                    if (e.button == 0
                        && _rectGui.Contains(e.mousePosition)
                        && _armed
                        && Time.realtimeSinceStartup >= _ignoreClicksUntil)
                    {
                        _dragging = true;
                        _moved = false;
                        _dragStartMouse = e.mousePosition;
                        _dragStartPos = _pos;
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (_dragging)
                    {
                        Vector2 delta = e.mousePosition - _dragStartMouse;
                        if (delta.sqrMagnitude > 9f) _moved = true;
                        _pos = _dragStartPos + delta;
                        UpdateRect();
                        e.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (_clickLogs < 12)
                    {
                        _clickLogs++;
                        Plugin.Info($"[UI] MouseUp pos={e.mousePosition} button={e.button} " +
                                    $"inside={_rectGui.Contains(e.mousePosition)} dragging={_dragging} armed={_armed}");
                    }

                    if (_dragCommitFrame == Time.frameCount)
                    {
                        // 已在 Update 里完成（可能在窗口外松开），这里只消费事件。
                        _dragCommitFrame = -1;
                        e.Use();
                        break;
                    }

                    if (_dragging && e.button == 0)
                    {
                        _dragging = false;
                        if (!_moved)
                        {
                            _controller.ToggleManual();
                            _idle = 0f;
                        }
                        else
                        {
                            SavePosition();
                        }
                        e.Use();
                    }
                    break;

                case EventType.Repaint:
                    DrawButton(texture);
                    break;
            }
        }

        private void DrawButton(Texture2D texture)
        {
            bool hover = _rectGui.Contains(Event.current.mousePosition);
            float alpha = _controller.Hidden ? 0.35f : 1f;

            if (_dragging) alpha = 1f;
            else if (hover) alpha = Mathf.Min(1f, alpha + 0.2f);

            float scale = _dragging ? 1.02f : (hover ? 1.06f : 1f);
            Rect draw = ScaleCentered(_rectGui, scale);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(draw, texture, ScaleMode.ScaleToFit, true);
            GUI.color = old;

            DrawFallbackCursor();
        }

        private static Rect ScaleCentered(Rect rect, float scale)
        {
            float w = rect.width * scale;
            float h = rect.height * scale;
            return new Rect(rect.center.x - w * 0.5f, rect.center.y - h * 0.5f, w, h);
        }

        private void DrawFallbackCursor()
        {
            if (!_controller.Hidden) return;
            if (Cursor.visible) return;
            if (Plugin.IsCustomCursorVisible) return;

            var texture = IconTexture.Cursor;
            if (texture == null) return;

            Vector2 m = Event.current.mousePosition;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(m.x - 6f, m.y - 6f, 12f, 12f), texture, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        private void DrawDurationSettings()
        {
            if (!_durationWasVisible)
            {
                _durationWasVisible = true;
                _durationFocus = true;
                _durationWindowInit = false;
            }

            if (!_durationDrawnLogged)
            {
                _durationDrawnLogged = true;
                Plugin.Info($"[UI] duration settings drawn: screen={Screen.width}x{Screen.height}");
            }

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.8f, 2f);
            if (!_durationWindowInit || _durationWindowRect.width < 10f)
            {
                float lw = Screen.width / scale;
                float lh = Screen.height / scale;
                _durationWindowRect = new Rect((lw - 460f) * 0.5f, (lh - 230f) * 0.5f, 460f, 230f);
                _durationWindowInit = true;
            }

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            GUI.Box(_durationWindowRect, "");
            GUI.BeginGroup(_durationWindowRect);
            DrawDurationWindow(0);
            GUI.EndGroup();

            GUI.matrix = oldMatrix;
        }

        private void DrawDurationWindow(int id)
        {
            bool canEdit = Plugin.CanEditDuration;
            float w = _durationWindowRect.width;

            GUI.Label(new Rect(16f, 6f, w - 32f, 22f), "Clear Screen - Auto-hide duration");
            GUI.Label(new Rect(16f, 30f, w - 32f, 22f), "Seconds before auto-hide (1-60):");

            bool oldEnabled = GUI.enabled;
            GUI.enabled = canEdit;
            GUI.SetNextControlName("wa_duration_input");
            string typed = GUI.TextField(new Rect(16f, 54f, 110f, 30f), Plugin.DurationSettingsText ?? "", 2);
            Plugin.DurationSettingsText = DigitsOnly(typed, 2);
            GUI.enabled = oldEnabled;

            if (canEdit)
            {
                GUI.Label(new Rect(134f, 58f, 80f, 22f), "seconds");
                GUI.Label(new Rect(16f, 92f, w - 32f, 22f),
                    "Current: " + (Plugin.CfgIdleSeconds != null ? Plugin.CfgIdleSeconds.Value.ToString("0") : "5") + " s");
            }
            else
            {
                GUI.Label(new Rect(16f, 90f, w - 32f, 40f),
                    "Auto-hide UI is OFF. Turn it on to edit the duration.");
                GUI.Label(new Rect(16f, 132f, w - 32f, 22f),
                    "Current: " + (Plugin.CfgIdleSeconds != null ? Plugin.CfgIdleSeconds.Value.ToString("0") : "5") + " s");
            }

            GUI.enabled = canEdit;
            bool apply = GUI.Button(new Rect(w - 216f, _durationWindowRect.height - 46f, 100f, 32f), "Apply");
            GUI.enabled = oldEnabled;
            bool close = GUI.Button(new Rect(w - 108f, _durationWindowRect.height - 46f, 92f, 32f), "Close");

            if (_durationFocus)
            {
                _durationFocus = false;
                GUI.FocusControl("wa_duration_input");
            }

            if (apply) ApplyDurationSetting();
            if (close) CloseDurationWindow();

            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    CloseDurationWindow();
                    e.Use();
                }
                else if (e.keyCode == KeyCode.Return)
                {
                    ApplyDurationSetting();
                    e.Use();
                }
            }
        }

        private static string DigitsOnly(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            var sb = new StringBuilder(maxLength);
            for (int i = 0; i < text.Length && sb.Length < maxLength; i++)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') sb.Append(c);
            }
            return sb.ToString();
        }

        private void ApplyDurationSetting()
        {
            if (!Plugin.CanEditDuration) return;

            int seconds;
            if (!int.TryParse(Plugin.DurationSettingsText, out seconds)) return;

            seconds = Mathf.Clamp(seconds, 1, 60);
            if (Plugin.CfgIdleSeconds != null)
            {
                Plugin.CfgIdleSeconds.Value = seconds;
                try { Plugin.Instance?.Config.Save(); } catch { }
            }
            Plugin.Info($"[Settings] 自动隐藏时长 = {seconds} 秒");
            CloseDurationWindow();
        }

        private void CloseDurationWindow()
        {
            Plugin.CloseDurationSettings();
            _durationWasVisible = false;
            _durationWindowInit = false;
            InputShield.Hide();
        }

        public void Shutdown()
        {
            if (_shutdown) return;
            _shutdown = true;

            try { _controller.Reset(); } catch { }
            try { InputShield.Destroy(); } catch { }

            if (Plugin.Host == this) Plugin.Host = null;
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            Shutdown();
        }
    }
}
