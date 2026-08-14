# 小埋键盘桌面精灵

一个适用于 Windows 10/11 的桌面精灵。按下键盘按键时，小埋会用对应的手按下屏幕上的键帽；移动鼠标时，右手会同步操作桌面上的鼠标。

## 功能

- 全局响应 A-Z 字母键，并高亮对应键帽。
- 数字、空格、Shift、Enter、方向键和功能键等非字母输入会映射到“其它”键。
- 鼠标移动时右手立即跟随；停止移动后快速回到桌沿。
- 启动时随机选择一个表情并常驻，点击顶部笑脸按钮可手动切换。
- 可从角色、桌面、键盘外壳或鼠标垫区域拖动整个精灵。
- 支持置顶、托盘隐藏和 25%-100% 缩放。
- 默认显示尺寸为设计尺寸的 25%。

## 下载与运行

从仓库的 [Releases](../../releases) 下载 `UmaruKeyPet.exe`。发布文件已包含 .NET 8 运行时，无需另行安装 .NET。

支持 Windows 10/11 x64。首次运行未签名程序时，Windows SmartScreen 可能显示安全提示。

## 隐私

程序只在内存中处理键盘和鼠标事件，用于驱动即时动画。它不会记录、保存或上传按键内容、鼠标轨迹、文件、账号信息或其他个人数据，也不包含网络请求和分析组件。

## 构建

需要 .NET 8 SDK：

```powershell
dotnet build -c Release
dotnet publish -p:PublishProfile=PortableWinX64
```

自包含单文件会生成到：

```text
bin/Release/portable-win-x64/UmaruKeyPet.exe
```

## 许可与版权

本项目原创代码使用 [MIT License](LICENSE)，允许个人和商业项目使用、修改及分发。

本项目是非官方同人项目。小埋角色及相关视觉素材不可商用，其权利归各自权利人所有，不属于 MIT 代码许可的授权范围。商业项目只能复用代码，必须移除并替换 `Assets/UmaruCharacter` 中的全部素材。当前 Release 程序包含这些素材，因此也仅限非商业使用。详情见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
