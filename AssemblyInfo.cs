using System.Reflection;
using CesiumLoader.SDK.Manifests;

[assembly: AssemblyTitle("RelicAdvisorMod")]
[assembly: AssemblyVersion("1.7.0.0")]
[assembly: AssemblyFileVersion("1.7.0.0")]
[assembly: ModManifest("筹码推荐助手", "1.7.0", "QianNong",
    "轮到自己选筹码时，给首推候选卡点亮官方大拇指并在候选卡上显示一行紧凑推荐理由；支持在加载器设置里管理筹码预设（选用/编辑/导入/分享/删除，默认官方预设）、流派建议、红绿选/不选提示、刷新建议与更优概率、地图/难度识别、队友与前瞻估值。纯本地运行，不联网、不采集或上传任何数据；只读显示，不修改游戏数据、不代发对局操作。规则数据来自拾星助手（astral-chip-compass，CC BY-SA 4.0；代码移植自其 AGPL-3.0 实现）。",
    Permissions = ModPermission.ReadGameState | ModPermission.UI,
    SdkVersion = "4.4.0",
    Platforms = ModPlatform.Windows)]
