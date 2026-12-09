# World Apart 清屏模式（WorldApartClearScreen）

给《不问凡尘 / World Apart》加一个“只留下当前动画/视频”的清屏功能。

- 左下角一个**小眼睛按钮**，可拖动到任意位置，位置会记住。
- 点击按钮：隐藏 HUD、对话框、字幕、按钮、菜单等全部 UI，**保留当前正在播放的 CG/动画视频**；按钮自身变成半透明。
- 再点一次恢复。
- `Ctrl+H` 作为备用开关（可在配置里改/关）。
- 键鼠 **5 秒没有任何输入**：自动进入清屏；任意输入立即恢复。
- 自动清屏只在“纯画面”状态触发：对话、剧情、菜单、切场景、游戏失焦时不自动清；
  但如果画面里**正在播放视频/动画**，则允许自动清屏并保留动画（`AutoHideDuringVideo`）。
- 接入 **LocalModManager**，会出现在它的功能开关列表里。

---

## 为什么不是直接关 UI 相机

游戏自带的 `UIManager.HideAllUI()` 会关闭 `UICamera` 和 `RootCanvas`。
本作的 CG/动画视频（AVPro `DisplayUGUI`）也挂在 UI 层级下，所以那样做会把视频一起关掉，表现为**整屏全黑**。

本插件改为**选择性隐藏**：

1. 在 UI 根下寻找正在显示的视频对象：AVPro `DisplayUGUI`（`Player != null`）或大面积 `RawImage`；
2. 保留这些对象的整条父链和子树；
3. 其余 UI 分支逐个记录原状态，然后隐藏 `CanvasGroup.alpha` / `Canvas.enabled` / `Graphic.enabled`；
4. 恢复时按记录还原。

`UICamera` 和 `RootCanvas` 始终保持开启，所以游戏世界不会黑，动画视频也不会被隐藏。

---

## 安装

将整个 `WorldApartClearScreen` 文件夹放到：

```
...\steamapps\common\A1\BepInEx\plugins\WorldApartClearScreen\
    └─ WorldApartClearScreen.dll
```

依赖：

- BepInEx 6.0.0-be.788（游戏当前使用的版本）
- LocalModManager（用于在管理器里显示开关；没有它插件无法加载）

重启游戏生效。卸载：删除上述文件夹即可，不会改游戏文件。

---

## 用 bat 安装 / 卸载

发布包根目录带两个脚本，和 `WorldApartClearScreen.dll` 放在一起即可：

**安装**

```bat
install.bat "D:\Program Files (x86)\Steam\steamapps\common\A1"
install.bat "D:\...\A1" /y
```

