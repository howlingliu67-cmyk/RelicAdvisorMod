# 筹码推荐助手（RelicAdvisorMod）

为《吉星派对 / Astral Party》写的 CesiumLoader 模组，适配 AstralParty.Toys 工具箱。
轮到自己选筹码时，按**当前角色 + 已持有筹码 + 轮次**给三张候选筹码打分，弹出一个小面板显示推荐度百分比、首推和理由短语。

> 思路与规则数据借鉴自开源工具 **拾星助手（astral-chip-compass）**，但本模组是游戏内 CesiumLoader 模组：直接读游戏事件与状态，不需要 OCR 截图，也不注入游戏逻辑；纯只读显示，不发送任何对局操作。

## 显示效果

```
筹码推荐 · 凛 · 第 4 轮
★ 标记喷罐  推荐度 90%  首推
    书页一张施加 2 层标记；推荐流派：标记
· 标靶  推荐度 9%
    出牌前先施加标记；推荐流派：标记
· 鹰眼瞄具  推荐度 <1%
    较少挑战怪物，攻击力加成收益低；推荐流派：标记
```

- 默认按推荐度从高到低排；可在配置里改成按游戏内候选顺序。
- 同系列严格上位替代（如三张拳击手套同时出现）会标「被XX上位替代」且不参与推荐度比较。
- 面板位置、字号、显示时长等都在 `config.json` / Toys 模组配置页里改。

## 当前实现范围（v1.6.0）

已移植拾星助手的完整推荐引擎：

- 自动层：角色专属规则、特性规则、通用规则（加分取最高 + 其余按 `extra_rule_factor` 合并为「其他特性」，扣分逐条列出）
- 大数据规则（全体 + 角色专属）
- 组合规则（含治愈来源 × 美工刀按层数折算）
- 概率型预判：开套预判、治愈来源提前加分/折算、美工刀预判
- 推荐流派加分、`keep_schools` 保流派扣分、已进入流派按推荐流派计算、**锁流派**
- 困难及以上难度的生存类筹码加分、**收入折算**
- **队友调分**（含「队友刚需排第二」）、**前瞻估值**
- 同系列严格上位替代、**循环往复专属估值**
- 选人后的流派建议（默认辅助流/主C流、队友主C倾向）、偏主C筹码红绿提醒（1.2.0）
- **本地补充冲突规则**（1.4.0）：半血类筹码（肾上腺素-高效/磨刀石）与回血/治愈类筹码的冲突，覆盖希罗/Z3000/帕帕拉/照；规则在 `tools/local_conflicts.json`，转换时合并，不覆盖上游数据
- **刷新行**（1.5.0）：有剩余刷新次数时把“刷新”作为一项参与推荐度与首推比较，可提示预计优于/不如当前最佳及概率
- **地图与难度识别**（1.5.0）：读取房间 MapId / Difficulty，换算地图名与 普通/困难/噩梦/疯狂/极限；支持噩梦摩托头盔加分、极限难度专属加分、按难度取地图进度上限/任务等级
- **自定义筹码方案**（1.5.0，简化版）：config.json 的 `customScheme` 填 JSON（hero/name/must/recommend/optional/avoid），按档位重排并显示档位标签；详见目录下说明
- **卡面标注**（1.6.0，1.7.0 修复溢出）：在候选卡描述前插入一行紧凑理由（前缀+推荐度+截断后的单个理由短语，避免超出卡面被截断），首推卡点亮官方大拇指图标，刷新按钮下方常显「建议刷新/不建议刷新 + 更优概率」；关闭 `annotateCards` 则改用悬浮窗显示完整推荐
- **筹码预设**（1.7.0）：在加载器（Toys）模组设置页里选用/编辑/导入/分享/删除预设，默认使用官方预设；预设存于模组目录 `presets.json`
- 按 `[softmax] temperature = 18` 折算推荐度百分比（最大余数法取整）

**仍缺：** 自定义方案的完整参考口径（收入降档、拿不到往后排、刷新行等）、地图 MapId 与拾星助手图名的运行时逐图核验。

