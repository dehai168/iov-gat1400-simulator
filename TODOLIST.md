# GAT1400 协议模拟器 TODOLIST

依据 `docs/GAT1400协议_v1.2.docx`（《公安视频图像信息数据库对接协议》V1.2 / GA/T 1400 VIID）开发。进度与 `docs/WORKLOG.md` 同步。

## P0 工程与交付

- [x] 阅读协议文档，梳理 URI、调用方式、上下级流程与 JSON 样例
- [x] 编写架构说明与本 TodoList
- [x] 初始化 C# / WinForms / .NET 8 工程
- [x] 编译通过并可启动界面
- [x] `--self-test` 验证上下级注册 / 保活 / 过车上报 / 目录查询
- [x] 新建同名 public GitHub 仓库并推送：https://github.com/dehai168/iov-gat1400-simulator

## P0 运行角色与连接

- [x] 启动时指定当前模拟器为**上级平台**或**下级平台**
- [x] 界面修改本机 DeviceID、用户、口令、监听端口
- [x] 多网卡勾选监听（指定 IPv4 或 0.0.0.0）
- [x] 多个对端：上级角色接入多个下级 / 下级角色接入多个上级
- [x] 配置持久化到 `%AppData%\Iov.Gat1400Simulator\config.json`

## P0 公共功能（注册认证）

- [x] `POST /VIID/System/Register`（`RegisterObject.DeviceID`）
- [x] `POST /VIID/System/UnRegister`
- [x] `POST /VIID/System/Keepalive`（默认约 5 分钟会话有效，周期保活）
- [x] `GET /VIID/System/Time`（`SystemTimeObject`）
- [x] 请求头 `User-Identify`（注册成功后携带 DeviceID）
- [x] 可选 HTTP Digest（兼容常见视图库对接）
- [x] 应答 `ResponseStatusObject`：RequestURL / StatusCode / StatusString / Id / LocalTime

## P0 级联：订阅 / 通知 / 布控 / 告警

- [x] `POST/PUT/DELETE /VIID/Subscribes`、`PUT /VIID/Subscribes/<ID>` 取消订阅
- [x] `POST/GET/DELETE /VIID/SubscribeNotifications`
- [x] `POST/PUT/DELETE /VIID/Dispositions`、`PUT /VIID/Dispositions/<ID>` 撤控
- [x] `POST/GET/DELETE /VIID/DispositionNotifications`
- [x] 下级按订阅 `ReceiveAddr` 回推通知；上级接收并入库

## P0 采集与目录

- [x] 采集设备 / 系统 / 卡口 / 车道：`APEs` `APSs` `Tollgates` `Lanes`
- [x] 机动车 / 非机动车 / 人脸 / 人员：批量新增、查询、修改、删除与单个 ID 操作
- [x] 物品 / 场景 / 图像 / 文件 / 视频片段元数据接口
- [x] 视频图像标签、分析规则、案事件元数据接口
- [x] 界面可编辑各指令 JSON 字段并发送

## P0 界面

- [x] 角色、网卡、对端列表、连接信息编辑
- [x] 指令协议字段表格 + JSON 预览
- [x] 运行日志与会话 / 资源统计
- [x] `--self-test` 本机双实例协议互连

## P1 增强

- [ ] 图像 / 文件 / 视频片段 `/Data` 二进制存取与界面选择本地图片推送
- [ ] 完整 GA/T 1400 查询条件（多字段 AND、分页 RecordStartNo / PageRecordNum 细化）
- [ ] 订阅明细 SubscribeDetail 按对象类型过滤推送
- [ ] 布控命中比对后自动告警
- [ ] HTTPS / 双向证书

## P2 质量

- [ ] 单元测试：Digest、JSON 包装、DeviceID、会话超时
- [ ] 两个进程互为上下级的自动化联调脚本
