<h1 align="center">随附 SuiFu</h1>

<p align="center">
  <img src="docs/chatgpt-dog.png" width="192" alt="一只系着花纹方巾的黑白小狗，拿着手机微笑">
</p>

<p align="center"><strong>嘿，chatgpt，chatgpt，帮我和客户对接一下</strong></p>

**在微信里点两处，在 AI 对话框里粘贴一次。** 随附 0.9 把选中的聊天截成一张长图，按原顺序附上能从微信取到并核对的文件。对话里的缩略图和文件卡片都留在原处，方便 AI 对照上下文。

<p align="center"><img src="docs/pocket.png" width="780" alt="蓝色皮革文件袋里依次放着聊天长图、PDF 和表格，下方是带加号的空袋和已复制的合盖状态"></p>

<p align="center"><a href="build/guide.txt">使用说明</a>　·　<a href="docs/preview.png">选段演示</a>　·　<a href="docs/native-settings.png">文件袋设置</a>　·　<a href="docs/selected.png">长图样例</a>　·　<a href="design/README.md">Blender 工程</a></p>

## 用两条横线选聊天

1. **启动**　解压 `SuiFu-0.9-Windows-x64.zip`，双击 `SuiFu.exe`。若 0.8 正在运行，先从托盘退出。0.7 或 0.7.1 可再次运行旧版退出。新版适用于 Windows 10 / 11 x64 和 .NET Framework 4.8，免安装，无须管理员权限、WebView2 或 Blender。试用版未签名。
2. **选段**　打开微信主窗口或独立聊天，鼠标移到消息之间，按 **Ctrl + Alt + L**。也可以保持微信在前台，点空袋上的 **＋**，把鼠标移回聊天。先点第一条消息上方的空隙，滚动，再点最后一条下方的空隙。从下往上选也可以。按 Esc、右键或再按一次快捷键取消。
3. **取件**　保持微信在前台。随附会按需回看选段，通过微信的「复制」或「另存为」取件。没有附件时，只复制长图。
4. **粘贴**　看到「共 N 项」即可切换到 ChatGPT 等支持文件粘贴的输入框，按 **Ctrl + V**。请核对数量、版本和清晰度，再自行发送。接收端不支持批量粘贴时，可以从 `Outbox` 拖入文件。

## 文件袋跟着件数伸缩

<p align="center"><img src="docs/sizes.png" width="840" alt="仅长图时一项，加上两个附件时三项，加上四个附件时五项。右边的金属扣保持原位，袋身向左展开"></p>

- **第一张永远是聊天长图**。长图以 01 开头，原件从 02 开始，按首次出现顺序排列。长图右边的数字对应文件名前的编号。相同原件可复用编号，边注超出图片限制时保留原始长图。
- **一次复制整批**。每页最多放一张长图和四份附件。用箭头或滚轮翻页，数字始终显示整批总数。悬停可看文件名。山景是图片类型图标，浮窗不会展示客户原图。[查看翻页和提醒](docs/details.png)
- **点金属扣可再次复制**。第一次复制在选段完成后自动进行。点袋身合盖，点合上的文件袋可重新查看。收起后可从托盘菜单选择「查看上次复制」。查看不会更改剪贴板，需要时点金属扣再次复制。重新选段或退出会清除这个入口。再次复制前会核对文件内容，发现文件丢失、被替换或核对期间剪贴板有变化时会停止。
- **点空袋的皮面打开设置**。也可以右键文件袋。开关控制快捷键，点按键即可录入新组合。冲突时保留原来的可用组合。拖动皮面可移动，收起后左击托盘图标可找回。[查看设置示例](docs/settings.png)

待命的文件袋宽 178、高 69 个逻辑像素。选段时它会隐藏。定位聊天区时优先使用 Windows UI Automation，也会根据窗口栏、聊天标题、侧栏和输入框边缘判断三栏布局。青色实心端点是已选起点，蓝色空心端点表示当前指向的位置。横线只随鼠标上下移动。

