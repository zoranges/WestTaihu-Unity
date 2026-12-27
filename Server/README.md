# 西太湖联机服务

客户端默认选择公网组队。HTTPS 健康检查地址为 https://8.155.137.222/westtaihu/squad/health 。游戏通道为 `wss://8.155.137.222/westtaihu/squad/v8`。Nginx 终止 TLS，仅将这两个精确路径转发到本机 127.0.0.1 的 31708 端口。原网站和 5011 端口的网页游戏各自保留。应用对公网证书执行正常校验，复用原有 IP 证书及自动续期定时器。

## 运行方式

- 服务器使用 .NET 10 的 ASP.NET Core 运行时。构建时共用游戏项目的碰撞网格和规则，使用 System.Numerics 适配向量运算。移动端仅发送操作，服务端统一处理战斗结果。房间和聊天存于进程内，重启服务会结束当前对局。
- 当前配置最多 16 个房间，每房 2～4 人。每个来源 IP 同时最多 16 条连接，握手受频率限制。单连接 4 小时后会重连。房主主动离开会解散房间，意外断线时预留 35 秒。队员退出会释放席位。六位码仅适合熟人组队，持码者在开战前可加入。
- 服务使用独立的动态系统用户。内存上限 320 MiB，CPU 配额为一个核心的 85%。对局状态约每秒下发 20 次，拥塞时只保留最新快照。16 个房间属于配置上限，未做满载压测。

## 重建与维护

在工程根目录用 .NET 10 SDK 执行 `dotnet publish Server/SquadService.csproj -c Release -o Logs/CloudService`。将同一构建的 SquadService.dll、SquadService.deps.json、SquadService.runtimeconfig.json、terrain.bytes 作为整体放进新的版本目录。

当前服务器安装根目录为 `/opt/westtaihu-squad`，版本目录为 `releases/081b`，`current` 指向运行版本。服务单元为 `westtaihu-squad.service`。升级前确认没有进行中的比赛，再切换 current，重启该独立服务，复核健康检查与房间测试。如需回退则切回原版本并重启。未修改代理配置时无需重新加载 Nginx。

代理的限流配置在 `/etc/nginx/conf.d/00-westtaihu-zones.conf`，公网 443 站点引用 `/etc/nginx/westtaihu-squad.inc`。原配置备份在安装根目录下的 backup-081。若停用服务，从 443 站点移除该 include，检查 nginx -t 通过后重新加载，停用独立服务即可。保留站点其他配置和原有证书。工程内不含服务器密钥。

检查状态使用 `systemctl status westtaihu-squad`。公网复测使用 `pwsh -NoProfile -File Tests/SquadCloudTest.ps1`，脚本会在已配置的公网服务创建短时测试房间。常规离线测试不会连接公网。
