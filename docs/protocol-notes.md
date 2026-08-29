# 协议要点（摘自 docs 对接文档 V1.2）

## 公共功能

| 功能 | URI | 方法 |
| --- | --- | --- |
| 注册 | `/VIID/System/Register` | POST |
| 注销 | `/VIID/System/UnRegister` | POST |
| 保活 | `/VIID/System/Keepalive` | POST |
| 校时 | `/VIID/System/Time` | GET |

注册体：`{"RegisterObject":{"DeviceID":"33010299011190000253"}}`  
保活体（文档示例）：`{"DeviceID":"..."}`（同时兼容 `KeepaliveObject` 包装）  
成功应答含 `ResponseStatusObject`：`StatusCode=0` 表示正常。

## 级联

| 功能 | URI |
| --- | --- |
| 订阅 | `/VIID/Subscribes` |
| 取消订阅 | `PUT /VIID/Subscribes/<ID>` |
| 通知 | `/VIID/SubscribeNotifications` |
| 布控 | `/VIID/Dispositions` |
| 撤控 | `PUT /VIID/Dispositions/<ID>` |
| 告警 | `/VIID/DispositionNotifications` |

订阅者 = 上级；被订阅者 = 下级。通知推到订阅里的 `ReceiveAddr`。

## 采集上传（下级 → 上级）

`/VIID/VideoSlices` `/VIID/Images` `/VIID/Files` `/VIID/Persons` `/VIID/Faces`  
`/VIID/MotorVehicles` `/VIID/NonMotorVehicles` `/VIID/Things` `/VIID/Scenes`  
`/VIID/VideoLabels` `/VIID/AnalysisRules`

## 目录查询

`/VIID/APEs` `/VIID/APSs` `/VIID/Tollgates` `/VIID/Lanes`

时间格式：`yyyyMMddHHmmss`。字符集 UTF-8。
