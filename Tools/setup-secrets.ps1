<#
  LAN PARTY – Secrets für den GitHub-Build hinterlegen (Unity-Konto und Windows-Zertifikat).
  Läuft lokal. Passwörter und Schlüssel gehen nur an die GitHub-Secrets und landen nicht im Repository.

  Voraussetzungen: GitHub CLI (gh) angemeldet, Repo bereits erstellt.
  Aufruf im Projektordner:   powershell -ExecutionPolicy Bypass -File Tools\setup-secrets.ps1

  Liegt das Projekt Clunks daneben, wird dessen Zertifikat mitbenutzt: gleicher Herausgeber, ein Zertifikat für beide Spiele.
#>
param(
    [string]$Publisher = 'JulianStadler.IT',
    [string]$Country = 'DE',
    [string]$Pfx,
    [switch]$SkipUnity,
    [switch]$SkipWindows
)
$ErrorActionPreference = 'Stop'
$OutputEncoding = New-Object Text.UTF8Encoding $false    # sonst gehen Umlaute in Passwörtern verloren
$root = Split-Path -Parent $PSScriptRoot

function Plain([Security.SecureString]$s) { [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)) }

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw "GitHub CLI 'gh' nicht gefunden (winget install GitHub.cli)." }
Push-Location $root
try {
    $repo = gh repo view --json nameWithOwner -q .nameWithOwner
    if ($LASTEXITCODE -ne 0 -or -not $repo) { throw 'Kein GitHub-Repo gefunden. Zuerst "gh repo create" ausführen.' }
    function SetSecret([string]$name, [string]$value) {
        $value | gh secret set $name --repo $repo
        if ($LASTEXITCODE -ne 0) { throw "Secret $name konnte nicht gesetzt werden." }
        Write-Host "  Secret $name gesetzt." -ForegroundColor Green
    }
    Write-Host "Repo: $repo"

    if (-not $SkipUnity) {
        Write-Host "`n== Unity-Konto ==" -ForegroundColor Cyan
        Write-Host '  Dieselben Zugangsdaten wie bei Clunks. Die Zwei-Faktor-Anmeldung muss aus sein.'
        SetSecret 'UNITY_EMAIL' (Read-Host 'Unity-Konto E-Mail')
        SetSecret 'UNITY_PASSWORD' (Plain (Read-Host 'Unity-Konto Passwort' -AsSecureString))
    }

    if (-not $SkipWindows) {
        Write-Host "`n== Windows-Code-Signing ==" -ForegroundColor Cyan
        $own = Join-Path $root '.secrets\lanparty-codesign.pfx'
        $clunks = Join-Path (Split-Path -Parent $root) 'Clunks\.secrets\clunks-codesign.pfx'
        if (-not $Pfx) { $Pfx = if (Test-Path $own) { $own } elseif (Test-Path $clunks) { $clunks } else { $own } }

        if (Test-Path $Pfx) {
            Write-Host "  Vorhandenes Zertifikat: $Pfx"
            $pass = Plain (Read-Host 'Passwort dieses Zertifikats' -AsSecureString)
            try { $null = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($Pfx, $pass) }
            catch { throw 'Falsches Zertifikats-Passwort, es wurde kein Zertifikat hinterlegt.' }
        }
        else {
            New-Item -ItemType Directory -Force (Split-Path -Parent $Pfx) | Out-Null
            $pass = Plain (Read-Host 'Neues Passwort für das Windows-Zertifikat' -AsSecureString)
            $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=$Publisher, O=$Publisher, C=$Country" `
                -KeyAlgorithm RSA -KeyLength 4096 -HashAlgorithm SHA256 -KeyExportPolicy Exportable `
                -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10)
            Export-PfxCertificate -Cert $cert -FilePath $Pfx -Password (ConvertTo-SecureString $pass -AsPlainText -Force) | Out-Null
            Write-Host "  Neues Zertifikat: $Pfx (bitte sichern)" -ForegroundColor Yellow
        }
        SetSecret 'WINDOWS_PFX_BASE64' ([Convert]::ToBase64String([IO.File]::ReadAllBytes($Pfx)))
        SetSecret 'WINDOWS_PFX_PASSWORD' $pass
    }
    Write-Host "`nFertig." -ForegroundColor Green
}
finally { Pop-Location }
