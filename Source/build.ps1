$ErrorActionPreference = 'Stop'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) {
    $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compilerPath)) { throw '.NET Framework 4.x C# compiler was not found.' }
$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Where-Object { $_.Name -ne 'ExportBrand.cs' } | ForEach-Object { $_.FullName })
$outputPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'CLIPTAV.exe'
& "$PSScriptRoot\build-assets.ps1"
$brandIcon = Join-Path (Split-Path $PSScriptRoot -Parent) 'Brand\CLIPTAV.ico'
& $compilerPath /nologo /target:winexe /platform:anycpu /optimize+ /utf8output `
    "/win32icon:$brandIcon" "/resource:$brandIcon,CLIPTAV.ico" `
    "/resource:$PSScriptRoot\translations.txt,CLIPTAV.translations" `
    "/win32manifest:$PSScriptRoot\app.manifest" "/out:$outputPath" `
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll `
    /reference:System.Security.dll $sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Write-Output "Built $outputPath"
