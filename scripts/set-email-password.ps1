# Saves the Gmail App password for onbazzr@gmail.com into your local settings file.
# The password is typed here (hidden) and written only to src\OnBazr.Api\appsettings.Development.json,
# which git ignores. It is never printed, logged or committed.
#
# Run from the project folder:   powershell -ExecutionPolicy Bypass -File scripts\set-email-password.ps1
param(
    [string]$SettingsFile = (Join-Path $PSScriptRoot '..\src\OnBazr.Api\appsettings.Development.json'),
    [securestring]$AppPassword
)

if (-not (Test-Path $SettingsFile)) { Write-Host "Settings file not found: $SettingsFile" -ForegroundColor Red; exit 1 }
if (-not $AppPassword) { $AppPassword = Read-Host 'Paste the 16-letter Gmail App password (it stays hidden)' -AsSecureString }

$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($AppPassword)
try { $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
$plain = ($plain -replace '\s', '')   # Google shows it as 4 groups of 4; spaces are not part of it

if ($plain -notmatch '^[a-zA-Z]{16}$') {
    Write-Host 'That does not look like an App password (it is 16 letters). Nothing was changed.' -ForegroundColor Red
    Write-Host 'Create one at https://myaccount.google.com/apppasswords (2-Step Verification must be on).'
    exit 1
}

$text = [IO.File]::ReadAllText($SettingsFile)
$pattern = '("Smtp"\s*:\s*\{[^}]*?"Password"\s*:\s*")[^"]*(")'
if ($text -notmatch $pattern) { Write-Host 'Could not find the Email > Smtp > Password setting in the file. Nothing was changed.' -ForegroundColor Red; exit 1 }
$new = [regex]::Replace($text, $pattern, ('${1}' + $plain + '${2}'), 1)
[IO.File]::WriteAllText($SettingsFile, $new, (New-Object Text.UTF8Encoding($false)))

Write-Host 'Saved. Now restart the API (or tell Claude "done") and press Email reminder on a shop in Dashboard > Businesses.' -ForegroundColor Green
