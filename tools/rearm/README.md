# 泰拉沦陷 2.0.1 美术复检

游戏读取 `Warhammer40kMod` 内的 PNG 和 C#。玩家包不含录制伴随模组、调试世界或生成原稿。

## 原稿与修整

先对照 `terraria-sprite-workflow` 中的实机比例，用生图模型出稿，再用 `generate2dsprite` 做分帧、去底。保留批次目录中的 `raw`、`manifest.json`、处理结果和验收记录。脚本负责色阶、轮廓、像素网格、握点、分层、锯齿运动和发光遮罩。缺件时回到生图步骤补齐。

本次优先由 Neon 生图。服务返回 503 后，按授权用内置生图工具补了 12 件近战武器、9 套战甲以及巢心母体后 4 帧。Neon 接手了补图的处理和验收。原稿归档在 `art_studies/rearm`。

| 目录 | 对象 | 游戏中的用途 |
| --- | --- | --- |
| `neon01` 至 `neon08` | 武器 000 至 109 | 97 件专属贴图、13 件战役武器、2 条锯刃动画 |
| `armor01` 至 `armor04` | 战甲 00 至 33 | 102 件物品、34 套各 10 层穿戴贴图 |
| `boss-velvet`、`boss-brood`、`boss-prism` | 三位首领各 8 帧 | 每位一条动作图和一条配套发光遮罩 |

## 只读验证

在项目根目录运行下列命令。Python 需要 Pillow、NumPy 和 OpenCV。

```sh
python3 -B tools/check_content.py
python3 -B tools/rearm/check.py
python3 -B -m unittest discover -s tools/rearm
python3 -B -m unittest discover -s tools/ascension
```

`check.py` 在空目录内从原稿重新打包，对照 221 张贴图的每个 RGBA 像素以及握持和枪口坐标。失败时先看具体差异。独立运行 `pack.py`、`suits.py` 或 `monsters.py` 会改写相应的游戏资产。

## 实机证据

发布用 `.tmod` 的 SHA-256 同时写入实机图鉴、实录镜头和中英文战地名录。封装脚本会拒绝混用不同版本的数据。将 `tools/ascension/matrix.py` 的本轮输出目录传给 `tools/rearm/receipt.py` 可以重新核对验收记录。传入 `--partial` 时仅读取已完成的测试。

本轮覆盖中英文界面、建图与读档、装备穿戴、双键攻击、强化战、巢心母体、四重神域、实弹通关和碰撞。使用临时存档、脚本输入、受控进度和辅助资源。联机、不同平台及自然开荒不在本轮验证范围内。历史版本的完整战役验收仍在 `production/evidence/v2.0.0`。
