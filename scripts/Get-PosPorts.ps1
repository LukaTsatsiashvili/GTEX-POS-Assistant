#Requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$IncludeDisconnected,
    [switch]$Today,
    [ValidateSet('FirstInstall','LastArrival','Port')]
    [string]$SortBy = 'FirstInstall',
    [switch]$Watch,
    [ValidateRange(1,60)]
    [int]$IntervalSeconds = 3
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($env:OS -ne 'Windows_NT') { throw 'This probe requires Windows.' }
Import-Module PnpDevice -ErrorAction Stop
if ($Watch -and ($Today -or $IncludeDisconnected)) {
    throw '-Watch monitors present devices only; run date/history filters separately.'
}

function Read-DeviceDate([string]$InstanceId, [string]$Key) {
    try {
        $property = Get-PnpDeviceProperty -InstanceId $InstanceId -KeyName $Key -ErrorAction Stop
        if ($null -eq $property.Data) { return $null }
        $date = [datetime]$property.Data
        if ($date.Year -lt 1900) { return $null }
        if ($date.Kind -eq [DateTimeKind]::Utc) { return $date.ToLocalTime() }
        return $date
    } catch {
        return $null
    }
}

function Get-PortIdentity($Device) {
    $path = 'HKLM:\SYSTEM\CurrentControlSet\Enum\' + $Device.InstanceId + '\Device Parameters'
    try {
        $value = Get-ItemPropertyValue -LiteralPath $path -Name PortName -ErrorAction Stop
        if ($value -is [string] -and $value -match '^COM[1-9][0-9]*$') {
            return @{ Name = $value.ToUpperInvariant(); Source = 'Registry' }
        }
        # A real non-COM assignment is not a COM port.
        if ($value) { return $null }
    } catch {
        # Older drivers or restricted keys may only expose a friendly-name hint.
    }
    if ($Device.FriendlyName -match '\((COM[1-9][0-9]*)\)\s*$') {
        return @{ Name = $Matches[1].ToUpperInvariant(); Source = 'FriendlyName hint' }
    }
    return $null
}

function Get-ActivePortNames {
    return @([System.IO.Ports.SerialPort]::GetPortNames() | Sort-Object -Unique)
}

function Get-Snapshot {
    # Enumerate all present devices first so an empty Ports class is not an error.
    $present = @(Get-PnpDevice -PresentOnly | Where-Object Class -eq 'Ports')
    $presentIds = @{}
    foreach ($device in $present) { $presentIds[$device.InstanceId] = $true }
    $active = @(Get-ActivePortNames)
    $devices = $present
    if ($IncludeDisconnected) {
        $devices = @(Get-PnpDevice | Where-Object Class -eq 'Ports')
    }
    foreach ($device in $devices) {
        $identity = Get-PortIdentity $device
        if ($null -eq $identity) { continue }
        $isPresent = $presentIds.ContainsKey($device.InstanceId)
        [pscustomobject]@{
            Port = $identity.Name
            Device = $device.FriendlyName
            Present = $isPresent
            ListedByOS = ($active -contains $identity.Name)
            Status = $device.Status
            FirstInstall = Read-DeviceDate $device.InstanceId 'DEVPKEY_Device_FirstInstallDate'
            LastInstall = Read-DeviceDate $device.InstanceId 'DEVPKEY_Device_InstallDate'
            LastArrival = Read-DeviceDate $device.InstanceId 'DEVPKEY_Device_LastArrivalDate'
            LastRemoval = Read-DeviceDate $device.InstanceId 'DEVPKEY_Device_LastRemovalDate'
            Source = $identity.Source
            InstanceId = $device.InstanceId
        }
    }
}

function Show-Snapshot($Rows) {
    $visible = @($Rows)
    if ($Today) {
        $todayDate = (Get-Date).Date
        $visible = @($visible | Where-Object {
            $null -ne $_.FirstInstall -and $_.FirstInstall.Date -eq $todayDate
        })
    }
    if ($SortBy -eq 'Port') {
        $visible = @($visible | Sort-Object { [long]($_.Port.Substring(3)) })
    } else {
        $visible = @($visible | Sort-Object -Property @{Expression={ $null -ne $_.$SortBy }; Descending=$true}, @{Expression={ $_.$SortBy }; Descending=$true}, Port)
    }
    if ($visible.Count -eq 0) { Write-Host 'No matching COM devices in the Ports class.' }
    else {
        $visible | Format-Table Port, Device, Present, ListedByOS, Status, FirstInstall, LastArrival, Source -AutoSize | Out-Host
    }
    $active = @(Get-ActivePortNames)
    $mapped = @($Rows | Where-Object Present | ForEach-Object Port)
    $unmapped = @($active | Where-Object { $mapped -notcontains $_ })
    if ($unmapped.Count -gt 0) {
        Write-Host ('OS-listed COM ports without a present Ports-class mapping: ' + ($unmapped -join ', '))
    }
    Write-Host ('Rows: ' + $visible.Count + '; OS-listed ports: ' + $active.Count)
}

$previous = @(Get-Snapshot)
Show-Snapshot $previous
if (-not $Watch) { return }

Write-Host 'Watching for changes (polling). Press Ctrl+C to stop.'
while ($true) {
    Start-Sleep -Seconds $IntervalSeconds
    try { $current = @(Get-Snapshot) }
    catch {
        Write-Warning ('Scan failed; previous successful snapshot retained: ' + $_.Exception.Message)
        continue
    }
    $old = @{}
    $new = @{}
    foreach ($row in $previous) { $old[$row.InstanceId + '|' + $row.Port] = $row }
    foreach ($row in $current) { $new[$row.InstanceId + '|' + $row.Port] = $row }
    foreach ($key in $new.Keys) {
        if (-not $old.ContainsKey($key)) {
            Write-Host ('{0:HH:mm:ss}  ADDED     {1}  {2}' -f (Get-Date), $new[$key].Port, $new[$key].Device)
        }
    }
    foreach ($key in $old.Keys) {
        if (-not $new.ContainsKey($key)) {
            Write-Host ('{0:HH:mm:ss}  REMOVED   {1}  {2}' -f (Get-Date), $old[$key].Port, $old[$key].Device)
        }
    }
    $previous = $current
}
