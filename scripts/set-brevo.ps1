# Saves your Brevo email settings into your local settings file.
# You type the SMTP login and sender here; the SMTP key is typed hidden. Everything is written only to
# src\OnBazr.Api\appsettings.Development.json, which git ignores. The key is never printed, logged or committed.
#
# Run from the project folder:   powershell -ExecutionPolicy Bypass -File scripts\set-brevo.ps1
param(
    [string]$SettingsFile = (Join-Path $PSScriptRoot '..\src\OnBazr.Api\appsettings.Development.json'),
    [string]$Login,
    [string]$Sender,
    [securestring]$SmtpKey
)

if (-not (Test-Path $SettingsFile)) { Write-Host "Settings file not found: $SettingsFile" -ForegroundColor Red; exit 1 }
if (-not $Login)  { $Login  = (Read-Host 'Brevo SMTP login (looks like 9a1b2c@smtp-brevo.com)').Trim() }
if (-not $Sender) { $Sender = (Read-Host 'Sender email you verified in Brevo (for example onbazzr@gmail.com)').Trim() }
if (-not $SmtpKey) { $SmtpKey = Read-Host 'Paste the Brevo SMTP key (it stays hidden)' -AsSecureString }

$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SmtpKey)
try { $key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
$key = $key.Trim()

if ($Login -notmatch '^[^@\s]+@[^@\s]+$') { Write-Host 'The SMTP login must look like an email address (it is shown on Brevo under SMTP & API > SMTP). Nothing was changed.' -ForegroundColor Red; exit 1 }
if ($Sender -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { Write-Host 'The sender must be an email address. Nothing was changed.' -ForegroundColor Red; exit 1 }
if ($key.Length -lt 20 -or $key -match '\s') { Write-Host 'That does not look like an SMTP key (a long string with no spaces). Nothing was changed.' -ForegroundColor Red; exit 1 }

$json = [IO.File]::ReadAllText($SettingsFile) | ConvertFrom-Json
if (-not $json.Email) { $json | Add-Member -NotePropertyName Email -NotePropertyValue ([pscustomobject]@{}) }
$smtp = [pscustomobject]@{
    Host = 'smtp-relay.brevo.com'; Port = 587; User = $Login; Password = $key
    From = $Sender; FromName = 'OnBazr'; ReplyTo = $Sender
}
if ($json.Email.PSObject.Properties['Smtp']) { $json.Email.Smtp = $smtp } else { $json.Email | Add-Member -NotePropertyName Smtp -NotePropertyValue $smtp }

[IO.File]::WriteAllText($SettingsFile, ($json | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding($false)))
Write-Host 'Saved. Tell Claude "done" and I will restart the site and test it.' -ForegroundColor Green
