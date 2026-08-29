namespace Iov.Gat1400Simulator.Protocol;

public sealed record ViidResource(
    string Path,
    string ListWrapper,
    string ItemWrapper,
    string IdField);

public sealed record ViidCommand(
    string Key,
    string Title,
    string Method,
    string Path,
    string DefaultJson);

public static class ViidCatalog
{
    public static readonly ViidResource[] Resources =
    [
        new("/VIID/APEs", "APEListObject", "APEObject", "ApeID"),
        new("/VIID/APSs", "APSListObject", "APSObject", "ApsID"),
        new("/VIID/Tollgates", "TollgateListObject", "TollgateObject", "TollgateID"),
        new("/VIID/Lanes", "LaneListObject", "LaneObject", "LaneId"),
        new("/VIID/MotorVehicles", "MotorVehicleListObject", "MotorVehicleObject", "MotorVehicleID"),
        new("/VIID/NonMotorVehicles", "NonMotorVehicleListObject", "NonMotorVehicleObject", "NonMotorVehicleID"),
        new("/VIID/Faces", "FaceListObject", "FaceObject", "FaceID"),
        new("/VIID/Persons", "PersonListObject", "PersonObject", "PersonID"),
        new("/VIID/Things", "ThingListObject", "ThingObject", "ThingID"),
        new("/VIID/Scenes", "SceneListObject", "SceneObject", "SceneID"),
        new("/VIID/Images", "ImageListObject", "ImageObject", "ImageID"),
        new("/VIID/Files", "FileListObject", "FileObject", "FileID"),
        new("/VIID/VideoSlices", "VideoSliceListObject", "VideoSliceObject", "VideoSliceID"),
        new("/VIID/VideoLabels", "VideoLabelListObject", "VideoLabelObject", "VideoLabelID"),
        new("/VIID/AnalysisRules", "AnalysisRuleListObject", "AnalysisRuleObject", "AnalysisRuleID"),
        new("/VIID/Cases", "CaseListObject", "CaseObject", "CaseID"),
        new("/VIID/Subscribes", "SubscribeListObject", "SubscribeObject", "SubscribeID"),
        new("/VIID/SubscribeNotifications", "SubscribeNotificationListObject", "SubscribeNotificationObject", "NotificationID"),
        new("/VIID/Dispositions", "DispositionListObject", "DispositionObject", "DispositionID"),
        new("/VIID/DispositionNotifications", "DispositionNotificationListObject", "DispositionNotificationObject", "NotificationID")
    ];

