# PCL Tools

面向 **PCL2（Plain Craft Launcher 2）** 的本地工具箱，前身是「土豆码计算器」。现在提供五块能力：

| 功能 | 说明 |
| --- | --- |
| **下载功能解锁** | 恢复 PCL 2.99 于 2026-10-20 关闭的原版安装、整合包安装、资源安装、修改页等全部下载/安装入口 |
| **主题列表** | 列出 PCL 全部主题（含隐藏主题与 **星空蓝 42**），一键应用并让运行中的 PCL **当场换色**；支持单个/批量**锁定**与解锁（仅 5–13 的普通隐藏主题）、自定义配色（色相/饱和/亮度/渐变） |
| **外观设置** | 管理 PCL 的背景图库（`PCL\Pictures`）：添加/删除/打开文件夹，还能让运行中的 PCL 立刻换一张 |
| **土豆码** | 识别码探测、土豆码生成/校验、活跃橙解锁、双公钥安装（官方码与本机码都能用） |
| **今日人品** | 复算 PCL 的「今日人品」：给一个分数找出下一次出现的日期，或给一个日期算出当天分数 |

- 版本：**2.4.2.0**（2026-12-20）
- 程序：`PCL Tools.exe`（免安装，双击运行；.NET Framework 4.x + **WPF**，单文件，内嵌 Mono.Cecil）
- 图标：`PCL Tools.ico` —— 在 PCL 六边形轮廓上加橙色 TOOLS 胶囊，已用 `/win32icon` 嵌入 exe
- 官网：<https://pt.laijalen.cn/>（站点源码见 `site\`，纯静态）
- 检查更新：底部状态栏「检查更新」/`--update`，读取官网 `version.json`，有新版直接给下载入口
- 源码：`src\PclWpf.cs`（核心/补丁/命令行/UIA 桥）+ `src\MainWindowWpf.cs`（WPF 界面）+ `src\JrrpCalc.cs`（今日人品算法），可用 `csc` 重新编译，见第九节
- 适配：**PCL 2.99.2.0（快照版 build 422）**，同时兼容 2.99.0.0 / 2.99.0.1 / 2.99.1.0 / 2.99.1.1
- 界面：**WPF 无边框圆角窗口（8px）+ 仿 PCL 标题栏**（主题色渐变、Logo、导航胶囊、最小化/关闭、按住顶栏拖动），页面切换带滑入 + 淡入动画；按钮为 WPF 原生圆角模板，配色按 PCL 当前主题（读取 `Setup.ini` 的 `UiLauncherTheme`，用 PCL 同一套 HSL 参数计算），**主题或自定义配色变化时窗口颜色实时跟随**

![PCL Tools 主界面](docs/shot-main.png)

> 界面参考的是 PCL 源码的 `FormMain.xaml`：`WindowStyle="None"`、48px 标题栏、顶栏三色渐变（`FromHSL(Hue±Δ, Sat, 48/54 + LightAdjust)`）、`MyRadioButton` 式导航、右侧最小化/关闭（PCL 为 `ResizeMode="CanMinimize"`，故本工具同样不提供最大化）。


---

## 一、快速开始

1. 双击 `PCL Tools.exe`；
2. 工具会自动在常见位置找 PCL（`PCL_PATH`、`..\PCL2`、`..\PCL`、`%APPDATA%` 等）；找不到时点「指定 PCL…」手动选择；
3. **先退出 PCL**（工具会检测并提示），然后：
   - 在「下载功能解锁」页点 **一键解锁全部下载功能**；
   - 在「主题列表」页点 **一键启用星空蓝（42）**；
4. 重新打开 PCL，进入「下载」即可看到完整页面；「今日人品」页不需要改 PCL，随时可用。

> 所有改动都可以还原：下载解锁会先把原版 exe 备份到 `backup\Plain Craft Launcher 2.exe.bak`，主题只是写 `Setup.ini` 的一行。

---

## 二、下载功能解锁

### 2.1 背景

2026-10-20，PCL 发布 2.99.0.0，Release 说明为：

> 为遵守相关法律法规，PCL 不再提供 MC 下载功能，非常抱歉 qwq……

从 2.14 到 2.99 的代码差异极小，核心只有一个新符号：

```vb
' ModSecret.vb
Public Const RestrictMcDownload As Boolean = True
```

所有下载入口都挂在它上面。由于是 `Const`，VB 编译器在编译期折叠常量：

- `If True Then Throw …` 变成无条件 `throw`，判断消失；
- `If RMD Then A Else B` 只保留 A 分支，**B 分支不会编进二进制**；
- 被 `Return` / `Throw` 挡住的后续语句按不可达代码**物理删除**。

所以官方 exe 里既没有可以「1 改 0」的开关字段，也没有被注释掉的功能——入口接线被裁掉了。但下游实现几乎全部幸存（7 个 `InstallPack*` 方法、`DlClientListLoader`、闭包类型等），补丁要做的只是把这些线按 2.14 的语义重新接回去。

