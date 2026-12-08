# Run after dotnet build -c Release, with Windows PowerShell in STA mode.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
$project = Split-Path -Parent $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $project 'bin\Release\net48\PebbleDock.exe'))
$app = New-Object System.Windows.Application
$app.ShutdownMode = 'OnExplicitShutdown'
foreach ($resource in 'Assets/PebbleMark.xaml','DockTheme.xaml') {
    $dictionary = New-Object System.Windows.ResourceDictionary
    $dictionary.set_Source([Uri]::new(('/PebbleDock;component/' + $resource),[UriKind]::Relative))
    $app.Resources.MergedDictionaries.Add($dictionary)
}
$dock = [Activator]::CreateInstance($assembly.GetType('PebbleDock.DockWindow'))
$private = [Reflection.BindingFlags]'Instance,NonPublic'
$type = $dock.GetType()
$follow = $type.GetMethod('FollowPointer',$private)
$shell = $dock.FindName('Shell')
$layout = $dock.FindName('DockLayout')
$origin = [System.Windows.Point]::new(0,0)

function Pump([int]$milliseconds) {
    $frame = New-Object System.Windows.Threading.DispatcherFrame
    $timer = New-Object System.Windows.Threading.DispatcherTimer
    $timer.Interval = [TimeSpan]::FromMilliseconds($milliseconds)
    $timer.Add_Tick({ $timer.Stop(); $frame.Continue = $false })
    $timer.Start()
    [System.Windows.Threading.Dispatcher]::PushFrame($frame)
}
function Leave {
    $event = [System.Windows.Input.MouseEventArgs]::new([System.Windows.Input.Mouse]::PrimaryDevice,0)
    $event.RoutedEvent = [System.Windows.Input.Mouse]::MouseLeaveEvent
    $layout.RaiseEvent($event)
}
function Check($condition,[string]$message) { if (!$condition) { throw $message } }
function Ends {
    $shell.PointToScreen($origin).X
    $shell.PointToScreen([System.Windows.Point]::new($shell.ActualWidth,0)).X
}

