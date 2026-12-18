# Builds deploy\out\stockvision.zip for Azure App Service (Linux, Python 3.12).
# It COPIES the StockVision backend; the StockVision project itself is never changed.
#
#   powershell -ExecutionPolicy Bypass -File deploy\stockvision\package.ps1
#   powershell -ExecutionPolicy Bypass -File deploy\stockvision\package.ps1 -Source "D:\other\StockVision-AI-main\backend"

param(
    [string]$Source
)

$ErrorActionPreference = 'Stop'
$here = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
if (-not $Source) { $Source = Join-Path $here '..\..\..\StockVision-AI-main\backend' }
$Source = (Resolve-Path $Source).Path
$outDir = Join-Path $PSScriptRoot '..\out'
$stage = Join-Path $outDir 'stockvision-stage'
$zip = Join-Path $outDir 'stockvision.zip'

if (-not (Test-Path (Join-Path $Source 'app\main.py'))) { throw "Not a StockVision backend folder: $Source" }
if (-not (Test-Path (Join-Path $Source 'models\best.pt'))) { throw "YOLO weights missing: $Source\models\best.pt" }

New-Item -ItemType Directory -Force $outDir | Out-Null
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

# Only what the API needs: code, weights, dependency list.
# Left out: .venv, local database, uploads, tests, .env (secrets), caches.
Copy-Item (Join-Path $Source 'app') (Join-Path $stage 'app') -Recurse
Copy-Item (Join-Path $Source 'models') (Join-Path $stage 'models') -Recurse
Get-ChildItem $stage -Recurse -Directory -Filter '__pycache__' | Remove-Item -Recurse -Force

# Same dependencies, plus the PyTorch CPU index so Linux installs the small CPU build of torch
# instead of the multi-GB CUDA build (the server has no GPU).
$req = [IO.File]::ReadAllText((Join-Path $Source 'requirements.txt'))
$header = "# Added for Azure: CPU-only PyTorch wheels`n--extra-index-url https://download.pytorch.org/whl/cpu`n`n"
[IO.File]::WriteAllText((Join-Path $stage 'requirements.txt'), $header + $req, (New-Object Text.UTF8Encoding $false))

if (Test-Path $zip) { Remove-Item $zip -Force }
# Write entries with "/" separators: Compress-Archive in Windows PowerShell uses "\", which Linux reads as part of the file name.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stageFull = (Resolve-Path $stage).Path.TrimEnd('\') + '\'
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        $name = $_.FullName.Substring($stageFull.Length).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $name, 'Optimal')
    }
} finally { $archive.Dispose() }
Remove-Item $stage -Recurse -Force

"Created $((Resolve-Path $zip).Path)  ({0:N1} MB)" -f ((Get-Item $zip).Length / 1MB)
