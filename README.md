# FlClashAutoStart

登录 Windows 后，在网络可用时静默启动 FlClash，开启系统代理，并将主分组「节点选择」设为「新加坡SG-HY2」。支持 TUN 开启和关闭两种状态，保留当前 TUN 设置。

## 运行条件

- Windows x64，FlClash 安装在 `D:\FlClash\FlClash.exe`。适配版本为 0.9.5。
- 已选择配置、开启系统代理并关闭 FlClash 自带的开机启动。配置须包含上述主分组和节点，缺少时跳过自动启动。
- 连接 `web.wlan.bjtu` 时等待校园网认证成功，其他网络只检查直连。校园网登录可由独立的 `BJTUAutoLogin` 插件完成。

## 安装

从 [Releases](https://github.com/HaodongLang/FlClashAutoStart/releases) 下载 `FlClashAutoStart.zip` 并解压至 D 盘的临时目录，在解压目录打开 PowerShell，运行 `.\Install.ps1`。安装目录为 `D:\Apps\FlClashAutoStart`。

| 计划任务 | 行为 |
| --- | --- |
| `FlClashAutoStart` | 等待网络，检查当前配置，每次登录只启动一次。手动退出后不会自动重启。 |
| `FlClashFixedNode` | 等待 FlClash 完全退出，恢复固定节点，供下次手动启动使用。 |

运行期间可以临时切换节点。最小化到托盘再打开属于同一次运行。静默启动和自动运行是 FlClash 的全局设置，也会影响手动启动。插件在 FlClash 未运行时更新当前配置的 `profiles.selected_map` 主分组，保留其余分流选择。

## 状态与卸载

安装目录下的 `status.txt` 和 `node-status.txt` 分别记录启动与节点状态。检查范围为本机代理设置和监听端口，节点的远端可用性需另行确认。完整状态说明见 [README.txt](README.txt)。

卸载时从托盘退出 FlClash，再在 PowerShell 运行 `& D:\Apps\FlClashAutoStart\Uninstall.ps1`。卸载会移除两个计划任务并恢复原来的静默启动和自动运行开关。

## 从源码构建

在 D 盘的仓库根目录运行 `.\src\Build.ps1`，使用 Windows 自带的 .NET Framework 4.x 编译器。运行 `.\Tests.exe` 可检查网络判断、当前配置兼容性和模拟配置操作。构建后可运行 `.\Install.ps1` 安装。
