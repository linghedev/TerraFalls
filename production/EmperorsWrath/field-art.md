# 军团阵地技能像素美术渲染器（`LegionFieldArt`）交接说明

## 1. 涉及文件
- 新增源码：[Warhammer40kMod/Common/Graphics/LegionFieldArt.cs](/Users/linghe/project/terraria/Warhammer40kMod/Common/Graphics/LegionFieldArt.cs)
- 新增文档：[production/EmperorsWrath/field-art.md](/Users/linghe/project/terraria/production/EmperorsWrath/field-art.md)
- 未改动任何既有源码（包括 `DoctrineProjectiles.cs`）、本地化、AI、伤害判定或网络协议。

## 2. 接线与调用方式
- 命名空间：`Warhammer40kMod.Common.Graphics`
- 类型：`internal static class LegionFieldArt`
- 唯一入口：
  ```csharp
  internal static void Draw(Projectile p, LegionProfile profile, int rank, int variant)
  ```
- 建议在 `DoctrineZoneProj.PreDraw(ref Color lightColor)` 中接线：
  - `BlackLegion` 继续保留原 `LegionRiftArt.DrawWarpRift(Projectile, Rank)`；
  - 其余 6 个阵地军团（`Salamanders`、`DeathGuard`、`ImperialFists`、`WordBearers`、`AlphaLegion`、`DarkAngels`）统一调用：
    ```csharp
    LegionFieldArt.Draw(Projectile, profile, Rank, Variant);
    return false;
    ```
  - 入口内部已自带 `Main.dedServ`、空引用、`!p.active` 与屏幕外（±240px/±260px）裁剪保护；对非上述 6 个军团安全空返回。

## 3. 六大阵地技能美术特点与判定对齐

全系列严格遵循 Terraria 2×2 逻辑像素网格对齐（零旋转矩形、无高分缩图模糊）、暗墨粗轮廓、3 档明暗分档、低中心遮挡（持续法术不糊死敌人与玩家护甲）与确定性节奏动画：

| 军团 | 对应机制 / 判定基准 | 视觉表现特点 |
| --- | --- | --- |
| **Salamanders**（夜曲熔火封路） | 5–6 个阵地，地面 `Center.Y + 10`，判定列宽 `56px`、高 `118px`，起喷延迟 `ai[2]` | **黑岩裂口 + 真实喷发熔岩**：延迟期先裂开暗玄武岩壳与熔缝预告；喷发首 10 帧爆发上冲并炸出碎岩；持续期由 8 层非对称蛇形收窄火舌构成（仅两侧与顶帽带暗烟墨边，中段红橙半透、细白热脊，不遮挡柱内敌人），底部坐实左右错落玄武岩裂口与熔池溢流，顶部间歇抛射熔岩滴。 |
| **DeathGuard**（疫病瘴雾阵线） | 3–4 个阵地，地面 `Center.Y + 18`，圆形判定半径 `78px`（Rank III `94px`） | **翻滚体积毒瘴烟团 + 爆裂毒泡**：自定义无重叠 3 层切片云团（亮黄绿顶脊 / 毒橄榄中腹 / 深腐底影 + 仅外轮廓沼泽墨线，避免半透叠成糊绿块）；底雾贴地压实，翻滚烟团沿外环与上拱排布、**刻意留空中心战斗窗**保证敌人与玩家轮廓锐利；外沿碎缕暗合真实 `78/94px` 范围；4 枚（减闪 2 枚）毒泡缓慢上升、膨胀并炸成 4 滴毒液。 |
| **ImperialFists**（铁拳金城壁垒） | 单阵地，跟随玩家前方 `54px`，全向拦截球半径 `64px`（Rank III `76px`），读 `DoctrineZoneProj.InterceptCount` | **金色装甲堡垒分片盾阵**：正前方沿 `ai[2]` 弧面排布 5 片（Rank III 7 片）带齿状城垛（merlon）的厚重帝皇金甲盾板，中片带铁金堡垒徽章，板间以硬光金能导流条衔接；背侧与两翼在真实 `64/76px` 拦截球边界绘制 4 组断开式金甲护角括弧，既明确真实全向拦截范围又绝不遮挡玩家动力甲；中心改用紧凑金铁中继信标替代原黑六角，且拦截计数越高 / 临近结束斥力爆发前能量条越亮并出现收束预告。 |
| **WordBearers**（黑暗使徒焚咒阵） | 单阵地，半径 `104px`（Rank III `122px`），每 `34` tick 跳一次伤害 | **热焰祭印（八芒混沌星）**：外圈由 8 段 2×2 阶梯暗红哥特符弧 + 8 枚带倒刺的暗铁绯红混沌箭头组成；内圈 `0.62r` 逆向慢旋 8 枚科尔基斯像素符文；**中心仅留低透明暗红锚印**确保阵内目标完全清晰；外沿 4 簇（减闪 2 簇）竖向舔舐的像素暗火随 `34` tick 伤害周期同步向外推涌一圈碎焰脉动。 |
| **AlphaLegion**（九头蛇镜像诡计） | 2–3 个全息诱饵，按 `ai[2]` 决定朝向，每 `52` tick（Rank III `42` tick）狙击一次 | **高识别度像素全息星际战士狙击诱饵**：基于 22×19 逻辑格（约 `44×38px`，匹配玩家动力甲实机尺寸）手绘无重叠全息甲片，含圆顶头盔与橘亮目镜缝、高耸双肩甲、动力背包、分腿厚护腿、带顶部瞄具的长管消音狙击爆弹枪，脚下配有全息发射盘；通过整行扫描线亮度波、适度透明与偶发微错位（减闪关闭）区别于真人玩家；开火前 10 帧瞄具与枪口亮起并伸出激光测距线，开火后 5 帧枪身后坐 `2px` 并爆发十字星消音枪口焰。 |
| **DarkAngels**（死翼等离子湮灭） | 3–4 枚延时等离子球，引信 `ai[2]`（29–50 tick），归零触发爆炸冲击波 | **不稳定过载等离子球**：以 20fps 量化沸腾的非重叠 2×2 水平切片构建卡利班翠绿—炽白核心球体（非素圆），随引信推进不断膨胀并在临爆前 6 帧出现压缩→骤涨临界拍；外围两片死翼骨白磁约束卡钳随引信逐渐撑裂外扩；表面抽打 3 条（减闪 2 条）阶梯锯齿等离子电弧，引信后 40% 浮现紧凑局部四角星芒预告引爆。 |