### 2.2 补丁清单（共 11 处，不含星空蓝按钮）

| # | 位置 | 作用 |
| --- | --- | --- |
| 1 | `PageDownloadInstall.LoaderInit` | 把名为「关闭下载」的假加载器换成真正的 `DlClientListLoader`（恢复 Mojang 版本列表） |
| 2 | `PageDownloadLeft..ctor` | 恢复左侧「安装（原版游戏）」页面项，不再强制跳到 Mod 页 |
| 3 | `ModModpack.ModpackInstall(File,…)` | 把限制 `throw` 改写为 `switch`，恢复 CurseForge / HMCL / MMC / MCBBS / Modrinth / 带启动器压缩包 / 纯压缩包 7 条安装链路 |
| 4 | `ModModpack.ModpackInstall()` | 方法体重建：弹文件选择框 → 选中文件 → 后台安装（`Dialogs.SelectFile` 跨程序集引用从内嵌的 MeloongCore.Wpf 导入） |
| 5 | `PageDownloadResourceDetail.InitializeStackResourceVersions` | 资源详情页恢复整合包「安装」按钮（双委托分支重建） |
| 6 | `PageDownloadModify.LoadInstanceFinished` | 版本设置 → 修改，恢复 Minecraft 版本卡片 |
| 7 | `PageSelectRight` | 无可用版本时恢复「下载」按钮 |
| 8 | `PageInstanceModDisabled.BtnDownload_Loaded` | 实例模组禁用页恢复「下载模组」按钮 |
| 9 | `PageLaunchLeft.RefreshButtonsUI` | 无实例时启动按钮显示「下载游戏」 |
| 10 | `PageResource.set_PageType` | 社区资源页恢复「安装整合包」按钮（按资源类型条件显示） |
| 11 | `ModSecret.UpdateStart` | 方法体替换为单条 `ret`，禁用自更新，防止补丁版被官方版静默覆盖 |

补丁通过 **Mono.Cecil** 读写 exe 的 IL：只改指令/元数据，不改变内嵌资源、图标与清单；写盘前做全模块悬空分支/异常处理边界扫描，写盘后重新加载并断言 11 处标记，全部通过才替换原文件。

### 2.3 使用流程

```text
退出 PCL → PCL Tools →「下载功能解锁」→ 一键解锁全部下载功能
  ├─ 自动备份原版 exe（backup\Plain Craft Launcher 2.exe.bak，已存在则不覆盖）
  ├─ 提取 PCL 内嵌依赖（PCL.Resources.resources 中 18 个程序集，供 P1 导入引用）
  ├─ 应用 11 处 IL 补丁 + 写盘前后双重校验
  └─ 覆盖写入 PCL 主程序
```

解锁后 PCL 的以下位置恢复：

- 「下载 → 安装」：原版游戏（正式版/预览版/远古版/愚人节版）、Forge / NeoForge / Fabric / Fabric API / OptiFine / OptiFabric 选择与「开始下载」；
- 「下载 → 社区资源 → 整合包」：安装整合包按钮、整合包资源的「安装」；
- 「版本设置 → 修改」：Minecraft 版本卡片（可换版本、改加载器）；
- 版本选择页空列表的「下载」按钮、实例模组禁用页的「下载模组」、启动页的「下载游戏」；
- 「更多」/拖拽等处的本地整合包安装入口。

### 2.4 还原

在「下载功能解锁」页点 **还原原版 PCL**，或命令行：

```text
PCL Tools.exe --unpatch-download
```

会用备份覆盖主程序，恢复到官方原版（SHA-256 回到 `2749AA5D…A453`）。

如果只想撤销某一项、保留其余补丁：

| 操作 | GUI 按钮 | 命令行 |
| --- | --- | --- |
| 只恢复 PCL 自动更新（撤销 P7） | 「恢复自动更新」 | `--restore-update` |

它从 `backup\Plain Craft Launcher 2.exe.bak` 中把原版 `ModSecret.UpdateStart` 复制回来，不影响其他补丁。之后再点「一键解锁」会重新应用全部补丁（工具会先还原原版再重打，避免补丁叠加）。

### 2.5 注意事项

- 补丁会**禁用 PCL 自更新**。PCL 的更新路径不止设置页按钮，还有服务器经 `ServerConfig` 下发的静默更新命令；如果不处理，补丁版会被官方版悄悄覆盖。禁用后公告、下载镜像等联网功能不受影响。
- PCL 更新（重装）到新版本后，补丁会失效；重新点一次「一键解锁」即可（工具会按版本重新检测，不重复备份）。
- 本工具只修改本机 exe，**请勿分发补丁后的 PCL**；这是 PCL 作者面对真实合规压力做出的决定，请尊重。
- 支持版本：`2.99.0.0` / `2.99.0.1` / `2.99.1.0` / `2.99.1.1` / `2.99.2.0`。其他版本会拒绝执行，避免破坏文件结构。
- 版本判断方式：工具内置了上述五个版本原版 exe 的 SHA-256，**比对哈希**而不是逐条猜 IL 特征，PCL 小改也不会误报「未解锁」。
- 备份按版本命名：`backup\Plain Craft Launcher 2.exe.2.99.2.0.bak`，升级 PCL 后不会拿旧备份把程序降级。