## 核对结果

| 文件袋提示 | 交付情况 |
| --- | --- |
| 共 1 项 | 在可读的选段里没有识别到附件，只有一张长图 |
| 共 3 项 | 一张长图和两份已核对的原件 |
| 已复制 | 本批文件已写入剪贴板，袋盖已合上 |
| 仅复制长图 | 微信提供的信息不足以核对附件，请对照原聊天补入缺少的文件 |
| 未复制或已暂存 | 未确认整批复制，剪贴板可能还留着取件时的临时内容，请先检查本地材料 |

看不到横线时，把聊天标题、消息区和输入框完整放到同一块屏幕上，收起聊天详情，移开遮挡。出现「未接上」时请往回滚动一点。请完整选入文件卡片并确认原件已经下载。

## 本地数据与限制

- 随附仅在触发后定位前台微信，整窗画面只在内存中处理。程序不读取聊天数据库，不扫描微信存储目录，不后台轮询剪贴板，不连接模型，不代发消息。
- 按 **Win + R**，输入 `%LOCALAPPDATA%\SuiFu`。其中 `Outbox` 存放备妥的文件，`Review` 存放待核对的材料，`Working` 是另存时的临时目录，`settings.ini` 保存开关和快捷键。退出不会清理本地文件或剪贴板。
- 接收端可能在粘贴时就上传文件。请只分享获得授权的材料，确认上传完成后再清理本地副本。
- 横线至少相距 18 像素，单轮不超过 5 分钟、28,000 像素高或 4,000 万像素。附件最多 30 份、合计 100 MB，单图不超过 20 MB。语音、动态表情、过期或无法通过微信菜单取得的文件不保证可取。接收端有自己的格式和大小限制。
- 本版在 Linux 交叉编译。在 Wine 隔离环境试跑过 Windows 界面、文件剪贴板和再次复制。微信窗口、滚动和取件测试使用模拟数据。尚未在实际 Windows 微信与 ChatGPT 间联调。首次建议先在「文件传输助手」里试一张图片和一份 PDF。

## 构建和验证

使用 Python 3.10 或更新版本和 .NET SDK 8。首次还原 .NET Framework 4.8 参考程序集需要 NuGet。常规构建直接使用仓库里的 19 个透明图层、程序图标和数字字形。

~~~sh
python build_sdk.py
python demo/build.py
python build/package.py
~~~

主程序输出到 `build/bin/SuiFu.exe`，压缩包输出到 `deliver`。用浏览器打开 `build/pocket.html` 可查看[交互演示](docs/studio.png)，也可以打开 `build/gesture.html` 直接练习选段。两个页面都使用虚构订单，内含演示材料，离线可用，不接触系统剪贴板。

可选测试需要 Pillow、Python Playwright 和 Chromium。用 `CHROMIUM_PATH` 指定浏览器路径。生成无声动效预览还需要 FFmpeg 和 libx264。

~~~sh
dotnet build build/CheckIsland.csproj
python build/vectors.py
dotnet run --project tests -c Release -- --window
dotnet run --project tests -c Release -- --lines
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- --selection
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python tests/island_test.py
python tests/gesture_test.py
python demo/showcase.py
python demo/film.py
python build/package.py
~~~

[原生窗口](shortcut/Island.xaml)和[窗口控制器](shortcut/Island.cs)负责操作，[分层绘制](shortcut/PocketArt.cs)负责材质与动画，[清单](shortcut/Pocket.cs)负责件数、页码和再次复制时的校验。快捷键由[消息窗口](shortcut/Port.cs)接收。[聊天识别](source/ChatPane.cs)、[布局定位](source/ChatLayout.cs)、[实时选段](source/CaptureSession.cs)、[拼接](source/Stitch.cs)和[文件交付](shortcut/Delivery.cs)分别做范围和来源校验。旧版 WebView2 界面仅供 `--classic` 兼容构建和回归测试，默认程序不加载网页。