## 4. 性能、联机与无障碍合规
- **专服安全**：入口第一行 `if (Main.dedServ || ...) return;`，零客户端纹理或绘制调用泄漏至服务端。
- **零每帧堆分配**：全部调色板、层宽表、`AlphaLegion` 像素全息表均为 `static readonly`；运行期仅使用栈上值类型标量与 `Vector2`。
- **`BattleEffects.Reduced` / `BattleEffects.Flash` 合规**：
  - 减闪模式下压低白热高光亮度（由纯白向中亮色回拉）、将火舌/毒泡/烟团/电弧/火星数量削减约 35%–50%、关闭 `AlphaLegion` 偶发微错位切片，所有动态节奏均采用平滑相位或 3-tick 量化，杜绝 60Hz 高频爆闪。
- **多阵地绘制预算控制**：
  - 所有单位仅使用 `TextureAssets.MagicPixel.Value`（单一纹理批次零切态）；
  - Salamanders（×5–6）单柱约 55–68 次绘制，DeathGuard（×3–4）单团约 55–75 次，AlphaLegion（×2–3）单诱饵约 50–62 次，DarkAngels（×3–4）单球约 45–62 次，ImperialFists / WordBearers 单阵地约 160–230 次，均不含满屏拉伸块或千百细碎粒子。

## 5. 风险与验收提示
1. **待主线接线**：本任务严格未修改 `DoctrineProjectiles.cs`，需由整合者按第 2 节在 `DoctrineZoneProj.PreDraw` 接入后方可在实机截图中生效。
2. **帝国之拳多人计数同步**：`DrawImperialFists` 读取 `DoctrineZoneProj.InterceptCount`，在单人模式与多人收到 `ClientReceiveShieldIntercept` 后可实时反映充能；多人极端丢包场景下最多回退为默认基础金盾亮度，不影响轮廓与范围可读性。
3. **阿尔法军团实际索敌朝向**：当前诱饵的默认左右朝向依据施放时的 `p.ai[2]`（`Cos(ai[2]) >= 0`）确定；若敌人在诱饵背后触发 `DoctrineZoneProj.AI` 自动索敌射击，诱饵本身不实时转身（零额外遍历 `Main.npc` 开销），后续如需随目标翻转，可在接线侧按需写入同步字段。
4. **实机对照建议**：接线后建议重点复核 6 张静帧（白天/黑夜各一组）：
   - `Salamanders` 地面裂口与草皮线的贴合度（`Center.Y + 10`）；
   - `DeathGuard` 3 团重叠时中央敌人甲胄的清晰度；
   - `ImperialFists` 背侧括弧与玩家身体间距是否清晰无遮挡；
   - `AlphaLegion` 与站立玩家同框时的身高比例、头盔目镜与枪口辨识度。
