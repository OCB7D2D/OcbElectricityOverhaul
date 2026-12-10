@echo off

REM Requires global install: npm install -g prettier @prettier/plugin-xml
for /f "delims=" %%i in ('npm root -g') do set "NPM_GLOBAL=%%i"

if not exist "%NPM_GLOBAL%\@prettier\plugin-xml\src\plugin.js" (
  echo Missing global @prettier/plugin-xml, run:
  echo   npm install -g prettier @prettier/plugin-xml
  pause
  exit /b 1
)

call prettier --plugin "%NPM_GLOBAL%\@prettier\plugin-xml\src\plugin.js" --use-tabs --write "Config/**/*.xml"

pause