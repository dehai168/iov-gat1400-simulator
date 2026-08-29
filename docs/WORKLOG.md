# 开发记录

## 2026-08-29

- 解析 `docs/GAT1400协议_v1.2.docx`：VIID URI 一览、注册保活、订阅通知、布控告警、JSON 包装与附录对象。
- 确认本文件为 GA/T 1400 精简对接说明：注册后用 `User-Identify`；保活窗口约 5 分钟；上级订阅、下级按 `ReceiveAddr` 回推。
- 编写 `TODOLIST.md`、`docs/architecture.md`，按同类 ONVIF WinForms 模拟器建立 .NET 8 工程。
- 实现角色切换、多网卡监听、多对端、公共功能与级联/采集主路径，界面可编辑协议字段。
- `dotnet build` Release 零警告通过；`dotnet run -- --self-test` 验证上级/下级 Register、Keepalive、MotorVehicles、APEs。
- 已创建 public 仓库并推送：https://github.com/dehai168/iov-gat1400-simulator
