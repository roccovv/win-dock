# Run with Windows PowerShell after a Release build.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,System.Runtime.Serialization
$project = Split-Path -Parent $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $project 'bin\Release\net48\PebbleDock.exe'))
$model = $assembly.GetType('PebbleDock.DockAppearance')
$file = Join-Path ([IO.Path]::GetTempPath()) ('pebble-appearance-' + [Guid]::NewGuid().ToString('N') + '.json')
function LoadSettings { $model.GetMethod('Load').Invoke($null,@([string]$file)) }
function CheckPreset($settings) {
    if ($settings.BackgroundColor -ne '#FFFFFF' -or $settings.Transparency -ne 100 -or $settings.Blur -ne 4 -or
        $settings.ZoomPercent -ne 160 -or $settings.SpeedPercent -ne 100) { throw 'Unexpected white glass defaults' }
}
try {
    CheckPreset (LoadSettings)
    $old = [ordered]@{ BackgroundColor='#283034'; Transparency=35; Blur=12; ZoomPercent=160; SpeedPercent=100 }
    [IO.File]::WriteAllText($file,($old | ConvertTo-Json))
    CheckPreset (LoadSettings)
    $old.Transparency = 36
    [IO.File]::WriteAllText($file,($old | ConvertTo-Json))
    $custom = LoadSettings
    if ($custom.BackgroundColor -ne '#283034' -or $custom.Transparency -ne 36) { throw 'Changed a custom legacy theme' }
    # Intentionally choosing all of the previous defaults is still a valid new custom theme.
    $custom.Transparency = 35
    $stream = [IO.File]::Create($file)
    try {
        $serializer = [Runtime.Serialization.Json.DataContractJsonSerializer]::new($model)
        $serializer.WriteObject($stream,$custom)
    } finally { $stream.Dispose() }
    $saved = LoadSettings
    if ($saved.BackgroundColor -ne '#283034' -or $saved.Transparency -ne 35) { throw 'Migrated a saved custom theme twice' }
    [IO.File]::WriteAllText($file, '{"PresetVersion":2,"Transparency":75}')
    if ((LoadSettings).Transparency -ne 75) { throw 'Overrode saved transparency' }
    Write-Host 'PASS first run, previous default preset, custom legacy settings, and custom preset round-trip'
} finally { if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) } }
