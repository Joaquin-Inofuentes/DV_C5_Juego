@echo off
set UNITY="C:\Program Files\Unity\Hub\Editor\6000.6.2f1\Editor\Unity.exe"
%UNITY% -batchmode -nographics -quit -projectPath "%~dp0" -executeMethod Redes.EditorTools.RedesBuild.BuildWindows -logFile "%~dp0log_build.txt"
echo Build exit code: %ERRORLEVEL%
