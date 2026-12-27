param([switch]$Test, [switch]$PublicBuild)
$ErrorActionPreference = "Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
$ref = Join-Path ([Environment]::GetFolderPath("ProgramFilesX86")) "Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$sdk = dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw "Install the .NET SDK." }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs = "mscorlib","System","System.Core","System.Xaml","System.Net.Http","System.Security","System.Web.Extensions","WindowsBase","PresentationCore","PresentationFramework","System.Xml","System.Drawing" | ForEach-Object { "/reference:$ref\$_.dll" }
$refs += "/reference:$ref\System.Windows.Forms.dll"
$winSdk = Get-ChildItem (Join-Path ([Environment]::GetFolderPath("ProgramFilesX86")) "Windows Kits\10\UnionMetadata\10.*\Windows.winmd") | Sort-Object FullName -Descending | Select-Object -First 1
if (!$winSdk) { throw "Install the Windows 10 or 11 SDK for local OCR." }
$refs += "/reference:$($winSdk.FullName)", "/reference:$env:windir\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll", "/reference:$ref\Facades\System.Runtime.dll"
$images = @()
$icon = @()
if (!$PublicBuild -and (1..13 | Where-Object { Test-Path -LiteralPath "Art\pose$_.png" }).Count -eq 13) {
    $images = 1..13 | ForEach-Object { "/resource:Art\pose$_.png,pose$_.png" }
    if (Test-Path -LiteralPath 'Whale.ico') { $icon = @('/win32icon:Whale.ico') }
}
if (!$PublicBuild -and (Test-Path -LiteralPath 'Art\board.png')) { $images += '/resource:Art\board.png,board.png' }
$flags = "/nologo","/noconfig","/nostdlib+","/langversion:latest","/optimize+","/codepage:65001","/platform:x64","/win32manifest:app.manifest"
if ($Test) {
    & dotnet $csc @flags @refs @images /target:exe /out:Check.exe /main:Check *.cs
    if ($LASTEXITCODE) { throw "Test build failed" }
    & .\Check.exe
    if ($LASTEXITCODE) { throw "Verification failed" }
} else {
    $exeName = 'deepseek' + [char]0x4F34 + [char]0x5B66 + '.exe'
    $sources = Get-ChildItem -Filter *.cs -File | Where-Object Name -ne "Check.cs" | ForEach-Object { $_.Name }
    & dotnet $csc @flags @refs @images @icon /target:winexe "/out:$exeName" /main:Program @sources
    if ($LASTEXITCODE) { throw "Build failed" }
}
} finally { Pop-Location }
