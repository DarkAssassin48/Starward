[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PackagePath,
    [Parameter(Mandatory)] [string] $SignToolPath,
    [Parameter(Mandatory)] [string] $Publisher
)

$ErrorActionPreference = 'Stop'
$package = Get-Item -LiteralPath $PackagePath
if ($package.Name -cne 'Starward.Fork.Widgets.msix' -or
    $Publisher -cne 'CN=DarkAssassin48 Starward Fork') {
    throw 'Only the fork widget test package may be signed by this script.'
}

$settings = @{
    Type = 'CodeSigningCert'
    Subject = $Publisher
    CertStoreLocation = 'Cert:\CurrentUser\My'
    KeyAlgorithm = 'RSA'
    KeyLength = 3072
    HashAlgorithm = 'SHA256'
    KeyExportPolicy = 'NonExportable'
    NotAfter = (Get-Date).AddYears(1)
}
$cert = New-SelfSignedCertificate @settings
try {
    & $SignToolPath sign /fd SHA256 /s My /sha1 $cert.Thumbprint $package.FullName
    if ($LASTEXITCODE -ne 0) { throw "SignTool failed ($LASTEXITCODE)." }
    Export-Certificate -Cert $cert -FilePath ([IO.Path]::ChangeExtension($package.FullName, '.cer')) | Out-Null
} finally {
    Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
}
