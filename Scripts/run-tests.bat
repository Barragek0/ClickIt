@echo off
setlocal
pushd "%~dp0.." || exit /b 1

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "Tests\Scripts\invoke-build-and-test.ps1" -Configuration Debug -PluginOutputPath "artifacts\Plugins\Compiled\ClickIt" -NoIncrementalBuild -SkipThirdPartyDecompile
set "TEST_EXIT_CODE=%ERRORLEVEL%"

popd
exit /b %TEST_EXIT_CODE%
