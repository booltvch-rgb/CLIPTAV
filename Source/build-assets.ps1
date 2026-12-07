$ErrorActionPreference = 'Stop'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) { $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$helperPath = Join-Path ([IO.Path]::GetTempPath()) ('CLIPTAV-Brand-' + [Guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compilerPath /nologo /target:exe /main:CLIPTAV.AssetExporter /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$helperPath" "$PSScriptRoot\Brand.cs" "$PSScriptRoot\I18n.cs" "$PSScriptRoot\ExportBrand.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Brand asset compilation failed.' }
    & $helperPath (Join-Path (Split-Path $PSScriptRoot -Parent) 'Brand')
    if ($LASTEXITCODE -ne 0) { throw 'Brand asset export failed.' }
} finally {
    if (Test-Path -LiteralPath $helperPath) { Remove-Item -LiteralPath $helperPath }
}
