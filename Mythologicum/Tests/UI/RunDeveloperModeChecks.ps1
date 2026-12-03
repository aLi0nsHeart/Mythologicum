param([string]$UnityEditorData = 'D:\MeineProgramme\Unity\6000.0.74f1\Editor\Data')

$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$originalMonoPath = $env:MONO_PATH
$locationPushed = $false
try {
    Push-Location -LiteralPath $projectRoot
    $locationPushed = $true
    $netCoreRunner = Join-Path $UnityEditorData 'Tools\netcorerun\netcorerun.exe'
    $compiler = Join-Path $UnityEditorData 'DotNetSdkRoslyn\csc.dll'
    $mono = Join-Path $UnityEditorData 'MonoBleedingEdge\bin\mono.exe'
    $unityAssemblies = Join-Path $UnityEditorData 'Managed\UnityEngine'
    foreach ($required in @($netCoreRunner, $compiler, $mono, $unityAssemblies)) {
        if (!(Test-Path -LiteralPath $required)) { throw "Required Unity tool missing: $required" }
    }
    $response = Get-ChildItem -LiteralPath 'Library\Bee\artifacts' -Recurse -File -Filter 'Assembly-CSharp.rsp' |
        Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if ($null -eq $response) { throw 'Open the project in Unity once so its compiler response file exists.' }
    $options = @(Get-Content -LiteralPath $response.FullName | Where-Object {
        $_ -notmatch '^\s*[-/](out|refout|target):' -and $_ -notmatch '^\s*".*\.cs"\s*$'
    })
    $runtime = @(Get-ChildItem -LiteralPath 'Assets\Mythologicum\Scripts' -Recurse -File -Filter 'DeveloperMode.cs')
    if ($runtime.Count -ne 1) { throw 'Expected exactly one runtime DeveloperMode.cs.' }
    $outputRoot = Join-Path $projectRoot 'Temp\DeveloperModeChecks'
    $null = New-Item -ItemType Directory -Path $outputRoot -Force
    $env:MONO_PATH = $unityAssemblies
    if ($originalMonoPath) { $env:MONO_PATH += [System.IO.Path]::PathSeparator + $originalMonoPath }
    foreach ($variant in @('Editor', 'Player')) {
        $variantOptions = @()
        $defines = @()
        foreach ($option in $options) {
            if ($option -match '^\s*[-/]define:(.*)$') {
                $defines += ($Matches[1].Trim('"') -split '[;,]') | Where-Object { $_ -and $_ -notmatch '^UNITY_EDITOR($|_)' }
            } else { $variantOptions += $option }
        }
        if ($variant -eq 'Editor') { $defines += 'UNITY_EDITOR' }
        $variantOptions += '-define:' + (($defines | Sort-Object -Unique) -join ';')
        $executable = Join-Path $outputRoot ($variant + '.exe')
        $responsePath = Join-Path $outputRoot ($variant + '.rsp')
        $arguments = $variantOptions + @('-target:exe', ('-out:"' + $executable + '"'),
            ('"' + $runtime[0].FullName + '"'), ('"' + (Join-Path $PSScriptRoot 'DeveloperModeChecks.cs') + '"'))
        Set-Content -LiteralPath $responsePath -Value $arguments -Encoding UTF8
        Write-Host "Compiling developer mode for $variant..."
        & $netCoreRunner $compiler ('@' + $responsePath)
        if ($LASTEXITCODE -ne 0) { throw "$variant developer-mode compilation failed." }
        & $mono $executable
        if ($LASTEXITCODE -ne 0) { throw "$variant developer-mode checks failed." }
        if ($variant -eq 'Player') {
            # Compile all player sources too, so accidental references to Editor-only
            # fields or UnityEditor APIs cannot hide behind a successful small probe.
            $playerOptions = @($variantOptions | Where-Object { $_ -notmatch '^\s*[-/]r:.*(UnityEditor|\.Editor[\.\/"])' })
            $playerSources = @(Get-ChildItem -LiteralPath 'Assets' -Recurse -File -Filter '*.cs' |
                Where-Object { $_.FullName -notmatch '[\\/]Editor[\\/]' } |
                Sort-Object FullName | ForEach-Object { '"' + $_.FullName + '"' })
            $playerResponse = Join-Path $outputRoot 'PlayerRuntime.rsp'
            $playerArguments = $playerOptions + @('-target:library', ('-out:"' + $outputRoot + '\PlayerRuntime.dll"')) + $playerSources
            Set-Content -LiteralPath $playerResponse -Value $playerArguments -Encoding UTF8
            Write-Host 'Compiling the complete player runtime without UnityEditor references...'
            & $netCoreRunner $compiler ('@' + $playerResponse)
            if ($LASTEXITCODE -ne 0) { throw 'The full player runtime failed to compile.' }
            Write-Host 'PASS: The complete player runtime compiles without Editor symbols or UnityEditor references.'
        }
    }
}
catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }
finally {
    $env:MONO_PATH = $originalMonoPath
    if ($locationPushed) { Pop-Location }
}
