@echo off
chcp 65001 >nul
cd /d "%~dp0"
rem 打包單一 exe（Unity 小遊戲也包在裡面，不需要旁邊的 unity 資料夾）
python tools\build_onefile.py %*
