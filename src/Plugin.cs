using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using LocalModManager.Abstractions;
using UnityEngine;
using Game;

#if PROBE2
using HostComponent = WorldApartClearScreen.ClearScreenProbe2Host;
#elif PROBE
using HostComponent = WorldApartClearScreen.ClearScreenProbeHost;
#else
using HostComponent = WorldApartClearScreen.ClearScreenHost;
#endif

namespace WorldApartClearScreen
{
    [BepInPlugin(Guid, DisplayName, Version)]
    [BepInDependency("local.modmanager", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BasePlugin, IManagedFeaturePlugin
    {
        public const string Guid =
#if PROBE2
            "com.worldapart.clearscreen.probe2";
#elif PROBE
            "com.worldapart.clearscreen.probe";
#else
            "com.worldapart.clearscreen";
#endif

        public const string DisplayName =
#if PROBE2
            "World Apart 清屏模式（探针2）";
#elif PROBE
            "World Apart 清屏模式（探针）";
#else
            "World Apart 清屏模式";
#endif
        public const string Version = "1.0.0";

        internal static Plugin Instance;
        internal static UIManager Ui;
        internal static HostComponent Host;

        internal static ConfigEntry<bool> CfgEnabled;
        internal static ConfigEntry<bool> CfgAutoHideEnabled;
        internal static ConfigEntry<float> CfgIdleSeconds;
        internal static ConfigEntry<bool> CfgAutoHideInDialogue;
        internal static ConfigEntry<bool> CfgAutoHideDuringVideo;
        internal static ConfigEntry<bool> CfgEnableHotkey;
        internal static ConfigEntry<KeyboardShortcut> CfgHotkey;
        internal static ConfigEntry<float> CfgButtonScale;
        internal static ConfigEntry<float> CfgButtonX;
        internal static ConfigEntry<float> CfgButtonY;
        internal static ConfigEntry<bool> CfgDebug;
        internal static ConfigEntry<bool> CfgProbeOnStart;
        internal static ConfigEntry<bool> CfgProbeInMenu;
        internal static ConfigEntry<bool> CfgProbeContinueGame;
        internal static ConfigEntry<bool> CfgProbeOpenRecollection;
        internal static ConfigEntry<bool> CfgProbeIgnoreForeground;
        internal static ConfigEntry<float> CfgProbeForceToggleSeconds;
        internal static ConfigEntry<bool> CfgProbeOpenDurationSettings;
        internal static ConfigEntry<float> CfgProbeDelaySeconds;

        internal static bool DurationSettingsVisible;
        internal static string DurationSettingsText = "5";

        internal static bool CanEditDuration =>
            CfgEnabled != null && CfgEnabled.Value
            && CfgAutoHideEnabled != null && CfgAutoHideEnabled.Value;

        private Harmony _harmony;
        private bool _featureEnabled;
        private FeaturePluginState _state = FeaturePluginState.Stopped;
        private string _status = "未启动";

        // ---- IManagedFeaturePlugin ----------------------------------------
        public string FeatureId =>
#if PROBE2
            "worldapart.clearscreen.probe2";
#elif PROBE
            "worldapart.clearscreen.probe";
#else
            "worldapart.clearscreen";
#endif
        public string DisplayNameText => DisplayName;
        string IManagedFeaturePlugin.DisplayName => DisplayName;
        public string Description =>
            "左下角眼睛按钮：点击隐藏全部 UI，再点恢复；键鼠空闲 5 秒自动清屏，任意输入恢复；Ctrl+H 备用。";
        public string FeatureVersion => Version;
        public bool DesiredEnabled => CfgEnabled != null && CfgEnabled.Value;
        public FeaturePluginState State => _state;
        public string StatusMessage => _status;

        public void SetEnabled(bool enabled)
        {
            try
            {
                if (CfgEnabled != null)
                {
                    CfgEnabled.Value = enabled;
                    Config.Save();
                }
                ApplyEnabledState();
                Info($"[LocalModManager] SetEnabled({enabled}) -> {_state} / {_status}");
            }
            catch (Exception ex)
            {
                _state = FeaturePluginState.Failed;
                _status = ex.Message;
                Error("SetEnabled 失败", ex);
            }
        }

        // ---- BepInEx lifecycle --------------------------------------------
        public override void Load()
        {
            Instance = this;
            BindConfig();

            _harmony = new Harmony(Guid);
            GameHooks.Apply(_harmony);
            InputPatches.Apply(_harmony);

            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<HostComponent>();
            }
            catch (Exception ex)
            {
                // 已经注册过时也可能走到这里，继续尝试 AddComponent。
                Warn("RegisterTypeInIl2Cpp 警告: " + ex.Message);
            }

            try
            {
                var go = new GameObject("WorldApartClearScreen_Host");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                Host = go.AddComponent<HostComponent>();
            }
            catch (Exception ex)
            {
                Error("创建 Host 失败", ex);
                _state = FeaturePluginState.Failed;
                _status = "Host 初始化失败";
                return;
            }

            ApplyEnabledState();
            Log.LogInfo($"{DisplayName} v{Version} 已加载。");
            Log.LogInfo($"  配置文件: {Config.ConfigFilePath}");
            Log.LogInfo($"  热键: {(CfgEnableHotkey.Value ? CfgHotkey.Value.ToString() : "已禁用")}，空闲 {CfgIdleSeconds.Value:0.#} 秒自动清屏");
            Log.LogInfo($"  LocalModManager: {_state} / {_status}");
        }

        public override bool Unload()
        {
            try { Host?.Shutdown(); } catch { }
            Host = null;
            try { _harmony?.UnpatchSelf(); } catch { }
            return true;
        }

        private void BindConfig()
        {
            CfgEnabled = Config.Bind("General", "Enabled", true,
                "是否启用清屏功能。关闭后按钮隐藏、自动清屏停用，并把 UI 恢复。");

            CfgIdleSeconds = Config.Bind("General", "IdleSeconds", 5f,
                new ConfigDescription(
                    "键鼠无输入多少秒后自动清屏。也可以在 Mod 管理器的“自动隐藏时长”行点击循环切换。",
                    new AcceptableValueRange<float>(1f, 60f)));

            CfgAutoHideEnabled = Config.Bind("General", "AutoHideEnabled", true,
                "键鼠空闲时是否自动清屏。也可以在 Mod 管理器的“自动隐藏 UI”开关切换。");

            CfgAutoHideInDialogue = Config.Bind("General", "AutoHideInDialogue", false,
                "对话/剧情播放时是否也允许自动清屏。默认 false（推荐），此时只有纯画面状态才会自动清屏；手动按钮与 Ctrl+H 始终可用。");

            CfgAutoHideDuringVideo = Config.Bind("General", "AutoHideDuringVideo", true,
                "只要画面里正在播放视频/动画（AVPro DisplayUGUI 或大面积 RawImage），就允许自动清屏并保留该动画。这是“看 CG 时自动清屏”的开关。");

            CfgEnableHotkey = Config.Bind("General", "EnableHotkey", true,
                "启用备用快捷键。");

            CfgHotkey = Config.Bind("General", "Hotkey",
                new KeyboardShortcut(KeyCode.H, new[] { KeyCode.LeftControl }),
                "备用快捷键，默认 Ctrl+H。");

            CfgButtonScale = Config.Bind("UI", "ButtonScale", 1f,
                new ConfigDescription(
                    "按钮大小倍率（会再乘屏幕高度缩放）。",
                    new AcceptableValueRange<float>(0.6f, 1.8f)));

            CfgButtonX = Config.Bind("UI", "ButtonX", -1f,
                "按钮位置 X（0~1 归一化坐标）。-1 表示使用默认左下角。");

            CfgButtonY = Config.Bind("UI", "ButtonY", -1f,
                "按钮位置 Y（0~1 归一化坐标）。-1 表示使用默认左下角。");

            CfgDebug = Config.Bind("Advanced", "DebugLog", false,
                "输出更多诊断日志（排查 UI 显隐问题时打开）。");

            CfgProbeOnStart = Config.Bind("Advanced", "ProbeOnStart", false,
                "诊断用：进入游戏世界后自动执行一次 HideAllUI/ShowAllUI 并记录各层状态，然后自动恢复。正常游玩请保持 false。");

            CfgProbeInMenu = Config.Bind("Advanced", "ProbeInMenu", false,
                "诊断用：允许 ProbeOnStart 在主菜单/登录界面也执行（不需要读档）。正常游玩请保持 false。");

            CfgProbeContinueGame = Config.Bind("Advanced", "ProbeContinueGame", false,
                "诊断用：进入主菜单后自动调用 MainMenuPanel.ContinueLastGame() 载入上次存档，用于自动进游戏验证。正常游玩请保持 false。");

            CfgProbeOpenRecollection = Config.Bind("Advanced", "ProbeOpenRecollection", false,
                "诊断用：打开 CG 回廊并尝试播放收藏视频，然后执行选择性隐藏测试。正常游玩请保持 false。");

            CfgProbeIgnoreForeground = Config.Bind("Advanced", "ProbeIgnoreForeground", false,
                "诊断用：忽略“游戏窗口必须在前台”的限制，用于后台自动化验证 5 秒自动清屏。正常游玩请保持 false。");

            CfgProbeOpenDurationSettings = Config.Bind("Advanced", "ProbeOpenDurationSettings", false,
                "诊断用：启动后自动打开“自动隐藏时长”设置小窗。正常游玩请保持 false。");

            CfgProbeForceToggleSeconds = Config.Bind("Advanced", "ProbeForceToggleSeconds", 0f,
                "诊断用：进入游戏世界 N 秒后自动触发一次清屏，再过 6 秒恢复。0 表示关闭。");

            CfgProbeDelaySeconds = Config.Bind("Advanced", "ProbeDelaySeconds", 6f,
                new ConfigDescription(
                    "ProbeOnStart 的延迟秒数（进入游戏世界后）。",
                    new AcceptableValueRange<float>(1f, 120f)));
        }

        private void ApplyEnabledState()
        {
            _featureEnabled = CfgEnabled != null && CfgEnabled.Value;
            try { Host?.SetFeatureEnabled(_featureEnabled); } catch (Exception ex) { Error("SetFeatureEnabled 失败", ex); }

            if (!_featureEnabled)
            {
                CloseDurationSettings();
                _state = FeaturePluginState.Stopped;
                _status = "已关闭";
            }
            else if (Host == null)
            {
                _state = FeaturePluginState.Failed;
                _status = "Host 未就绪";
            }
            else
            {
                _state = FeaturePluginState.Running;
                _status = "运行中";
            }
        }

        // ---- helpers -------------------------------------------------------
        internal static bool IsActive =>
            Instance != null && Instance._featureEnabled && Host != null;

        internal static bool IsInGame
        {
            get
            {
                try
                {
                    var space = SpaceManager.Instance;
                    return space != null && space.CurrentGameWorld != null;
                }
                catch { return false; }
            }
        }

        internal static bool IsDialoguePlaying
        {
            get
            {
                try { return DialogueMediaPanel.IsDialoguePlaying(); }
                catch { return false; }
            }
        }

        internal static bool IsCinematicPlaying
        {
            get
            {
                try
                {
                    var cinematic = CinematicManager.Instance;
                    return cinematic != null && cinematic.HasOwner;
                }
                catch { return false; }
            }
        }

        internal static bool IsChangingSpace
        {
            get
            {
                try
                {
                    var space = SpaceManager.Instance;
                    return space != null && space.IsChangingSpace;
                }
                catch { return false; }
            }
        }

        internal static bool IsCustomCursorVisible
        {
            get
            {
                try
                {
                    var cursor = CursorManager.Instance;
                    if (cursor == null || !cursor.IsUsingCustomCursor) return false;

                    var canvas = cursor.cursorCanvas;
                    if (canvas != null && (!canvas.enabled || !canvas.gameObject.activeInHierarchy))
                        return false;

                    var go = cursor.CurrentCustomCursor;
                    if (go == null || !go.activeInHierarchy) return false;

                    var group = go.GetComponent<CanvasGroup>();
                    if (group != null && group.alpha < 0.01f) return false;

                    return true;
                }
                catch { return false; }
            }
        }

        internal static bool AnyMenuOpen
        {
            get
            {
                var ui = Ui;
                if (ui == null) return false;

                try
                {
                    int count = ui.OrderedPanelSlotCount;
                    for (int i = 0; i < count; i++)
                    {
                        BaseUI panel;
                        if (!ui.TryGetPanelAtOrder(i, out panel) || panel == null) continue;
                        if (!panel.IsShowing) continue;
                        if (panel.UILayer < UILayer.FeatureLayer) continue;
                        if (IsPersistentPanel(panel)) continue;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Debug("AnyMenuOpen 异常: " + ex.Message);
                }
                return false;
            }
        }

        /// <summary>
        /// 这些面板在正常游戏里也一直存在（对话播放宿主、提示条、跑马灯等），
        /// 不能当作“菜单打开”，否则 5 秒自动清屏会被永久挡住。
        /// </summary>
        private static bool IsPersistentPanel(BaseUI panel)
        {
            try
            {
                string name = panel.name ?? string.Empty;
                return name.StartsWith("DialoguePlaybackHostPanel", StringComparison.Ordinal)
                       || name.StartsWith("ActiveHotkeyTipBarPanel", StringComparison.Ordinal)
                       || name.StartsWith("ImportantInformationPanel", StringComparison.Ordinal)
                       || name.StartsWith("LbSingleMessagePanel", StringComparison.Ordinal)
                       || name.StartsWith("LBMessagePanel", StringComparison.Ordinal)
                       || name.StartsWith("MarqueeMessagePanel", StringComparison.Ordinal);
            }
            catch { return false; }
        }

        internal static void OpenDurationSettings()
        {
            if (CfgEnabled != null && !CfgEnabled.Value) return;

            int current = CfgIdleSeconds != null
                ? Mathf.Clamp(Mathf.RoundToInt(CfgIdleSeconds.Value), 1, 60)
                : 5;
            DurationSettingsText = current.ToString();
            DurationSettingsVisible = true;
            Info("[Settings] 打开自动隐藏时长设置窗口。");
        }

        internal static void CloseDurationSettings()
        {
            DurationSettingsVisible = false;
        }

        internal static void Info(string message)
        {
            try { Instance?.Log.LogInfo(message); } catch { }
        }

        internal static void Warn(string message)
        {
            try { Instance?.Log.LogWarning(message); } catch { }
        }

        internal static void Error(string message, Exception ex = null)
        {
            try { Instance?.Log.LogError(ex == null ? message : message + ": " + ex); } catch { }
        }

        internal static void Debug(string message)
        {
            try
            {
                if (Instance != null && CfgDebug != null && CfgDebug.Value)
                    Instance.Log.LogInfo("[debug] " + message);
            }
            catch { }
        }
    }
}
