param(
	[Parameter(Mandatory = $true)]
	[ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+\z')]
	[string]$Version,

	[ValidatePattern('\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z')]
	[string]$Repository = 'bossulthegoat-stack/SulStrap',

	[ValidatePattern('\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z')]
	[string]$AssetRepository = 'bossulthegoat-stack/SulStrap',

	[Parameter(Mandatory = $true)]
	[string]$OutputDirectory,

	[ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+\z')]
	[string]$ManifestVersion = '1.12.0'
)

$ErrorActionPreference = 'Stop'

$identifier = 'bossulthegoat-stack.SulStrap'
$packageFolder = Join-Path $OutputDirectory ("bossulthegoat-stack\SulStrap\" + $Version)
[System.IO.Directory]::CreateDirectory($packageFolder) | Out-Null

$assetName = 'SulStrap.exe'
$tag = 'v' + $Version
$installerUrl = "https://github.com/$AssetRepository/releases/download/$tag/$assetName"
$releaseUrl = "https://github.com/$Repository/releases/tag/$tag"

$downloads = Join-Path ([IO.Path]::GetTempPath()) ('SulStrapWinget/' + [Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($downloads) | Out-Null
$assetPath = Join-Path $downloads $assetName

Write-Host ('  Downloading ' + $installerUrl)
try {
	Invoke-WebRequest -Uri $installerUrl -OutFile $assetPath -UseBasicParsing
	$hash = (Get-FileHash -Path $assetPath -Algorithm SHA256).Hash
} finally {
	if ([System.IO.File]::Exists($assetPath)) {
		[System.IO.File]::Delete($assetPath)
	}
	[System.IO.Directory]::Delete($downloads)
}

$versionManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$ManifestVersion.schema.json
PackageIdentifier: $identifier
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $ManifestVersion
"@

$installerManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$ManifestVersion.schema.json
PackageIdentifier: $identifier
PackageVersion: $Version
Installers:
  - Architecture: x64
    InstallerType: exe
    InstallerUrl: $installerUrl
    InstallerSha256: $hash
    InstallerSwitches:
      Silent: -quiet
      SilentWithProgress: -quiet
    InstallModes:
      - interactive
      - silent
      - silentWithProgress
    UpgradeBehavior: install
    Scope: user
    AppsAndFeaturesEntries:
      - DisplayName: SulStrap
        DisplayVersion: $Version
        Publisher: SulStrap
        ProductCode: SulStrap
ManifestType: installer
ManifestVersion: $ManifestVersion
"@

$localeManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$ManifestVersion.schema.json
PackageIdentifier: $identifier
PackageVersion: $Version
PackageLocale: en-US
Publisher: bossulthegoat-stack
PublisherUrl: https://github.com/bossulthegoat-stack
PublisherSupportUrl: https://github.com/bossulthegoat-stack/SulStrap/issues
PackageName: SulStrap
PackageUrl: https://github.com/bossulthegoat-stack/SulStrap
License: GPL-3.0-only
LicenseUrl: https://github.com/bossulthegoat-stack/SulStrap/blob/main/LICENSE
ShortDescription: Fast, customizable Roblox bootstrapper with FastFlags, mods and deep customization
Description: |-
  SulStrap is a launcher for Roblox on Windows with FastFlags, custom integrations,
  multi instance support, modular UI customization and performance tuning. The app
  installs per user, keeps Windows and Linux in sync and updates itself from GitHub.
Moniker: sulstrap
Tags:
  - roblox
  - launcher
  - bootstrapper
  - fastflags
  - game-launcher
ReleaseNotesUrl: $releaseUrl
ManifestType: defaultLocale
ManifestVersion: $ManifestVersion
"@

[System.IO.File]::WriteAllText((Join-Path $packageFolder "$identifier.installer.yaml"), $installerManifest + "`r`n")
[System.IO.File]::WriteAllText((Join-Path $packageFolder "$identifier.locale.en-US.yaml"), $localeManifest + "`r`n")
[System.IO.File]::WriteAllText((Join-Path $packageFolder "$identifier.yaml"), $versionManifest + "`r`n")

Write-Host ('  SHA256 ' + $hash)
Write-Host ('  Manifests written to ' + $packageFolder)
