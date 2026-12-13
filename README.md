# AI 分流助手 · 3.0.0

Windows x64 桌面工具。选择应用，把匹配进程的网络连接交给本机 SOCKS5 代理。助手保留 Windows 系统代理、DNS 和默认路由设置。

[获取正式版](https://github.com/ZZC43013/ai-route-assistant/releases/latest) · [版本说明](CHANGELOG.md)

## 第一次使用

1. 下载并解压 AIRoute-3.0.0-win-x64.zip。在 PowerShell 中用 `Get-FileHash .\AIRoute-3.0.0-win-x64.zip` 与发布页提供的 SHA256SUMS.txt 核对。程序未做代码签名。
2. 在 Windows 10 / 11 x64 上准备 .NET Framework 4.8、Visual C++ x64 运行库和本机 SOCKS5 代理。关闭代理客户端的全局 TUN，保持客户端运行。退出旧版助手或其他 ProxiFyre 实例。
3. 启动 AIRoute.exe。默认连接 `127.0.0.1:7890`，可在设置中修改端口。当前支持无认证 SOCKS5。握手成功只代表代理端口可用。
4. 如缺少 Windows Packet Filter，可点击安装并确认。驱动安装需要管理员权限，可能短暂断网或要求重启。首次安装和启动引擎时需要访问 GitHub，见下方离线说明。
5. 选择应用并启动分流。重新打开目标应用，在应用内验证联网，并在代理客户端查看对应请求。要修改选择或端口，先停止分流。

## 应用与配置

- 内置 11 项预设，扫描当前用户的应用包、扩展目录、常用安装目录和 PATH。非标准安装位置请手动添加。应用升级或更换路径后请重新扫描。
- 可以从运行进程选择，也能浏览或拖入本地 EXE、指向本地 EXE 的快捷方式。快捷方式只取目标文件，忽略启动参数。自定义应用默认关闭，最多 200 项。鼠标悬停查看匹配路径。
- 默认选择已检测到的 Codex 桌面版和 Antigravity。Codex 桌面版包含同包 ChatGPT。VS Code 的 Codex 扩展独立可选。代理整个 Code.exe 会影响共享进程里的其他功能。避免添加共享解释器或代理引擎本身，以免扩大范围或形成回环。
- 设置自动保存在 `%LOCALAPPDATA%\AIRoute\v3\profile.json`。导出的 JSON 包含本机绝对路径，不要直接公开。导入会替换已有应用选择、端口与托盘选项，不会更改开机启动。跨机器迁移后需核对路径。
- 默认关闭窗口后驻留托盘，双击托盘图标恢复，右键可停止分流或退出。开机启动默认关闭，开启后仅启动助手。移动程序前请先关闭开机启动。

## 引擎与边界

使用 [ProxiFyre 2.10.0](https://github.com/wiresock/proxifyre/releases/tag/v2.10.0)（AGPL-3.0）及 [Windows Packet Filter 3.6.2.1](https://github.com/wiresock/ndisapi/releases/tag/v3.6.2)（按上游许可）。本发行包不包含这两个组件。助手调用独立进程，不注册代理服务。离线使用可将上游原始文件放入 `%LOCALAPPDATA%\AIRoute\v3`，名称如下。SHA-256 固定值见 Engine.cs。

- `ProxiFyre-v2.10.0-x64.zip`
- `Windows.Packet.Filter.3.6.2.1.x64.msi`（仅缺少驱动时需要）

进程匹配采用完整文件路径并关闭子进程继承。同一文件的所有实例共用一条规则。引擎使用普通权限，受保护进程、提权进程或其他辅助进程可能无法匹配。DNS 沿用现有设置，回环及引擎支持的局域网地址绕过，UDP 取决于上游代理能力。系统代理原已开启时，其他应用可能依旧使用它。当前版本不保证网络隔离。

助手异常退出后，先检查托盘及任务管理器中的引擎路径。诊断日志位于数据目录的 engine-2.10.0 子目录。卸载前关闭开机启动，退出助手，再移除程序和数据目录。网络驱动不会随助手退出而卸载；仅在确认其他程序不依赖它时通过 Windows 已安装应用卸载。

## 本地构建和检查

在 Windows x64 上用 PowerShell 执行 `.\build.ps1`，输出为 `dist\AIRoute.exe`。执行 `.\test.ps1` 可在临时目录测试窗口、规则、配置和快捷方式解析，无需启动网络引擎或安装驱动。测试会探测本机 7890 端口。

发布构建可使用 `.\build.ps1 -OutputDir dist\stable`。可选的 `.\tests\route.ps1` 会用正式版程序、运行中的 ndisrd 驱动和单独的测试目录启动 ProxiFyre。它只选择一个临时测试进程，尝试连接 1.1.1.1 的 TCP 443 端口，由本机模拟 SOCKS5 代理返回标记。未选中的对照程序和停用后的程序会尝试直接建立 TCP 连接，不发送应用层数据。此测试不检查 UDP、IPv6 或特定应用的登录状态。

## 许可证

AI 分流助手的原创代码与界面采用 [MIT 许可证](LICENSE)，也涵盖此前的 Beta 项目代码。第三方组件、商标、音乐和其他媒体素材不在此许可范围内，分别遵循各自的许可条款。
