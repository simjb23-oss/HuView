<p align="center"><img src="icon/huview.svg" width="96" alt="HuView"></p>

<h1 align="center">HuView</h1>

<p align="center"><a href="README.md">한국어</a> · <b>English</b> · <a href="README.zh.md">中文</a></p>

A fast photo viewer (WPF) with a 3D (STEP/STL) viewing add-on. A Hurom banner is shown at the bottom of the window.

## Download
Get **HuView_Setup.exe** from [Releases](../../releases/latest) and run it. No administrator rights are needed. HuView, HuView 3D and the STEP converter are installed together.
The files are self-signed (Hurom Internal Tools), so an "Unknown publisher" warning may appear at first.

## Language
The interface follows the Windows display language (한국어 · English · 中文).

## Build
`powershell -File build.ps1` (csc from .NET Framework 4, sources are UTF-8) — builds `HuView.exe` and `HuView3D.exe`. Translations live in `lang.tsv`; the installer is built by compiling `setup/setup.iss` with Inno Setup 6.

## License notice
step2stl.exe is OpenCascade (cadquery-ocp, LGPL 2.1 with exception) packaged with PyInstaller. Source: engine/step2stl.py
