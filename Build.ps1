param([string]$Output = (Join-Path $PSScriptRoot "DeskCat.exe"))

$ErrorActionPreference = "Stop"
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $framework)) {
    $framework = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path -LiteralPath $framework)) {
    throw "The .NET Framework 4.x C# compiler is missing."
}

$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter "*.cs" -File |
    ForEach-Object { $_.FullName })
$icon = Join-Path $PSScriptRoot "DeskCat.ico"
$references = "/reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xml.dll,System.Xml.Linq.dll,System.Net.Http.dll,System.Web.Extensions.dll"
& $framework /nologo /langversion:5 /codepage:65001 /warnaserror+ /optimize+ /target:winexe "/out:$Output" "/win32icon:$icon" $references $sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}
