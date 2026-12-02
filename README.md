# 猫咪陪班（DeskCat）

DeskCat 是一个 Windows 桌宠。你可以把自家猫咪或狗狗的照片做成卡通角色，让它在你打字时伸爪敲键盘，或叫另一只宠物来换班。

## 使用方法

首次启动时宠物库为空，导入第一只宠物后，它就会出现在桌面上。

1. 双击 `DeskCat.exe`，在宠物库点击「导入照片」。可以一次选择多张 PNG、JPG、BMP、GIF 或 TIFF 照片。每张照片会单独裁切，并建立一个宠物条目。
2. 导入后可以批量生成 AI 动作，也可以点「稍后再说」，先用照片陪班。之后选中宠物，再点「生成 AI 动作」即可。程序会参考照片中的脸型、毛色和花纹，为同一只宠物生成九个姿势。
3. 点击另一只宠物的卡片即可换班。新宠物走到键盘前，两只面对面停一下，上一只再转身走开。使用 AI 形象时，猫咪会做出哈气的动作，狗狗会张嘴作吠叫状，平时还会眨眼。照片和 AI 形象都能跟随键盘、鼠标移动和点击做动作。

「使用 AI 动画形象」可以在生成的角色和照片之间切换。关闭宠物库窗口后，桌宠会继续运行。双击任务栏通知区域的爪印图标可重新打开宠物库，右键点击图标可退出程序。

## 选择生图服务

打开「生成 AI 动作」，选择图像服务，再填写该服务的模型名称和密钥。模型需要同时支持**输入参考照片和输出图片**。仅提供文本对话或文生图的接口无法按宠物照片生成形象。

| 图像服务 | 如何配置 |
| --- | --- |
| OpenAI | 选择 OpenAI 并填写密钥，也可设置 `OPENAI_API_KEY`。程序会调用 [Images Edits 接口](https://developers.openai.com/api/reference/resources/images/methods/edit)。 |
| Gemini | 选择 Gemini 并填写密钥，也可设置 `GEMINI_API_KEY`。程序会把照片与动作描述一起发给 [Gemini 生图模型](https://ai.google.dev/gemini-api/docs/image-generation)。 |
| 自定义兼容接口 | 选择服务商支持的协议，填写完整的生图接口地址、模型 ID 和该服务的密钥。自建服务若不要求鉴权，可以留空密钥。 |

接入自定义服务时，「OpenAI 图像编辑」使用 multipart 表单发送 `model`、`prompt` 和 `image`，地址通常以 `/v1/images/edits` 结尾。「Gemini 图像生成」使用 `generateContent`，在 `inlineData` 中传入照片，地址可以写成 `https://你的服务域名/v1beta/models/{model}:generateContent`，程序会填入模型 ID。远程服务使用 HTTPS，本机服务也可以用 `http://127.0.0.1:端口`。

## 照片、密钥与费用

导入照片和播放已保存的动作都可以离线进行。点击「开始生成」后，程序才会将**本次选中的宠物裁切后的照片**和九个动作的绘制要求发送给窗口显示的接收主机，每只宠物发起一次生成请求。服务方可能按你的 API 账户用量收费。

如果 OpenAI 兼容服务返回图片直链，桌宠会向链接指向的主机单独下载生成结果。该主机可能是 CDN，可以看到请求来源的 IP 地址和完整下载 URL。桌宠不会在下载请求中附加宠物照片或用于生成的 API 密钥。

桌宠会从返回的图中提取九个姿势。支持透明背景，也能在本机去除约定的纯品红底色。照片副本、生成的动作和生图设置保存在 `%LOCALAPPDATA%\DeskCat`。

自定义地址只有在使用标准路径 `/v1/images/edits` 或 `/v1beta/models/{model}:generateContent`，且没有查询参数、URL 内身份信息或片段时才会保存。Gemini 路径也可以直接填与你选择的模型匹配的模型名。其他有效的自定义地址仅在本次运行中保留，下次启动需重新填写。请把该服务的 API 密钥填在密钥框中。密钥框中的值只存在本次运行的内存中。

## 从源码编译

在含有 .NET Framework 4.x C# 编译器的 Windows 电脑上解压源码，然后在解压目录中运行下面的 PowerShell 命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

编译后，`DeskCat.exe` 会出现在同一目录。

## 项目来源

DeskCat 使用 C# 和 Windows Forms 独立实现。键鼠联动和宠物换班的玩法灵感来自 [Clack Clack](https://github.com/Chingyim/Clack-Clack)。

## 许可证

DeskCat 的源码和随附文档采用 [MIT 许可证](./LICENSE)。分发源码、程序或其重要部分时，请保留许可证中的版权声明和许可声明。个人导入的宠物照片和生成的角色图由各自提供者另行决定是否分享。