---

## 三、主题列表与星空蓝

### 3.1 主题对照

| Id | 主题 | Id | 主题 | Id | 主题 |
| --- | --- | --- | --- | --- | --- |
| 0 | 龙猫蓝 | 5 | 玄素黑 | 10 | 跳票红 |
| 1 | 甜柠青 | 6 | 铁杆粉 | 11 | 极客蓝 |
| 2 | 小草绿 | 7 | 神秘紫 | 12 | 滑稽彩 |
| 3 | 菠萝黄 | 8 | 秋仪金 | 13 | 欧皇彩 |
| 4 | 橡木棕 | 9 | 活跃橙 | 14 | 自定义 |
| **42** | **星空蓝** | | | | |

### 3.2 关于星空蓝（42）

- PCL 内部**确实内置了主题 42**：`ModSecret.ThemeRefresh` 中 `Case 42` 定义为 HSL(225, 60%, 浅色调 −15)，标题栏使用 `Images\Themes\42.png`，即深蓝「星空蓝」；
- 它在 `ThemeCheckOne` 中与 `{0,1,2,3,4}` 一起**恒为已解锁**，但 PCL 设置界面的主题单选列表是编译进 BAML 的固定 15 个按钮（0–14），**原版没有 42 的按钮**；
- **本工具通过可选补丁把第 16 个按钮真正加进 PCL 设置页**：在 `PageSetupUI..ctor` 中按 XAML 同等语义构造一个 `MyRadioBox`（`Text="星空蓝"`、ToolTip=`生命、宇宙以及一切的终极答案...`、`SettingService.Key="UiLauncherTheme"`、`SettingService.Value="42"`、`Grid.Row=3 / Column=1`），并给主题 Grid 追加一行。它与 PCL 原生主题按钮完全同构——会参与单选互斥、`SettingService` 刷新与保存，点击后立即写入 `UiLauncherTheme=42`；
- 效果：**修改 exe 后，PCL 设置 → 个性化 → 主题列表永久显示「星空蓝」，位置是第三行最后一个（原「自定义」按钮所在列）；原「自定义」按钮移到第四行第一个**。鼠标悬停显示「生命、宇宙以及一切的终极答案...」，点击即切换，重启后仍可看到（实测截图见 `docs\PCL-星空蓝按钮.png`）；
- 实现方式：PCL 的 BAML 资源由 WPF 的 `PresentationBuildTasks` 编译，但当前环境重新编译 `PageSetupUI.xaml` 时，BAML 编译器无法解析 PCL 自包含程序集（依赖以字节数组内嵌、运行时才加载），故改用 IL 注入同构控件——效果与在 BAML 中静态声明一致，且不触碰 UI 资源的类型/连接 ID 表，风险更低。

### 3.3 隐藏主题解锁方式

| 主题 | 解锁方式 |
| --- | --- |
| 玄素黑（5） | 在主题列表里**多次点击未解锁的玄素黑**（每点一次它就会更亮一点，直到解锁） |
| 铁杆粉（6） | 启动 PCL 99 次 |
| 神秘紫（7） | 点击 **Dev0.4.4** 版本中的隐藏按钮 |
| 秋仪金（8） | 需 **Rank ≥ 23**（如 Rank23 土豆码）；判定看 Rank 等级，**不走 `UiLauncherThemeHide2`** |
| 活跃橙（9） | 反馈 Bug / PR 后由作者发放土豆码 |
| 跳票红（10） | 正版登录 |
| 极客蓝（11） | 进行**解密游戏**；解锁土豆码为 `PuzzleUnlock-识别码后四位`（工具「揭示极客蓝答案」可查看，默认不在列表中显示，以免影响解谜） |
| 滑稽彩（12） | 愚人节成功点击一次「启动游戏」按钮 |
| 欧皇彩（13） | 今日人品达到一次 100 |
| 自定义（14） | 解锁 5–13 中的 **5 个**后自动可用；判定看已解锁数量，**不走 `UiLauncherThemeHide2`** |

> 8 与 14 是 PCL 里的「特殊判定」主题，因此本工具**不再**把它们写入解锁集合，主题列表里它们的「类型」列显示 `—`（不显示「可用 / 隐藏」）。

### 3.4 使用方法

