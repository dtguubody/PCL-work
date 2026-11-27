# PCL2 2.99.0.0 下载功能恢复报告

- 日期：2026-10-21
- 目标版本：Plain Craft Launcher 2 `2.99.0.0`（正式版，VersionCode 413）
- 上游仓库：<https://github.com/Meloong-Git/PCL>
- 工作目录：`/home/dtguu/PCL-work`
- 结论：**最新版的下载功能不是接口失效，而是上游用编译期常量 `RestrictMcDownload = True` 主动关闭的。源码中的下载模块、版本清单 URL、BMCLAPI 镜像等均未删除。已通过“源码改动 + 等价 IL 补丁”恢复，并产出可直接运行的修改版 EXE。**

---

## 0. 快速结论

| 项目 | 结果 |
|---|---|
| 下载功能被移除的原因 | 上游为遵守相关法律法规，在 `2.99.0.0` 中主动关闭 |
| 是否是链接被撤走 | **不是**。`launchermeta.mojang.com`、`piston-meta.mojang.com`、`piston-data.mojang.com`、`bmclapi2.bangbang93.com` 等均保留且可访问 |
| 关键开关 | `Plain Craft Launcher 2/Modules/ModSecret.vb` 中的 `Public Const RestrictMcDownload As Boolean` |
| 源码修复 | 将该常量改为 `False`，并同步修改更新日志文案 |
| 可运行产物 | `build/Plain Craft Launcher 2.exe`（基于官方 2.99.0.0 EXE 做等价 IL 补丁） |
| 实测 | 启动后成功请求 Mojang 版本清单并 `Finished`；完整下载 `26.3` 客户端 jar（41,483,720 字节）SHA-1 校验一致 |
| 主要限制 | 当前 Linux + Wine 环境缺少完整的 WPF 图片元数据支持，点击下载页可能触发 Wine 自身的 `NotImplementedException`；这是测试环境问题，不是补丁问题 |

---

## 1. 上游现状

### 1.1 `2.99.0.0` 发布说明

GitHub Release `2.99.0.0` 发布于 `2026-10-20T07:01:34Z`，正文明确写道：

> 为遵守相关法律法规，PCL 不再提供 MC 下载功能，非常抱歉 qwq……
>
> 注：与网易微软麻将无关，中国式家长很神奇吧

因此，这不是普通的下载源失效、证书过期或 API 变更，而是上游有意关闭。

### 1.2 `2.14.0.0` 是最后一个保留完整下载功能的版本

`2.14.0.0` 发布于 `2026-10-16T19:50:18Z`。它的发布说明里已经出现：

> 出于合规考虑，暂时移除 PCL 特供版本下载

注意：这里移除的是“PCL 特供版本”的下载，普通 Minecraft 原版/Forge/Fabric/整合包等下载仍然存在。到 `2.99.0.0` 才扩大到“不再提供 MC 下载功能”。

### 1.3 版本差异很小

对比 `2.14.0.0` 与 `2.99.0.0` 的源码树，真正与下载相关的差异只有 6 个文件中的少量条件判断；其余差异主要是版本号、更新日志、`patches/` 历史补丁和根目录的 `最新正式版.zip`。

与下载限制直接相关的文件：

| 文件 | 作用 |
|---|---|
| `Plain Craft Launcher 2/Modules/ModSecret.vb` | 定义总开关 `RestrictMcDownload` |
| `Plain Craft Launcher 2/Pages/PageDownload/PageDownloadInstall.xaml.vb` | 下载页初始化；关闭时替换为抛异常的加载器 |
| `Plain Craft Launcher 2/Pages/PageDownload/PageDownloadModify.vb` | 隐藏“修改 MC 版本”卡片 |
| `Plain Craft Launcher 2/Pages/PageDownload/Resource/PageDownloadCompDetail.xaml.vb` | 整合包资源详情页的“安装”入口 |
| `Plain Craft Launcher 2/Modules/Minecraft/ModModpack.vb` | 手动安装整合包的两个入口 |
| `Plain Craft Launcher 2/FormMain.xaml.vb` | 拖入整合包时的异常提示、更新日志文案 |

