[CmdletBinding(SupportsShouldProcess)]
param([switch] $Unregister, [switch] $TrustCertificate)

$ErrorActionPreference = 'Stop'
$packageName = 'DarkAssassin48.Starward.Widgets'
$publisher = 'CN=DarkAssassin48 Starward Fork'

if ([Environment]::OSVersion.Version.Build -lt 22000) {
    throw 'Windows 11 is required for the Starward Fork widgets.'
}

$registered = @(Get-AppxPackage -Name $packageName | Where-Object {
    $_.Name -ceq $packageName -and $_.Publisher -ceq $publisher
})

if ($Unregister) {
    if ($TrustCertificate) { throw 'Use -Unregister without -TrustCertificate.' }
    foreach ($package in $registered) {
        if ($PSCmdlet.ShouldProcess($package.PackageFullName, 'Unregister the fork widget provider')) {
            Remove-AppxPackage -Package $package.PackageFullName
        }
    }
    return
}

$versionIni = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'version.ini') -Raw
if ($versionIni.Trim() -cnotmatch '^version=(?<version>build\.[a-zA-Z0-9][a-zA-Z0-9.-]*)$') {
    throw 'Run this script from the extracted Starward Fork test build.'
}
$appDirectory = Join-Path $PSScriptRoot "app-$($Matches.version)"
$msix = Join-Path $appDirectory 'Starward.Fork.Widgets.msix'
$cer = Join-Path $appDirectory 'Starward.Fork.Widgets.cer'
$exe = Join-Path $appDirectory 'Starward.exe'
if (!(Test-Path -LiteralPath $msix -PathType Leaf) -or !(Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw 'The widget MSIX and Starward binary must be in the active app-build folder.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($msix)
try {
    $entry = $archive.GetEntry('AppxManifest.xml')
    if (!$entry) { throw 'The widget MSIX has no manifest.' }
    $stream = $entry.Open()
    try {
        $manifest = [Xml.XmlDocument]::new()
        $manifest.XmlResolver = $null
        $manifest.Load($stream)
    } finally { $stream.Dispose() }
    $entry = $archive.GetEntry('AppxSignature.p7x')
    if (!$entry) { throw 'The widget MSIX is unsigned; Windows cannot activate an unsigned provider.' }
    if ($TrustCertificate) {
        $stream = $entry.Open()
        $signature = [IO.MemoryStream]::new()
        try {
            $stream.CopyTo($signature)
            $signatureBytes = $signature.ToArray()
        } finally { $stream.Dispose(); $signature.Dispose() }
    }
} finally { $archive.Dispose() }

$identity = $manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Identity"]')
if (!$identity -or $identity.GetAttribute('Name') -cne $packageName -or $identity.GetAttribute('Publisher') -cne $publisher) {
    throw 'This is not the Starward Fork widget package. The official Starward package will not be registered by this script.'
}

$newTrustedPath = $null
if ($TrustCertificate) {
    Add-Type -AssemblyName System.Security
    $cert = [Security.Cryptography.X509Certificates.X509Certificate2]::new($cer)
    if ($cert.Subject -cne $publisher -or $cert.Issuer -cne $publisher -or
        $signatureBytes.Length -lt 5 -or [Text.Encoding]::ASCII.GetString($signatureBytes, 0, 4) -cne 'PKCX') {
        throw 'The supplied certificate or signing block does not match the fork package.'
    }
    $cms = [Security.Cryptography.Pkcs.SignedCms]::new()
    $cms.Decode([byte[]]$signatureBytes[4..($signatureBytes.Length - 1)])
    $cms.CheckSignature($true)
    if ($cms.SignerInfos.Count -ne 1 -or $cms.SignerInfos[0].Certificate.Thumbprint -cne $cert.Thumbprint) {
        throw 'The public certificate did not sign the widget package.'
    }
    $trustedPath = "Cert:\LocalMachine\TrustedPeople\$($cert.Thumbprint)"
    if (!(Test-Path -LiteralPath $trustedPath) -and
        $PSCmdlet.ShouldProcess($cert.Thumbprint, 'Trust only this test signer in LocalMachine\TrustedPeople')) {
        $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
        if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
            throw 'Open PowerShell as administrator to trust this test certificate.'
        }
        Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
        $newTrustedPath = $trustedPath
    }
}

if ($PSCmdlet.ShouldProcess($appDirectory, 'Register the Starward Fork widget provider')) {
    try {
        Add-AppxPackage -Path $msix -ExternalLocation $appDirectory
        $provider = Get-AppxPackage -Name $packageName | Where-Object { $_.Publisher -ceq $publisher }
        if (!$provider) { throw 'Windows did not report the registered fork provider.' }
        # The portable launcher must keep Windows' registered external location.
        New-Item -Path (Join-Path $appDirectory '.fork-widget-provider') -ItemType File -Force -ErrorAction Continue | Out-Null
        $provider | Select-Object Name, Version, Status
    } catch {
        if ($newTrustedPath) {
            Remove-Item -LiteralPath $newTrustedPath
        }
        throw
    }
}
