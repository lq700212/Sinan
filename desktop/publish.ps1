# ============================================================
# Compatibility entry point.
#
# Desktop packaging now lives in tools/build_release.py, so the
# two platforms share one script and one naming convention
# (安装包 司南_<version>_安装包.exe + 绿色版 zip). This wrapper is kept only for
# existing docs/scripts that still call publish.ps1.
#
# Usage (from anywhere):
#   powershell -ExecutionPolicy Bypass -File publish.ps1
# Output (repository root dist/):
#   司南_<version>_安装包.exe (main deliverable)
#   司南_<version>_win-x64.zip  (portable)
# ============================================================

$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
python tools/build_release.py --desktop-only $args
exit $LASTEXITCODE