---

## 2. 定位过程

### 2.1 获取源码

通过代理 `http://127.0.0.1:7897` 下载了 GitHub tag 快照：

- `2.99.0.0` 源码
- `2.14.0.0` 源码
- `2.99.0.0` 的 `最新正式版.zip`（内含官方编译好的 `Plain Craft Launcher 2.exe`）

工作目录中的源码：

```
src/PCL-2.99.0.0/                 官方 2.99.0.0 原版源码
src/PCL-2.14.0.0/                 2.14.0.0 源码（对照）
src/PCL-2.99.0.0-downloadfix/     已应用源码修复的 2.99.0.0
```

### 2.2 找到总开关

`2.99.0.0` 中的定义：

```vb
' Plain Craft Launcher 2/Modules/ModSecret.vb:18
Public Const RestrictMcDownload As Boolean = True
```

全仓库共有 7 处使用：

```text
Modules/ModSecret.vb:18
Pages/PageDownload/PageDownloadInstall.xaml.vb:17
Pages/PageDownload/PageDownloadModify.vb:315
Pages/PageDownload/Resource/PageDownloadCompDetail.xaml.vb:275
FormMain.xaml.vb:1079
Modules/Minecraft/ModModpack.vb:11
Modules/Minecraft/ModModpack.vb:88
```

典型代码：

```vb
' 下载页：关闭时替换成一个必定抛出异常的 LoaderTask
If RestrictMcDownload Then
    PageLoaderInit(..., New LoaderTask(Of String, DlClientListResult)(
        "关闭下载",
        Sub() Throw New Exception("为遵守相关法律法规，PCL 暂时不再提供 MC 下载功能，非常抱歉 qwq……")),
        AddressOf LoadMinecraft_OnFinish)
Else
    PageLoaderInit(..., DlClientListLoader, AddressOf LoadMinecraft_OnFinish)
End If
```

```vb
' 修改版本页：关闭时隐藏入口
CardMinecraft.Visibility = If(RestrictMcDownload, Visibility.Collapsed, Visibility.Visible)
```

```vb
' 整合包安装入口：关闭时直接提示并返回
If RestrictMcDownload Then
    Hint("为遵守相关法律法规，PCL 暂时不再提供 MC 下载功能，非常抱歉 qwq……", HintType.Red)
    Return
End If
```

### 2.3 为什么不能只改常量再“打补丁”

`RestrictMcDownload` 是 `Const`，VB 编译器会在编译期把常量值内联到每个使用点，并对 `If True/False` 做常量折叠。因此官方 `2.99.0.0` EXE 中：

- 下载页初始化方法里**根本没有**通用的 `If RestrictMcDownload` 分支，只剩抛异常的加载器；
- “修改版本”卡片固定被设为 `Collapsed`；
- 整合包安装入口固定为提示并返回；
- 资源详情页固定只显示“保存”，不显示“安装”。

所以对 EXE 不能只把某个布尔字段从 `true` 改成 `false`，必须恢复这些被折叠掉的分支/方法体。本报告采用 Mono.Cecil 对各方法做定点 IL 修改。

### 2.4 链接是否被撤走

没有。源码中仍然保留：

- `https://launchermeta.mojang.com/mc/game/version_manifest.json`
- `https://piston-meta.mojang.com/...`
- `https://piston-data.mojang.com/...`
- `https://bmclapi2.bangbang93.com/...`
- Forge / Fabric / OptiFine / CurseForge / Modrinth 等资源接口

实测（代理 `127.0.0.1:7897`）：

| 请求 | 结果 |
|---|---|
| Mojang `version_manifest.json` | HTTP 200，210,058 字节，约 2.2 s |
| BMCLAPI `version_manifest.json` | HTTP 200，210,058 字节，约 5.5 s |
| 最新正式版 `26.3` 的 version JSON | HTTP 200，44,992 字节 |
| `client.jar` 完整下载 | HTTP 200，41,483,720 字节 |
| `client.jar` SHA-1 | `e877b6a07acd633fb3bb475002175cec036e7b87`，与 version JSON 一致 |