    public static ViidResource? Find(string path)
    {
        path = path.TrimEnd('/');
        return Resources.FirstOrDefault(x =>
            path.Equals(x.Path, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(x.Path + "/", StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<ViidCommand> Commands { get; } = BuildCommands();

    private static List<ViidCommand> BuildCommands()
    {
        return
        [
            new("Register", "注册 Register", "POST", "/VIID/System/Register",
                """{"RegisterObject":{"DeviceID":"33010299011190000253"}}"""),
            new("UnRegister", "注销 UnRegister", "POST", "/VIID/System/UnRegister",
                """{"UnRegisterObject":{"DeviceID":"33010299011190000253"}}"""),
            new("Keepalive", "保活 Keepalive", "POST", "/VIID/System/Keepalive",
                """{"DeviceID":"33010299011190000253"}"""),
            new("Time", "校时 Time", "GET", "/VIID/System/Time", "{}"),
            new("Subscribe", "批量订阅", "POST", "/VIID/Subscribes",
                """{"SubscribeListObject":{"SubscribeObject":[{"SubscribeID":"","Title":"过车","SubscribeDetail":"13","ResourceURI":"","ApplicantName":"admin","ApplicantOrg":"模拟器","BeginTime":"20200101000000","EndTime":"20301231235959","ReceiveAddr":"","OperateType":"0","Reason":"测试"}]}}"""),
            new("Unsubscribe", "取消订阅", "PUT", "/VIID/Subscribes/{id}",
                """{"SubscribeObject":{"SubscribeCancelOrg":"模拟器","SubscribeCancelPerson":"admin","CancelTime":"","CancelReason":"手动取消"}}"""),
            new("SubscribeNotify", "订阅通知", "POST", "/VIID/SubscribeNotifications",
                """{"SubscribeNotificationListObject":{"SubscribeNotificationObject":[{"NotificationID":"","Title":"通知主题","SubscribeID":"","TriggerTime":"","InfoIDs":""}]}}"""),
            new("Disposition", "批量布控", "POST", "/VIID/Dispositions",
                """{"DispositionListObject":{"DispositionObject":[{"DispositionID":"","Title":"测试布控","DispositionCategory":"1","TargetFeature":"(1=测试)","PriorityLevel":3,"ApplicantName":"admin","ApplicantOrg":"模拟器","BeginTime":"20200101000000","EndTime":"20301231235959","OperateType":0,"DispositionStatus":0,"DispositionRange":1,"ReceiveAddr":""}]}}"""),
            new("DispositionRemove", "撤控", "PUT", "/VIID/Dispositions/{id}",
                """{"DispositionObject":{"OperateType":1,"DispositionRemoveOrg":"模拟器","DispositionRemovePerson":"admin","DispositionRemoveTime":"","DispositionRemoveReason":"手动撤控"}}"""),
            new("APEQuery", "查询采集设备", "GET", "/VIID/APEs", "{}"),
            new("APSQuery", "查询采集系统", "GET", "/VIID/APSs", "{}"),
            new("TollgateQuery", "查询卡口", "GET", "/VIID/Tollgates", "{}"),
            new("LaneQuery", "查询车道", "GET", "/VIID/Lanes", "{}"),
            new("MotorVehicleAdd", "上传机动车", "POST", "/VIID/MotorVehicles", DefaultMotorVehicleJson()),
            new("FaceAdd", "上传人脸", "POST", "/VIID/Faces", DefaultFaceJson()),
            new("PersonAdd", "上传人员", "POST", "/VIID/Persons",
                """{"PersonListObject":{"PersonObject":[{"PersonID":"","InfoKind":1,"SourceID":"","DeviceID":"","IDType":"111","IDNumber":"","Name":"张三","GenderCode":"1"}]}}"""),
            new("NonMotorAdd", "上传非机动车", "POST", "/VIID/NonMotorVehicles",
                """{"NonMotorVehicleListObject":{"NonMotorVehicleObject":[{"NonMotorVehicleID":"","InfoKind":1,"SourceID":"","DeviceID":"","HasPlate":"0"}]}}"""),
            new("MotorVehicleQuery", "查询机动车", "GET", "/VIID/MotorVehicles", "{}"),
            new("FaceQuery", "查询人脸", "GET", "/VIID/Faces", "{}")
        ];
    }

    private static string DefaultMotorVehicleJson() =>
        """
        {
          "MotorVehicleListObject": {
            "MotorVehicleObject": [
              {
                "MotorVehicleID": "",
                "InfoKind": 1,
                "SourceID": "",
                "TollgateID": "33010200001210000001",
                "DeviceID": "",
                "LaneNo": 1,
                "HasPlate": "1",
                "PlateClass": "99",
                "PlateColor": "1",
                "PlateNo": "浙A12345",
                "Speed": 40,
                "Direction": "1",
                "VehicleClass": "K33",
                "VehicleColor": "1",
                "PassTime": "",
                "NameOfPassedRoad": "测试路段"
              }
            ]
          }
        }
        """;

    private static string DefaultFaceJson() =>
        """
        {
          "FaceListObject": {
            "FaceObject": [
              {
                "FaceID": "",
                "InfoKind": 1,
                "SourceID": "",
                "DeviceID": "",
                "GenderCode": "1",
                "AgeUpLimit": 40,
                "AgeLowerLimit": 20,
                "LocationMarkTime": ""
              }
            ]
          }
        }
        """;
}
