param(
	[string]$OutputPath = (Join-Path $PSScriptRoot 'synthetic-yahoo.json')
)

$holidays = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
@('2023-01-16', '2023-02-20', '2023-04-07', '2023-05-29', '2023-06-19') | ForEach-Object {
	[void]$holidays.Add($_)
}

$dates = [System.Collections.Generic.List[datetime]]::new()
for ($date = [datetime]::new(2023, 1, 3); $dates.Count -lt 125; $date = $date.AddDays(1)) {
	$dateKey = $date.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
	if ($date.DayOfWeek -notin @([DayOfWeek]::Saturday, [DayOfWeek]::Sunday) -and -not $holidays.Contains($dateKey)) {
		$dates.Add($date)
	}
}

$timestamps = [System.Collections.Generic.List[long]]::new()
$opens = [System.Collections.Generic.List[double]]::new()
$highs = [System.Collections.Generic.List[double]]::new()
$lows = [System.Collections.Generic.List[double]]::new()
$closes = [System.Collections.Generic.List[double]]::new()
$volumes = [System.Collections.Generic.List[int]]::new()
$adjustedCloses = [System.Collections.Generic.List[double]]::new()

for ($index = 0; $index -lt $dates.Count; $index++) {
	$date = $dates[$index]
	$utc = [datetime]::new($date.Year, $date.Month, $date.Day, 17, 0, 0, [DateTimeKind]::Utc)
	$close = 100.0 + ($index * 0.25) + [Math]::Sin($index / 5.0)
	$timestamps.Add(([DateTimeOffset]::new($utc)).ToUnixTimeSeconds())
	$opens.Add($close - 0.3)
	$highs.Add($close + 1.0)
	$lows.Add($close - 1.0)
	$closes.Add($close)
	$adjustedCloses.Add($close)
	$volumes.Add(1000000 + $index)
}

$source = @{
	chart = @{
		result = @(
			@{
				meta = @{
					symbol = 'SYNTH'
					instrumentType = 'EQUITY'
					exchangeName = 'NYSE'
					fullExchangeName = 'New York Stock Exchange'
					exchangeTimezoneName = 'America/New_York'
					currency = 'USD'
					dataGranularity = '1d'
				}
				timestamp = $timestamps.ToArray()
				indicators = @{
					quote = @(
						@{
							open = $opens.ToArray()
							high = $highs.ToArray()
							low = $lows.ToArray()
							close = $closes.ToArray()
							volume = $volumes.ToArray()
						}
					)
					adjclose = @(@{ adjclose = $adjustedCloses.ToArray() })
				}
			}
		)
		error = $null
	}
}

$json = $source | ConvertTo-Json -Depth 20 -Compress
[System.IO.File]::WriteAllText([System.IO.Path]::GetFullPath($OutputPath), $json, [System.Text.UTF8Encoding]::new($false))
Write-Output "Synthetic fixture written: $([System.IO.Path]::GetFullPath($OutputPath))"
Write-Output "Source observations: $($dates.Count); last completed synthetic session: $($dates[$dates.Count - 1].ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture))"
