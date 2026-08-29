# GAT1400 模拟器架构

## 协议依据

`docs` 中的对接文档基于 GA/T 1400.X-2017 视图库（VIID）：HTTP + UTF-8 JSON。

- URL：`<Protocol>://<Hostname>:<Port><URI>(?query)`
- 方法：GET / POST / PUT / DELETE
- 头：`Content-Type` / `Accept` = `application/json;charset=utf-8`；注册后带 `User-Identify`
- 时间字段：`yyyyMMddHHmmss`

## 上下级

文档约定：谁消费回传数据谁是**上级**，提供数据的一方是**下级**。

| 方向 | 行为 |
| --- | --- |
| 下级 → 上级 | Register / Keepalive / UnRegister；上传采集对象；按 ReceiveAddr 推送通知 / 告警 |
| 上级 → 下级 | 订阅 Subscribes、布控 Dispositions、查询目录与历史 |

因此**两种角色都要起 HTTP 服务**：上级收注册和数据，下级收订阅和布控。

运行时在界面选择角色：

- **上级平台**：监听多网卡；接受多个下级注册；可向多个下级发订阅 / 布控 / 查询。
- **下级平台**：监听多网卡；向多个上级注册并保活；接收订阅后向各上级 ReceiveAddr 推送。

## 进程结构

```
WinForms UI (MainForm)
    └── SimulatorHost
            ├── ViidHttpServer   Kestrel，按勾选网卡 Listen
            ├── ViidStore        内存资源库 + 注册会话
            └── ViidClient       对每个 Peer 出站（Digest + User-Identify）
```

配置：`%AppData%\Iov.Gat1400Simulator\config.json`。

## 资源路由

除 `/VIID/System/*` 外，集合资源按统一包装处理：

`{XxxListObject: { XxxObject: [ ... ] }}`，单项用对象内 ID 字段（如 `MotorVehicleID`、`ApeID`）。

`/<ID>`、`/<ID>/Info`、`/<ID>/Data` 分别对应整对象、信息、二进制（Data 先占位）。

## 界面字段

指令目录给出默认 JSON（来自协议示例）。用户在表格中改字段，或直接改 JSON，再对选中对端发送。连接信息（对端 Host/Port/DeviceID/账号）同样可在界面改。
