# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Reads every TRX file of a test run, writes the counts and the name of every test that neither passed nor failed to the job
# summary, and fails when there is no result file or not a single test was executed (dotnet test itself ends green then).
param([Parameter(Mandatory)][string]$ResultsDirectory)

$ErrorActionPreference = 'Stop'

$files = @(Get-ChildItem -LiteralPath $ResultsDirectory -Filter '*.trx' -File -ErrorAction SilentlyContinue)
if ($files.Count -eq 0) { throw "No TRX file in $ResultsDirectory, so no test run can be proven." }

$results = @(foreach ($file in $files) {
    ([xml](Get-Content -LiteralPath $file.FullName -Raw -Encoding utf8)).TestRun.Results.UnitTestResult
}) | Where-Object { $_ }

$passed = @($results | Where-Object outcome -EQ 'Passed').Count
$failed = @($results | Where-Object outcome -EQ 'Failed').Count
$skipped = @($results | Where-Object { $_.outcome -ne 'Passed' -and $_.outcome -ne 'Failed' })

$lines = @("### .NET tests ($env:RUNNER_OS)", '', "Passed: $passed, failed: $failed, skipped or not run: $($skipped.Count)")
if ($skipped.Count -gt 0) {
    $lines += @('', '````')
    $lines += $skipped | ForEach-Object { "$($_.outcome): $($_.testName)" } | Sort-Object
    $lines += '````'
}

$lines | Write-Host
if ($env:GITHUB_STEP_SUMMARY) { $lines | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8 }

if ($passed + $failed -eq 0) { throw 'No test was executed.' }