try {
    # Only the in-memory models belong to the fixture. Never save pins or user preferences.
    $settings = $type.GetField('appearance',$private).GetValue($dock)
    $settings.ZoomPercent = 160
    $settings.SpeedPercent = 100
    $settings.Transparency = 75
    $type.GetMethod('ApplyAppearance',$private).Invoke($dock,@())
    $dock.Show()
    $overflowCount = [int][Math]::Ceiling([System.Windows.SystemParameters]::WorkArea.Width / 56) + 4
    foreach ($count in 4,1,0,$overflowCount) {
        $paths = [Collections.Generic.List[string]]::new()
        for ($i = 0; $i -lt $count; $i++) { $paths.Add((Join-Path $env:WINDIR 'explorer.exe')) }
        $type.GetField('paths',$private).SetValue($dock,$paths)
        $type.GetMethod('RenderPins',$private).Invoke($dock,@())
        $type.GetMethod('PositionDock',$private).Invoke($dock,@())
        Leave
        Pump 320
        $rest = @(Ends)
        Check ([Math]::Abs($shell.Background.Opacity - 0.25) -lt 0.0001) 'Idle glass should have the configured opacity'
        $follow.Invoke($dock,@([double]($dock.Width / 2)))
        Pump 320
        $expanded = @(Ends)
        Check ([Math]::Abs($shell.Background.Opacity - 0.28) -lt 0.0001) 'Glass should settle after a single entry fade'
        Check ($expanded[0] -lt $rest[0] -and $expanded[1] -gt $rest[1]) 'Both edges should expand on entry'
        $left = $shell.TranslatePoint($origin,$dock).X
        $right = $left + $shell.ActualWidth
        if ($count -ne $overflowCount) {
            $follow.Invoke($dock,@([double]($right - 2)))
            Check ($type.GetField('lensIndex',$private).GetValue($dock) -eq $count) 'The right edge should target the final pin or the menu in an empty Dock'
        }
        $points = @($left + 2; $left + 25; $left + 67; ($left + $right) / 2; $right - 28; $right - 2)
        $script:frameResizes = 0
        $watch = [System.Windows.SizeChangedEventHandler]{ $script:frameResizes++ }
        $shell.Add_SizeChanged($watch)
        try {
            foreach ($x in @($points + $points[($points.Length-1)..0])) {
                for ($repeat = 0; $repeat -lt 4; $repeat++) {
                    $follow.Invoke($dock,@([double]$x))
                    $index = $type.GetField('lensIndex',$private).GetValue($dock)
                    $fraction = $type.GetField('lensFraction',$private).GetValue($dock)
                    if ($repeat -eq 0) { $firstIndex = $index; $firstFraction = $fraction }
                    Check ($index -eq $firstIndex -and [Math]::Abs($fraction - $firstFraction) -lt 0.001) 'A stationary pointer changed its lens target'
                    Pump 16
                    $now = @(Ends)
                    Check ([Math]::Abs($shell.Background.Opacity - 0.28) -lt 0.0001) 'Crossing icons changed the glass opacity'
                    Check ($now[0] -eq $expanded[0] -and $now[1] -eq $expanded[1]) 'A screen-space frame edge moved during traversal'
                }
            }
            if ($count -eq $overflowCount) {
                $viewport = $dock.FindName('Viewport')
                $viewport.ScrollToRightEnd()
                Pump 80
                Check ($viewport.HorizontalOffset -gt 0) 'Overflow fixture did not scroll'
                $x = $viewport.TranslatePoint([System.Windows.Point]::new($viewport.ActualWidth - 33,100),$dock).X
                for ($repeat = 0; $repeat -lt 8; $repeat++) {
                    $follow.Invoke($dock,@([double]$x))
                    $fraction = $type.GetField('lensFraction',$private).GetValue($dock)
                    if ($repeat -eq 0) { $firstFraction = $fraction }
                    Check ($type.GetField('lensIndex',$private).GetValue($dock) -eq $count) 'Scrolled last visible pin should magnify'
                    Check ([Math]::Abs($fraction - $firstFraction) -lt 0.001) 'Scrolling to the end destabilized the lens'
                    Pump 18
                }
            }
            Check ($script:frameResizes -eq 0) 'Shell received a resize between pointer entry and exit'
        } finally { $shell.Remove_SizeChanged($watch) }
        Leave
        Pump 320
        $closed = @(Ends)
        Check ([Math]::Abs($shell.Background.Opacity - 0.25) -lt 0.0001) 'Exit should restore the idle glass opacity'
        Check ($rest[0] -eq $closed[0] -and $rest[1] -eq $closed[1]) 'Leaving should restore the original frame'
        Write-Host "PASS $count pins: entry fade, fixed screen edges and opacity, stable targets, exit fade"
        if ($count -eq 4 -and [System.Windows.SystemParameters]::ClientAreaAnimation) {
            $settings.SpeedPercent = 25
            $edgeAt = $type.GetMethod('SlotEdge',$private)
            $first = $dock.FindName('Pins').Children[1]
            $second = $dock.FindName('Pins').Children[2]
            $firstX = ($edgeAt.Invoke($dock,@([int]2,$false)) + $edgeAt.Invoke($dock,@([int]2,$true))) / 2
            $secondX = ($edgeAt.Invoke($dock,@([int]3,$false)) + $edgeAt.Invoke($dock,@([int]3,$true))) / 2
            $follow.Invoke($dock,@([double]$firstX))
            Pump 950
            Check ($first.Magnification -eq 1.6 -and [Math]::Abs($second.Magnification - 1.3) -lt 0.001) 'First hover did not settle'
            $follow.Invoke($dock,@([double]$secondX))
            Pump 110
            Check ($second.Magnification -gt 1.31 -and $second.Magnification -lt 1.55) 'Crossing icons skipped intermediate scales at 0.25x'
            $inFlight = $second.Magnification
            $follow.Invoke($dock,@([double]$firstX))
            Check ([Math]::Abs($second.Magnification - $inFlight) -lt 0.001) 'Changing direction snapped the icon to a target'
            Pump 950
            Check ($first.Magnification -eq 1.6 -and [Math]::Abs($second.Magnification - 1.3) -lt 0.001) 'Reversing direction did not settle'
            Check ($type.GetField('animatingIcons',$private).GetValue($dock).Count -eq 0) 'Settled icons kept the rendering loop active'
            $settings.SpeedPercent = 100
            Leave
            Pump 320
            Write-Host 'PASS slow hover crosses intermediate scales, reverses continuously, and stops rendering when settled'
        }
    }
    if ([System.Windows.SystemParameters]::ClientAreaAnimation) {
        $settings.SpeedPercent = 25
        $follow.Invoke($dock,@([double]($dock.Width / 2)))
        Pump 140
        $partial = $shell.Background.Opacity
        Check ($partial -gt 0.25 -and $partial -lt 0.28) 'Entry should pass through intermediate opacity values'
        Leave
        Check ([Math]::Abs($partial - $shell.Background.Opacity) -lt 0.003) 'Reversing the fade jumped to an endpoint'
        Pump 1100
        Check ([Math]::Abs($shell.Background.Opacity - 0.25) -lt 0.0001) 'Reversed fade did not settle'
        Write-Host 'PASS interrupted fade reverses from its displayed opacity'
    }
    $settings.SpeedPercent = 100
    foreach ($transparency in 0,100) {
        $settings.Transparency = $transparency
        $type.GetMethod('ApplyAppearance',$private).Invoke($dock,@())
        $follow.Invoke($dock,@([double]($dock.Width / 2)))
        Pump 320
        Check ([Math]::Abs($shell.Background.Opacity - (1 - $transparency / 100)) -lt 0.0001) 'Hover changed an opacity endpoint'
        Leave
        Pump 320
    }
    Write-Host 'PASS transparent and opaque slider endpoints'
} finally { $dock.Close() }
