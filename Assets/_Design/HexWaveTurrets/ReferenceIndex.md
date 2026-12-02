# Turret 机制参考图索引

迁入日期：2026-12-01。图由确定性 hexgrid 绘图程序生成；每张 PNG 为 2400 × 1600。图中的箭头表示主传播意图，不是波场模拟。

主库：`F:\CodexDocs\_MajorStudio\Magic`。主 manifest：该目录中的 `AssetManifest.md`。主素材组：`TurretLogicReferences`。

本项目只复制当前交付图，不移动主库素材，也不迁入旧版本、生成脚本或旧吟唱 UI 探索。源稿和历史保留在主库相应 `source/<asset_id>/vNNN/` 目录。

| Asset ID | 当前图 | 主库状态 | 主要内容 |
| --- | --- | --- | --- |
| turret_state_rules | [v002](References/turret_state_rules_illustration_v002.png) | review | 有效触发、最后输出、冷却阻挡与反射。 |
| turret_routing_types | [v002](References/turret_routing_types_illustration_v002.png) | review | 增幅器、折向器、分流器。 |
| turret_timing_types | [v002](References/turret_timing_types_illustration_v002.png) | review | 汇流器、蓄波器、释波炮。 |
| turret_combo_chain_merge | [v002](References/turret_combo_chain_merge_illustration_v002.png) | review | 串联增强与分路汇流。 |
| turret_combo_resonance_loop | [v002](References/turret_combo_resonance_loop_illustration_v002.png) | review | 无限回路、冷却断路、恢复后旧波重触发。 |
| turret_combo_detour_reentry | [v002](References/turret_combo_detour_reentry_illustration_v002.png) | review | 邻格绕路与延迟重入的条件。 |

## 阅读约定

- 橙色：输入 / 初始波；青色：有效输出 / 主路径；红色：冷却阻挡 / 反射；蓝色：等待 / 备用路径。
- 正六边形为逻辑地块；塔占一个 hex。圆形 S 标记为 Spell 源，紫色六边形 S 为分流器，需结合形状和上下文区分。
- 单塔页中的字母表示类型；回路页中 A / B / C 表示三座增幅器的实例，不表示蓄波器类型。
- 在图中展示的端口与参数是候选方案，除已确认通用规则外，仍需与实际实现核对。
- 这批是机制参考图，尚未包含 turret 的正式外观设计、模型规格或战斗 VFX 定稿。

## 后续同步

主库产生新版本时，先确认该版本用于当前开发基线，再更新项目图、文档链接与本索引。保持图片文件名中的版本号，避免把新图覆盖为旧版本文件名。迁入本项目不改变主库的 review / approved / final 状态。