## 安装 / 卸载

- 已部署到：`<游戏目录>\AstralParty_ModLoader\mods\RelicAdvisorMod\`
  （`RelicAdvisorMod.dll` / `.pdb` / `RelicAdvisorMod.json` / `config.json` / `data\advisor_data.json`）
- 重启游戏生效，Toys 模组列表里会显示「筹码推荐助手」。
- 卸载：关闭游戏后删除该文件夹即可；或在 Toys 里停用。
- 分发压缩包：`dist/RelicAdvisorMod-1.7.0.zip`（解压到 `mods/` 即可）。

## 筹码预设（1.7.0）

全部在加载器 **AstralParty.Toys → 模组 → 筹码推荐助手 → 配置** 里完成，无需热键：

- `activePreset`：当前使用的预设名称，默认 **官方预设**（不套用自定义档位，按官方推荐规则计算）。把 `presetList` 里的名称填到这里即切换。
- `presetList`（只读，自动更新）：当前可用预设列表。
- `presetManage`：编辑 / 新建 / 导入预设。粘贴一行方案文本后保存设置，模组自动处理并清空该栏：
  - 格式：`【方案名】角色｜必选：A、B｜推荐：C｜可选：D｜不选：E｜说明：…｜作者：…`
  - 角色填「通用」或留空适用所有角色；同名预设会被覆盖修改，新名称则新建。
  - 兼容拾星助手「筹码方案 v2/v3」可读分享文本（地图段自动忽略）以及旧版 `customScheme` JSON。
  - 想修改已有预设：先用 `presetShare` 把它的文本生成到 `presetShareText`，改完粘贴回 `presetManage` 保存即可覆盖。
- `presetDelete`：要删除的预设名称；保存后自动删除并清空。若删的是当前预设会自动切回官方预设；官方预设不可删除。
- `presetShare`：要分享的预设名称（留空或填「当前」= 当前预设）；保存后分享文本写入 `presetShareText` 并清空此项。
- `presetShareText`：由模组生成的分享文本（与拾星助手可读格式兼容），复制给他人即可。
- `presetStatus`：最近一次操作的结果提示（成功/失败/未识别筹码等）。
- 旧配置里的 `customScheme` 会在首次启动时自动迁移为筹码预设。

## 配置项（config.json）

| 键 | 默认 | 说明 |
|---|---|---|
| `enabled` | `true` | 总开关 |
| `fontSize` | `18` | 面板字号 12–32 |
| `panelWidth` | `360` | 面板最小宽度（像素） |
| `offsetX` | `24` | 面板距屏幕左边缘 |
| `offsetY` | `240` | 面板距屏幕顶部 |
| `displaySeconds` | `45` | 自动隐藏秒数；`0` = 选定/离开对局前不隐藏 |
| `showPercent` | `true` | 显示推荐度百分比 |
| `showReasons` | `true` | 显示理由短语 |
| `maxReasons` | `2` | 每张候选显示的理由条数 0–3 |
| `sortByPercent` | `true` | 按推荐度排序（关闭则按游戏内顺序） |
| `debugLog` | `false` | 在加载器日志里输出每次推荐的候选、分值和分项 |
| `customScheme` | `""` | 自定义筹码方案 JSON（hero/name/must/recommend/optional/avoid），留空不用 |
| `annotateCards` | `true` | 是否在候选卡描述前插入一行紧凑理由、点亮首推大拇指并显示刷新建议；关闭则用悬浮窗显示完整推荐 |
| `activePreset` | `"官方预设"` | 当前使用的筹码预设名称 |
| `presetList` | `"官方预设"` | 可用预设列表（模组自动更新，只读） |
| `presetManage` | `""` | 编辑/导入预设（保存后自动处理并清空；同名覆盖、新名新建） |
| `presetDelete` | `""` | 要删除的预设名称（保存后自动删除并清空） |
| `presetShare` | `""` | 要生成分享文本的预设名称（留空=当前预设；保存后写入 `presetShareText` 并清空） |
| `presetShareText` | `""` | 分享文本（模组生成，可复制） |
| `presetStatus` | `""` | 最近一次预设操作的结果提示（模组写入） |

## 许可与来源

- 本模组代码按 **AGPL-3.0** 提供（见 `LICENSE`）；代码移植自开源工具 **拾星助手（astral-chip-compass）**：https://github.com/s1nan-dev/astral-chip-compass
- `data/advisor_data.json` 的筹码数据与推荐规则改编自拾星助手（**CC BY-SA 4.0**，其数据改编自 Astral Party Wiki），转换时另合并本模组本地补充冲突规则（同按 CC BY-SA 4.0 提供）。
- 纯本地只读模组：不联网、不采集或上传数据、不修改游戏数据、不代发对局操作。

## 构建

- `dotnet build RelicAdvisorMod.csproj -c Release`；需要预先准备 `refs/` 下的 CesiumLoader.SDK.dll、CesiumLoader.Analyzers.dll 与 `refs/game/` 的游戏程序集（从 CesiumLoader 安装目录/工具获取；因版权原因未随仓库分发）。
- `tools/convert_data.py` 用于从拾星助手的数据重新生成 `data/advisor_data.json`，需要本地有拾星助手源码仓库（`reference/astral-chip-compass-main`），并会合并 `tools/local_conflicts.json` 的本地补充规则。

## 工程结构

```
RelicAdvisorMod/
├─ AssemblyInfo.cs          [assembly: ModManifest] 元数据
├─ ModEntry.cs              入口、配置、事件队列（线程安全）、游戏状态读取、FairyGUI 面板绘制
├─ AdvisorEngine.cs         推荐引擎（规则打分 + softmax 推荐度）
├─ AdvisorData.cs           数据模型与 JSON 加载
├─ MiniJson.cs              极简 JSON 解析器
├─ OverlayPanel.cs          FairyGUI 悬浮面板
├─ config.json / RelicAdvisorMod.json / data/advisor_data.json
├─ refs/                    编译期引用（CesiumLoader.SDK / Analyzer / 游戏引用程序集）
├─ tools/
│  ├─ convert_data.py       把拾星助手数据转为 data/advisor_data.json
│  ├─ gen_cases.py          用拾星助手原版引擎生成对照用例（常规分项）
│  └─ gen_cases_endless.py  循环往复估值的对照用例（用 v1 口径分值表打补丁）
├─ verify/ (工作区上级目录)   C# 引擎对照校验程序（与参考引擎逐分项比对）
└─ dist/                    打包产物 zip
```

## 开发与重新生成

```bash
# 1) 更新数据（拾星助手的筹码/角色/规则变了之后重跑）
python3 tools/convert_data.py

# 2) 离线对照验证引擎（拾星助手原版引擎作 oracle）
python3 tools/gen_cases.py --count 800 --seed 777 --out ../verify/cases_big.json
python3 tools/gen_cases_endless.py --count 240 --out ../verify/cases_endless_big.json
cd ../verify && dotnet run -c Release -- ../RelicAdvisorMod cases_big.json
cd ../verify && dotnet run -c Release -- ../RelicAdvisorMod cases_endless_big.json

# 3) 构建 / 预检 / 打包
dotnet build -c Release
../reference/sdk-tools/apcsm.exe check .
../reference/sdk-tools/apcsm.exe sync .
../reference/sdk-tools/apcsm.exe package . -o dist
```

## 数据来源与许可

- 推荐规则与筹码/角色资料来自 [s1nan-dev/astral-chip-compass](https://github.com/s1nan-dev/astral-chip-compass)（代码 AGPL-3.0；`data/` 与 `mechanics/` 资料 CC BY-SA 4.0，改编自 Astral Party Wiki）。`tools/convert_data.py` 只做格式转换，规则含义不变。
- 本模组为玩家自制非官方工具，仅做本地只读显示；使用第三方模组可能违反游戏用户协议，请自行评估风险。