- 不带参数双击时，会自动尝试默认 Steam 路径；找不到会让你拖入游戏文件夹。
- `/y` 表示静默，不再等待按键。
- 覆盖安装前会把旧 DLL 和配置备份到 `BepInEx\plugins\WorldApartClearScreen_backup\<yyyyMMdd_HHmmss>\`。
- 如果游戏装在 Program Files 且提示无写入权限，右键脚本“以管理员身份运行”。
- 安装前请先完全退出游戏。

**卸载**

```bat
uninstall.bat "D:\...\A1"
uninstall.bat "D:\...\A1" /y
uninstall.bat "D:\...\A1" /y /delconfig
```

- 只删除 `BepInEx\plugins\WorldApartClearScreen`，不会动 BepInEx 核心和其他 mod。
- 默认保留配置文件，并在删除前备份为 `com.worldapart.clearscreen.cfg.bak_<yyyyMMdd_HHmmss>`。
- `/delconfig` 表示同时删除配置文件。
- `/y` 表示跳过确认。

---

## 配置

配置文件：`BepInEx\config\com.worldapart.clearscreen.cfg`

| 键 | 默认 | 说明 |
|---|---|---|
| `General.Enabled` | `true` | 总开关；关闭后按钮消失并恢复 UI |
| `General.AutoHideEnabled` | `true` | 键鼠空闲自动清屏开关（Mod 管理器里的“自动隐藏 UI”） |
| `General.IdleSeconds` | `5` | 空闲多少秒自动清屏（1–60，在 Mod 管理器的小窗里输入） |
| `General.AutoHideInDialogue` | `false` | 对话/剧情时是否允许自动清屏（无视频时） |
| `General.AutoHideDuringVideo` | `true` | 正在播放视频/动画时允许自动清屏并保留视频 |
| `General.EnableHotkey` | `true` | 是否启用备用快捷键 |
| `General.Hotkey` | `LeftControl + H` | 备用快捷键 |
| `UI.ButtonScale` | `1` | 按钮大小倍率 |
| `UI.ButtonX` / `ButtonY` | `-1` | 按钮归一化坐标；`-1` 表示默认左下角 |
| `Advanced.DebugLog` | `false` | 输出诊断日志 |
| `Advanced.ProbeOnStart` | `false` | 诊断用：自动执行一次选择性隐藏/恢复并记录状态 |
| `Advanced.ProbeInMenu` | `false` | 诊断用：允许探针在主菜单执行 |
| `Advanced.ProbeContinueGame` | `false` | 诊断用：主菜单自动“继续上次游戏” |
| `Advanced.ProbeForceToggleSeconds` | `0` | 诊断用：进游戏 N 秒后自动触发一次清屏 |

修改配置后重启游戏生效（`Enabled` 由 LocalModManager 切换时可即时生效）。

---

## 在 Mod 管理器里设置

打开 LocalModManager 的功能页，会看到三行：

| 行 | 作用 |
|---|---|
| **World Apart 清屏模式** | 整个插件总开关；关闭后按钮隐藏、自动清屏停用并恢复 UI，其余两行显示为关闭 |
| **World Apart 自动隐藏 UI** | 键鼠空闲自动清屏的开关，切换即时生效；主开关关闭时显示关闭、点击无效 |
| **World Apart 自动隐藏时长** | 点击打开设置小窗，输入 **1–60 秒**；自动隐藏关闭或主开关关闭时输入框锁定，无法输入 |

说明：

- 主开关重新打开后，自动隐藏会恢复为关闭前的状态。
- 时长行的开关只作为“打开设置”的入口，真正的数值在弹出的小窗里输入，按 Apply 保存、Close 取消。
- 为了实现“原生开关行”而不改 LocalModManager 的 UI 内部，自动隐藏开关和时长各注册成了一个轻量 feature，所以功能列表里会看到三个清屏相关条目，这是有意设计。

---

## 行为细节

- **手动清屏**与**自动清屏**是两个独立状态：
  - 自动清屏时，任何键鼠输入都会恢复；
  - 手动清屏时，移动鼠标/按键不会恢复，必须再点按钮或按 `Ctrl+H`；
  - 自动清屏状态下点按钮，会先恢复，而不是切成手动清屏。
- 清屏时保留：
  - 当前正在播放的 AVPro `DisplayUGUI` 视频；
  - 大面积 `RawImage` 视频/CG；
  - 它们的父链容器与子树。
- 清屏时隐藏：
  - 其余所有 `CanvasGroup` / `Graphic` / 嵌套 `Canvas`；
  - 对话框、字幕、选项按钮、HUD、菜单、遮罩等。
- `DialoguePlaybackHostPanel`、快捷键提示条、重要信息条、跑马灯等**常驻面板**不会被当成“菜单打开”，所以不会挡住 5 秒自动清屏。
- 安全阀：过场/剧情（Cinematic）正在播放、但没有识别到任何动画显示对象时，会取消本次清屏并恢复，避免再次出现“动画被一起藏掉、整屏全黑”；普通文字对话允许清屏（只隐藏文字，世界仍保留）。
- 如果清屏后游戏自绘光标也被隐藏，会补一个极简白色圆点指针，保证按钮能点到。

---

## 诊断

需要排查“动画没保留/UI 没隐藏干净”时，临时打开：

```ini
[Advanced]
DebugLog = true
```

日志在 `BepInEx\LogOutput.log`，搜 `[ClearScreen] selective hide` / `keep display`：

```
[ClearScreen] selective hide: roots=2 displays=1 groups=138 canvases=9 graphics=527
[ClearScreen]   keep display: UIRoot(Clone)/.../VideoResourcePlayer/DisplayUGUI
```

- `displays=0`：当前画面没有识别到视频对象，会隐藏全部 UI（游戏世界仍保留）。
- `keep display`：被保留的动画路径；如果这里列出的不是你想要保留的动画对象，把日志发我。

---

## 已知限制

- 清屏期间游戏若新开一个面板，新 UI 可能直接显示；再点一次按钮重新清屏即可。
- 自动清屏依赖系统级键鼠空闲时间（`GetLastInputInfo`），手柄输入不算“键鼠输入”。
- 游戏更新后如果 `UIManager`、`DisplayUGUI` 等接口改名，需要同步更新插件；插件会做存在性检查并写警告日志。
