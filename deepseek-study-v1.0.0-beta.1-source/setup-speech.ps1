# Windows x64. Run from a source checkout with Python + pip and curl.exe.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'Speech'
$runtime = Join-Path $root 'Runtime'
$python = Join-Path $runtime 'python.exe'
$tts = 'https://huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX/resolve/1939ad2a8e416c0acfeecc08a694d14ef25f2231'
$mdd = 'https://huggingface.co/vksbhandary/pronunciation-en/resolve/1fbf522b4a99cb5798c8a3f86a4d7707cd1ee1c2'
$dict = 'https://raw.githubusercontent.com/cmusphinx/cmudict/master'
$hashes = @{
    'python-embed.zip' = '4ACBED6DD1C744B0376E3B1CF57CE906F9DC9E95E68824584C8099A63025A3C3'
    'Kokoro/af_heart.bin' = 'D583CCFF3CDCA2F7FAE535CB998AC07E9FCB90F09737B9A41FA2734EC44A8F0B'
    'Kokoro/am_michael.bin' = '1D1F21DD8DA39C30705CD4C75D039D265E9BC4A2A93ED09BC9E1B1225EB95BA1'
    'Kokoro/bf_emma.bin' = '669FE0647F9DD04FCAB92F1439A40EEB4C8B4AB1F82E4996FE3D918CE4A63B73'
    'Kokoro/config.json' = 'DF34B4F930B23447CD4DC410FABFB42EB3F24E803E6C3F97D618FB359380A36F'
    'Kokoro/model_quantized.onnx' = 'FBAE9257E1E05FFC727E951EF9B9C98418E6D79F1C9B6B13BD59F5C9028A1478'
    'Kokoro/README.md' = 'B8FD888B4782F4D4AE85E2F1587CAFD727037F4F138F72429EF1BD5908C0E9D8'
    'Kokoro/tokens.json' = '5ABB01E2403B072BF03D04FDE160443E209D7A0DAD49A423BE15196B9B43C17F'
    'Pronunciation/CMU-LICENSE' = 'BD4CE8E44170A5F9F481310CA85C51DE3C4F851A65E679B40E603B143BD3542A'
    'Pronunciation/cmudict.dict' = '81917843C7F44CE2B094AC63873C2C7A4CF802040792C455BA3CA406891C3D22'
    'Pronunciation/LICENSE' = 'CFC7749B96F63BD31C3C42B5C471BF756814053E847C10F3EB003417BC523D30'
    'Pronunciation/model.int8.onnx' = 'CA77C146B9CB568AE173D327EF3CF72E7F09A147AB829D572F8EBA2AD28B2508'
    'Pronunciation/README.md' = 'F9308C0C551FD2BDE5DFEB0CA1FBF1EF285B753E878514FEE252BAD437353B0D'
    'Pronunciation/vocab.json' = 'F5481B0A50D50E024233BE364E5518270CCC5447DEA9E0FD01525F0478CAB458'
}

function Get-SpeechAsset([string]$Name, [string]$Url) {
    $file = Join-Path $root $Name
    if (Test-Path -LiteralPath $file -PathType Leaf) {
        if ((Get-FileHash -LiteralPath $file).Hash -eq $hashes[$Name]) { return }
        throw "Unexpected local asset. Preserve it outside Speech before restoring $Name."
    }
    Write-Host "Downloading $Name"
    curl.exe --proto '=https' --proto-redir '=https' -fLsS --retry 2 -o "$file.part" $Url
    if ($LASTEXITCODE -ne 0) { throw "Download failed for $Name" }
    if ((Get-FileHash -LiteralPath "$file.part").Hash -ne $hashes[$Name]) {
        throw "SHA256 mismatch for $Name. Check upstream changes."
    }
    Move-Item -LiteralPath "$file.part" -Destination $file
}

foreach ($folder in 'Runtime','Kokoro','Pronunciation') {
    $null = New-Item -ItemType Directory -Force -Path (Join-Path $root $folder)
}
$pth = Join-Path $runtime 'python312._pth'
if (!(Test-Path -LiteralPath $python) -or !(Test-Path -LiteralPath $pth)) {
    Get-SpeechAsset 'python-embed.zip' 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip'
    Expand-Archive -LiteralPath (Join-Path $root 'python-embed.zip') -DestinationPath $runtime -Force
}
if (!((Get-Content -LiteralPath $pth) -contains 'packages')) {
    Add-Content -LiteralPath $pth -Encoding ascii -Value @('', 'packages')
}
$check = "import pypdf,numpy,onnxruntime,espeakng_loader,flatbuffers,packaging; assert onnxruntime.__version__=='1.32.0'"
& $python -B -c $check 2>$null
if ($LASTEXITCODE -ne 0) {
    $packages = Join-Path $runtime 'packages'
    python -m pip install --no-cache-dir --disable-pip-version-check --upgrade --no-deps --target $packages --only-binary=:all: --platform win_amd64 --implementation cp --python-version 3.12 --abi cp312 --index-url https://pypi.org/simple numpy==2.2.6 onnxruntime==1.32.0 espeakng-loader==0.2.4 flatbuffers==26.12.11 packaging==26.4 pypdf==7.4.2
    if ($LASTEXITCODE -ne 0) { throw 'pip could not install the speech runtime.' }
    & $python -B -c $check
    if ($LASTEXITCODE -ne 0) { throw 'Speech runtime failed its import check.' }
}
Get-SpeechAsset 'Kokoro/model_quantized.onnx' "$tts/onnx/model_quantized.onnx"
Get-SpeechAsset 'Kokoro/tokens.json' 'https://huggingface.co/hexgrad/Kokoro-82M/resolve/main/config.json'
foreach ($name in 'af_heart.bin','am_michael.bin','bf_emma.bin') {
    Get-SpeechAsset "Kokoro/$name" "$tts/voices/$name"
}
foreach ($name in 'config.json','README.md') { Get-SpeechAsset "Kokoro/$name" "$tts/$name" }
foreach ($name in 'model.int8.onnx','vocab.json','LICENSE','README.md') {
    Get-SpeechAsset "Pronunciation/$name" "$mdd/$name"
}
Get-SpeechAsset 'Pronunciation/cmudict.dict' "$dict/cmudict.dict"
Get-SpeechAsset 'Pronunciation/CMU-LICENSE' "$dict/LICENSE"
Write-Host 'Speech runtime and model files verified.'
