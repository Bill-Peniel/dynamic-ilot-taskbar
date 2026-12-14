# Builds dist\Ilot-Setup-<version>.exe. Needs the .NET 10 SDK and Inno Setup 6.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = ([xml](Get-Content "$root\Ilot.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$app = "$root\dist\app"
if (Test-Path $app) { Remove-Item $app -Recurse -Force }

& "$env:ProgramFiles\dotnet\dotnet.exe" publish "$root\Ilot.csproj" -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true -p:DebugType=none -o $app -v q -nologo
if ($LASTEXITCODE) { throw 'publish failed' }

$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }
& $iscc /Q "/DAppVersion=$version" "$root\installer\ilot.iss"
if ($LASTEXITCODE) { throw 'setup failed' }
Get-Item "$root\dist\Ilot-Setup-$version.exe" | Select-Object FullName, @{n='Mo';e={[math]::Round($_.Length/1MB,1)}} | Format-List
