param(
	[Parameter(Mandatory = $true)]
	[string]$RepositoryRoot,
	[Parameter(Mandatory = $true)]
	[string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$root = [System.IO.Path]::GetFullPath($RepositoryRoot)
$expected = @{
	sourceRevision = 'd8e3257a8a99138058b7a21653c8655884f2f078'
	packages = @(
		@{
			id = 'TensorSpace.Core'
			version = '1.0.0'
			packageSha256 = '667c54343d748b71a2d6bdd229dbd6602118e2470446f6eb9cd88c8be794b86d'
			lockContentHash = 'aETlpTul0c0iQ3aUN82taOirhG117/2Z+aYVrfTyBM+4SBQpRu+0ZLYZkU4SAbTVx5G1VqgFV76e3EEkzNe5ng=='
			assembly = 'TensorSpace.Core.dll'
			assemblyIdentity = 'TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
			assemblySha256 = 'ffd9c5b59f1d53007bd5ee085c55786b6cda0d52a317624a448716ae1504a184'
		},
		@{
			id = 'TensorSpace.SignalProcessing'
			version = '1.0.0'
			packageSha256 = 'b1fb6d23fb93fed75708f1cd7ee604d54ece192cc374deebbce9e278e39d1451'
			lockContentHash = 'Z7SO+cr1Vl1ZSLZ+fvdKdny/QEf5MC9QKHuiRgFQ0kKdgdzNZbTCTS0hDzpQVUYJhOrO1TKeC6h7SD3xuAfIBg=='
			assembly = 'TensorSpace.SignalProcessing.dll'
			assemblyIdentity = 'TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
			assemblySha256 = 'b88eee4fc747ba7363d2b412d41a47e324c513e4ffd76e9f9eb3bca2a999cff2'
		},
		@{
			id = 'MathNet.Numerics'
			version = '5.0.0'
			packageSha256 = '44724254ce8ec6ab8917b9f931b7bfa0d6ee7016e481ee942dc6c07333a0995a'
			lockContentHash = 'pg1W2VwaEQMAiTpGK840hZgzavnqjlCMTVSbtVCXVyT+7AX4mc1o89SPv4TBlAjhgCOo9c1Y+jZ5m3ti2YgGgA=='
			assembly = 'MathNet.Numerics.dll'
			assemblyIdentity = 'MathNet.Numerics, Version=5.0.0.0, Culture=neutral, PublicKeyToken=null'
			assemblySha256 = '83b41a608e438409d6520d01124f52f57409e229791c0e074e315ace7d9f4134'
		}
	)
}

$sdkVersion = (& dotnet --version).Trim()
if ($LASTEXITCODE -ne 0 -or $sdkVersion -ne '11.0.101') {
	throw "Expected .NET SDK 11.0.101; found '$sdkVersion'."
}

$runtimeLines = @(& dotnet --list-runtimes)
if ($LASTEXITCODE -ne 0 -or -not ($runtimeLines | Where-Object { $_ -match '^Microsoft\.NETCore\.App 10\.' })) {
	throw 'The .NET 10 runtime required by the FD5 projects is not installed.'
}

$lockPath = Join-Path $root 'Aetherion\research\fd5\runner\packages.lock.json'
$lock = Get-Content -LiteralPath $lockPath -Raw | ConvertFrom-Json
$lockedPackages = $lock.dependencies.'net10.0'
$feedRoot = Join-Path $root 'Aetherion\TensorSpace\artifacts\packages'
$packageCacheRoot = Join-Path $env:NUGET_PACKAGES ''
$assemblyRoot = Join-Path $root 'Aetherion\research\fd5\runner\bin\Release\net10.0'
$verified = foreach ($package in $expected.packages) {
	$packageFile = "$($package.id).$($package.version).nupkg"
	$feedPackagePath = Join-Path $feedRoot $packageFile
	$cachePackagePath = Join-Path $packageCacheRoot ("{0}\{1}\{0}.{1}.nupkg" -f $package.id.ToLowerInvariant(), $package.version)
	$assemblyPath = Join-Path $assemblyRoot $package.assembly
	$requiredPaths = @($cachePackagePath, $assemblyPath)
	if ($package.id.StartsWith('TensorSpace.', [System.StringComparison]::Ordinal)) {
		$requiredPaths += $feedPackagePath
	}

	$lockEntry = $lockedPackages.PSObject.Properties[$package.id].Value
	if ($null -eq $lockEntry -or $lockEntry.resolved -ne $package.version -or $lockEntry.contentHash -ne $package.lockContentHash) {
		throw "The checked-in NuGet lock entry for $($package.id) differs from the accepted T2.6 identity."
	}

	foreach ($path in $requiredPaths) {
		if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
			throw "Required dependency identity file is missing: $path"
		}
	}

	$cacheHash = (Get-FileHash -LiteralPath $cachePackagePath -Algorithm SHA256).Hash.ToLowerInvariant()
	$assemblyHash = (Get-FileHash -LiteralPath $assemblyPath -Algorithm SHA256).Hash.ToLowerInvariant()
	$assemblyIdentity = [System.Reflection.AssemblyName]::GetAssemblyName($assemblyPath).FullName
	$feedHash = if ($package.id.StartsWith('TensorSpace.', [System.StringComparison]::Ordinal)) {
		(Get-FileHash -LiteralPath $feedPackagePath -Algorithm SHA256).Hash.ToLowerInvariant()
	} else {
		$null
	}
	if (($null -ne $feedHash -and $feedHash -ne $package.packageSha256) -or $cacheHash -ne $package.packageSha256 -or $assemblyHash -ne $package.assemblySha256 -or $assemblyIdentity -ne $package.assemblyIdentity) {
		throw "Resolved $($package.id) package or assembly identity differs from the accepted T2.6 dependency gate."
	}

	[ordered]@{
		id = $package.id
		version = $package.version
		packageSha256 = $cacheHash
		localFeedSha256 = $feedHash
		lockContentHash = $lockEntry.contentHash
		assemblyIdentity = $assemblyIdentity
		assemblySha256 = $assemblyHash
	}
}

$dependencyGatePath = Join-Path $root 'Aetherion\docs\FD5_3_TENSORSPACE_DEPENDENCY_GATE.md'
$dependencyGate = Get-Content -LiteralPath $dependencyGatePath -Raw
if (-not $dependencyGate.Contains($expected.sourceRevision)) {
	throw 'The dependency gate does not record the exact authorized TensorSpace source revision.'
}

$result = [ordered]@{
	tensorspaceSourceRevision = $expected.sourceRevision
	dotnetSdkVersion = $sdkVersion
	dotnetRuntimeLines = $runtimeLines
	lockFileSha256 = (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash.ToLowerInvariant()
	packages = @($verified)
}
$outputDirectory = Split-Path -Parent $OutputPath
[System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
$json = ConvertTo-Json -InputObject $result -Depth 8
[System.IO.File]::WriteAllText([System.IO.Path]::GetFullPath($OutputPath), $json + "`n", [System.Text.UTF8Encoding]::new($false))
Write-Output $json
