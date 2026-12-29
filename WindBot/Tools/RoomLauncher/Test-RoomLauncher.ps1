# Windows PowerShell 5.1, STA. Exercise WPF and the real client against a
# temporary loopback peer. No game installation, live room or duel is used.
param([ValidateSet("Debug", "Release")][string] $Configuration = "Release")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$base = Join-Path $PSScriptRoot "bin\$Configuration"
# In this standalone test process, resolve the native SQLite library from
# the application directory, just as when starting WindBotRoom.exe.
[AppDomain]::CurrentDomain.SetData("APPBASE", $base)
[void][Reflection.Assembly]::LoadFrom("$base\WindBot.exe")
[void][Reflection.Assembly]::LoadFrom("$base\WindBotRoom.exe")
$window = [WindBot.RoomLauncher.RoomWindow]::new()
$dispatcher = $window.Dispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))

function Get-Field([string] $name) {
    return $window.FindName($name)
}

function Invoke-Click($control) {
    if (!$control.IsEnabled) { throw "Disabled control $($control.Name)" }
    $control.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
}

function Test-Roster {
    foreach ($bot in (Get-Field Bots).Items) {
        if (!$bot.Name -or $bot.Name.Length -gt 19 -or
            ![WindBot.Game.AI.DecksManager]::HasDeck($bot.Deck) -or
            !(Test-Path -LiteralPath "$base/Decks/$($bot.FileName).ydk") -or
            !(Test-Path -LiteralPath "$base/Dialogs/$($bot.Dialog).json")) {
            throw "Invalid registration or missing files for $($bot.Title)"
        }
    }
    Write-Host "Checked $((Get-Field Bots).Items.Count) entries."
}

function Wait-Until([scriptblock] $condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::ApplicationIdle)
        if (& $condition) { return }
        Start-Sleep -Milliseconds 15
    } while ($clock.Elapsed.TotalSeconds -lt 12)
    throw "Timeout waiting for $condition. Status was $((Get-Field Status).Text)"
}

function Read-Packet([IO.BinaryReader] $reader, [byte] $id) {
    $packet = $reader.ReadBytes($reader.ReadUInt16())
    if ($packet[0] -ne $id) { throw "Expected $id, got $($packet[0])" }
    return ,$packet
}

function Connect-Bot([string] $query, [string] $name, [string] $deck) {
    (Get-Field Search).Text = $query
    if ((Get-Field Chosen).Text -ne $name) { throw "Search failed for $query" }
    Invoke-Click (Get-Field Join)
    Wait-Until { $listener.Pending() }
    $peer = $listener.AcceptTcpClient()
    $peer.ReceiveTimeout = 4000
    $stream = $peer.GetStream()
    $reader = [IO.BinaryReader]::new($stream)
    [void](Read-Packet $reader 0x17)
    $info = Read-Packet $reader 0x10
    $join = Read-Packet $reader 0x12
    if ([Text.Encoding]::Unicode.GetString($info, 1, 40).TrimEnd([char]0) -ne $name -or
        [BitConverter]::ToUInt16($join, 1) -ne 0x1362 -or
        [Text.Encoding]::Unicode.GetString($join, 9, 40).TrimEnd([char]0) -cne $password) {
        throw 'Incorrect join request'
    }
    if (!$deck) {
        [byte[]] $reject = 9,0,2,1,0,0,0,1,0,0,0
        $stream.Write($reject, 0, $reject.Length)
        Wait-Until { (Get-Field Status).Text -match 'Join rejected' }
        $peer.Dispose()
        return
    }

    # Room acknowledgement, then assignment to the second seat.
    [byte[]] $reply = 8,0,0x12,0,0,0,0,0,0,5, 2,0,0x13,1
    $stream.Write($reply, 0, $reply.Length)
    $update = Read-Packet $reader 2
    $ids = for ($offset = 9; $offset -lt $update.Length; $offset += 4) {
        [BitConverter]::ToInt32($update, $offset)
    }
    $expected = Get-Content -LiteralPath "$base\Decks\$deck.ydk" | Where-Object { $_ -match '^\d+$' }
    if (($ids -join ',') -ne ($expected -join ',')) { throw "Wrong cards in $deck" }
    $next = $reader.ReadBytes($reader.ReadUInt16())
    if ($next[0] -eq 0x16) { $next = Read-Packet $reader 0x22 } # optional welcome
    if ($next[0] -ne 0x22) { throw "Missing ready request for $name" }
    Wait-Until { (Get-Field Sessions).Children[0].Children[1].Text -eq 'In room' }
    if ((Get-Field Join).IsEnabled -or (Get-Field Formats).IsEnabled) { throw 'Duplicate or mixed format allowed' }
    Write-Host "$name passed join, card list and ready checks."
    return $peer
}

$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$peers = @()
try {
    $listener.Start()
    Test-Roster
    (Get-Field Search).Text = 'noSuchBot'
    if ((Get-Field Join).IsEnabled) { throw 'Join enabled with an empty selection' }
    (Get-Field Search).Clear()
    (Get-Field Port).Text = '65536'
    Invoke-Click (Get-Field Join)
    if ((Get-Field Status).Text -notmatch '65535') { throw 'Invalid port accepted' }
    (Get-Field Port).Text = $listener.LocalEndpoint.Port.ToString()
    (Get-Field Password).Password = '12345678901234567890'
    Invoke-Click (Get-Field Join)
    if ((Get-Field Status).Text -notmatch '19') { throw 'Long password accepted' }
    $password = 'a = "b" & ' + [char]0x2605
    (Get-Field Password).Password = $password
    $peers += Connect-Bot 'thecrimsonking' 'The Crimson King' 'AI_TheCrimsonKing'
    $peers += Connect-Bot 'gate guard' 'Gate Guardian' 'AI_GateGuardian'
    Invoke-Click (Get-Field Sessions).Children[0].Children[0]
    Wait-Until { (Get-Field Sessions).Children.Count -eq 1 }
    if ((Get-Field Sessions).Children[0].Children[2].Text -ne 'The Crimson King') { throw 'Wrong bot left' }
    $peers[0].Dispose()
    Wait-Until { (Get-Field Formats).IsEnabled }
    Connect-Bot 'EXOD' 'Millennium EXOD' ''
    $peers += Connect-Bot 'EXOD' 'Millennium EXOD' 'AI_MillenniumEXOD'
    [byte[]] $finish = 1,0,0x15,1,0,0x16
    $peers[-1].GetStream().Write($finish, 0, $finish.Length)
    Wait-Until { (Get-Field Status).Text -match 'Duel finished' }
    (Get-Field Search).Clear()
    (Get-Field Rush).IsChecked = $true
    Invoke-Click (Get-Field Rush)
    Test-Roster
    $peers += Connect-Bot 'Excutie' 'Excutie' 'AI_Excutie'
    $peers[-1].Dispose()
    Wait-Until { (Get-Field Formats).IsEnabled }
    Write-Host 'PASS validation, simultaneous clients, disconnect, rejection and format switch.'
}
finally {
    foreach ($peer in $peers) { $peer.Dispose() }
    $listener.Stop()
}
