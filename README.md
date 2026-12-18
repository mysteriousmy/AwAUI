# AwAUI Linux 桌面验证

以下录屏来自隔离的 Linux x64 桌面，使用演示项目和本地页面。GIF 作预览，MP4 保留更高分辨率。这个分支只存放验证用例与演示，合并代码时无需带入媒体文件。

| 功能 | 实际操作 | 核对依据 |
| --- | --- | --- |
| [文件与文件夹选择器](chooser.mp4) | 在原生 Wayland 上分别运行原版和修复版框架，依次点击打开文件夹、打开文件 | [39 次操作、24 次关闭及回退记录](checks/picker.txt) |
| [分层窗口与局部点击穿透](layers.mp4) | 播放逐字高亮、拖动、锁定、点击下层编辑器，再通过控制区解锁 | [合成器矩阵](checks/final-matrix.txt) · [Wayland 协议计数](checks/surface-wire.txt) |
| [原生 WebView](wpe.mp4) | 同一扩展在添加 WPE 前后打开网页，测试消息、中文输入、暂停、缩放和隐藏恢复 | [子表面更新和空闲采样](checks/webview.txt) |
| [按需准备运行时的试用版](trial.mp4) | 系统没有 WPE WebKit 时，试用版第一次创建网页才准备应用私有运行时 | [NativeAOT 冒烟结果](checks/native-aot.txt) |

## 测试边界

- 文件选择器对照采用 AwA.Code 0.1.15 源码。两组都用相同的原生宿主选择逻辑与本地项目引用，分别构建 AwAUI `68f2ba9` 和 `527c10e`。未强制更改系统的默认文件管理器。无座席的 Weston/Pixman 中，GTK 4 测试需指定 Cairo，见记录末尾。
- 分层窗口由示例创建。协议计数中的 `old` 是开发中的初版，`new` 是状态合并版。两者已经支持分层。比较同一批属性请求，不能把数值当作与发行版的帧率对比。
- WebView 对照在相同的 AwA.Code 原生 Wayland 宿主下，分别使用 AwAUI `ecd5f35` 和 `ed7c6ae`。两边都提供 WPE WebKit 2.54.5。试用版录像单独验证应用接入 `PrepareWpeRuntimeAsync` 的路径。应用分发的 Linux x64 私有包和缓存策略不属于框架默认行为。
- 帧率表使用 Sway 虚拟输出，每档采集约 6 秒。统计网页子表面的协议提交，主表面计数和新导入次数按同一窗口取样。动画暂停后滚动条仍可能短时重绘。`idle1` 和 `idle2` 是稳定后的空闲样本。录屏本身的帧率不用于推算硬件实际显示帧率。
- `native-aot.txt` 使用组合分支编译的两个冒烟程序。`aot-missing` 预期获得缺库诊断。`aot-loss` 模拟设备丢失。GTK 4 快照使用 `GSK_RENDERER=gl`，系统默认 GSK Vulkan 在本机也会在独立 WebKitGTK MiniBrowser 中报告图像创建校验告警。

## 重现

可在各功能分支直接运行 `tests/AwAUI.Wayland.Smoke` 或 `tests/AwAUI.WebView.Linux.Smoke`，命令见各自的 README。下面两个演示用于额外的手工交互测试。

### 歌词悬浮层

使用 .NET 11，指定包含 `ecd5f35` 的 AwAUI 源码根目录。歌词和动画在本地生成，无需外部音源。支持 layer-shell 时锁定正文后，点击会交给下层窗口，可继续点击控制区解锁。普通窗口由合成器决定位置。

```sh
dotnet run --project LyricsDemo -c Release -p:AwAUIRoot=/path/to/AwAUI
```

### 本地 WebView 扩展

`WebViewDemo` 是一个不依赖外部网站的示例扩展。使用支持原生 Wayland WebView 的 AwA.Code 构建和可用的 WPE WebKit 2.0 运行时。按下列命令从源码打包。

```sh
(cd WebViewDemo && zip -q -r ../wayland-webview.vsix '[Content_Types].xml' extension.vsixmanifest extension)
```

在自己的临时工作区中通过 VSIX 安装。检查源码后按编辑器流程信任该扩展及测试工作区，按 F1 运行 `Open WPE WebKit Demo`。输入文字并发送，确认收到扩展回传的相同内容，切换到其他标签后再返回。
