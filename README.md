# 小动物自主回畜舍 | Critter Return to Stable

An independent Oxygen Not Included mod for open ranch layouts. Domesticated critters seek reachable Stable services when needed, and leave after receiving all applicable buffs.

## Features / 功能

- 缺少 Buff 时主动返回可达畜舍；获得全部可用 Buff 后主动离舍，并限制自主闲逛重新入舍。
- Full buffs are determined from the union of applicable services in reachable stables, not a fixed list. Disabled/incompatible stations, unreachable services and empty drink feeders are not required.
- Existing grooming, condo, drinking, shearing and milking return logic is retained. Ready harvest services and native non-idle chores take priority.
- No forced teleportation or eviction from a closed pen. Wild, trapped, confined and drowning critters are excluded. Unresolved reachability fails open.
- Uses native movement. Shared path-check budget: 36 per idle decision; return search range: 96 cells; retry interval: 8 seconds; incoming limit: 4 per stable; timeout: 60 seconds (Unity game time).
- No new buildings, serialized save fields or dependencies on other mods.

## Validation / 验证

| Service | Status |
|---|---|
| Grooming / 照料 | In-game tested |
| Critter condo / 动物公寓 | In-game tested |
| Drinking station / 直饮器 | In-game tested |
| Full-buff exit and idle exclusion / 满 Buff 离舍及限制闲逛入舍 | User-confirmed in-game functional test |
| Shearing and milking / 剪毛及挤奶 | Implemented and mock-tested; dedicated actual-save validation pending |

44 original and 25 new offline policy assertions passed (69 total). These use mock game objects rather than Unity runtime. The latest observed session logged 1,924 full-buff checks and 23 accepted exit movements, zero unknown checks and zero actual idle-step blocks; these counters are not unique animals or confirmed completed exits. Idle candidate filtering can prevent entry before the step guard is needed. Large-ranch CPU impact and all species/DLC combinations have not been benchmarked.

## Installation / 安装

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854946847) or [v0.1.3 Release](https://github.com/madman2014/oni-critter-return-to-stable/releases/tag/v0.1.3). Extract the ZIP's CritterReturn folder into the game's mods/Local directory, enable and restart. Use one installation channel only; do not enable both local and Workshop copies.

Minimum build metadata: 764025. Back up saves before testing. Compatibility with every game build or other mod is not guaranteed.

## Build and tests

Run build.ps1 with -ManagedDir pointing to your installed OxygenNotIncluded_Data/Managed directory. Output: build/CritterReturn.dll. Copy it with the YAML manifests to a local mod directory. No game assemblies or assets are distributed.

Run tests/run-tests.ps1 with Windows .NET Framework 4.x C# compiler.

## License

MIT covers the independent code and documentation only. Oxygen Not Included and runtime dependencies belong to their respective owners; see THIRD_PARTY_NOTICES.md.
