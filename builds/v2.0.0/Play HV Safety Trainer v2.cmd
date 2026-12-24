@echo off
rem HV Safety Trainer version 2.0.0 (Unity WebGL slice): double-click to play (Windows; needs Python 3).
rem Starts a local web server for the game folder and opens it in your browser. Close this window to stop.
title HV Safety Trainer v2.0.0 - close this window to stop
cd /d "%~dp0game"
set PY=
where python >nul 2>nul && set PY=python
if not defined PY where py >nul 2>nul && set PY=py
if not defined PY (
  echo Python 3 is needed: install it from https://www.python.org/downloads/ and try again.
  pause
  exit /b 1
)
start "" http://127.0.0.1:8800/
%PY% -m http.server 8800 --bind 127.0.0.1