1. 退出 PCL；
2. **加入第 16 个按钮**：在「主题列表」页点 **「把星空蓝加入 PCL 设置列表（第 16 个按钮）」**（或命令行 `--patch-theme42`），会修改 PCL 主程序并自动备份；
3. **直接应用主题**：选中列表项 →「应用选中主题」，或点「一键启用星空蓝（42）」，写入 `Setup.ini`；
4. 普通隐藏主题（5–13）会同时写入 `UiLauncherThemeHide2` 解锁集合；
5. 「解锁全部隐藏主题」把 **5–13** 一次性写入解锁集合；`42` 恒解锁、`8` 看 Rank、`14` 看已解锁数量，三者均**跳过**（日志会说明）；
6. 「揭示极客蓝答案」会显示并复制 `PuzzleUnlock-<识别码后四位>`，平时不在主题列表中显示。


### 3.5 锁定 / 解锁主题

主题的可用状态就写在 UiLauncherThemeHide2 里（竖线分隔的「已解锁」集合），所以在列表里选中一行就能：

- **锁定选中主题**：把该 id 从解锁集合里移除，PCL 重启后它回到隐藏状态；
- **解锁选中主题**：写回解锁集合（等价于 PCL 自己的 ThemeUnlock）；
- **一键锁定所有主题**：把 5、6、7、9、10、11、12、13 全部移出，只剩默认主题。

以下主题**不参与**锁定/解锁，点它们会直接给出原因：

| id | 主题 | 原因 |
| --- | --- | --- |
| 0–4 | 龙猫蓝 / 甜柠青 / 小草绿 / 菠萝黄 / 橡木棕 | 默认主题，本来就无需解锁 |
| 8 | 秋仪金 | 看 Rank 等级（CurrentRank ≥ 23），判定不走 UiLauncherThemeHide2 |
| 14 | 自定义 | 看已解锁隐藏主题数量（≥ 5 个） |
| 42 | 星空蓝 | PCL 内部恒为已解锁 |

> 如果 PCL 当前主题正好被锁掉，工具会提示「下次启动会回落到龙猫蓝（0）」——PCL 启动时的 ThemeCheckAll 就是这么处理的。

### 3.6 实时同步：PCL 换主题，工具跟着变

PCL 只在启动时读一次 `PCL\Setup.ini`，所以从工具改主题仍然是「写完重启生效」——工具不会再去点 PCL 的界面（试过，模拟鼠标点得太假，反而碍事，2.3.1.0 已经删掉）。

反方向是实时的：工具用 `FileSystemWatcher` 盯着 `PCL\Setup.ini`，PCL 内部换主题会立刻写回这个文件，工具读到后重算 HSL 并刷新自己的标题栏、按钮、导航颜色。实测：在 PCL 里点「菠萝黄」，工具日志打印「检测到 PCL 主题变化，已同步为 3」，整个窗口连同按钮一起变黄；点「自定义」，工具同步为 14 并跟随青色。

- **配色公式**：`PclTheme` 完整实现了 PCL 的 `ThemeRefresh`——每个主题的 HSL 三元组、主题 2 的 `±5` 色相偏移、主题 13 的 `-30/+10/+50`、主题 5 的单色三段、主题 12 的四段彩虹都在；主题 14 取 `UiLauncherHue/UiLauncherSat/UiLauncherLight-20`，渐变分量取 `UiLauncherDelta-90`。
- **自定义配色（14）**：主题页下方四条滑块（色调 0–360、饱和度 0–100、亮度 0–40、色调渐变 0–180），拖动即时预览；点「写入自定义颜色」把值写进 `Setup.ini`，PCL 重启后套用；「从 PCL 读回」把 PCL 里的值拉回来。
- 工具写字会短暂触发 watcher，所以同步逻辑带 120ms 去抖 + 900ms 自写屏蔽，避免自己改自己引发回环。

### 3.7 星空蓝按钮的注入与移除

「把星空蓝加入 PCL 设置列表（第 16 个按钮）」是**可选**的 IL 补丁，从 2.3.1.0 起它不再属于「一键解锁」：

- 位置挪到「主题列表」页，点一下才注入；旁边就是「从 PCL 设置列表删除星空蓝按钮」，可一键撤回；
- 「一键解锁全部下载功能」只打 11 处补丁（状态显示 11/11），不会再顺带把星空蓝按钮塞进 PCL；
- 42 的 ToolTip 用了原作者的梗：**生命、宇宙以及一切的终极答案...**（《银河系漫游指南》里 42 的梗，作者不是随手选的数字）。

### 3.8 外观设置：换 PCL 的背景图

