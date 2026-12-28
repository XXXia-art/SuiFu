# 随附的伸缩文件袋

这套界面按提供的蓝色皮革文件袋方案制作。外层是带压槽和蜡线的钴蓝皮面，里层是深蓝衬里，隔片位于纸张之间。聊天纸片高出袋口 43 个逻辑像素，附件高出 31 个。金属扣固定在袋身右侧。奶油色背景用于演示，Windows 浮窗的袋外区域透明。

[空袋、装入和合盖](../docs/pocket.png) · [一项、三项、五项](../docs/sizes.png) · [纸卡与翻页](../docs/details.png) · [设置](../docs/native-settings.png)

## 打开模型

使用 Blender 4.3 或更高版本打开 `SuiFu-0.9-Pocket.blend`。在 Blender 顶栏的场景菜单中切换「长图与两个附件」「仅长图」「长图与四个附件」「空袋」「已复制」。默认使用正交相机。按 F12 通过 Cycles 查看纹理、高光和投影。场景的「奶油底纸」集合可关闭渲染，方便导出透明背景。

- 在大纲视图选择各组的空物体，可整体移动纸张、隔层、袋扣等零件。文字已转成轮廓网格，山景纹理已内嵌，打开工程不需要额外字体或图片。
- 皮纹由 Voronoi、噪声、颜色和凹凸节点生成。前片有单独的卷边、压线槽和针脚。金属扣由多圈剖面、拉丝法线和独立的压印轮廓构成。折角和纸张是分开的网格。
- 工程按正面正交相机下的界面效果制作，便于修改材质、层次和图标。只建模了这个视角所需的部件，背部没有制作完整可生产的皮具结构。
- 改动合成场景后，程序内的素材不会自动变化。要把设计调整带回 Windows，请同步修改 `atelier.py` 里的部件并重新输出图层，或按原有尺寸与透明边界替换同名 PNG 后再编译。

## 从代码生成

`atelier.py` 的坐标以逻辑像素计，X 向右，Y 向下，Z 朝向相机。一个逻辑像素对应 0.04 个 Blender 单位。场景用的是正交相机和面积光。程序分层素材会为纸张和金属分别布光，独立场景共用实体灯光，两种渲染的反光有细微区别。

以下命令在项目根目录运行。Blender 需要内置 Python 和 NumPy。重建中文轮廓时，在系统里安装 Noto Sans CJK Bold 或设置环境变量 `SUIFU_CJK` 指向中文字体文件。已交付的工程无需安装这些字体。西文标签优先使用 DejaVu Sans Bold。

~~~sh
blender -b --factory-startup -t 4 --python-exit-code 1 -P design/assembly.py -- --out build --scale 3 --samples 112 --no-render
blender -b --factory-startup -t 4 --python-exit-code 1 -P design/atelier.py -- --scale 4 --samples 52
blender -b --factory-startup -t 4 --python-exit-code 1 -P design/atelier.py -- --scale 4 --samples 36 --only image
python shortcut/compile_art.py
python build_sdk.py
python demo/build.py
~~~

第一条生成包含五个场景的 `.blend`。删除 `--no-render` 可额外导出五张渲染图。生成单个图层可用 `--only front`、`--only copy` 等参数，加 `--blend` 会另存部件工程。建议试画时用 `--out build/artwork` 避免覆盖程序素材。`shortcut/compile_art.py` 通过 Playwright 和 Chromium 绘制多尺寸图标和边注数字，只在修改图标或字形时需要。

## Windows 合成

| 素材 | 逻辑尺寸 | 用途 |
| --- | --- | --- |
| front、back | 532 × 84 | 根据整针间距裁去中段，保留圆角和两端包边 |
| closed | 216 × 84 | 收起时显示的带盖皮袋 |
| divider | 12 × 26 | 文件之间的隔片 |
| copy、plus、stud、dismiss | 40 × 40 | 再次复制、开始选段、查看和收起 |
| chat、pdf、sheet、image、word 等 11 张纸片 | 76 × 96 | 通过清单里的扩展名选择图标，第一张始终代表长图 |

[WPF 绘制](../shortcut/PocketArt.cs)在静止时停止逐帧回调。纸张依次滑入，退出时下沉，袋盖盖住袋口。Windows 关闭动画或启用高对比度时直接切换。首次显示才解码对应素材，界面不读取真实附件生成缩略图。 [阴影](../shortcut/PocketShadow.cs)跟随圆角与折角。[离线演示](../demo/leather.js)复用同一组图层。

设置卡片有两行。第一行放标题和开关，第二行放快捷键。仅在自定义快捷键后显示恢复按钮。文字优先使用系统已安装的字体。[开关与纸卡](../shortcut/Motion.cs)采用临界阻尼弹簧，中途反向时保留当前位置和速度。纸卡与文字一起在袋口处裁切，金属扣随卡片转动 45°。

实际窗口测试需要 Windows 桌面和 .NET Framework 4.8。以下命令只编译测试入口，使用示例文件名绘制状态，结果不会打进正式程序。最后一条通过 Playwright 排版原生控件输出的透明帧。

~~~powershell
python build_sdk.py --test-surface
.\build\bin\SurfaceCheck.exe build\surface
python design/proofs.py build/surface
~~~

给 `SurfaceCheck.exe build\surface` 追加 `--sequence`，可在 `build\surface\motion` 输出每秒 60 帧的设置开合与开关动画。帧来自 WPF 控件，不采集桌面内容。

## 交互参考

[Apple 动效指南](https://developer.apple.com/design/human-interface-guidelines/motion)和[反馈指南](https://developer.apple.com/design/human-interface-guidelines/feedback)用于安排短暂状态变化和减弱动态效果。紧凑模式与展开模式延续了上一版参考的 [Live Activities](https://developer.apple.com/design/human-interface-guidelines/live-activities)、[CleanShot X](https://cleanshot.com/) 和 [NotchDrop](https://www.notchdrop.com/) 的小型操作入口。文件袋的造型、纸片顺序和各状态以本次提供的两张设计图为准。
