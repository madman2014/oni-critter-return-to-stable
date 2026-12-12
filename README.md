# 小动物自主回畜舍 | Critter Return to Stable

An independent Oxygen Not Included mod for open ranch layouts. When a domesticated critter outside a valid Stable needs an available ranch service, its next idle wander can lead it back to a reachable Stable. Native movement and interactions do the actual work.

## 功能与测试状态 / Features and validation

| 服务 / Service | 状态 / Status |
|---|---|
| 照料 / Grooming | 实机测试通过 / In-game tested |
| 动物公寓 / Critter condo | 实机测试通过 / In-game tested |
| 直饮器 / Critter drinking station | 实机测试通过 / In-game tested |
| 剪毛 / Shearing | 已实现、离线测试通过，尚无实际存档验证 / Implemented and mock-tested; in-game save testing pending |
| 挤奶 / Milking | 已实现、离线测试通过，尚无实际存档验证 / Implemented and mock-tested; in-game save testing pending |

欢迎有剪毛、挤奶条件的玩家试用并反馈动物种类、设施类型、畜舍布局和复现步骤。 All five service families include the corresponding vanilla terrestrial/aquatic variants where available; individual variants have not all been tested in-game.

- 不传送、不凭空添加 Buff、不直接生产物资。保留复制人技能、工作优先级、资源消耗、动物成熟和拥挤机制。
- 仅在闲逛阶段引导有效畜舍外的驯化动物。原版服务优先，无合适目标时恢复原版闲逛。
- Uses native navigation costs and reachability for up to 36 candidates within a 96-cell geometric search range. Per-critter retry interval: 8 seconds; per-room in-flight limit: 4; timeout: 60 seconds (Unity game time).
- 获得服务后恢复自然活动，不强制离开畜舍，也不保证始终无拥挤。已位于有效畜舍内的动物不会被本 MOD 引导至其他畜舍。
- No additional serialized save fields, buildings, or dependencies on other mods. An in-flight quota is not a population or crowding limit. Large-ranch CPU impact has not been benchmarked.

## 安装 / Installation

Download the ZIP from the [v0.1.2 release](https://github.com/madman2014/oni-critter-return-to-stable/releases/tag/v0.1.2), extract the CritterReturn folder to the game's mods/Local directory, then enable the mod in the game. Prefer one installation channel only; do not enable both local and Workshop copies.

Development baseline: build 764025 or later as declared in the manifest; compiled against the local game assemblies. Compatibility with every later build, DLC, species and other mods is not guaranteed. Back up saves before testing.

## Build and tests

Run build.ps1 with -ManagedDir pointing to your own OxygenNotIncluded_Data/Managed directory. The script writes build/CritterReturn.dll. Copy the resulting DLL with the YAML manifests into a local mod folder for development. No game assemblies are distributed here.

Run tests/run-tests.ps1 on Windows with .NET Framework 4.x and its C# compiler. 44 assertions exercise the actual policy using mock game objects; they are not Unity runtime tests.

## License

MIT covers the independent code and documentation only. Oxygen Not Included, its assets and runtime dependencies belong to their respective owners; see THIRD_PARTY_NOTICES.md.
