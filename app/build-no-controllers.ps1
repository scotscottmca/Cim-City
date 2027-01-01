# Builds app/CimCity/no-controllers/no-controllers.dll, which the export needs (#110), with the C compiler of Visual Studio or its Build Tools.
#   pwsh app/build-no-controllers.ps1
$ErrorActionPreference = 'Stop'
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'no C compiler: install the C++ build tools of Visual Studio' }
Push-Location "$PSScriptRoot\CimCity\no-controllers"
try {
  cmd /c "`"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul && cl /nologo /W4 /WX /O1 /GS- /LD no-controllers.c /link /NODEFAULTLIB /ENTRY:DllMain /OUT:no-controllers.dll kernel32.lib"
  if ($LASTEXITCODE -or -not (Test-Path no-controllers.dll)) { throw 'the build failed' }
  Remove-Item no-controllers.obj, no-controllers.lib, no-controllers.exp -ErrorAction SilentlyContinue
  Get-Item no-controllers.dll | ForEach-Object { "$($_.Name): $($_.Length) bytes" }
} finally { Pop-Location }
