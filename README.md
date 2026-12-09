<p align="center"><img src="icon/huview.svg" width="96" alt="HuView"></p>

<h1 align="center">휴뷰 (HuView)</h1>

<p align="center"><b>한국어</b> · <a href="README.en.md">English</a> · <a href="README.zh.md">中文</a></p>

빠른 사진 보기 프로그램(WPF)과 3D(STEP/STL) 보기 추가기능입니다. 창 아래에 휴롬 광고 띠가 있습니다.

## 받기
[Releases](../../releases/latest)에서 **HuView_Setup.exe** 를 받아 실행하세요. 관리자 권한은 필요 없습니다. 휴뷰 · 휴뷰 3D · STEP 변환기가 함께 설치됩니다.
받은 파일은 자체 서명(Hurom Internal Tools)이라 처음에는 「알 수 없는 게시자」 경고가 뜰 수 있습니다.

## 언어
윈도우 표시 언어(한국어 · English · 中文)에 맞춰 화면이 바뀝니다.

## 빌드
`powershell -File build.ps1` (.NET Framework 4 의 csc, 소스는 UTF-8) — `HuView.exe`, `HuView3D.exe` 를 만듭니다. 번역표는 `lang.tsv`, 설치 파일은 Inno Setup 6 으로 `setup/setup.iss` 를 컴파일합니다.

## 라이선스 고지
step2stl.exe 는 OpenCascade(cadquery-ocp, LGPL 2.1 + 예외 조항)를 PyInstaller 로 묶은 것입니다. 원본: engine/step2stl.py
