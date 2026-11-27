# PCL2 2.99.0.0 下载功能恢复包

本目录包含：

- `Plain Craft Launcher 2.exe`：修改版，恢复 MC 下载功能，可直接运行（Windows 10/11，.NET Framework 4.8）
- `Plain Craft Launcher 2.original-2.99.0.0.exe`：官方 2.99.0.0 原版，供对照/回滚
- `source.patch`：面向源码的修复补丁（仅修改 `RestrictMcDownload` 和更新日志文案）
- `PCL2-2.99.0.0-下载功能恢复报告.md`：完整分析、定位、修改与验证报告
- `logs/test-startup.log`：修改版启动后成功加载 Mojang 版本清单的日志
- `net-test/`：版本清单、客户端 jar 下载与 SHA-1 校验结果

## 使用

1. 先备份原有的 PCL 目录。
2. 把 `Plain Craft Launcher 2.exe` 放到一个**独立文件夹**中运行，不要直接覆盖正在使用的官方版本。
3. 首次运行同意用户协议，打开“下载”页即可看到版本列表。
4. 如需代理，在 Windows 系统代理中设置，或在 PCL 内切换下载源（如 BMCLAPI）。
5. 建议关闭自动更新，避免修改版被新版覆盖。

## 校验

```text
修改版 EXE : 60e9e1f2f7b16d42825ba191d7fb5a4f4a140f6853da4270b992236a9395570d
官方原版   : 6b6e1260cb5a1d6a303855f1c60cab3d0bc1aebba7e40a964180188b271e7386
源码补丁   : 77d5e0aab020fa82178ef9a92b401d92039a483a7901bdcd31e22a0c9b2229ac
```

## 注意

- 上游移除下载功能是出于合规考虑；本修改仅供个人学习、备份和本地研究，请勿公开分发。
- 修改版未签名，SmartScreen 可能提示未知发布者。
- 本包恢复普通 MC 版本/整合包下载，不保证恢复“PCL 特供版本”下载。