PCL 的背景图来自 `PCL\Pictures\`，每次启动或点「刷新背景图片」时随机取一张。「外观设置」页把这件事搬到工具里：

- 列表显示 `PCL\Pictures` 下所有图片（排除 `.ini`/`.db`）与张数；
- **添加图片…** 多选复制进该文件夹，重名自动加 ` (2)`；
- **删除选中** / **打开文件夹**；
- 改完图片后重启 PCL（或在 PCL「设置 → 个性化」里点一下「刷新背景图片」）即可生效。2.3.2.0 删掉了工具里那个「让 PCL 立刻换一张」按钮——模拟点击别人的界面太脆弱，不如让用户自己点一下。

支持 png / jpg / bmp / gif / webp；分辨率不限，建议 1920×1080 以上。

---


## 四、土豆码（原功能）


PCL 的土豆码是 **ECDSA P-256 数字签名**：`SHA256(识别码 + 版本号 + 特性串)`，PCL exe 内置**公钥**（`RUNTMS…c+S`）。

- 官方私钥只在上游作者手里，本机、开源仓库、2.14/2.99 两个 exe、内嵌 MeloongCore 中都没有私钥，因此**任何"看起来像 Theme9"的码都无法被原版 PCL 验签通过**。
- 本工具提供两条互补路径：

| 模式 | 做法 | 代价 |
| --- | --- | --- |
| **① 直接解锁**（推荐，免补丁） | 按 PCL 自身 `ThemeUnlock` 规则写入 `UiLauncherThemeHide2` 并切换主题 | 不修改 PCL；等价于 PCL 内置解锁动作 |
| **② 安装双公钥** | 在 `ModSecret.CheckPotatoCode` 里插入一个 `PCL.DualVerify.Check(msg, sig)` 调用：先按官方公钥验，抛 `SecurityException` 再按本机公钥验 → 官方码与本机码同时可用 | 不用改 PCL 的界面逻辑；`--restore` 一键还原 |

界面：识别码自动探测 → 填特性（如 `Rank23,Update,Theme9`）→ 计算并复制；支持校验任意土豆码并区分「官方签名 / 本机签名」。

**土豆码格式**

```text
Key      = "CD" + 版本2字符 + base64(签名) + "#" + base64(UTF8(特性串))
解码      Key.Substring(4).Replace("p","=").Replace("%","p").Split('#')
签名消息  Identify + Key[2] + Key[3] + 特性串
校验      BCrypt.BCryptVerifySignature(ECDSA_P256, SHA256(消息), 签名, 公钥)   // 签名定长 64，公钥 blob 定长 72
```

**识别码**（`ModSecret.GetIdentify`）

```text
LastConfig = HKLM\SYSTEM\HardwareConfig\LastConfig（去 {} 并大写）
种子        = HKCU\Software\PCL\Identify
h          = GetStableHashCode(LastConfig + 种子).ToString("X") → EnsureLength(…,16)
识别码      = h[4..8]-h[12..16]-h[0..4]-h[8..12]
示例（虚构）：{03000200-0400-0500-0006-000700080009} + 4524884019744768
      → 73A9B39E380E5BD3 → B39E-5BD3-73A9-380E
