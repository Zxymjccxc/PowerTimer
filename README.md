# PowerTimer · 电源定时助手

一个完全离线、无需安装的 Windows 桌面小工具：让电脑在指定时间 **关机、睡眠或休眠**，也可以立即执行。原生 WinForms 编写，单文件 `PowerTimer.exe`（约 85 KB），不联网、不收集任何数据。

![PowerTimer 主界面（演练模式）](docs/screenshot-main.png)

> 截图取自演练模式，用于展示三种动作；真实运行时，系统未启用的动作会自动标记为“未启用”。

## 功能

- **三种动作**：关机、睡眠、休眠。设备未启用或不支持的功能会显示“未启用”，点击后会说明原因。
- **两种执行方式**：
  - 立即执行：二次确认后立刻发出电源指令。
  - 定时执行：15 分钟 / 30 分钟 / 1 小时 / 2 小时快捷预设，或用加减按钮、鼠标滚轮自定义 **1 分钟 ～ 23 小时 59 分钟**。
- **清晰倒计时**：右侧环形进度、剩余时间、目标时刻、计时方式；窗口标题同步显示倒计时。
- **随时取消**：计时期间可一键取消；关闭窗口时计时不会中断，而是隐藏到系统托盘继续运行。
- **系统托盘**：显示剩余时间，支持恢复主界面、取消定时和退出。
- **单实例**：再次启动程序会唤回已隐藏的窗口，而不是打开第二份。
- **隐私友好**：没有网络请求、遥测、自动更新、开机启动或历史记录，不需要管理员权限。
- **演练模式**：`--dry-run` 只记录即将执行的命令，适合审查与测试，不会真的关机或睡眠。

![PowerTimer 倒计时界面（演练模式）](docs/screenshot-countdown.png)

## 下载与运行

1. 下载 [dist/PowerTimer.exe](dist/PowerTimer.exe)。
2. 双击运行。程序是绿色单文件，不写注册表、不需要安装。
3. 选择动作与时间，点击主按钮并在确认框中确认即可。

**系统要求**：Windows 10 / Windows 11（x64），系统自带的 .NET Framework 4.8。Windows 7 / 8 未测试。

> 如果从浏览器下载后被 SmartScreen 提示“未知发布者”，这是因为没有购买代码签名证书。可核对源码后自行执行 `build.ps1` 重新编译。

## 使用说明

### 定时关机

- 选择「定时执行」并设定时长，确认后由 Windows 的 `shutdown.exe` 接管倒计时：
  `shutdown.exe /s /f /t <秒数> /c "PowerTimer scheduled shutdown"`。
- 因此即使关闭本软件，关机仍会执行；重新打开软件后界面不再知道这个计划，若要取消，可在开始计时的同一个程序实例里点「取消定时」，或手动运行 `shutdown /a`。
- 在本软件内取消会调用 `shutdown.exe /a`。
- 立即关机执行 `shutdown.exe /s /f /t 0`，会强制关闭正在运行的程序，请先保存工作。

### 定时睡眠 / 休眠

- 睡眠和休眠无法交给 `shutdown.exe` 定时，由软件内部倒计时到点后调用 Windows 电源接口 `SetSuspendState`。
- 计时期间请保持软件运行。点击窗口关闭按钮会自动隐藏到托盘继续计时；只有从托盘菜单选择「退出 PowerTimer」才会取消计时（退出前会再次确认）。
- 若「休眠」显示为“未启用”，通常是系统关闭了休眠功能。可在管理员终端运行 `powercfg /hibernate on` 后重新打开本软件。

### 计时期间

- 动作、预设时长、立即/定时切换都会被锁定，只保留「取消定时」。
- 到点后界面自动回到待命状态，窗口标题恢复为 `PowerTimer · 电源定时助手`。
- 关闭窗口且没有进行中的计时时会直接退出并移除托盘图标。

### 键盘操作

- `Tab` / `Shift+Tab` 在控件间移动，`Enter` 或 `空格` 激活按钮、卡片和预设。
- 分段切换支持方向键；时长加减控件支持方向键、`Home`、`End` 与鼠标滚轮。
- 确认框默认焦点在取消按钮，`Esc` 可关闭确认框；破坏性操作需要再次确认。

