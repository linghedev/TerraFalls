# 七种怪物的像素底稿

[底稿](lineup.png) 与 [生成提示词](prompt.txt) 用于追溯造型。按从左到右的顺序，上排是放血鬼、瘟疫携带者、欲魔和死灵战士，下排是粉红惧妖、蓝色惧妖、奔跑与扑击两种姿势的刀虫。

在项目根目录执行以下命令可从底稿分出八张透明造型。较低的去底阈值能保留欲魔的紫色头冠。

```bash
python3 "$HOME/.codex/skills/generate2dsprite/scripts/generate2dsprite.py" process \
  --input art_studies/bestiary/lineup.png --prompt-file art_studies/bestiary/prompt.txt \
  --output-dir obj/bestiary-study --target asset --mode single --rows 2 --cols 4 \
  --cell-size 448 --label-prefix unit --fit-scale 0.95 --align bottom --shared-scale \
  --component-mode largest --threshold 15 --edge-threshold 20 --trim-border 0 \
  --edge-clean-depth 1 --component-padding 0 --min-component-area 4 \
  --edge-touch-margin 0 --reject-edge-touch
```

分帧后按各自画布归并色块，逐格校正眼睛、牙齿、武器和轮廓，分别调整手臂、腿、尾巴和武器的位置。游戏使用[定稿网格](../../tools/bestiary-grid.json)，其中每个字符对应 2×2 像素，点号代表透明。用 `node tools/pack-bestiary.mjs` 即可复现最终图集，无需重新生成底稿。