```

**设置加密**（`Settings.DesEncrypt`）：DES-CBC / IV `95168702` / PKCS7 / base64，密钥 = `EnsureLength(GetStableHashCode("PCL"+识别码).ToString(), 'X', 8).Substring(0,8)`。

---

## 五、今日人品

PCL「百宝箱 → 今日人品」给出的 0–100 分完全由**日期 + 识别码**决定，跟网络、设备、运气都无关。工具用同一套算法复算，并且能反向用：

| 用法 | 说明 |
| --- | --- |
| **指定人品值 → 哪天出现** | 输入目标分数（0–100）与起始日期，向后逐日枚举，找出下一次命中的日期，并列出随后 5 次与 10 年内的出现次数 |
| **指定日期 → 多少分** | 输入任意日期，算出当天的人品值（含原始 `num` 与 PCL 原文吐槽） |

- 算法逐行取自 `PCL\PageOtherTest.cs:1499-1500`（对应本工具 `src\JrrpCalc.cs`）：

```csharp
h1  = StableHash($"asdfgbn{年内第几天}12#3$45{年}IUY");
h2  = StableHash($"QWERTY{识别码}0*8&6{当月几号}kjhg");
num = (int)Math.Round(Math.Abs(((double)h1 / 3.0 + (double)h2 / 3.0) / 527.0) % 1001.0);
人品 = num < 970 ? (int)Math.Round((double)num / 969.0 * 99.0) : 100;
```

- `StableHash` 就是 PCL 生成识别码、加密设置用的那套 64 位散列：`n = 5381; n = (n << 5) ^ n ^ c; return n ^ 0xA98F501BC684032F`（返回 `ulong`）。`Math.Round` 是 .NET 默认的银行家舍入，**必须按 double 复算**，改成整数运算会差 1 分。
- 注意两张哈希的分工：第一段用**年内第几天 + 年**，第二段用**识别码 + 当月几号**——所以同一天不同识别码、同一识别码不同年份的结果都不同。
- 识别码一栏可编辑：填别人的识别码即可算那台机器的结果（同识别码结果唯一、可复现）。
- 分数分布：`num` 在 0–1000 上近似均匀，`num ≥ 970`（31 个取值）直接给 100，其余每个分数约 0.98%。因此 **100 分约 3.1%，平均约 29.5 天出现一次**（10 年内实测 124 次）。
- 100 分在 PCL 里会顺带 `ThemeUnlock(13)` 解锁「欧皇彩」；工具只把这句话原样显示，**不改任何设置**。
- 枚举上限固定 10 年（3653 天），超过就报「10 年内没有出现」；一次完整枚举只是 3653 次散列计算，毫秒级完成。

**实测校验**：2026-11-04，工具用本机识别码算出 **46** 分；同一天 PCL 自己弹窗也是「你今天的人品值是：46！勉强还行吧……？」——逐字一致。

![工具的今日人品页](docs/shot-jrrp.png)

---

## 六、命令行

GUI 与命令行共用同一套逻辑（输出同时写入 `cli_last.txt`）：

```text
PCL Tools.exe --state                 查看识别码 / 设置 / 主题 / PCL 路径与补丁状态
PCL Tools.exe --gen Rank23,Update,Theme9   生成土豆码
PCL Tools.exe --check <土豆码>         校验（官方签名 or 本机签名）
PCL Tools.exe --unlock 9              免补丁解锁主题 9 并切换
PCL Tools.exe --theme 42              应用主题（支持 42 星空蓝）
PCL Tools.exe --themes                列出全部主题及可用状态
PCL Tools.exe --patch-download        解锁下载功能（11 处补丁，不再注入星空蓝按钮）
PCL Tools.exe --patch-theme42         只把星空蓝按钮加入 PCL 设置列表
PCL Tools.exe --restore-update        只恢复 PCL 自动更新（撤销 P7）
PCL Tools.exe --hide-theme42          从 PCL 设置列表移除星空蓝按钮
PCL Tools.exe --unpatch-download      还原原版 PCL
PCL Tools.exe --patch-status          查看补丁状态
PCL Tools.exe --install               安装双公钥（官方码 + 本机码）并把已存特性迁移进新码
PCL Tools.exe --restore               还原原版公钥
PCL Tools.exe --setpotato <土豆码>      直接写入 Potatoes（加密存储）
PCL Tools.exe --update                检查更新（读官网 version.json）
PCL Tools.exe --lock 9                锁定主题（从解锁列表移除）
PCL Tools.exe --lock-all              一键锁定全部普通隐藏主题
PCL Tools.exe --selftest              全套自检
```

---

## 七、验证记录

- **下载解锁**：对 2.99.2.0（build 422）实测，11 处补丁全部应用（该版本社区资源新增「地图」一栏，补丁后正常显示）；对 2.99.1.1（build 420）实测，11 处补丁全部应用（其中「整合包安装调度」在该版本已被 PCL 移除入口，自动跳过）；对 2.99.0.1（build 416）实测，11 处补丁全部应用；启动 PCL 后日志出现 `切换主要页面：Download`，并加载 `DlClientListLoader`、OptiFine / Fabric / NeoForge 列表（见 `PCL\Log1.txt`）；下载页完整显示「原版游戏 / 社区资源」与「开始下载」。
- **星空蓝按钮（第 16 个）**：补丁后打开「设置 → 个性化」，主题列表最后一行出现「星空蓝」单选按钮（UI 自动化枚举到 `星空蓝`，界面截图见 `docs/shot-theme.png`）；点击「龙猫蓝」→ `Setup.ini` 变为 `UiLauncherTheme:0`，点击「星空蓝」→ 变回 `UiLauncherTheme:42`，日志打印 `[ModSecret] 刷新主题：42`；鼠标悬停读取到的 ToolTip 为 `生命、宇宙以及一切的终极答案...`（42 的出处，见 3.2）。
- **单独撤销**：`--restore-update` 后补丁状态中「禁用自更新」变回 `[ ]`、PCL 启动正常；`--hide-theme42` 后「星空蓝主题按钮」变回 `[ ]`，重启 PCL 设置页恢复为 15 个主题按钮；再执行 `--patch-download` 会先还原原版再重打 11 处，状态回到 11/11。
- **还原**：`--unpatch-download` 后 exe SHA-256 回到 `2749AA5DE361FF35A857DD0CA6BA4B0C8AECAA68FEDEAC413F54CE3899DBA453`（6,019,072 字节）。
- **土豆码**：用户提供的官方样例码可校验为「官方签名通过」（载荷 `Rank23,Update,Theme8`），说明格式解码、签名消息构造与 base64 转义均正确。
- **今日人品**：2026-11-04 用本机识别码算出 46 分；PCL 2.99.0.1 自己弹窗显示「你今天的人品值是：46！勉强还行吧……？」，逐字一致（界面截图见 `docs/shot-jrrp.png`）。反向枚举：目标 100 分、起始 2026-11-04 → 下次 2026-12-13（39 天后），10 年内 124 次，与 31/1001≈3.1% 的概率吻合。
- **实时切换**：工具里选中「小草绿」点应用 → 日志「检测到 PCL 正在运行，正在通知它立刻切换…」→「已让 PCL 立刻切到「小草绿」。」，PCL 标题栏当场变绿并勾上单选钮；随后在 PCL 里点「菠萝黄」，工具日志「检测到 PCL 主题变化，已同步为 3。」并整窗变黄；PCL 切到「自定义」，工具同步为 14 并跟随青色（含标题栏渐变）。
- **外观设置**：把图片放进 `PCL\Pictures`，PCL 启动后随机用到；2.3.2.0 起工具只负责管理图片，不再模拟点击 PCL。
- **双公钥**：给 `D:\PCL2` 打上双公钥补丁后启动 PCL，`Potatoes` 里的本机码正常生效；随后在 PCL 里输入官方 Theme8 土豆码，日志输出「土豆码包含的特性：Rank23, Update, Theme8」并提示「已成功解锁！」——官方码与本机码同时在用。
- **写盘安全**：写回前全模块扫描分支/switch/异常处理边界，写回后重新加载断言标记；测试中曾捕获并修复「假加载器构造函数误匹配 `Action<LoaderTask>`」「switch 目标指向未入列对象」「`UIElementCollection.Add` 返回 int 未 pop 导致栈失衡」等问题，均已通过复检。

当前状态：

```text
识别码        （工具自动探测，见 --state）
本机公钥      RUNTMSAAAAAB1wMNFXNOo+xdQmLluAX7r6OcslxShJHwEQ0EGRju51tqcbh8t8uSOVi2q1KXNX+mUU9id9V6DCFagfBYKjkG2
PCL 主程序    （自动定位，2.99.2.0 / build 422）
下载功能      已解锁（11 / 11 补丁）
当前主题      UiLauncherTheme:42（星空蓝）
原版备份      backup\Plain Craft Launcher 2.exe.bak
```

---

## 八、目录结构

```text
D:\PCL Tools\
├─ PCL Tools.exe              主程序（WPF + 命令行，单文件，内嵌 Mono.Cecil）
├─ README.md                  本文件
├─ data\potato_key.txt        本机 P-256 私钥（请勿外传；丢失后已签发的码无法再生成/校验）
├─ backup\                    原版 PCL exe 备份（还原用）
├─ docs\                      界面与效果截图
├─ src\
│  ├─ PclWpf.cs               PCL Tools 核心源码（Core / Patcher / 命令行）
│  ├─ MainWindowWpf.cs        WPF 界面源码（四个页面）
│  ├─ JrrpCalc.cs             今日人品算法（与 PCL 逐行等价）
│  ├─ PclTools.cs             旧版 WinForms 界面源码（历史，已由 WPF 版取代）
│  ├─ AssemblyInfo.cs         版本信息
│  ├─ PotatoCalc.cs           旧版「土豆码计算器」源码（历史）
│  ├─ PCL-main\               PCL 开源源码（研究用）
│  └─ PCLDecompiled\ + ModSecret*.cs   2.99 反编译资料
└─ tools\                     逆向工具（ilspycmd）与 PCL 内嵌程序集
```

---

## 九、重新编译

本机用 .NET Framework 自带 `csc` 即可（无需 Visual Studio）：

```bat
csc /target:winexe /out:"PCL Tools.exe" /optimize+ /codepage:65001 ^
    /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Security.dll /r:System.Drawing.dll ^
    /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" ^
    /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" ^
    /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" ^
    /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll ^
    /r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll ^
    /r:Mono.Cecil.dll ^
    /resource:Mono.Cecil.dll,PclTools.Mono.Cecil.dll ^
    src\PclWpf.cs src\MainWindowWpf.cs src\JrrpCalc.cs src\AssemblyInfo.cs
