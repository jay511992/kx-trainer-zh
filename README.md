# KX Trainer V2 v4.3.1 中文汉化包

KX Trainer V2 4.3.1 的 Web 界面简体中文汉化。原版 DLL / EXE 零改动，仅替换 Web 层资源。

## 使用方法

1. 下载本仓库的 `KXTrainerV2.LangInstaller.exe`（或解压整个 Release）；
2. 将 exe 放在 `KXTrainerV2-Release-v4.3.1` 目录附近，双击运行；
3. 安装器自动识别目标目录，点击「开始安装」，完成后点「启动汉化」。

首次运行会检查 .NET 8 Windows Desktop Runtime，缺失时自动从微软官网下载。

## 恢复英文

关闭 KX Trainer，把 `原版Web界面-v4.3.1.zip` 解压到 KX 根目录覆盖，再用原版 `Launch KXTrainerV2.bat` 启动。
（安装器首次安装时也会在 KX 根目录生成相同的 `汉化前Web界面-v4.3.1.zip` 备份。）

## 汉化范围

- Web 主界面：菜单、设置、传送、地图制作、热键、状态提示、Web 弹窗
- 登录窗口及部分原生对话框仍为英文

## 从源码构建

依赖：Python 3、Node.js 18+、.NET 8 SDK、.NET 8 Windows Desktop Runtime、Microsoft Edge（浏览器验证用）。

```powershell
cd LangInject
powershell -NoProfile -ExecutionPolicy Bypass -File .\build_lang_inject.ps1 -SkipDeploy
```

构建流程：还原英文资源 → 合并译文 → JS AST 翻译 → 语法检查 → 生成包密钥 → 加密资源 → 解密验证 → 打包 → 编译安装器 → 安装器探针验证 → 浏览器冒烟验证。

详细维护说明见 [`LangInject/汉化更新指南.md`](LangInject/汉化更新指南.md)。

## 目录结构

```
├── KXTrainerV2.LangInstaller.exe   # 一键安装器（内含加密语言包）
├── 原版Web界面-v4.3.1.zip          # 恢复英文用
├── 汉化说明.txt
├── 界面预览-*.png
└── LangInject/                     # 完整构建工程
    ├── complete_web_i18n.py        # 译文主表 + 构建入口
    ├── localize_v43.cjs            # JS AST 翻译工具
    ├── locales/zh-CN/              # 译文 JSON
    ├── LangInstaller/              # WPF 安装器源码
    ├── LangLauncher/               # 启动器（解密 .kxj）
    ├── dist/                       # 构建产物
    └── verification/               # 验证脚本与报告
```

## 验证报告（verification/）

| 报告 | 内容 |
|---|---|
| `localization-report.json` | 294 处界面修改、518 条译文 |
| `installer-report.json` | 安装器部署探针 6 项检查 |
| `browser-report.json` | 浏览器冒烟 12 项检查 |
| `original-binaries.json` | 官方 267 个文件 SHA-256 基线 |

## 许可与署名

汉化由卡卡制作。禁止倒卖。KX Trainer 版权归其原作者所有。