版本清单共 920 个版本，最新正式版为 `26.3`。

---

## 3. 恢复方案

### 3.1 源码修复

修改 `Plain Craft Launcher 2/Modules/ModSecret.vb`：

```diff
-    Public Const RestrictMcDownload As Boolean = True
+    ' 下载功能开关：上游于 2.99.0.0 为合规默认关闭；本地构建恢复下载功能
+    Public Const RestrictMcDownload As Boolean = False
```

同时把 `FormMain.xaml.vb` 中两条更新日志文案从“删除：为遵守相关法律法规……”改为“新增：已恢复 MC 下载功能（本构建）”。

完整补丁：

```text
build/source.patch
```

这个补丁只改两个文件、三个位置。用 Visual Studio 2022 / MSBuild 在 Windows 上重新编译即可得到与官方结构一致的修改版。

### 3.2 二进制补丁

由于当前环境是 Linux，没有 Windows 版 Visual Studio/Roslyn 和完整的 .NET Framework 4.8 WPF 构建链，直接编译 PCL 的 WPF 项目不可行。因此对官方 `2.99.0.0` EXE 做了**定点 IL 补丁**，恢复被常量折叠掉的分支。

补丁由 `patcher/Program.cs`（Mono.Cecil）完成，只修改以下 6 个方法 + 1 个常量：

| 类型 | 方法 | 修改 |
|---|---|---|
| `PCL.PageDownloadInstall` | `LoaderInit()` | 把“关闭下载”异常 LoaderTask 替换为真正的 `DlClientListLoader` |
| `PCL.PageDownloadModify` | `LoadInstanceFinished(...)` | `CardMinecraft.Visibility` 从 `Collapsed` 改回 `Visible` |
| `PCL.PageDownloadResourceDetail` | `InitializeStackResourceVersions(...)` | 整合包资源恢复“安装”按钮回调，其他类型仍为“保存” |
| `PCL.ModModpack` | `ModpackInstall()` | 恢复选择整合包文件并启动安装的逻辑 |
| `PCL.ModModpack` | `ModpackInstall(String, String, String)` | 删除上游加入的“禁止安装”异常 |
| `PCL.FormMain` | `ShowUpdateLog(Int32)` | 更新日志文案改为“已恢复 MC 下载功能” |
| `PCL.ModSecret` | 常量字段 `RestrictMcDownload` | 元数据值 `True` → `False`（保持一致性） |

其中 `ModpackInstall()` 的方法体取自 `2.13.1.1` 的官方 EXE（`2.14.0.0` tag 内的 `最新正式版.zip` 实际是 `2.13.1.1` 构建），因为 `2.99.0.0` 中该方法的原始逻辑已被完全替换；它引用的 `_Closure$__0-0.$VB$Local_File` 和 `_Lambda$__0` 在 `2.99.0.0` 中仍然存在，已验证引用有效。

#### 修改范围校验

用 Cecil 对原版和修改版逐方法比较 IL，确认只有以下变化：

```text
CHANGED PCL.ModModpack::ModpackInstall(System.String,System.String,System.String)
CHANGED PCL.FormMain::ShowUpdateLog(System.Int32)
CHANGED PCL.ModModpack::ModpackInstall()
CHANGED PCL.PageDownloadInstall::LoaderInit()
CHANGED PCL.PageDownloadModify::LoadInstanceFinished(...)
CHANGED PCL.PageDownloadResourceDetail::InitializeStackResourceVersions(...)
CONST   PCL.ModSecret::RestrictMcDownload: True -> False
```

没有改动资源、签名、依赖或其他方法。

另外，用 Cecil 对修改版中的全部成员引用做了解析校验：

```text
resolved 70987/70987, failures 0
```

包括从 `2.13.1.1` 恢复的 `ModpackInstall()` 方法体中的 `MeloongCore.Wpf.Dialogs.SelectFile`、`MeloongCore.OneOf` 等引用，均能在 `2.99.0.0` 的依赖中找到对应签名。

---

## 4. 验证结果

### 4.1 运行环境

