$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '.env'
if (Test-Path $path) { throw '.env already exists.' }
function New-RandomSecret {
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    [Convert]::ToBase64String($bytes)
}
@("DB_PASSWORD=$(New-RandomSecret)", "JWT_KEY=$(New-RandomSecret)") | Set-Content $path -Encoding ascii
