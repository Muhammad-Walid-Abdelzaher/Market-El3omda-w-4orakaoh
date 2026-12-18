# Starts StockVision on this PC and opens an ngrok tunnel to it.
# The StockVision project itself is not changed.
#
#   powershell -ExecutionPolicy Bypass -File deploy\stockvision\start-local.ps1 -Domain your-name.ngrok-free.app
#
# Leave both windows open while the online MVC app needs shelf analysis. Close them to stop.

param(
    [Parameter(Mandatory = $true)][string]$Domain,
    [string]$Backend,
    [int]$Port = 8000,
    [switch]$SkipWarmup
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot can be empty inside param() on Windows PowerShell 5.1, so resolve the default here.
$here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
if (-not $Backend) { $Backend = Join-Path $here '..\..\..\StockVision-AI-main\backend' }
$Backend = (Resolve-Path $Backend).Path
$python = Join-Path $Backend '.venv\Scripts\python.exe'
$Domain = $Domain -replace '^https?://', '' -replace '/+$', ''

if (-not (Test-Path $python)) { throw "StockVision virtual environment not found: $python" }
# ngrok: on PATH, or where winget puts it when no PATH link was created.
$ngrok = (Get-Command ngrok -ErrorAction SilentlyContinue).Source
if (-not $ngrok) {
    $ngrok = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter 'ngrok.exe' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $ngrok) { throw "ngrok is not installed. Run: winget install ngrok.ngrok" }

function Test-StockVision { try { Invoke-RestMethod "http://127.0.0.1:$Port/health" -TimeoutSec 3 | Out-Null; $true } catch { $false } }

# 1. StockVision API in its own window (skipped if it is already running).
if (Test-StockVision) { Write-Host "StockVision is already running, reusing it." } else {
Start-Process powershell -WorkingDirectory $Backend -ArgumentList @(
    '-NoExit', '-Command',
    "`$host.UI.RawUI.WindowTitle = 'StockVision API'; & '$python' -m uvicorn app.main:app --host 127.0.0.1 --port $Port"
)
}

# 2. Wait until it answers /health (first start can take a while).
Write-Host "Waiting for StockVision on port $Port ..."
$ready = $false
for ($i = 0; $i -lt 60; $i++) {
    if (Test-StockVision) { $ready = $true; break } else { Start-Sleep 2 }
}
if (-not $ready) { throw "StockVision did not start. Check the 'StockVision API' window for the error." }
Write-Host "StockVision is running." -ForegroundColor Green

# 2b. Warm-up: the first analysis loads the YOLO and OCR models (about a minute). Do it now with a sample
#     shelf image, so the first real analysis from the website is fast. Adds one entry to StockVision's own history.
if (-not $SkipWarmup) {
    $sample = Get-ChildItem (Join-Path $Backend '..\images') -File -Include *.jpg, *.jpeg, *.png -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    # Send the branch's current name: without it StockVision would rename branch 1 to "Main Branch".
    $branch = try { @(Invoke-RestMethod "http://127.0.0.1:$Port/api/branches" -TimeoutSec 10) | Select-Object -First 1 } catch { $null }
    if ($sample -and $branch) {
        Write-Host "Loading the AI models (up to a minute) ..."
        $code = curl.exe -s -o NUL -w "%{http_code}" --max-time 180 -F "file=@$($sample.FullName)" -F "confidence=0.25" -F "branch_id=$($branch.id)" --form-string "branch_name=$($branch.name)" "http://127.0.0.1:$Port/api/vision/analyze"
        if ($code -eq '201') { Write-Host "AI models are ready." -ForegroundColor Green }
        else { Write-Host "Warm-up did not finish (HTTP $code). The first analysis may be slow." -ForegroundColor Yellow }
    }
}

# 3. Public tunnel on your free ngrok domain.
Write-Host "Public URL: https://$Domain   (check https://$Domain/health)" -ForegroundColor Cyan
# --domain works on both older and newer ngrok v3 builds (newer ones also accept --url).
& $ngrok http $Port "--domain=$Domain"
