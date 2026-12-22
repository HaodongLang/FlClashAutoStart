FlClash 开机后台自动连接

适用于本机 Windows x64 和 D:\FlClash\FlClash.exe（0.9.5）。
启动器、状态和原始开关记录位于 D:\Apps\FlClashAutoStart。

登录 Windows 后，当前用户的 FlClashAutoStart 计划任务会在后台等待网络就绪。
若连接 web.wlan.bjtu，会直接向 login.bjtu.edu.cn 查询本次认证状态。校园网登录仍由原插件负责。
在所有网络上，启动器会绕过代理，通过 HTTPS 访问 www.microsoft.com，失败时再尝试 www.baidu.com，确认直连可用。离线时继续等待。
网络就绪后，启动器在 FlClash 未运行时将它已有设置中的 silentLaunch 和 autoRun 打开。FlClash 自带的开机启动应保持关闭，系统代理应开启。TUN 开启和关闭均可，启动器保留现有设置。
静默启动和自动运行是 FlClash 的全局设置，也影响以后手动打开 FlClash 的行为。
开机启动前，插件将当前配置的“节点选择”设为“新加坡SG-HY2”。其他分组、订阅和分流规则保持原样。若当前订阅缺少此节点或格式无法识别，插件将跳过自动启动，不另选节点。
FlClashFixedNode 任务会在后台等待 FlClash 完全退出，随后将该主分组恢复到指定节点，供下次手动打开使用。运行时可以临时换节点。只隐藏窗口或从托盘打开仍属于同一次运行。若用户在退出后立即重启、退出时任务未运行或节点已被移除，直接手动打开可能沿用原选择。
插件使用 Windows SQLite 接口，只在 FlClash 未运行时修改现有数据库中当前配置的 selected_map 对应条目。若配置格式变化，需重新验证兼容性。
每次登录只启动一次，已运行则跳过。手动退出后不会自动重启。启动器不监控后续网络切换。
启动后只检查 Windows 系统代理及其本地监听端口，不检测节点的远端可用性。

状态文件 D:\Apps\FlClashAutoStart\status.txt 只保留最近状态。
节点检查结果记录在同目录的 node-status.txt。fixed-node-ready 表示已保存指定节点，pending-app-exit 表示等待完全退出，fixed-node-unavailable 表示未匹配到节点或主分组。
waiting-network / waiting-ssid 表示等待网络或无线网络识别。
waiting-campus-login 表示等待校园网认证。
waiting-direct-internet 表示等待外网直连。
already-running-proxy-ready 表示检测到应用已运行且本地代理已开启。
proxy-ready 表示启动后已检测到本地代理。
proxy-not-confirmed 表示 60 秒内未确认系统代理。
no-profile 表示没有选中配置。
system-proxy-disabled 表示系统代理开关已关闭。
duplicate-autostart 表示 FlClash 内置的开机启动也已打开。

重新安装时解压到 D 盘，在解压目录的 PowerShell 中运行 .\Install.ps1。
卸载时从托盘退出 FlClash，再运行 D:\Apps\FlClashAutoStart\Uninstall.ps1。卸载程序会恢复安装前的两个开关，保留 FlClash 和校园网插件。
源码位于 src 目录。运行 .\src\Build.ps1 构建，Tests.exe 可测试网络判断和模拟配置。压缩包中只有固定节点名称，不包含账号、订阅链接、节点密钥、个人配置或日志。
