# Pebble Dock

一个轻量的 Windows 桌面程序坞。Dock 位于主屏幕桌面底部中央，普通应用窗口可以盖住它。回到桌面即可使用，鼠标移到图标上时会显示名称。

![Pebble Dock 默认外观](docs/dock.png)

## 运行

在装有 .NET Framework 4.8 或更高版本的 Windows 10 / 11 上，双击发布目录中的 `PebbleDock.exe`。初次启动会显示本机可用的资源管理器、Microsoft Edge、记事本和计算器。

## 使用

| 操作 | 方法 |
| --- | --- |
| 固定项目 | 从资源管理器拖入应用、快捷方式、文件或文件夹。支持多选，松开鼠标时的指示线标出插入位置。 |
| 从对话框选择 | 点击左侧 Pebble 图标，选择「选择应用或文件…」或「选择文件夹…」。 |
| 打开项目 | 单击图标，或在图标获得键盘焦点时按 Enter。 |
| 调整顺序 | 按住图标拖到新位置。项目较多时，可用滚轮或两端的箭头浏览。 |
| 移除项目 | 右键图标，选择「从 Dock 移除」。原文件会保留。 |
| 调节外观和动画 | 点击左侧 Pebble 图标，选择「设置…」。滑动时即时预览，停止调整后自动保存。 |
| 开机自启 | 在「设置…」开启「开机自启」。开关默认关闭。 |
| 检查更新 | 在「设置…」底部查看当前版本，点击「检查更新」。发现新版本后，可以打开 GitHub 下载页。 |
| 退出 | 点击最左侧的 Pebble 图标，选择「退出 Dock」。 |

固定列表和顺序自动保存在 `%LOCALAPPDATA%\PebbleDock\pins.json`。

自动启动开关通过当前账户的 Windows 启动文件夹生效。[Windows 启动应用说明](https://support.microsoft.com/en-us/windows/experience/startup-boot/configure-startup-applications-in-windows)

## 外观与动画

| 设置 | 范围 | 默认值 |
| --- | --- | --- |
| 主题颜色 | RGB 颜色 | `#FFFFFF` |
| 背景透明度 | 0% 到 100% | 100% |
| 壁纸模糊半径 | 0 到 24 个设备无关像素（DIP） | 4 DIP |
| 悬停放大比例 | 1× 到 1.6× | 1.6× |
| 动画速度 | 0.25× 到 3× | 1× |

「主题颜色」支持点击「选色…」打开系统调色板，也可以输入十六进制色值，如 `#4080C0`。主题色会同步应用于 Dock、设置窗口、右键菜单、悬停提示和控件。透明度单独控制 Dock 底色。文件选择器和系统调色板使用 Windows 的外观。

背景模糊使用 Dock 所在位置的 Windows 系统壁纸。纯色壁纸的模糊效果在视觉上相同。使用第三方动态壁纸时，可将模糊半径设为 0，直接透出实时桌面。当 Windows 关闭动画时，图标会即时调整大小并省略启动弹跳。

设置保存在 `%LOCALAPPDATA%\PebbleDock\appearance.json`。设置面板中的「恢复外观默认」可还原上表中的数值。升级时，使用整套旧默认参数的配置会采用新的白色预设，单独调整过的配置继续生效。

## Dock 交互

鼠标进入 Dock 时，外框从中心向两侧轻微展开一次。半透明底板会随之轻微提亮。横向移动经过图标、分隔线和两端时，底板亮度与外框宽度保持稳定。图标从底边向上放大，左右相邻图标随指针位置平滑让位。快速折返时，图标从当前位置转向。离开后，底板和图标逐渐复位。点击启动程序或快捷方式时，图标上跳一次，默认速度下约 1 秒平滑落回原位。拖动排序时使用常规图标尺寸。[材质和动效参考](https://codepen.io/stevenlei/pen/poNXLXK)

## 构建

在 Windows 上使用 .NET 8 SDK，从项目目录执行以下命令。

```powershell
dotnet publish .\PebbleDock.csproj -c Release -o .\dist
```

发布目录中的 `PebbleDock.exe` 和 `PebbleDock.exe.config` 可一起复制到目标电脑。项目使用 C#、WPF 和 Windows Shell，图标取自本机系统。

## 发布更新

在 [GitHub Releases](https://github.com/roccovv/win-dock/releases) 获取免安装包。发布新版本时，先更新 `PebbleDock.csproj` 的 `Version`，使用 Release 配置构建，将 EXE 和同目录的配置文件打入 ZIP，再发布对应的正式 Release，例如 `v1.2.0`。

设置里的检查按钮读取这个仓库最新的公开正式 Release，并按数字比较版本。公开发布可免登录读取，私有 Release 需要 GitHub 身份认证。[GitHub 发布接口说明](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)
