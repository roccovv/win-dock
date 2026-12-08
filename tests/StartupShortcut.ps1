# Run after a Release build using Windows PowerShell in STA mode.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
$project = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $project 'bin\Release\net48\PebbleDock.exe'
$assembly = [Reflection.Assembly]::LoadFrom($exe)
$app = New-Object System.Windows.Application
$app.ShutdownMode = 'OnExplicitShutdown'
foreach ($resource in 'Assets/PebbleMark.xaml', 'DockTheme.xaml') {
    $theme = New-Object System.Windows.ResourceDictionary
    $theme.set_Source([Uri]::new(('/PebbleDock;component/' + $resource), [UriKind]::Relative))
    $app.Resources.MergedDictionaries.Add($theme)
}
$assembly.GetType('PebbleDock.AppPalette').GetMethod('Apply').Invoke($null, @([System.Windows.Media.Colors]::White))

$root = Join-Path $project ('obj\startup-test-' + [Guid]::NewGuid().ToString('N'))
$folder = Join-Path $root 'Startup'
$target = Join-Path $root 'Pebble Dock with spaces.exe'
$link = Join-Path $folder 'Pebble Dock.lnk'
$other = Join-Path $folder 'Another app.lnk'
$preferences = Join-Path $root 'appearance.json'
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$registration = $assembly.GetType('PebbleDock.StartupShortcut').GetConstructor($flags, $null, [type[]]@([string], [string]), $null)
$startup = $registration.Invoke(@([string]$folder, [string]$target))
$appearance = [Activator]::CreateInstance($assembly.GetType('PebbleDock.DockAppearance'))
$settingsType = $assembly.GetType('PebbleDock.AppearanceWindow')
$settings = $settingsType.GetConstructors($flags)[0]
$apply = [Action]{}
$panelArgs = @($appearance.psobject.BaseObject, $apply, [string]$preferences, $startup.psobject.BaseObject)
$click = [System.Windows.Controls.Primitives.ToggleButton].GetMethod('OnClick', $flags)
function Check($condition, [string]$failure) { if (!$condition) { throw $failure } }

$panel = $null
[IO.Directory]::CreateDirectory($root) | Out-Null
try {
    [IO.File]::Copy($exe, $target)
    $panel = $settings.Invoke($panelArgs)
    $panel.Show()
    $panel.UpdateLayout()
    $switch = $panel.FindName('StartupSwitch')
    Check ($switch.IsEnabled -and !$switch.IsChecked -and ![IO.Directory]::Exists($folder)) 'Opening settings should not create a startup entry'
    $click.Invoke($switch, @())
    Check ($switch.IsChecked -and [IO.File]::Exists($link)) 'Turning on the switch should create the shortcut'
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($link)
    Check ($shortcut.TargetPath -eq $target -and $shortcut.WorkingDirectory -eq $root) 'Shortcut should target this executable and use its directory'
    $settingsType.GetMethod('Reset', $flags).Invoke($panel, @($null, $null))
    Check ($switch.IsChecked -and [IO.File]::Exists($link)) 'Resetting appearance changed automatic startup'
    $panel.Close()
    $panel = $settings.Invoke($panelArgs)
    $switch = $panel.FindName('StartupSwitch')
    Check ($switch.IsChecked) 'Reopening settings did not reflect the registered shortcut'
    [IO.File]::WriteAllText($other, 'unrelated entry')
    $click.Invoke($switch, @())
    Check (!$switch.IsChecked -and ![IO.File]::Exists($link) -and [IO.File]::Exists($other)) 'Turning off should remove only the Dock shortcut'
    Write-Host 'PASS startup off by default, switch registration, shortcut target, reload and removal'
} finally {
    if ($panel) { $panel.Close() }
    foreach ($file in $link, $other, $preferences, $target) {
        if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) }
    }
    if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder) }
    [IO.Directory]::Delete($root)
}