## 演练模式（不会执行真实操作）

```powershell
.\dist\PowerTimer.exe --dry-run --trace .\dryrun-trace.log
```

- 窗口和托盘会明确标注「演练模式」。
- 所有计划执行的命令只追加到 trace 文件（UTF-8，仅包含时间戳与动作），不会调用 `shutdown.exe`，也不会让系统睡眠或休眠。
- 不传 `--trace` 时，默认写入 `%TEMP%\PowerTimer-dryrun.log`。
- 演练模式下所有动作都显示为可用，便于在没有休眠硬件的环境中检查界面。

## 从源码构建

无需 Visual Studio 或 .NET SDK，使用 Windows 自带的 .NET Framework 4.8 C# 编译器即可：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

输出为 `dist\PowerTimer.exe`。如果 PowerShell 已允许本地脚本，也可以直接运行 `.\build.ps1`。

运行核心逻辑自测：

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

重新生成图标（可选）：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\make-icon.ps1
```

### 项目结构

```text
PowerTimer/
├─ src/
│  ├─ Program.cs          入口、命令行解析、单实例与唤回窗口
│  ├─ MainForm.cs         主界面绘制、计时流程、托盘与退出逻辑
│  ├─ Controls.cs         自绘按钮、动作卡片、分段切换、步进器、倒计时面板
│  ├─ DialogForm.cs       确认 / 提示弹窗
│  ├─ PowerActions.cs     电源指令封装、倒计时模型、时间格式与校验
│  ├─ Ui.cs               主题、字体、绘图与图标
│  ├─ AssemblyInfo.cs     程序集元数据
│  └─ app.manifest        DPI 感知、asInvoker、Windows 10/11 兼容声明
├─ tests/
│  ├─ SelfTest.cs         核心逻辑自测（无界面、无真实电源调用）
│  └─ run-tests.ps1
├─ tools/make-icon.ps1    生成 assets/app.ico
├─ assets/                图标
├─ docs/                  README 截图
├─ dist/PowerTimer.exe    已编译的绿色版程序
├─ build.ps1
├─ PRIVACY.md
└─ LICENSE
```

## 验证范围

已验证：

- 核心自测全部通过：时长校验、关机参数生成、时间格式化、倒计时模型、执行路由、演练追踪（7 组）。
- 在 150% DPI、Windows 11 上实际渲染并检查主界面、立即执行页、倒计时进行中、取消后提示、确认弹窗。
- 通过真实鼠标点击走通演练流程：立即关机 / 立即睡眠 / 立即休眠（确认后各自只写一条对应的执行记录）、1 分钟定时关机（到点约 60.06 秒后触发、自动解锁并显示完成提示）、取消计时（取消后不再触发）。
- 0 分钟校验：不弹出确认框、不写入执行记录，界面内联提示“请先设置大于 0 的时长”。
- 正常模式下，当前测试机报告“睡眠”未启用，界面将其标记为“未启用”并阻止选择；这验证了设备能力检测分支。
- 计时中关闭窗口 → 隐藏到托盘且进程存活 → 再次启动程序唤回原窗口 → 取消定时 → 无计时时关闭窗口退出。

未在自动化测试中真实触发：

- 真实的系统关机、睡眠、休眠（避免中断当前工作环境）。相关的 Windows 接口与参数已按官方用法封装，但实际效果仍取决于目标电脑的电源设置、驱动与固件。首次使用建议先保存工作并分别手动验证一次。
- 需要管理员权限的“关闭休眠”/“重新启用休眠”系统设置；软件本身不需要管理员权限，也不会修改这些设置。

## 隐私与安全

详见 [PRIVACY.md](PRIVACY.md)。简要说明：

- 没有网络代码，不包含任何 HTTP/Socket/遥测/统计/更新组件。
- 不读取、不写入个人文件；仅读取系统电源能力，并按用户操作调用 Windows 电源指令。
- 不保存设置或历史；只有在显式使用 `--dry-run` 时才会写本地演练日志。
- 清单声明 `asInvoker`，不需要管理员权限。

## 许可证

[MIT](LICENSE) © 2026 PowerTimer contributors
