# IOV GAT1400 协议模拟器

基于 C# WinForms 的 GA/T 1400（视图库 VIID）协议模拟器。运行时可指定本实例为**上级平台**或**下级平台**，在界面中修改连接信息与指令字段，支持多个对端接入和多网卡监听。

协议依据见 `docs/GAT1400协议_v1.2.docx` 与 [docs/protocol-notes.md](docs/protocol-notes.md)。任务清单见 [TODOLIST.md](TODOLIST.md)，开发记录见 [docs/WORKLOG.md](docs/WORKLOG.md)。

## 功能

- 启动角色：上级平台 / 下级平台
- 本机 DeviceID、用户、口令、端口、Digest、`User-Identify`
- 勾选一块或多块网卡监听（含 `0.0.0.0`）
- 多个上级或下级对端：主机、端口、DeviceID、账号
- 注册 / 保活 / 注销 / 校时
- 订阅、通知、布控、告警
- 采集目录（APE/APS/卡口/车道）与机动车、人脸、人员等对象的增删改查
- 指令 JSON 字段可在表格中编辑后发送

## 运行环境

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（开发）或 .NET 8 Desktop Runtime（运行）

## 编译

```bash
dotnet build Iov.Gat1400Simulator.slnx -c Release
```

运行：

```bash
dotnet run --project src/Iov.Gat1400Simulator -c Release
```

生成结果位于 `src/Iov.Gat1400Simulator/bin/Release/net8.0-windows/Iov.Gat1400Simulator.exe`。

## 使用说明

1. 选择角色。下级会向对端列表中的上级做 Register + Keepalive；上级监听并接受下级注册。
2. 勾选监听网卡，填写本机 DeviceID 与端口。两个实例互连时端口不能冲突。
3. 在中间添加对端（对方 IP/端口/账号/DeviceID）。
4. 右侧选择指令，改字段或 JSON，发送到选中对端或全部对端。
5. 配置保存在 `%AppData%\Iov.Gat1400Simulator\config.json`。

本地互测：开两个进程，一个上级端口 8080，一个下级端口 8081 并指向 `127.0.0.1:8080`。也可运行无界面自测：

```bash
dotnet run --project src/Iov.Gat1400Simulator -c Release -- --self-test
```

## License

MIT
