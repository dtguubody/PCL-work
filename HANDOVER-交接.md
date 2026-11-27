# PCL2 下载功能恢复 — Windows 交接说明

- 备份时间：2026-10-21
- 来源机器：Linux（Ubuntu 26.04）
- 备份位置：`Application 盘:\MCBACKUP\`
- 来源目录：`/home/dtguu/PCL-work`

---

## 1. 换到 Windows 后先做什么

1. 打开“此电脑”，进入 **Application** 磁盘。
2. 打开 `MCBACKUP` 目录。
3. **不要直接覆盖你原来的 PCL 安装目录。** 新建一个独立文件夹，例如：
   ```
   D:\PCL2-DownloadFix\
   ```
4. 把 `MCBACKUP\Plain Craft Launcher 2.exe` 复制到 `D:\PCL2-DownloadFix\`。
5. 双击运行。首次运行同意用户协议即可。
6. 打开“下载”页，应该能看到 MC 版本列表。

如果 Windows SmartScreen 提示“未知发布者”：

- 点击“更多信息” → “仍要运行”。
- 这是正常的，因为修改版 EXE 没有代码签名。
- 可用下面的 SHA-256 校验文件是否完整。

---

## 2. 文件说明

| 文件/目录 | 用途 |
|---|---|
| `Plain Craft Launcher 2.exe` | **修改版，恢复了 MC 下载功能，直接运行这个** |
| `Plain Craft Launcher 2.original-2.99.0.0.exe` | 官方 2.99.0.0 原版，用于对照或回滚 |
| `source.patch` | 源码补丁，只改 `RestrictMcDownload` 和更新日志文案 |
| `PCL2-2.99.0.0-downloadfix.zip` | 完整打包（EXE、源码补丁、报告、日志等） |
| `PCL2-2.99.0.0-下载功能恢复报告.md` | 完整分析、修改和验证报告 |
| `PCL-work/` | Linux 上的完整工作目录（源码、脚本、日志、测试数据） |

`PCL-work/` 里还包含：

- `src/PCL-2.99.0.0/`：官方源码
- `src/PCL-2.99.0.0-downloadfix/`：已应用源码修复的源码
- `build/`：修改版 EXE、原版 EXE、补丁、日志
- `patcher/`：Mono.Cecil 二进制补丁工具源码
- `net-test/`：版本清单和客户端 jar 下载验证数据
- `logs/test-startup.log`：修改版启动成功加载版本清单的日志

---

## 3. 校验值

```text
修改版 EXE:
SHA-256 60e9e1f2f7b16d42825ba191d7fb5a4f4a140f6853da4270b992236a9395570d

官方原版 EXE:
SHA-256 6b6e1260cb5a1d6a303855f1c60cab3d0bc1aebba7e40a964180188b271e7386

源码补丁:
SHA-256 77d5e0aab020fa82178ef9a92b401d92039a483a7901bdcd31e22a0c9b2229ac
```

Windows 上可在 PowerShell 中校验：

```powershell
Get-FileHash ".\Plain Craft Launcher 2.exe" -Algorithm SHA256
```

---

## 4. 结论回顾

- 上游 PCL2 `2.99.0.0` 不是下载接口失效，而是用编译期常量 `RestrictMcDownload = True` 主动关闭了 MC 下载。
- 源码里的下载模块、Mojang / BMCLAPI 链接、Forge/Fabric/整合包逻辑都还在。
- 修改版恢复了下载页初始化、修改版本入口、整合包安装入口等被常量折叠掉的分支。
- 已实测：
  - 版本清单成功加载（Mojang 官方源，920 个版本，最新正式版 `26.3`）
  - 完整下载 `26.3` 的 `client.jar`，41,483,720 字节
  - SHA-1 与官方 version JSON 完全一致：`e877b6a07acd633fb3bb475002175cec036e7b87`

---

## 5. 重要注意事项

1. **自动更新会覆盖修改版。** 建议在 PCL 设置里关闭自动更新，或者使用独立目录并定期备份 EXE。
2. 本修改只恢复普通 MC 版本/整合包等下载，**不保证恢复“PCL 特供版本”下载**（该功能在 2.14.0.0 就已单独移除）。
3. 在 Linux + Wine 下测试时，Wine 的 WPF 图片元数据 API 不完整，点击下载页可能触发 `NotImplementedException`；这是 Wine 环境问题，不是补丁问题。正常 Windows 10/11 不会出现。
4. 上游移除下载功能是出于合规考虑。本备份仅供个人学习、备份和本地研究使用，请勿公开分发修改版 EXE。
5. 如果下载源慢，可在 Windows 系统代理中配置你的代理（例如 `127.0.0.1:7897`），或在 PCL 内切换 BMCLAPI 下载源。

---

## 6. 如何从源码重新编译（可选）

需要 Windows + Visual Studio 2022（“.NET 桌面开发”工作负载）+ .NET Framework 4.8 Developer Pack。

```powershell
git clone https://github.com/Meloong-Git/PCL.git
cd PCL
git checkout 2.99.0.0
git submodule update --init --recursive
```

然后应用 `source.patch`：

```powershell
git apply -p1 "X:\MCBACKUP\source.patch"
```

编译：

```powershell
msbuild "Plain Craft Launcher 2.sln" /p:Configuration=Release /p:Platform="Any CPU"
```

生成的 EXE 在 `Plain Craft Launcher 2\bin\Release\`。

---

## 7. 回滚

如果修改版有问题：

1. 关闭 PCL。
2. 用 `Plain Craft Launcher 2.original-2.99.0.0.exe` 覆盖修改版 EXE。
3. 或者直接删除修改版所在的独立文件夹。

不会影响你原来的 PCL 安装（前提是不要覆盖原目录）。
