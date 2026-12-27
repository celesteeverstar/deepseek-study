# Compile from an allowlisted source tree. Never ship a developer's prebuilt executable.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$version = '1.0.0'
$tag = "deepseek-study-v$version-beta.1"
$output = Join-Path $PSScriptRoot 'release'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ("deepseek-release-" + [guid]::NewGuid().ToString('N'))
$source = Join-Path $scratch 'source'
$win = Join-Path $scratch 'win-x64'
foreach ($dir in $output,$source,$win) {
    [void][IO.Directory]::CreateDirectory($dir)
}
$common = @('README.md','GUIDE.md','LICENSE','projects.png','voice.py','textbook.py','setup-speech.ps1')
$files = $common + @(
    '.gitignore','app.manifest','build.ps1','release.ps1',
    'Art.cs','Chat.cs','Check.cs','ControlCenter.cs','Core.cs','Developer.cs','English.cs',
    'Exams.cs','Lab.cs','Learning.cs','Local.cs','LocalLibrary.cs','Materials.cs','MathBoard.cs',
    'Models.cs','Preferences.cs','PromptBook.cs','ReadAlong.cs','Recall.cs','Revision.cs',
    'Services.cs','Speech.cs','Transfer.cs','Tutor.cs','UI.cs'
)
foreach ($file in $files) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $source
}
function Write-StudyArchive([string]$Folder,[string]$Suffix) {
    $archive = Join-Path $scratch "$tag-$Suffix.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($Folder,$archive,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
    return $archive
}
$srcZip = Write-StudyArchive $source 'source'
$build = Join-Path $source 'build.ps1'
if ($Test) { & $build -Test -PublicBuild }
& $build -PublicBuild
$exe = Join-Path $source ('deepseek' + [char]0x4F34 + [char]0x5B66 + '.exe')
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -ne $version) { throw 'Version mismatch' }
$resources = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe)).GetManifestResourceNames()
if ($resources.Count) { throw 'Unexpected embedded resources in release' }
Copy-Item -LiteralPath $exe -Destination $win
foreach ($file in $common) {
    Copy-Item -LiteralPath (Join-Path $source $file) -Destination $win
}
$winZip = Write-StudyArchive $win 'win-x64'
$checks = foreach ($archive in $srcZip,$winZip) {
    Copy-Item -LiteralPath $archive -Destination $output -Force
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($archive))"
}
$checks | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ASCII
Write-Host "Release files: $output"