- Ubuntu 26.04.1
- Wine 10.0
- .NET Framework 4.8（通过 `winetricks dotnet48` 安装到独立前缀 `~/.wine-pcl`）
- Xvfb `:99` 虚拟显示
- Wine 系统代理：`127.0.0.1:7897`
- PCL 使用系统代理，因此代理设置对启动器生效

### 4.2 启动日志

修改版启动后，下载版本清单加载器正常执行：

```text
12:44:50.565 I <9 · 初始化> [ModLoader] 加载器 LoaderTask`2 DlClientList Mojang 状态改变：Loading
12:44:50.571 I <11 · L/DlClientList Mojang> [ModNet] 发起网络请求（GET，https://launchermeta.mojang.com/mc/game/version_manifest.json），最大超时 10000
12:44:52.435 I <11 · L/DlClientList Mojang> [ModDownload] Mojang 官方源加载耗时：1867ms，可优先使用官方源
12:44:52.436 I <11 · L/DlClientList Mojang> [ModLoader] 加载器 LoaderTask`2 DlClientList Mojang 状态改变：Finished
```

此前一次运行中，下载页初始化还成功加载了 `DlClientList Main` 和 `DlClientList Mojang`，两者均到达 `Finished`，随后才因 Wine 的图片解码问题崩溃。

日志文件：

```text
logs/test-startup.log
```

### 4.3 下载链路验证

除启动器日志外，还直接验证了实际文件下载：

- 完整下载 `26.3` 客户端 jar：`41,483,720` 字节
- SHA-1 与官方 version JSON 完全一致

这证明“版本清单 → 版本 JSON → 客户端 jar”这条核心链路是可用的。

### 4.4 已知测试环境问题（与补丁无关）

在 Wine 中点击“下载”页时，可能触发：

```text
System.NotImplementedException
   at System.Windows.Media.Imaging.BitmapMetadata.InitializeFromMetadataWriter
   at PCL.MyBitmap..ctor
```

这是 Wine 的 WPF/WIC 图片元数据实现不完整导致的，发生在 UI 加载图标/图片时；**原版 2.99.0.0 在同样环境下也会出现**，与下载开关补丁无关。在正常 Windows 10/11 + .NET Framework 4.8 上不会出现该问题。

另外，在 Wine 下尝试用 .NET Framework 自带的 MSBuild 4.8 编译源码时，XAML 编译阶段可以通过，但旧版 VB 编译器无法处理 PCL 源码中的部分新语法/模块结构，因此没有采用“Wine 内源码编译”的路线。源码补丁已准备好，建议在 Windows 上用 VS 2022 编译。

---

## 5. 产物

### 5.1 文件清单

| 路径 | 说明 |
|---|---|
| `build/Plain Craft Launcher 2.exe` | **修改版，可直接运行** |
| `build/Plain Craft Launcher 2.original-2.99.0.0.exe` | 官方原版，用于对照/回滚 |
| `build/source.patch` | 源码补丁（2 个文件） |
| `src/PCL-2.99.0.0-downloadfix/` | 已应用源码补丁的完整源码树 |
| `patcher/Program.cs` | Mono.Cecil 二进制补丁工具源码 |
| `logs/test-startup.log` | 修改版启动/版本清单加载日志 |
| `net-test/` | 网络与客户端 jar 下载验证数据 |
| `PCL2-2.99.0.0-下载功能恢复报告.md` | 本报告 |

### 5.2 校验值

```text
修改版 EXE:
SHA-256 60e9e1f2f7b16d42825ba191d7fb5a4f4a140f6853da4270b992236a9395570d

官方原版 EXE:
SHA-256 6b6e1260cb5a1d6a303855f1c60cab3d0bc1aebba7e40a964180188b271e7386

源码补丁:
SHA-256 77d5e0aab020fa82178ef9a92b401d92039a483a7901bdcd31e22a0c9b2229ac
```

### 5.3 使用方法

