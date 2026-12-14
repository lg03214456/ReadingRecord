$ErrorActionPreference = 'Stop'
$privatePath = '(?i)(^|/)(release|backups|\.build)(/|$)|\.(xlsx|xlsm|xlsb|xls|xltx|xltm|pfx|p12|pem|key|exe|zip)$|(^|/)(\.env(\..*)?|ReadingRecord[^/]*\.(csv|tsv)|ReadingRecord\.(draft|reminder|goals)\.json.*)$'
$secret = 'gh[pousr]_[A-Za-z0-9]{24,}|github_pat_[A-Za-z0-9_]{25,}|AKIA[0-9A-Z]{16}|-----BEGIN ([A-Z0-9 ]+ )?PRIVATE KEY-----|https?://[^/[:space:]:@]+:[^/@[:space:]]+@'
$localSecret = $secret.Replace('[:space:]', '\s')

function Read-Git([string[]]$Arguments, [int[]]$AllowedExitCodes = @(0)) {
    $result = & git -c core.quotepath=false @Arguments
    if ($LASTEXITCODE -notin $AllowedExitCodes) {
        throw ('Git check failed: ' + $Arguments[0])
    }
    $result
}

$root = Read-Git @('rev-parse', '--show-toplevel')
Push-Location -LiteralPath $root
try {
    $problems = [System.Collections.Generic.List[string]]::new()
    $candidates = @(Read-Git @('ls-files', '--cached', '--others', '--exclude-standard') | Sort-Object -Unique)
    foreach ($path in $candidates) {
        if ($path -match $privatePath) {
            $problems.Add("Local tracked or unignored data file: $path")
            continue
        }
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        foreach ($match in Select-String -LiteralPath $path -Pattern $localSecret) {
            $problems.Add(('Working file resembles a credential: {0}:{1}' -f $path, $match.LineNumber))
        }
    }

    foreach ($path in Read-Git @('grep', '--cached', '-I', '-l', '-E', '-e', $secret, '--') @(0, 1)) {
        $problems.Add("Staged file resembles a credential: $path")
    }

    foreach ($path in Read-Git @('log', '--format=', '--name-only', 'HEAD') |
        Where-Object { $_ -match $privatePath } | Sort-Object -Unique) {
        $problems.Add("Data or credential file appears in the branch history: $path")
    }

    foreach ($commit in Read-Git @('rev-list', 'HEAD')) {
        foreach ($path in Read-Git @('grep', '-I', '-l', '-E', '-e', $secret, $commit, '--') @(0, 1)) {
            $problems.Add("Committed file resembles a credential: $path")
        }
    }

    if ($problems.Count -gt 0) {
        $problems | Sort-Object -Unique | ForEach-Object { Write-Warning $_ }
        throw 'Resolve these findings before pushing.'
    }
    if (@(Read-Git @('ls-files', '--', '.github/workflows')).Count -gt 0) {
        Write-Warning 'This branch tracks a GitHub Actions workflow. Check whether it is intended for this push.'
    }
    Write-Output 'PASS: no protected file paths or common credential patterns found.'
}
finally {
    Pop-Location
}