```

- WPF 的三个程序集必须给**完整路径**（`csc` 不会去 GAC 里找它们），`System.Xaml.dll` 与 `netstandard.dll` 也来自 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\`。
- `netstandard.dll` 是因为 `Mono.Cecil` 是 netstandard2.0 目标，缺了会报 `CS0012: 类型“System.Object”在未被引用的程序集中定义`。
- 只需要 `PclWpf.cs` + `MainWindowWpf.cs` + `JrrpCalc.cs` + `AssemblyInfo.cs`；`PclTools.cs`、`PotatoCalc.cs` 是旧版源码，各自也带 `Main()`，一起编译会报重复入口。
- `Mono.Cecil.dll`（361,472 字节，0.11.6）可从 `PCL Tools.exe` 的内嵌资源里取出：`[Reflection.Assembly]::Load(bytes).GetManifestResourceStream('PclTools.Mono.Cecil.dll')`。
- 产物约 479 KB。`Mono.Cecil.dll` 以资源形式内嵌，运行时经 `AssemblyResolve` 加载，因此产物是单文件。

---

## 十、还原与卸载

1. **还原下载功能**：工具内「还原原版 PCL」或 `--unpatch-download`（同时会移除加入的星空蓝按钮，因为两者都是对 exe 的补丁）；
2. **还原主题**：在主题列表里选回原主题（如「龙猫蓝」），或手动把 `PCL\Setup.ini` 的 `UiLauncherTheme` 改回 `0`；
3. **撤掉本机公钥**（如装过）：`--restore`；
4. **删除土豆码**：`--setpotato 空`，或删除注册表 `HKCU\Software\PCL\Potatoes`；
5. **完全卸载**：删除 `PCL Potato` 文件夹即可（PCL 本体不受影响）。

---

## 十一、技术细节（补丁实现摘要）

补丁用 Mono.Cecil 直接编辑 IL，核心手法与验证：

| 手法 | 例子 |
| --- | --- |
| 单指令替换 | `ldc.i4.2`（Collapsed）→ `ldc.i4.0`（Visible） |
| 整段换一条 | 13 条「假加载器」构造 → 1 条 `ldsfld DlClientListLoader` |
| 控制流重建 | 限制 `throw` 三连原地改写为 `ldloc PackType` + `switch(10)`，插入 7 个 case 块（`call InstallPackXxx` + `leave`） |
| 方法体整体重建 | 无参 `ModpackInstall()`：`Dialogs.SelectFile` → 存闭包 → `RunInThread`，跨程序集引用从内嵌 `MeloongCore.Wpf.dll` 导入 |
| 分支重建 | 资源详情页 `ToListItem` 前插入 `TargetResourceType == ModPack` 判断，构造 `MyListItem/MyIconButton` 双委托 |
| 方法体桩化 | `ModSecret.UpdateStart` → 单条 `ret` |

覆盖 PCL 2.99.0.0 / 2.99.0.1 / 2.99.1.0 / 2.99.1.1 / 2.99.2.0 的方法签名与局部变量布局；版本不符时工具拒绝执行。

---

*本工具仅用于研究与本地功能恢复。请尊重 PCL 作者（Meloong）的授权规则与合规决定，勿分发修改后的程序。*
---

## 十二、检查更新与官网

### 12.1 检查更新

界面底部状态栏右侧有「检查更新」，命令行用 `--update`。

流程：`GET https://pt.laijalen.cn/version.json` → 取 `version` → 与 `Assembly.GetName().Version`（按 4 段整数）比较 → 有新版弹窗并给下载入口；没有则提示已是最新。

