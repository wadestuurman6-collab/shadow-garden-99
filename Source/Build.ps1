param(
    [string]$CompilerPath = 'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
if (!(Test-Path -LiteralPath $CompilerPath -PathType Leaf)) {
    throw 'Supply the path to a Roslyn C# compiler with -CompilerPath.'
}

$referenceNames = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Drawing.dll',
    'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'Accessibility.dll', 'System.Xaml.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\WindowsBase.dll', 'WPF\WindowsFormsIntegration.dll')
$references = foreach ($name in $referenceNames) {
    $referencePath = Join-Path $framework $name
    if (!(Test-Path -LiteralPath $referencePath -PathType Leaf)) {
        throw "Missing .NET Framework reference $referencePath"
    }
    '/reference:' + $referencePath
}

$resourceNames = @('ShadowGarden.shadow_singing_worker.py', 'ShadowGarden.SetupSingingEngine.ps1')
$resources = foreach ($name in $resourceNames) {
    '/resource:' + (Join-Path $PSScriptRoot $name) + ',' + $name
}

$buildDirectory = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Path $buildDirectory -Force | Out-Null
$assemblyPath = Join-Path $buildDirectory 'mb_ShadowGardenKaraoke.dll'
$sourcePath = Join-Path $PSScriptRoot 'Encore.cs'
$compileArguments = @('/nologo', '/noconfig', '/nostdlib+', '/target:library',
    '/platform:x86', '/optimize+', '/langversion:latest', ('/out:' + $assemblyPath))
$resources += '/resource:' + (Join-Path $PSScriptRoot 'Alignment.py') + ',ShadowGarden.Alignment.py'
foreach ($worker in 'Coach.py','Translate.py','Infinity.html','Eternity.js','Forever.js','three.min.js','Qr.bin') { $resources += '/resource:' + (Join-Path $PSScriptRoot $worker) + ',ShadowGarden.' + $worker }
& $CompilerPath @compileArguments @references @resources $sourcePath (Join-Path $PSScriptRoot 'QuickSyncDialog.cs') (Join-Path $PSScriptRoot 'VideoMatch.cs') (Join-Path $PSScriptRoot 'PhraseLoop.cs') (Join-Path $PSScriptRoot 'PhraseSearch.cs') (Join-Path $PSScriptRoot 'Chorus.cs') (Join-Path $PSScriptRoot 'VideoSync.cs') (Join-Path $PSScriptRoot 'EclipseArt.cs') (Join-Path $PSScriptRoot 'EclipseControls.cs') (Join-Path $PSScriptRoot 'Director.cs') (Join-Path $PSScriptRoot 'Landscape.cs') (Join-Path $PSScriptRoot 'Widget.cs') (Join-Path $PSScriptRoot 'Alignment.cs') (Join-Path $PSScriptRoot 'AlignmentPanel.cs') (Join-Path $PSScriptRoot 'PersonalStudio.cs') (Join-Path $PSScriptRoot 'Insight.cs') (Join-Path $PSScriptRoot 'Coach.cs') (Join-Path $PSScriptRoot 'DesktopStage.cs') (Join-Path $PSScriptRoot 'GpuStage.cs') (Join-Path $PSScriptRoot 'Worlds.cs') (Join-Path $PSScriptRoot 'ThemeStudio.cs') (Join-Path $PSScriptRoot 'AfterglowLyrics.cs') (Join-Path $PSScriptRoot 'Adaptive.cs') (Join-Path $PSScriptRoot 'Remote.cs') (Join-Path $PSScriptRoot 'Infinity.cs') (Join-Path $PSScriptRoot 'Duet.cs') (Join-Path $PSScriptRoot 'Eternity.cs') (Join-Path $PSScriptRoot 'Vault.cs') (Join-Path $PSScriptRoot 'AfterHours.cs') (Join-Path $PSScriptRoot 'Portraits.cs') (Join-Path $PSScriptRoot 'Forever.cs') (Join-Path $PSScriptRoot 'Calendar35.cs') (Join-Path $PSScriptRoot 'Studio33.cs') (Join-Path $PSScriptRoot 'Dj33.cs')
if ($LASTEXITCODE -ne 0) {
    throw "Shadow Garden failed to compile ($LASTEXITCODE)."
}
Write-Output $assemblyPath

