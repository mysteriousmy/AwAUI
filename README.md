# AwAUI Scroll Lab

同一组手势在三种边缘效果下的表现。三列从左向右依次是 **Overpan**（Windows、Linux）、**Elastic**（macOS、iOS、HarmonyOS）和 **Stretch**（Android）。每组依次回放触屏拖动、触控板拖动、触屏甩动和触控板惯性。按下的按钮标出当前手势。

![横向专辑列表的左右两端](horizontal.gif)

![纵向曲目列表的上下两端](vertical.gif)

- [三种效果并排播放，60 fps](comparison.mp4)
- [为单个列表覆盖应用设置，再恢复继承，60 fps](per-controller.mp4)

画面来自 AwAUI 的 Headless 软件渲染器，使用手动帧时钟将同一组输入送入事件管线。GIF 为 25 fps 的裁剪预览，MP4 保留完整界面。画面上方的“平台默认”表示录制主机的配置，当前生效的效果在每个列表右上角。回放只用于比较视觉反馈，触控板驱动和原生合成器表现需要在相应平台检查。

## 运行桌面示例

使用 .NET 11 SDK。下面两份检出应放在同一父目录，示例直接引用[本次变更的源码](https://github.com/mysteriousmy/AwAUI/commit/819fa12d6f2b8ef24934ef7169de32decb3edef4)。

```sh
git clone --single-branch --branch codex/elastic-overscroll https://github.com/mysteriousmy/AwAUI.git AwAUI-scroll
git -C AwAUI-scroll switch --detach 819fa12d6f2b8ef24934ef7169de32decb3edef4
git clone --single-branch --depth 1 --branch demo/scroll-edge-effects https://github.com/mysteriousmy/AwAUI.git ScrollPreview
dotnet run --project ScrollPreview/ScrollLab/ScrollLab.csproj -c Release -f net11.0
```

1. 在「全局」中切换效果，拖动上方的专辑或下方的曲目。没有触控板或触屏时，用列表下方的按钮回放。
2. 在「仅专辑」中选择 Android，然后把「全局」改为 iOS。专辑继续拉伸，曲目改为橡皮筋回弹。
3. 回到「仅专辑」，选择「跟随全局」恢复继承。在「全局」中选择「跟随平台」还原窗口初始设置。
4. 用普通鼠标滚轮对照。它仍能滚动，抵达边缘时不会产生上述效果。

## 复测输入处理和帧开销

[独立测量代码](probes/LocalScrollMeasurements.cs) 使用框架测试工程中的辅助类型。在上面的临时检出中运行以下命令。用完后可从测试目录移除复制的文件。

```sh
cp ScrollPreview/probes/LocalScrollMeasurements.cs AwAUI-scroll/tests/AwAUI.UI.UnitTests/
SCROLL_PROBE_OUT="$PWD/scroll.csv" dotnet test AwAUI-scroll/tests/AwAUI.UI.UnitTests/AwAUI.UI.UnitTests.csproj \
  -c Release -f net11.0 --filter FullyQualifiedName~LocalScrollMeasurements
```

每个场景 320 行，模拟 120 Hz。预热 1,600 次后再采集 1,600 次。CSV 中的 `inputB` 为当前线程每次输入分派的托管分配，`frameB` 为紧接着执行一次帧推进的托管分配，`idle` 表示释放后不再请求动画帧且拉伸已清除。它们用于区分输入、绘制和停止状态，不能据此推断真实硬件的帧率或整机功耗。
