[CmdletBinding()]
param(
	[string]$AetherionRoot = (Join-Path $PSScriptRoot '..\Aetherion'),
	[string]$TensorSpaceRoot = (Join-Path $PSScriptRoot '..\..\TensorSpace\TensorSpace'),
	[string]$EvidencePath = (Join-Path $env:TEMP ('Aetherion-T5-dependency-evidence-' + [Guid]::NewGuid().ToString('N') + '.json'))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression

$AcceptedTensorSpaceCommit = '499e2dff34637386bdea82663d0871fe08fe6392'
$AetherionRoot = (Resolve-Path $AetherionRoot).Path
$TensorSpaceRoot = (Resolve-Path $TensorSpaceRoot).Path
$PackageFeed = Join-Path $AetherionRoot 'TensorSpace\artifacts\packages'
$SolutionPath = Join-Path $AetherionRoot 'Aetherion.slnx'
$AnalysisProject = Join-Path $AetherionRoot 'src\Aetherion.Analysis\Aetherion.Analysis.csproj'
$ConsumerOutput = Join-Path $AetherionRoot 'tests\Aetherion.UnitTests\bin\Release\net10.0'
$IntegrationConsumerOutput = Join-Path $AetherionRoot 'tests\Aetherion.IntegrationTests\bin\Release\net10.0'
$AssetsPath = Join-Path $AetherionRoot 'src\Aetherion.Analysis\obj\project.assets.json'

$EvaluatedFeedOutput = & dotnet msbuild $AnalysisProject '-getProperty:TensorSpaceLocalPackageFeed' '-nologo'
if ($LASTEXITCODE -ne 0) {
	throw 'Could not evaluate TensorSpaceLocalPackageFeed for the analysis project.'
}
$EvaluatedFeed = [string]($EvaluatedFeedOutput -join [Environment]::NewLine).Trim()
$ExpectedFeed = [System.IO.Path]::GetFullPath($PackageFeed).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
if ([System.IO.Path]::GetFullPath($EvaluatedFeed).TrimEnd([System.IO.Path]::DirectorySeparatorChar) -ne $ExpectedFeed) {
	throw "TensorSpaceLocalPackageFeed resolves to '$EvaluatedFeed'; expected '$ExpectedFeed'."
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
	throw "TensorSpace working tree is not clean; refusing to build unverified packages: $($SourceStatus -join '; ')"
}

$CoreProject = Join-Path $TensorSpaceRoot 'src\TensorSpace.Core\TensorSpace.Core.csproj'
$SignalProcessingProject = Join-Path $TensorSpaceRoot 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj'
Invoke-Checked 'dotnet' @('pack', $CoreProject, '--configuration', 'Release', '--output', $PackageFeed)
Invoke-Checked 'dotnet' @('pack', $SignalProcessingProject, '--configuration', 'Release', '--output', $PackageFeed)

$PackageEvidence = @{}
foreach ($PackageId in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$PackagePath = Join-Path $PackageFeed ($PackageId + '.1.0.0.nupkg')
	$PackageEvidence[$PackageId] = [ordered]@{
		Identity = $PackageId + '/1.0.0'
		PackagePath = $PackagePath
		PackageSha256 = Get-Sha256 $PackagePath
	}
}

$PackageCache = Join-Path $env:TEMP ('Aetherion-T5-isolated-nuget-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $PackageCache | Out-Null
Invoke-Checked 'dotnet' @('restore', $SolutionPath, '--force', '--packages', $PackageCache, "-p:TensorSpaceLocalPackageFeed=$PackageFeed", "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('build', $SolutionPath, '--configuration', 'Release', '--no-restore', "-p:RestorePackagesPath=$PackageCache")

if (-not (Test-Path -LiteralPath $AssetsPath -PathType Leaf)) {
	throw "Analysis restore assets were not produced: $AssetsPath"
}
$Assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
$SourceProperty = $Assets.project.restore.sources.PSObject.Properties | Where-Object { $_.Name -eq $PackageFeed }
if ($null -eq $SourceProperty) {
	throw 'The intended local package feed is absent from project.assets.json restore sources.'
}
$ResolvedEvidence = @{}
foreach ($PackageId in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$Library = $Assets.libraries.PSObject.Properties | Where-Object { $_.Name -eq ($PackageId + '/1.0.0') }
	if ($null -eq $Library -or $Library.Value.type -ne 'package') {
		throw "project.assets.json did not resolve expected package $PackageId/1.0.0."
	}
	$PackageCacheDirectory = Join-Path $PackageCache $Library.Value.path.Replace('/', '\')
	$CachedPackage = Join-Path $PackageCacheDirectory ($PackageId + '.1.0.0.nupkg')
	$CachedPackageHash = Get-Sha256 $CachedPackage
	if ($CachedPackageHash -ne $PackageEvidence[$PackageId].PackageSha256) {
		throw "Resolved isolated-cache package hash for $PackageId differs from the intended local-feed artifact."
	}

	$PackageAssemblyEvidence = Get-PackageAssemblyEvidence $PackageEvidence[$PackageId].PackagePath ($PackageId + '.dll')
	$PackageAssemblyIdentity = $PackageAssemblyEvidence.AssemblyIdentity
	$PackageAssemblyHash = $PackageAssemblyEvidence.AssemblySha256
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

$UnitTests = Join-Path $AetherionRoot 'tests\Aetherion.UnitTests\Aetherion.UnitTests.csproj'
$IntegrationTests = Join-Path $AetherionRoot 'tests\Aetherion.IntegrationTests\Aetherion.IntegrationTests.csproj'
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
	RestoreSources = @($Assets.project.restore.sources.PSObject.Properties.Name)
	PackageArtifacts = $PackageEvidence
	ResolvedDependencies = $ResolvedEvidence
	FocusedTests = @('Aetherion.UnitTests.DescriptiveMetrics', 'Aetherion.IntegrationTests.TransformationWorkflow', 'Aetherion.IntegrationTests.DescriptiveExperimentExecution_ProducesMatchedConstantSignalResultsAndRepeatableIdentities')
}
$Evidence | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $EvidencePath -Encoding utf8
Write-Host "TensorSpace T5 dependency verification passed. Evidence: $EvidencePath"
Write-Host "Isolated package cache retained for inspection: $PackageCache"
