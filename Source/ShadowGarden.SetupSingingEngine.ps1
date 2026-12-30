param(
    [ValidateSet('auto','cpu','cuda')][string]$Device = 'auto',
    [ValidateSet('studio','fast')][string]$Profile = 'studio',
    [string]$WorkerPath = (Join-Path $PSScriptRoot 'shadow_singing_worker.py'),
    [string]$EngineRoot = (Join-Path $env:USERPROFILE 'ShadowGardenKaraoke\SingingEngine'),
    [switch]$CloseWhenDone
)
$ErrorActionPreference = 'Stop'
$EngineRoot = [IO.Path]::GetFullPath($EngineRoot)
New-Item -ItemType Directory -Force -Path $EngineRoot | Out-Null
$mutex = New-Object System.Threading.Mutex($false, 'Local\ShadowGardenSingingEngineSetupV15')
$owned = $false
$setupExit = 1
$logPath = Join-Path $EngineRoot 'setup-v15.log'
$statusPath = Join-Path $EngineRoot 'setup-status.json'
function Write-JsonAtomic([string]$path, $value) {
    $temp = $path + '.' + [Guid]::NewGuid().ToString('N') + '.writing'
    try {
        [IO.File]::WriteAllText($temp, ($value | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding($false)))
        for ($attempt = 0; $attempt -lt 9; $attempt++) {
            try {
                if ([IO.File]::Exists($path)) { [IO.File]::Replace($temp, $path, [System.Management.Automation.Language.NullString]::Value) }
                else { [IO.File]::Move($temp, $path) }
                break
            } catch [IO.IOException] {
                if ($attempt -eq 8) { throw }
                Start-Sleep -Milliseconds (25 * ($attempt + 1))
            }
        }
    } finally { if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) } }
}
function Write-State([string]$stage, [string]$message, [bool]$done = $false, [bool]$success = $false, [string]$failure = '') {
    Write-Host $message
    $value = @{Stage=$stage;Message=$message;Percent=-1;Completed=$done;Success=$success;Error=$failure;UpdatedUtc=[DateTime]::UtcNow.ToString('o')}
    Write-JsonAtomic $statusPath $value
}
function Find-Python {
    $candidates = New-Object 'System.Collections.Generic.List[string]'
    $candidates.Add((Join-Path $EngineRoot 'Python311\python.exe'))
    $launcher = Get-Command py.exe -ErrorAction SilentlyContinue
    if ($launcher) {
        foreach ($version in @('3.11','3.12','3.10')) {
            try {
                $candidate = & $launcher.Source "-$version" -c 'import sys; print(sys.executable)' 2>$null
                if ($LASTEXITCODE -eq 0 -and $candidate) { $candidates.Add([string]$candidate) }
            } catch { }
        }
    }
    foreach ($version in @('311','312','310')) {
        $candidates.Add((Join-Path $env:LOCALAPPDATA "Programs\Python\Python$version\python.exe"))
        $candidates.Add((Join-Path $env:ProgramFiles "Python$version\python.exe"))
    }
    $command = Get-Command python.exe -ErrorAction SilentlyContinue
    if ($command -and $command.Source -notlike '*\WindowsApps\*') { $candidates.Add($command.Source) }
    foreach ($candidate in $candidates) {
        if (-not (Test-Path -LiteralPath $candidate -PathType Leaf)) { continue }
        try {
            & $candidate -c 'import sys, struct; sys.exit(0 if (3,10) <= sys.version_info[:2] <= (3,12) and struct.calcsize(chr(80)) == 8 else 1)' 2>$null
            if ($LASTEXITCODE -eq 0) { return $candidate }
        } catch { }
    }
    return $null
}
function Install-Torch([bool]$cuda) {
    $variant = if ($cuda) { '2.5.1+cu121' } else { '2.5.1+cpu' }
    $index = if ($cuda) { 'https://download.pytorch.org/whl/cu121' } else { 'https://download.pytorch.org/whl/cpu' }
    Write-State 'installing' $(if ($cuda) { 'Installing CUDA-enabled AI libraries...' } else { 'Installing CPU AI libraries...' })
    & $venvPython -m pip install "torch==$variant" "torchaudio==$variant" --index-url $index
    if ($LASTEXITCODE -ne 0) { throw 'PyTorch installation failed. Check the connection or retry CPU repair.' }
}
function Test-Engine {
    Write-State 'checking' 'Checking the real AI runtime and downloading model weights...'
    # Windows PowerShell 5.1 turns redirected native stderr (including a
    # normal model-download progress bar) into ErrorRecords. Check the actual
    # process exit and persisted status instead of treating progress as failure.
    $previousPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $checkPath = Join-Path $EngineRoot 'setup-check-status.json'
        if (Test-Path -LiteralPath $checkPath) { Remove-Item -LiteralPath $checkPath -Force }
        $checkDevice = if ($gpu) { 'cuda' } else { 'cpu' }
        & $venvPython -I -X utf8 -u $WorkerPath --check --download-model --profile $Profile --device $checkDevice --status $checkPath 2>&1 | ForEach-Object { Write-Host $_ }
        $result = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previousPreference }
    if ($result -eq 0) {
        try {
            $check = Get-Content -LiteralPath $checkPath -Raw | ConvertFrom-Json
            if (-not $check.Completed -or -not $check.Success) { return 1 }
        } catch { return 1 }
    }
    return $result
}
try {
    try { $owned = $mutex.WaitOne(0) }
    catch [Threading.AbandonedMutexException] { $owned = $true }
    if (-not $owned) { throw 'Another singing engine setup is running. Finish that window first.' }
    Start-Transcript -Path $logPath -Force | Out-Null
    Write-State 'starting' 'SHADOW GARDEN // LOCAL INSTRUMENTAL ENGINE'
    Write-Host 'Songs stay on your PC. First setup downloads Python packages and model weights.'
    Write-Host ('Shared engine folder: ' + $EngineRoot)
    Remove-Item -LiteralPath (Join-Path $EngineRoot 'ready-v15.json') -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $EngineRoot 'setup-check-status.json') -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path -LiteralPath $WorkerPath -PathType Leaf)) { throw 'The AI worker helper is missing. Extract the complete package.' }

    Write-State 'checking' 'Checking the 64-bit Windows Visual C++ runtime...'
    $runtime = Join-Path $env:WINDIR 'System32\vcruntime140_1.dll'
    if (-not (Test-Path -LiteralPath $runtime)) {
        Write-State 'installing' 'Installing the official Microsoft x64 Visual C++ runtime. Windows may request administrator approval.'
        $installer = Join-Path $EngineRoot 'vc_redist.x64.exe'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri 'https://aka.ms/vc14/vc_redist.x64.exe' -OutFile $installer
        $signature = Get-AuthenticodeSignature -LiteralPath $installer
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*Microsoft Corporation*') { throw 'The Microsoft runtime installer signature could not be verified.' }
        $runtimeProcess = Start-Process -FilePath $installer -ArgumentList '/install /passive /norestart' -WindowStyle Hidden -Wait -PassThru
        if ($runtimeProcess.ExitCode -notin @(0,3010,1638)) { throw 'Visual C++ runtime installation did not finish. Retry after installing the Microsoft x64 runtime.' }
    }
    Write-State 'checking' 'Finding a supported 64-bit Python installation...'
    $python = Find-Python
    if (-not $python) {
        $winget = Get-Command winget.exe -ErrorAction SilentlyContinue
        if (-not $winget) { throw 'Install 64-bit Python 3.11 from python.org and retry. Windows App Installer supplies winget for automatic setup.' }
        Write-State 'installing' 'Installing 64-bit Python 3.11 into the shared engine folder...'
        & $winget.Source install --id Python.Python.3.11 --exact --source winget --scope user --architecture x64 --location (Join-Path $EngineRoot 'Python311') --silent --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw 'Python installation did not finish. Install 64-bit Python 3.11 and retry.' }
        $python = Find-Python
        if (-not $python) { throw 'Python is not available yet. Close this window and retry setup.' }
    }
    $venvRoot = Join-Path $EngineRoot '.venv'
    $venvPython = Join-Path $venvRoot 'Scripts\python.exe'
    $valid = $false
    if (Test-Path -LiteralPath $venvPython) {
        try { & $venvPython -I -c 'import sys,struct; sys.exit(0 if sys.version_info[:2] in ((3,10),(3,11),(3,12)) and struct.calcsize(chr(80)) == 8 else 1)' 2>$null; $valid = $LASTEXITCODE -eq 0 } catch { }
    }
    if (-not $valid) {
        if (Test-Path -LiteralPath $venvRoot) {
            $resolvedVenv = [IO.Path]::GetFullPath($venvRoot)
            $previousVenv = [IO.Path]::GetFullPath($venvRoot + '.previous-' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
            $engineBoundary = $EngineRoot.TrimEnd('\') + '\'
            if (-not $resolvedVenv.StartsWith($engineBoundary, [StringComparison]::OrdinalIgnoreCase) -or
                -not $previousVenv.StartsWith($engineBoundary, [StringComparison]::OrdinalIgnoreCase)) { throw 'The environment backup path is outside the engine folder.' }
            Move-Item -LiteralPath $resolvedVenv -Destination $previousVenv
        }
        Write-State 'installing' 'Creating the private 64-bit AI environment...'
        & $python -m venv $venvRoot
        if ($LASTEXITCODE -ne 0) { throw 'The private AI environment could not be created.' }
    }
    Write-State 'installing' 'Installing pinned package tools...'
    & $venvPython -m pip install --upgrade 'pip==25.0.1' 'setuptools==75.8.0' 'wheel==0.45.1'
    if ($LASTEXITCODE -ne 0) { throw 'Package tools could not be installed. Check your internet connection.' }
    $gpu = $Device -eq 'cuda'
    if ($Device -eq 'auto') { $gpu = $null -ne (Get-Command nvidia-smi.exe -ErrorAction SilentlyContinue) }
    try { Install-Torch $gpu } catch {
        if ($Device -ne 'auto' -or -not $gpu) { throw }
        Write-State 'installing' 'GPU setup failed. Retrying with the CPU engine...'
        $gpu = $false; Install-Torch $false
    }
    Write-State 'installing' 'Installing the separator and bundled audio decoder...'
    & $venvPython -m pip install 'numpy==1.26.4' 'demucs==4.0.1' 'soundfile==0.13.1' 'imageio-ffmpeg==0.6.0'
    if ($LASTEXITCODE -ne 0) { throw 'Audio packages did not finish installing.' }
    $env:TORCH_HOME = Join-Path $EngineRoot 'models'
    $code = Test-Engine
    if ($code -ne 0 -and $gpu -and $Device -eq 'auto') {
        Write-State 'installing' 'The GPU libraries did not pass their runtime check. Retrying CPU repair...'
        $gpu = $false; Install-Torch $false; $code = Test-Engine
    }
    if ($code -ne 0) {
        $detail = 'The runtime did not publish a successful check. Review setup-v15.log and retry Repair / CPU.'
        try { $check = Get-Content -LiteralPath (Join-Path $EngineRoot 'setup-check-status.json') -Raw | ConvertFrom-Json; if ($check.Error) { $detail = $check.Error } } catch { }
        throw ('AI validation failed. ' + $detail)
    }
    Write-JsonAtomic (Join-Path $EngineRoot 'ready-v15.json') @{Version='15.0.0';Device=$(if ($gpu) {'cuda'} else {'cpu'});Python=$venvPython;Profile=$Profile;CheckedUtc=[DateTime]::UtcNow.ToString('o')}
    Write-State 'ready' 'READY. The AI runtime and model weights passed their checks.' $true $true
    $setupExit = 0
} catch {
    $failure = $_.Exception.Message
    if ($owned) { Write-State 'failed' ('Setup failed: ' + $failure) $true $false $failure }
    else { Write-Host ('Setup failed: ' + $failure) -ForegroundColor Red }
    Write-Host ('Log: ' + $logPath) -ForegroundColor Yellow
} finally {
    try { Stop-Transcript | Out-Null } catch { }
    if ($owned) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
    if (-not $CloseWhenDone -or $setupExit -ne 0) { Read-Host 'Press Enter to close' }
}
exit $setupExit
