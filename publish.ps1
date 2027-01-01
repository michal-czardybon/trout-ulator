# Makes packages that need no .NET installed: publish\Trout-ulator-<system>.zip
# .\publish.ps1                     Windows
# .\publish.ps1 linux-x64,osx-arm64 others (built here, but not tried there)
param([string[]]$Systems = @("win-x64"))
$ErrorActionPreference = "Stop"
foreach ($system in $Systems) {
    $folder = Join-Path $PSScriptRoot "publish\$system\Trout-ulator"
    dotnet publish "$PSScriptRoot\src\TroutUlator.App" -c Release -r $system --self-contained true -p:DebugType=none -o $folder -v quiet --nologo
    if ($LASTEXITCODE) { throw "The build for $system failed." }
    Compress-Archive $folder "$PSScriptRoot\publish\Trout-ulator-$system.zip" -Force
}
Get-ChildItem "$PSScriptRoot\publish\*.zip" | Select-Object Name, Length
