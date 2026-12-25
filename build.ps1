$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'Install .NET Framework 4.8 on x64 Windows.' }
$files = ([xml](Get-Content -Raw GlobalBroadcastAutomation.Phase0.csproj)).Project.ItemGroup.Compile.Include | Where-Object { $_ }
New-Item -Force -ItemType Directory bin\Release | Out-Null
& $compiler /nologo /platform:x64 /target:winexe /optimize+ /debug- /out:bin\Release\GlobalBroadcastAutomation.exe $files
if ($LASTEXITCODE) { throw 'Compilation failed' }
Copy-Item App.config bin\Release\GlobalBroadcastAutomation.exe.config