`version.json` 格式（仓库里 `site\version.json` 就是同一份）：

```json
{
  "version": "2.1.0.0",
  "date": "2026-11-04",
  "download": "https://pt.laijalen.cn/download/PCL%20Tools.exe",
  "notes": ["……"]
}
```

- 解析器是手写的（只找 `"key"` 后面的第一个字符串 / `[` … `]` 里的字符串），不依赖 JSON 库。
- 网络失败、域名没解析、文件缺失都只是返回 `error` 文本，界面显示「检查失败」，不会崩。
- 当前 `2.1.0.0`；域名没上线时 `--update` 会直接报 `未能解析此远程名称`。

### 12.2 官网

`site\` 是一份纯静态站点，丢到任意静态服务器即可：

```text
site\
├─ index.html
├─ version.json          检查更新用（见 12.1）
├─ README.md             部署与发版说明
├─ assets\               style.css / app.js / icon-256.png / icon-512.png / favicon.ico / shot-*.png
└─ download\PCL Tools.exe
```

- 深浅色：默认跟随系统，右上角可手动切换（记在 `localStorage`）；`?theme=light` / `?theme=dark` 可强制。
- `?static=1` 跳过进场动画，方便截图或生成静态预览。
- 发版要同步三处：`download\PCL Tools.exe`、`version.json` 的版本号、`index.html` 里的版本号与 SHA-256。
- Nginx 配置与发版步骤见 `site\README.md`。
---

## 十三、源码与发布

- 源码：<https://github.com/Jalen9428/PCL-Tools>（MIT）。仓库**不含官网源码**，只有 `src\` 四个 .cs、`README.md`、`LICENSE`、`PCL Tools.ico` 与 `docs\` 截图。
- 程序下载：官网 `download/PCL Tools.exe`（与仓库里的 `AssemblyInfo.cs` 版本号一致）。
- 版本号对应关系：`AssemblyInfo.cs` 的 `AssemblyVersion` = 官网 `version.json` 的 `version`。
- 每个版本打 tag 并建 Release，Release 里附该版本编译好的 `PCL-Tools.exe`。
- 仓库结构（不带本地备份与截图原件）：

```text
PCL-Tools\
├─ README.md / LICENSE / .gitignore
├─ src\                PclWpf.cs / MainWindowWpf.cs / JrrpCalc.cs / AssemblyInfo.cs
├─ site\               官网（index.html + assets + download + version.json）
└─ docs\               界面截图
```

重新编译见第九节；PCL Tools.ico 在仓库根目录，/win32icon 指向它即可。