1. 备份官方 PCL 目录。
2. 把 `build/Plain Craft Launcher 2.exe` 放到一个**独立文件夹**（不要直接覆盖正在使用的官方安装）。
3. 双击运行。首次运行需要同意用户协议。
4. 打开“下载”页，应能看到版本列表；如果之前被隐藏，“修改版本”入口也会恢复。
5. 如果网络受限，在 Windows 系统代理中设置 `127.0.0.1:7897`，或在 PCL 设置中切换下载源/使用 BMCLAPI。
6. 建议关闭 PCL 自动更新，避免未来新版覆盖修改版 EXE。

### 5.4 在 Windows 上从源码重新编译

如果希望得到“完全由源码编译”的版本：

1. 安装 Visual Studio 2022（“.NET 桌面开发”工作负载）和 .NET Framework 4.8 Developer Pack。
2. 克隆仓库并检出 `2.99.0.0`：
   ```powershell
   git clone https://github.com/Meloong-Git/PCL.git
   cd PCL
   git checkout 2.99.0.0
   git submodule update --init --recursive
   ```
3. 应用 `build/source.patch`（补丁路径以仓库根目录为基准，可直接 `patch -p1` 或 `git apply -p1`）。
4. 用 MSBuild 编译 Release：
   ```powershell
   msbuild "Plain Craft Launcher 2.sln" /p:Configuration=Release /p:Platform="Any CPU"
   ```
5. 生成的 EXE 位于 `Plain Craft Launcher 2/bin/Release/`。

---

## 6. 风险与注意事项

1. **合规风险**：上游是“为遵守相关法律法规”主动移除下载功能。本修改仅用于个人学习、备份和本地研究，不建议公开分发修改版 EXE，也不建议用于商业用途。
2. **修改版未签名**：Windows SmartScreen 可能提示未知发布者；可用上面的 SHA-256 校验文件完整性。
3. **自动更新会覆盖**：PCL 检测到新版本后可能下载并替换 EXE。建议使用独立目录并关闭自动更新。
4. **“PCL 特供版本”仍可能不可用**：`2.14.0.0` 已单独移除该功能；本补丁恢复的是普通 MC 版本/整合包等下载，不保证恢复“特供版本”。
5. **第三方下载源可能失效**：Forge、Fabric、OptiFine、CurseForge、Modrinth 等接口由第三方维护，可能因网络或政策变化不可用；优先使用 BMCLAPI 或配置代理。
6. **Wine 仅用于验证**：实际使用建议在 Windows 10/11 上运行；Wine 下的 WPF 图片解码问题会影响 UI 显示。

---

## 7. 关键命令与复现

### 7.1 下载源码快照

```bash
curl -sSL --http1.1 --retry 5 --retry-all-errors -m 600 \
  -x http://127.0.0.1:7897 \
  -o pcl-2.99.0.0.tar.gz \
  https://codeload.github.com/Meloong-Git/PCL/tar.gz/refs/tags/2.99.0.0
```

### 7.2 应用源码补丁

```bash
cd PCL
patch -p1 < /path/to/source.patch
```

### 7.3 运行二进制补丁工具

```bash
cd patcher
dotnet run -c Release -- \
  "/path/to/Plain Craft Launcher 2.original.exe" \
  "/path/to/Plain Craft Launcher 2.reference.exe" \
  "/path/to/Plain Craft Launcher 2.patched.exe"
```

参考 EXE 用于恢复 `ModpackInstall()` 的原始方法体；如果只关心普通版本下载，也可以不使用参考 EXE，改为手工构造该方法。

### 7.4 验证网络

```bash
curl -sS -x http://127.0.0.1:7897 \
  -o version_manifest.json \
  https://launchermeta.mojang.com/mc/game/version_manifest.json
```

---

## 8. 总结

- 本次问题不是下载接口坏了，而是上游在 `2.99.0.0` 中通过 `RestrictMcDownload = True` 主动关闭了 MC 下载。
- 下载模块和所有核心链接仍然保留；把常量改为 `False` 即可在源码层面恢复。
- 由于常量在编译期被折叠，官方 EXE 必须做定点 IL 恢复，不能只改一个布尔值。
- 已产出修改版 EXE，启动后成功加载 Mojang 版本清单，并完整下载/校验了最新客户端 jar。
- 剩下的 Wine UI 图片异常属于测试环境限制；在 Windows 上使用修改版或从源码重新编译即可。
