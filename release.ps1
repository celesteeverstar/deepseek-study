# Compile from an allowlisted source tree. Never ship a developer's prebuilt executable.
param(
    [switch]$Test, [string]$Compiler, [string]$Cache,
    [ValidatePattern('^[0-9a-fA-F]{40}$')][string]$SigningThumbprint,
    [string]$SignToolPath
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$version = '1.3.0'
$tag = "deepseek-study-v$version-beta.1"
$signArgs = @()
if ($SigningThumbprint) {
    if (!$SignToolPath) { throw 'Specify the Windows SDK signtool.exe path with -SignToolPath' }
    $tool = (Get-Item -LiteralPath $SignToolPath -ErrorAction Stop).FullName
    if ([IO.Path]::GetFileName($tool) -ne 'signtool.exe' -or $tool.Contains('$')) { throw 'Invalid SignTool path' }
    $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SigningThumbprint" -ErrorAction Stop
    if (!$cert.HasPrivateKey -or $cert.NotAfter -le (Get-Date)) { throw 'Signing certificate unavailable or expired' }
    $tsa = 'http://timestamp.digicert.com'
    $signArgs = @('sign','/fd','SHA256','/sha1',$SigningThumbprint,'/tr',$tsa,'/td','SHA256')
}
function Test-StudySignature([string]$File) {
    $sig = Get-AuthenticodeSignature -LiteralPath $File
    if ($sig.SignerCertificate.Thumbprint -ne $SigningThumbprint -or !$sig.TimeStamperCertificate -or
        $sig.Status -in @('NotSigned','HashMismatch','NotSupportedFileFormat','Incompatible')) {
        throw "Signature or timestamp check failed for $File"
    }
    Write-Host "Signature present: $File ($($sig.Status))"
}
$output = Join-Path $PSScriptRoot "release\$tag"
$scratch = Join-Path ([IO.Path]::GetTempPath()) ("deepseek-release-" + [guid]::NewGuid().ToString('N'))
$source = Join-Path $scratch 'source'
$win = Join-Path $scratch 'win-x64'
foreach ($dir in $output,$source,$win) {
    [void][IO.Directory]::CreateDirectory($dir)
}
$common = @('README.md','GUIDE.md','LICENSE','ARTWORK.md','projects.png','voice.py','textbook.py','setup-speech.ps1')
$files = $common + @(
    'DeepseekStudy.csproj','global.json','.github/workflows/windows.yml','tests/test_voice.py',
    '.gitignore','app.manifest','build.ps1','release.ps1','installer.iss','speech-files.iss','ChineseSimplified.isl','ChineseTraditional.isl','Whale.ico',
    'Lang.cs','Art.cs','Chat.cs','Check.cs','ControlCenter.cs','Core.cs','Developer.cs','Diagnostics.cs','English.cs',
    'Exams.cs','Lab.cs','Learning.cs','Local.cs','LocalLibrary.cs','Materials.cs','MathBoard.cs',
    'Models.cs','Preferences.cs','PromptBook.cs','ReadAlong.cs','Recall.cs','Revision.cs',
    'Services.cs','Maintenance.cs','SpeechPackages.cs','LearnerIpa.cs','StudyFocus.cs','ReviewQuestions.cs','StudyDialog.cs','LessonProgress.cs','DailyGoal.cs','CustomExam.cs','ExamSources.cs','Speech.cs','Transfer.cs','Tutor.cs','UI.cs','WordStudy.cs','Kana.cs','WordImport.cs','WordView.cs','WordPractice.cs','WordTools.cs','Resources.cs','ResourceView.cs','Bank.cs','ReviewPlan.cs','Worksheet.cs'
)
foreach ($file in $files) {
    $destination = Join-Path $source $file
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $destination
}
$artDir = Join-Path $source 'Art'
[void][IO.Directory]::CreateDirectory($artDir)
$art = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Art') -Filter '*.png' -File | Sort-Object Name | ForEach-Object {
    if ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Artwork link not allowed: $_" }
    $_.Name
})
foreach ($required in @('board.png') + @(1..13 | ForEach-Object { "pose$_.png" })) {
    if ($art -cnotcontains $required) { throw "Missing artwork: $required" }
}
foreach ($name in $art) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "Art\$name") -Destination $artDir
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
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
if (Compare-Object ($art + @('voice.py','speech-files.iss')) $assembly.GetManifestResourceNames() -CaseSensitive) { throw 'Artwork manifest mismatch' }
foreach ($name in @('voice.py','speech-files.iss')) {
    $stream = $assembly.GetManifestResourceStream($name)
    try {
        if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath (Join-Path $source $name)).Hash) { throw "Component resource mismatch: $name" }
    } finally { $stream.Dispose() }
}
foreach ($name in $art) {
    $stream = $assembly.GetManifestResourceStream($name)
    try {
        if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath (Join-Path $artDir $name)).Hash) {
            throw "Embedded artwork mismatch: $name"
        }
    } finally { $stream.Dispose() }
}
if ($SigningThumbprint) {
    & $tool @signArgs $exe
    if ($LASTEXITCODE) { throw 'Application signing failed' }
    Test-StudySignature $exe
}
Copy-Item -LiteralPath $exe -Destination $win
foreach ($file in $common) {
    Copy-Item -LiteralPath (Join-Path $source $file) -Destination $win
}
$winZip = Write-StudyArchive $win 'win-x64'
$artifacts = @($srcZip,$winZip)
if ($Compiler) {
    $runtime = Join-Path $scratch 'runtime'
    function Expand-VerifiedPackage($name,$url,$hash,$destination) {
        $file = Join-Path $scratch $name
        if ($Cache -and (Test-Path -LiteralPath (Join-Path $Cache $name))) {
            Copy-Item -LiteralPath (Join-Path $Cache $name) -Destination $file
        } else {
            curl.exe --proto '=https' --proto-redir '=https' -fLsS --retry 2 -o $file $url
            if ($LASTEXITCODE) { throw "Download failed: $name" }
        }
        if ((Get-FileHash -LiteralPath $file).Hash -ne $hash) { throw "Hash mismatch: $name" }
        [IO.Compression.ZipFile]::ExtractToDirectory($file,$destination)
    }
    Expand-VerifiedPackage 'python-embed.zip' 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' '4ACBED6DD1C744B0376E3B1CF57CE906F9DC9E95E68824584C8099A63025A3C3' $runtime
    Add-Content -LiteralPath (Join-Path $runtime 'python312._pth') -Encoding ascii -Value @('', 'packages')
    Expand-VerifiedPackage 'pypdf-7.4.2-py3-none-any.whl' 'https://files.pythonhosted.org/packages/22/9e/d1dfa9f3fe72390050fff365c34137aab93f9d46771046fdd33ba0281ada/pypdf-7.4.2-py3-none-any.whl' '50c057d2928b337757944aff50d9da4f72666381f9f94f3684f490f1380bd3f7' (Join-Path $runtime 'packages')
    $setupSign = @()
    if ($SigningThumbprint) {
        $command = '$q' + $tool + '$q ' + ($signArgs -join ' ') + ' $f'
        $setupSign = @('/DStudySign', "/Sstudy=$command")
    }
    & $Compiler /Qp @setupSign "/DVersion=$version" "/DTag=$tag" "/DPayload=$win" "/DRuntime=$runtime" "/O$scratch" (Join-Path $source 'installer.iss')
    if ($LASTEXITCODE) { throw 'Installer compilation failed' }
    $setup = Join-Path $scratch "$tag-setup-x64.exe"
    if ($SigningThumbprint) { Test-StudySignature $setup }
    $artifacts += $setup
}
$checks = foreach ($archive in $artifacts) {
    Copy-Item -LiteralPath $archive -Destination $output -Force
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($archive))"
}
$checks | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ASCII
Write-Host "Release files: $output"
