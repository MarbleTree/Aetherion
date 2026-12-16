[CmdletBinding()]
param(
	[string]$AetherionRoot = (Join-Path $PSScriptRoot '../Aetherion'),
	[string]$TensorSpaceRoot = (Join-Path $PSScriptRoot '../../TensorSpace/TensorSpace'),
	[string]$PackageCachePath = '',
	[string]$EvidencePath = (Join-Path $env:TEMP ('Aetherion-T5-dependency-evidence-' + [Guid]::NewGuid().ToString('N') + '.json'))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression

$AcceptedTensorSpaceCommit = '499e2dff34637386bdea82663d0871fe08fe6392'
$AetherionRoot = (Resolve-Path $AetherionRoot).Path
$TensorSpaceRoot = (Resolve-Path $TensorSpaceRoot).Path
$PackageFeed = Join-Path $AetherionRoot 'TensorSpace.T5/artifacts/packages'
$NuGetConfig = Join-Path $AetherionRoot 'NuGet.T5.config'
$UnitTests = Join-Path $AetherionRoot 'tests/Aetherion.UnitTests/Aetherion.UnitTests.csproj'
$IntegrationTests = Join-Path $AetherionRoot 'tests/Aetherion.IntegrationTests/Aetherion.IntegrationTests.csproj'
$ConsumerOutput = Join-Path $AetherionRoot 'tests/Aetherion.UnitTests/bin/Release/net10.0'
$IntegrationConsumerOutput = Join-Path $AetherionRoot 'tests/Aetherion.IntegrationTests/bin/Release/net10.0'
$AssetsPath = Join-Path $AetherionRoot 'src/Aetherion.Analysis/obj/project.assets.json'
$ExpectedPackageHashes = @{
	'TensorSpace.Core' = 'B6EC08F72388552A85AE23BC85AE2C05E2F86142417FF421AE5927D5760FE74F'
	'TensorSpace.SignalProcessing' = 'A486D219C990BE2A7FD2B562DC003B6AC326CE5608558B1782ABC059F739E642'
}
$ExpectedAssemblyHashes = @{
	'TensorSpace.Core' = 'd8aac149904e9634299d1e8a69f982fc65c13f3989cebef225caa506f0620525'
	'TensorSpace.SignalProcessing' = '3923a46537755c9d260e3b6be28d357b697f9f76a719a88891a74b2469e9c3d7'
}
$ExpectedAssemblyIdentities = @{
	'TensorSpace.Core' = 'TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
	'TensorSpace.SignalProcessing' = 'TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
}

function Invoke-Checked {
	param(
		[Parameter(Mandatory = $true)][string]$Executable,
		[Parameter(Mandatory = $true)][string[]]$Arguments
	)

	& $Executable @Arguments
	if ($LASTEXITCODE -ne 0) {
		throw "Command failed with exit code $LASTEXITCODE`: $Executable $($Arguments -join ' ')"
	}
}

function Get-Sha256 {
	param([Parameter(Mandatory = $true)][string]$Path)
	if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
		throw "Expected artifact does not exist: $Path"
	}

	return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Get-PackageAssemblyEvidence {
	param(
		[Parameter(Mandatory = $true)][string]$PackagePath,
		[Parameter(Mandatory = $true)][string]$AssemblyFileName
	)

	$packageStream = [System.IO.File]::OpenRead($PackagePath)
	try {
		$archive = [System.IO.Compression.ZipArchive]::new($packageStream, [System.IO.Compression.ZipArchiveMode]::Read)
		try {
			$entryPath = 'lib/net10.0/' + $AssemblyFileName
			$entry = $archive.GetEntry($entryPath)
			if ($null -eq $entry) {
				throw "Verified package archive does not contain expected assembly entry $entryPath."
			}

			$entryStream = $entry.Open()
			try {
				$memoryStream = New-Object System.IO.MemoryStream
				try {
					$entryStream.CopyTo($memoryStream)
					$assemblyBytes = $memoryStream.ToArray()
				}
				finally {
					$memoryStream.Dispose()
				}
			}
			finally {
				$entryStream.Dispose()
			}
		}
		finally {
			$archive.Dispose()
		}
	}
	finally {
		$packageStream.Dispose()
	}

	$sha256 = [Security.Cryptography.SHA256]::Create()
	try {
		$assemblyHash = [BitConverter]::ToString($sha256.ComputeHash($assemblyBytes)).Replace('-', '').ToLowerInvariant()
	}
	finally {
		$sha256.Dispose()
	}

	$assemblyIdentity = [Reflection.Assembly]::Load($assemblyBytes).GetName().FullName
	return [ordered]@{
		EntryPath = $entryPath
		AssemblyIdentity = $assemblyIdentity
		AssemblySha256 = $assemblyHash
	}
}

$SourceCommit = (& git -C $TensorSpaceRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $SourceCommit -ne $AcceptedTensorSpaceCommit) {
	throw "TensorSpace source commit mismatch. Expected $AcceptedTensorSpaceCommit; found $SourceCommit."
}
$SourceStatus = @(& git -C $TensorSpaceRoot status --porcelain)
if ($LASTEXITCODE -ne 0 -or $SourceStatus.Count -ne 0) {
	throw "TensorSpace working tree is not clean; refusing to verify unaccepted source: $($SourceStatus -join '; ')"
}

$PackageEvidence = @{}
foreach ($PackageId in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$PackagePath = Join-Path $PackageFeed ($PackageId + '.1.0.0.nupkg')
	if (-not (Test-Path -LiteralPath $PackagePath -PathType Leaf)) {
		throw "Accepted T5 archive is missing at $PackagePath; this verifier will not rebuild or substitute historical packages."
	}
	$PackageHash = Get-Sha256 $PackagePath
	if ($PackageHash -ne $ExpectedPackageHashes[$PackageId]) {
		throw "Accepted T5 archive hash mismatch for $PackageId; refusing to restore or rebuild it."
	}
	$PackageEvidence[$PackageId] = [ordered]@{
		Identity = $PackageId + '/1.0.0'
		PackagePath = $PackagePath
		PackageSha256 = $PackageHash
	}
}


$PackageCache = if ([string]::IsNullOrWhiteSpace($PackageCachePath)) {
	Join-Path $env:TEMP ('Aetherion-T5-isolated-nuget-' + [Guid]::NewGuid().ToString('N'))
}
else {
	[System.IO.Path]::GetFullPath($PackageCachePath)
}
New-Item -ItemType Directory -Path $PackageCache -Force | Out-Null
Invoke-Checked 'dotnet' @('restore', $UnitTests, '--configfile', $NuGetConfig, '--force', '--no-cache', '--packages', $PackageCache, "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('restore', $IntegrationTests, '--configfile', $NuGetConfig, '--force', '--no-cache', '--packages', $PackageCache, "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('build', $UnitTests, '--configuration', 'Release', '--no-restore', "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('build', $IntegrationTests, '--configuration', 'Release', '--no-restore', "-p:RestorePackagesPath=$PackageCache")

if (-not (Test-Path -LiteralPath $AssetsPath -PathType Leaf)) {
	throw "Analysis restore assets were not produced: $AssetsPath"
}
$Assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
$SourceProperty = $Assets.project.restore.sources.PSObject.Properties | Where-Object { $_.Name -eq $PackageFeed }
if ($null -eq $SourceProperty) {
	throw 'The intended local package feed is absent from project.assets.json restore sources.'
}
$T26Feed = Join-Path $AetherionRoot 'TensorSpace/artifacts/packages'
if ($Assets.project.restore.sources.PSObject.Properties.Name -contains $T26Feed) {
	throw 'The T2.6 package feed was present in the accepted T5 restore graph.'
}
$PackageFolders = @($Assets.packageFolders.PSObject.Properties.Name)
if ($PackageFolders.Count -ne 1 -or [System.IO.Path]::GetFullPath($PackageFolders[0]).TrimEnd([System.IO.Path]::DirectorySeparatorChar) -ne $PackageCache.TrimEnd([System.IO.Path]::DirectorySeparatorChar)) {
	throw 'The accepted T5 restore graph did not use only its isolated package cache.'
}
$ResolvedEvidence = @{}
foreach ($PackageId in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$Library = $Assets.libraries.PSObject.Properties | Where-Object { $_.Name -eq ($PackageId + '/1.0.0') }
	if ($null -eq $Library -or $Library.Value.type -ne 'package') {
		throw "project.assets.json did not resolve expected package $PackageId/1.0.0."
	}
	$PackageCacheRelativePath = $Library.Value.path.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
	$PackageCacheDirectory = Join-Path $PackageCache $PackageCacheRelativePath
	$CachedPackage = Join-Path $PackageCacheDirectory ($PackageId + '.1.0.0.nupkg')
	$CachedPackageHash = Get-Sha256 $CachedPackage
	if ($CachedPackageHash -ne $PackageEvidence[$PackageId].PackageSha256) {
		throw "Resolved isolated-cache package hash for $PackageId differs from the intended local-feed artifact."
	}

	$PackageAssemblyEvidence = Get-PackageAssemblyEvidence $PackageEvidence[$PackageId].PackagePath ($PackageId + '.dll')
	$PackageAssemblyIdentity = $PackageAssemblyEvidence.AssemblyIdentity
	$PackageAssemblyHash = $PackageAssemblyEvidence.AssemblySha256
	if ($PackageAssemblyIdentity -ne $ExpectedAssemblyIdentities[$PackageId] -or $PackageAssemblyHash -ne $ExpectedAssemblyHashes[$PackageId]) {
		throw "Accepted T5 assembly identity or hash mismatch for $PackageId."
	}
	$Consumers = @{}
	foreach ($OutputDirectory in @($ConsumerOutput, $IntegrationConsumerOutput)) {
		$ConsumerAssembly = Join-Path $OutputDirectory ($PackageId + '.dll')
		$ConsumerHash = Get-Sha256 $ConsumerAssembly
		$ConsumerIdentity = [Reflection.AssemblyName]::GetAssemblyName($ConsumerAssembly).FullName
		if ($ConsumerHash -ne $PackageAssemblyHash -or $ConsumerIdentity -ne $PackageAssemblyIdentity) {
			throw "Aetherion consumer assembly $ConsumerAssembly does not match the assembly extracted from the resolved $PackageId package."
		}
		$Consumers[$OutputDirectory] = [ordered]@{
			AssemblyIdentity = $ConsumerIdentity
			AssemblySha256 = $ConsumerHash
		}
	}

	$ResolvedEvidence[$PackageId] = [ordered]@{
		ResolvedPackage = $Library.Name
		PackagePathInIsolatedCache = $Library.Value.path
		FeedPackageSha256 = $PackageEvidence[$PackageId].PackageSha256
		ResolvedCachePackageSha256 = $CachedPackageHash
		PackageAssemblyArchiveEntry = $PackageAssemblyEvidence.EntryPath
		PackageAssemblyIdentity = $PackageAssemblyIdentity
		PackageAssemblySha256 = $PackageAssemblyHash
		AetherionConsumerAssemblies = $Consumers
	}
}

Invoke-Checked 'dotnet' @('test', $UnitTests, '--configuration', 'Release', '--no-build', '--no-restore', '--filter', 'FullyQualifiedName~DescriptiveMetrics', "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('test', $IntegrationTests, '--configuration', 'Release', '--no-build', '--no-restore', '--filter', 'FullyQualifiedName~TransformationWorkflow', "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('test', $IntegrationTests, '--configuration', 'Release', '--no-build', '--no-restore', '--filter', 'FullyQualifiedName~DescriptiveExperimentExecution_ProducesMatchedConstantSignalResultsAndRepeatableIdentities', "-p:RestorePackagesPath=$PackageCache")

$Evidence = [ordered]@{
	VerifiedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
	AetherionCommit = (& git -C (Split-Path $AetherionRoot -Parent) rev-parse HEAD).Trim()
	TensorSpaceSourceCommit = $SourceCommit
	TensorSpaceWorkingTreeClean = $true
	PackageFeed = $PackageFeed
	IsolatedPackageCache = $PackageCache
	PackageCacheFolders = $PackageFolders
	RestoreSources = @($Assets.project.restore.sources.PSObject.Properties.Name)
	PackageArtifacts = $PackageEvidence
	ResolvedDependencies = $ResolvedEvidence
	FocusedTests = @('Aetherion.UnitTests.DescriptiveMetrics', 'Aetherion.IntegrationTests.TransformationWorkflow', 'Aetherion.IntegrationTests.DescriptiveExperimentExecution_ProducesMatchedConstantSignalResultsAndRepeatableIdentities')
}
$Evidence | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $EvidencePath -Encoding utf8
Write-Host "TensorSpace T5 dependency verification passed. Evidence: $EvidencePath"
Write-Host "Isolated package cache retained for inspection: $PackageCache"
