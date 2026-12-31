# 《泰拉沦陷》誓印战甲原画批次

用户刚指出的对象是 34 套战甲及对应头胸腿。每人独立一组并只写分配目录，不能触碰 Mod、其他人的资产、安装与构建，不能派子任务。我统一做动态配装、实机验证与发布。必须读 /Users/linghe/.codex/skills/terraria-sprite-workflow/SKILL.md 和 references/armor-case.md，再读 /Users/linghe/.codex/skills/generate2dsprite/SKILL.md 及其 prompt-rules。用户明确要求 Neon 优先调用生图模型，允许脚本微调生图结果。用内建 generate_image 或 image_gen 实际生成，禁止 SVG 或全程脚本绘制，禁止把样稿简单换色。生成工具不可用或配额受限就诚实说明，并保留逐格写好的高质量可用英文 prompt 与索引。
 
先看项目 art_studies/armor/D/pixels/power-idle.png，和 production/TerraFalls-Armada/check/suits.png，前者提供简练像素比例和体积，后者只提供旧版对应的阵营颜色。production/TerraFalls-Armada/art/atlas.jsonl 的 group=suit 是 0..33 索引，group=part 按编号*3+0,1,2 分别是头、胸、腿。Warhammer40kMod/Common/Ascension/Regalia/RegaliaSpecs.cs 为各套规格和色系。原创盔甲造型，别复制现成图案和 IP 特定标志。请明确每格的头盔轮廓、肩甲外形、胸腹结构、主色和目镜色，给每个不同的视觉识别点。
 
原画用同一类全身站姿图集。8 套用 4列×2行，9 套用 3列×3行。纯品红 #FF00FF 底，每格一人平视右侧身，露少量正面、正右朝向，空手、无特效、不带武器和底座、脚底平齐，整个人宽高约 0.7，头盔比例约三成、躯干四成、胫甲和靴子三成。每格同样视觉高度，完整不裁切，眼部细长亮光，头肩、腰线、腿裤有清楚深色分界，双靴前后错开，有空隙。泰拉瑞亚粗像素、工业哥特金属体积、阶梯边、封闭靛黑外轮廓、俯光、大片明暗面和少量亮边，禁止毛糙高频纹理、反锯齿、巨大光晕、无意义方块或巨型角色立绘。避免过宽翅膀、高耸天线和长披风遮住双腿。保存原始图、可复用的手写 prompt、索引和 generate2dsprite 处理参数；对照整张逐个匹配。验收透明二值和 2×2 像素，允许脚本微调去底、轮廓、色阶、锚点和网格。
 
交付 final/NN.png 两位数字套装号 00 到 33，单人透明静态正右全身，画布 48×56 物理像素、2×2 同色逻辑格、脚底到物理 y=54（末像素行 53），可见身高 46–50px、左右适度留空、统一腰线，缩小比例可微调，优先保留连贯头胸腿外形。另存高分辨率透明分格图到 clean/NN.png 供父线程拆层。可给 manifest.json 备注每张的脚踝、腰线和颈线。请逐个亲自看 1× 与 4×，不要自行接入游戏。
