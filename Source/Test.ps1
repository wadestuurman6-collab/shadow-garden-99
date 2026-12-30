param([string[]]$Only)
$ErrorActionPreference='Stop'
$dir=Join-Path $PSScriptRoot 'build'
$dll=Join-Path $dir 'mb_ShadowGardenKaraoke.dll'
$compiler='C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$env:TEMP=$env:TMP=Join-Path $dir 'temp'
$previews=Join-Path $dir 'previews'
New-Item -ItemType Directory -Force -Path $env:TEMP,$previews | Out-Null
$failures=@()
foreach ($case in Get-ChildItem $PSScriptRoot -Filter '*Checks.cs') {
    $id=$case.BaseName
    if ($Only -and $Only -notcontains $id) { continue }
    $exe=Join-Path $dir ($id+'.exe')
    & $compiler /nologo /platform:x86 /target:exe /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll "/r:$dll" "/out:$exe" $case.FullName
    if ($LASTEXITCODE) { $failures+=$id; continue }
    $arg=if ($id -eq 'CompatibilityChecks') { $dll } elseif ($id -eq 'QuickSyncChecks') { Join-Path $previews 'QuickSync.png' } else { $previews }
    $out=Join-Path $dir ($id+'.log')
    $err=Join-Path $dir ($id+'.err')
    $proc=Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList ('"'+$arg+'"') -WorkingDirectory $dir -RedirectStandardOutput $out -RedirectStandardError $err
    $budget=if($id -eq 'InfinityChecks'){180000}else{110000}
    if (!$proc.WaitForExit($budget)) { $proc.Kill(); $failures+=$id; continue }
    $proc.Refresh()
    if ($proc.ExitCode -ne 0) { $failures+=$id; Get-Content $err -First 5 }
    Write-Output ($id+' - '+(Get-Content $out -Tail 1))
}
if ($failures.Count) {throw ('Failed checks: '+ ($failures -join ', '))}

