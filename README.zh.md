<p align="center"><img src="icon/huview.svg" width="96" alt="HuView"></p>

<h1 align="center">休看图 (HuView)</h1>

<p align="center"><a href="README.md">한국어</a> · <a href="README.en.md">English</a> · <b>中文</b></p>

快速的图片查看程序（WPF），并带有 3D（STEP/STL）查看附加功能。窗口底部有 Hurom 广告条。

## 下载
在 [Releases](../../releases/latest) 下载 **HuView_Setup.exe** 并运行。无需管理员权限。休看图、休看图 3D 和 STEP 转换器会一起安装。
文件使用自签名（Hurom Internal Tools），首次运行时可能会出现“未知发布者”警告。

## 语言
界面会跟随 Windows 显示语言（한국어 · English · 中文）。

## 构建
`powershell -File build.ps1`（使用 .NET Framework 4 的 csc，源码为 UTF-8）— 生成 `HuView.exe` 与 `HuView3D.exe`。翻译表为 `lang.tsv`；安装程序用 Inno Setup 6 编译 `setup/setup.iss` 生成。

## 许可说明
step2stl.exe 是用 PyInstaller 打包的 OpenCascade（cadquery-ocp，LGPL 2.1 含例外条款）。源码：engine/step2stl.py
