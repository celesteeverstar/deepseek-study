param([switch]$Test, [switch]$PublicBuild)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $name = if ($Test) { 'Check.exe' } else { 'deepseek' + [char]0x4F34 + [char]0x5B66 + '.exe' }
    & dotnet build DeepseekStudy.csproj -c Release "-p:StudyTest=$($Test.IsPresent)" --nologo
    if ($LASTEXITCODE) { throw 'Build failed' }
    Copy-Item -LiteralPath (Join-Path 'bin/Release/net48' $name) -Destination $PSScriptRoot -Force
    if ($Test) {
        & ./Check.exe
        if ($LASTEXITCODE) { throw 'Verification failed' }
    }
} finally { Pop-Location }
