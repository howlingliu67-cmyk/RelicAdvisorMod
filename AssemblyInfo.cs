using System.Reflection;
using CesiumLoader.SDK.Manifests;

[assembly: AssemblyTitle("RelicAdvisorMod")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]
[assembly: ModManifest("筹码推荐助手", "1.6.0", "QianNong",
    "轮到自己选筹码时，在游戏内浮窗给出三张候选的推荐度、首推与理由；支持流派建议、红绿选/不选提示、刷新建议、地图/难度识别、队友与前瞻估值。纯本地运行，不联网、不采集或上传任何数据；只读显示，不修改游戏数据、不代发对局操作。规则数据来自拾星助手（astral-chip-compass，CC BY-SA 4.0；代码移植自其 AGPL-3.0 实现）。",
    Permissions = ModPermission.ReadGameState | ModPermission.UI,
    SdkVersion = "4.4.0",
    Platforms = ModPlatform.Windows)]
