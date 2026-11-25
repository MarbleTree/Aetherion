[CmdletBinding()]
param(
	[string]$AetherionRoot = (Join-Path $PSScriptRoot '..\Aetherion'),
	[string]$TensorSpaceRoot = (Join-Path $PSScriptRoot '..\..\TensorSpace\TensorSpace'),
	[string]$EvidencePath = (Join-Path $env:TEMP ('Aetherion-T4-dependency-evidence-' + [Guid]::NewGuid().ToString('N') + '.json'))
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$AcceptedTensorSpaceCommit = '2eef2cf3e4fc28171915c58e4dd97f1a4fb03cdb'
$AetherionRoot = (Resolve-Path $AetherionRoot).Path
$TensorSpaceRoot = (Resolve-Path $TensorSpaceRoot).Path
$PackageFeed = (Resolve-Path (Join-Path $AetherionRoot 'TensorSpace\artifacts\packages')).Path
$SolutionPath = Join-Path $AetherionRoot 'Aetherion\Aetherion.slnx'
$ConsumerOutput = Join-Path $AetherionRoot 'Aetherion\tests\Aetherion.UnitTests\bin\Release\net10.0'
$AssetsPath = Join-Path $AetherionRoot 'Aetherion\src\Aetherion.Analysis\obj\project.assets.json'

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

$SourceCommit = (& git -C $TensorSpaceRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) {
	throw 'Unable to read the TensorSpace source commit.'
}
if ($SourceCommit -ne $AcceptedTensorSpaceCommit) {
	throw "TensorSpace source commit mismatch. Expected $AcceptedTensorSpaceCommit; found $SourceCommit."
}

$SourceStatus = @(& git -C $TensorSpaceRoot status --porcelain)
if ($LASTEXITCODE -ne 0) {
	throw 'Unable to verify TensorSpace working-tree status.'
}
if ($SourceStatus.Count -ne 0) {
	throw "TensorSpace working tree is not clean; refusing to build unverified packages:`n$($SourceStatus -join "`n")"
}

$CoreProject = Join-Path $TensorSpaceRoot 'src\TensorSpace.Core\TensorSpace.Core.csproj'
$SignalProcessingProject = Join-Path $TensorSpaceRoot 'src\TensorSpace.SignalProcessing\TensorSpace.SignalProcessing.csproj'
Invoke-Checked 'dotnet' @('pack', $CoreProject, '--configuration', 'Release', '--output', $PackageFeed)
Invoke-Checked 'dotnet' @('pack', $SignalProcessingProject, '--configuration', 'Release', '--output', $PackageFeed)

$PackageEvidence = @{}
foreach ($PackageId in @('TensorSpace.Core', 'TensorSpace.SignalProcessing')) {
	$PackagePath = Join-Path $PackageFeed ($PackageId + '.1.0.0.nupkg')
	$PackageEvidence[$PackageId] = [ordered]@{
		Version = '1.0.0'
		PackagePath = $PackagePath
		PackageSha256 = Get-Sha256 $PackagePath
	}
}

$PackageCache = Join-Path $env:TEMP ('Aetherion-T4-isolated-nuget-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $PackageCache | Out-Null
Invoke-Checked 'dotnet' @('restore', $SolutionPath, '--force', '--packages', $PackageCache, "-p:TensorSpaceLocalPackageFeed=$PackageFeed", "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('build', $SolutionPath, '--configuration', 'Release', '--no-restore', "-p:RestorePackagesPath=$PackageCache")

if (-not (Test-Path -LiteralPath $AssetsPath -PathType Leaf)) {
	throw "Analysis restore assets were not produced: $AssetsPath"
}
$Assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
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
		throw "Resolved cache package hash for $PackageId differs from the intended local-feed artifact."
	}

	$PackageAssembly = Join-Path (Join-Path $PackageCacheDirectory 'lib\net10.0') ($PackageId + '.dll')
	$AnalysisAssembly = Join-Path $ConsumerOutput ($PackageId + '.dll')
	$PackageAssemblyHash = Get-Sha256 $PackageAssembly
	$ResolvedAssemblyHash = Get-Sha256 $AnalysisAssembly
	if ($ResolvedAssemblyHash -ne $PackageAssemblyHash) {
		throw "Aetherion.Analysis output assembly $PackageId does not match the assembly extracted from the resolved NuGet package."
	}

	$AssemblyIdentity = [Reflection.AssemblyName]::GetAssemblyName($AnalysisAssembly).FullName
	$ResolvedEvidence[$PackageId] = [ordered]@{
		ResolvedPackage = $Library.Name
		PackagePathInIsolatedCache = $Library.Value.path
		PackageSha256 = $CachedPackageHash
		PackageAssemblyIdentity = [Reflection.AssemblyName]::GetAssemblyName($PackageAssembly).FullName
		PackageAssemblySha256 = $PackageAssemblyHash
		AetherionUnitTestConsumerAssemblyIdentity = $AssemblyIdentity
		AetherionUnitTestConsumerAssemblySha256 = $ResolvedAssemblyHash
	}
}

$UnitTests = Join-Path $AetherionRoot 'Aetherion\tests\Aetherion.UnitTests\Aetherion.UnitTests.csproj'
$IntegrationTests = Join-Path $AetherionRoot 'Aetherion\tests\Aetherion.IntegrationTests\Aetherion.IntegrationTests.csproj'
Invoke-Checked 'dotnet' @('test', $UnitTests, '--configuration', 'Release', '--no-build', '--no-restore', '--filter', 'FullyQualifiedName~TensorSpaceSignalTransformationAdapterTests', "-p:RestorePackagesPath=$PackageCache")
Invoke-Checked 'dotnet' @('test', $IntegrationTests, '--configuration', 'Release', '--no-build', '--no-restore', '--filter', 'FullyQualifiedName~TransformationWorkflow', "-p:RestorePackagesPath=$PackageCache")

$Evidence = [ordered]@{
	VerifiedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
	AetherionCommit = (& git -C $AetherionRoot rev-parse HEAD).Trim()
	TensorSpaceSourceCommit = $SourceCommit
	TensorSpaceWorkingTreeClean = $true
	PackageFeed = $PackageFeed
	IsolatedPackageCache = $PackageCache
	PackageArtifacts = $PackageEvidence
	ResolvedDependencies = $ResolvedEvidence
	FocusedTests = @(
		'Aetherion.UnitTests.TensorSpaceSignalTransformationAdapterTests'
		'Aetherion.IntegrationTests.ObservationDomainPreparationIntegrationTests.TransformationWorkflow*'
	)
}
$Evidence | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $EvidencePath -Encoding utf8
Write-Host "TensorSpace T4 dependency verification passed. Evidence: $EvidencePath"
Write-Host "Isolated package cache retained for inspection: $PackageCache"
