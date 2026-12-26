# 隐私说明与发布审计

**结论：PowerTimer 不收集、不上传、不出售任何个人数据，也不包含联网功能。**

## 数据流

| 场景 | 读取 | 写入 | 网络 |
| --- | --- | --- | --- |
| 正常使用 | 由 Windows 提供的电源能力状态（睡眠 / 休眠是否可用） | 无设置、无历史、无缓存、无日志 | 无 |
| 立即/定时执行 | 当前系统时间 | 由 Windows 自身处理电源状态 | 无 |
| 计时结束 / 取消 | 无 | 无 | 无 |
| 演练模式 `--dry-run` | 当前系统时间 | 仅追加“时间戳 + 动作/命令”到指定文件；未指定时写入 `%TEMP%\PowerTimer-dryrun.log` | 无 |
| 自测程序 | 临时 trace 文件 | 写入后随即删除 | 无 |

程序不读取用户名、计算机名、IP、MAC 地址、浏览器数据、剪贴板、文件列表或任何账号信息。

## 会调用的系统操作

| 操作 | 接口 / 命令 | 触发条件 |
| --- | --- | --- |
| 立即关机 | `shutdown.exe /s /f /t 0` | 用户选择关机、立即执行并在确认框确认 |
| 定时关机 | `shutdown.exe /s /f /t <秒> /c "PowerTimer scheduled shutdown"` | 用户选择关机、定时执行并确认（非演练模式） |
| 取消定时关机 | `shutdown.exe /a` | 计时由 Windows 接管时，用户点击「取消定时」或确认退出 |
| 睡眠 / 休眠 | `powrprof.dll` 的 `SetSuspendState` | 用户立即执行并确认，或应用内计时到点 |
| 能力查询 | `powrprof.dll` 的 `IsPwrSuspendAllowed` / `IsPwrHibernateAllowed` | 启动时检查卡片是否可用 |

不调用 PowerShell、CMD、注册表、计划任务、服务安装、开机启动或任何安装程序；清单声明 `requestedExecutionLevel = asInvoker`，不请求管理员权限。

## 仓库与二进制审计

发布前执行以下检查（脚本见 [tools/privacy-audit.ps1](tools/privacy-audit.ps1)）：

- 源代码与脚本中不存在网络 API、Socket、WebClient、HttpClient、遥测或外部提交地址。
- 仓库文本文件中不存在个人路径、用户名、邮箱、令牌、私钥或带凭证的 URL。
- 编译出的 `PowerTimer.exe` 不包含本地工作区路径、用户名或密钥特征串。
- 仓库只包含本项目的源码、测试、图标、文档与绿色版可执行文件；`dist` 中的测试产物与日志被忽略。

GitHub 仓库本身的提交记录会显示发布者使用的 GitHub 账号，这是 GitHub 平台行为，与本软件运行时无关。

## 权限说明

- 睡眠 / 休眠是否可用由 Windows 和设备决定，程序只做查询与调用。
- 若需要启用休眠，请在管理员终端自行运行 `powercfg /hibernate on`；本软件不会自动修改系统设置。
