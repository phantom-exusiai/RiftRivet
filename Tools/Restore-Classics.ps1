$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $root 'Assets/RiftRivet/Resources/Classics'
$tracks = Import-Csv -LiteralPath (Join-Path $PSScriptRoot 'Classics.csv')
if ($tracks.Count -ne 50) { throw 'Expected 50 tracks in Classics.csv' }
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$restored = 0
for ($i = 0; $i -lt $tracks.Count; $i++) {
    $track = $tracks[$i]
    $id = $i.ToString('D2')
    if ($track.id -ne $id -or $track.sha256 -notmatch '^[0-9a-f]{64}$' -or
        $track.url -notmatch '^https://archive\.org/download/MusopenCollectionAsFlac/\S+\.ogg$') {
        throw "Invalid entry for track $id"
    }
    $file = Join-Path $dest "$id.ogg"
    if (Test-Path -LiteralPath $file) {
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $track.sha256) {
            throw "SHA-256 mismatch. Move $file outside the project and retry."
        }
        continue
    }
    $temp = Join-Path $root 'Temp'
    New-Item -ItemType Directory -Force -Path $temp | Out-Null
    $part = Join-Path $temp ("classic-$id-" + [guid]::NewGuid().ToString('N') + '.part')
    try {
        Write-Host "Restoring $id.ogg"
        & curl.exe --proto '=https' --fail --silent --show-error --location --retry 3 --max-time 240 --output $part $track.url
        if ($LASTEXITCODE) { throw "Download failed for $id.ogg" }
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -ne $track.sha256) {
            throw "Unexpected download checksum for $id.ogg"
        }
        [IO.File]::Move($part, $file)
        $restored++
    } finally {
        if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part }
    }
}
Write-Host "Verified 50 classical recordings ($restored downloaded)."
