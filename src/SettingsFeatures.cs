using BepInEx;
using BepInEx.Unity.IL2CPP;
using LocalModManager.Abstractions;

namespace WorldApartClearScreen
{
    /// <summary>
    /// Mod 管理器里的“自动隐藏 UI”开关。
    /// 主开关关闭时显示为关闭；重新打开主开关会恢复关闭前的自动隐藏状态。
    /// </summary>
    [BepInPlugin(Guid, "World Apart 自动隐藏 UI", Plugin.Version)]
    [BepInDependency(Plugin.Guid)]
    public sealed class AutoHideFeaturePlugin : BasePlugin, IManagedFeaturePlugin
    {
        public const string Guid = "com.worldapart.clearscreen.autohide";

        public override void Load() { }
        public override bool Unload() => true;

        public string FeatureId => "worldapart.clearscreen.autohide";
        public string DisplayName => "自动隐藏 UI";
        public string Description => "键鼠空闲时自动进入清屏；关闭后只能手动点眼睛或按 Ctrl+H。";
        public string FeatureVersion => Plugin.Version;

        // 主开关关闭时，这一行显示为关闭；配置值保留，主开关重新打开后恢复。
        public bool DesiredEnabled =>
            Plugin.CfgEnabled != null && Plugin.CfgEnabled.Value
            && Plugin.CfgAutoHideEnabled != null && Plugin.CfgAutoHideEnabled.Value;

        public FeaturePluginState State =>
            Plugin.Instance == null ? FeaturePluginState.Stopped :
            Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value ? FeaturePluginState.Stopped :
            Plugin.Host != null ? FeaturePluginState.Running : FeaturePluginState.Starting;

        public string StatusMessage
        {
            get
            {
                if (Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value) return "主开关已关闭";
                return DesiredEnabled ? "自动清屏已开启" : "自动清屏已关闭";
            }
        }

        public void SetEnabled(bool enabled)
        {
            if (Plugin.CfgAutoHideEnabled == null) return;
            if (Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value)
            {
                // 主开关关闭时子开关只显示关闭，不接受修改。
                Plugin.Info("[Settings] 主开关已关闭，忽略自动隐藏 UI 的切换。");
                return;
            }

            Plugin.CfgAutoHideEnabled.Value = enabled;
            try { Plugin.Instance?.Config.Save(); } catch { }
            Plugin.Info($"[Settings] 自动隐藏 UI = {enabled}");
        }
    }

    /// <summary>
    /// Mod 管理器里的“自动隐藏时长”行。点击开关打开设置小窗，里面是 1-60 的数字输入框。
    /// </summary>
    [BepInPlugin(Guid, "World Apart 自动隐藏时长", Plugin.Version)]
    [BepInDependency(Plugin.Guid)]
    public sealed class AutoHideDurationFeaturePlugin : BasePlugin, IManagedFeaturePlugin
    {
        public const string Guid = "com.worldapart.clearscreen.duration";

        public override void Load() { }
        public override bool Unload() => true;

        public string FeatureId => "worldapart.clearscreen.duration";
        public string DisplayName => "自动隐藏时长";
        public string Description => "点击开关打开设置窗口，输入 1-60 秒。";
        public string FeatureVersion => Plugin.Version;

        // 保持开启作为“打开设置”的入口；主开关关闭时显示关闭。
        public bool DesiredEnabled =>
            Plugin.CfgEnabled != null && Plugin.CfgEnabled.Value;

        public FeaturePluginState State =>
            Plugin.Instance == null ? FeaturePluginState.Stopped :
            Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value ? FeaturePluginState.Stopped :
            Plugin.Host != null ? FeaturePluginState.Running : FeaturePluginState.Starting;

        public string StatusMessage
        {
            get
            {
                if (Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value) return "主开关已关闭";
                string seconds = Plugin.CfgIdleSeconds != null
                    ? Plugin.CfgIdleSeconds.Value.ToString("0")
                    : "5";
                return $"{seconds} 秒（点击设置）";
            }
        }

        public void SetEnabled(bool ignored)
        {
            if (Plugin.CfgEnabled != null && !Plugin.CfgEnabled.Value)
            {
                Plugin.Info("[Settings] 主开关已关闭，忽略时长设置。");
                return;
            }

            Plugin.OpenDurationSettings();
        }
    }
}
