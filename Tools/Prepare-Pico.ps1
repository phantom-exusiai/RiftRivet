# Unity 6000.7 removed GetInstanceID. Embed a pinned SDK without modifying Unity's shared cache.
param([string]$Checkout)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$commit = 'e0740bf309b26a0b9adae33c506514569bfe5d38'
$dest = Join-Path $root 'Packages/com.unity.xr.picoxr'
if (Test-Path $dest) {
    if ((Get-Content "$dest/package.json" -Raw | ConvertFrom-Json).version -ne '3.4.0') { throw 'Unexpected embedded SDK version' }
} else {
    $work = Join-Path $root ('Temp/pico-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    if (!$Checkout) {
        $Checkout = Join-Path $work 'source'
        git clone --branch release_3.4.0 --depth 1 https://github.com/Pico-Developer/PICO-Unity-Integration-SDK.git $Checkout
    }
    if ((git -C $Checkout rev-parse HEAD) -ne $commit) { throw 'Unexpected PICO SDK revision' }
    git -C $Checkout archive --format=tar --output="$work/sdk.tar" $commit
    if ($LASTEXITCODE) { throw 'Cannot export PICO SDK' }
    New-Item -ItemType Directory -Path "$work/package" | Out-Null
    tar -xf "$work/sdk.tar" -C "$work/package"
    if ($LASTEXITCODE) { throw 'Cannot unpack PICO SDK' }
    Move-Item -LiteralPath "$work/package" -Destination $dest
    Remove-Item -LiteralPath "$work/sdk.tar"
}
$file = "$dest/SpatialAudio/Runtime/PXR_Audio_Spatializer_SceneGeometry.cs"
$text = [IO.File]::ReadAllText($file)
[IO.File]::WriteAllText($file, $text.Replace('GetInstanceID()', 'GetEntityId()'))
& (Join-Path $PSScriptRoot 'Restore-Classics.ps1')
