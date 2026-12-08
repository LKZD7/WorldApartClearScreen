param(
    [string]$GameDir = 'D:\Program Files (x86)\Steam\steamapps\common\A1',
    [string]$WorkDir = 'D:\Documents\deepseek-harness\default-workspace\WorldApartClearScreen\agent'
)

$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path (Join-Path $WorkDir 'captures') | Out-Null

Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class AgentWin32
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int cmd);

    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    [DllImport("user32.dll")]
    public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    public const uint LEFTDOWN = 0x0002;
    public const uint LEFTUP = 0x0004;
    public const uint KEYUP = 0x0002;
}
'@

function Write-Status([string]$text) {
    Set-Content -LiteralPath (Join-Path $WorkDir 'status.txt') -Value ("[{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $text) -Encoding UTF8
}

function Get-GameProcess {
    Get-Process -Name WorldApart -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Ensure-Window {
    param($proc)
    for ($i = 0; $i -lt 60; $i++) {
        if ($proc.HasExited) { return $null }
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { return $proc.MainWindowHandle }
        Start-Sleep -Milliseconds 500
    }
    return $null
}

function Save-WindowCapture {
    param([IntPtr]$hwnd, [string]$tag)

    $r = New-Object AgentWin32+RECT
    if (-not [AgentWin32]::GetWindowRect($hwnd, [ref]$r)) { return "GetWindowRect failed" }
    $w = $r.Right - $r.Left
    $h = $r.Bottom - $r.Top
    if ($w -le 0 -or $h -le 0) { return "bad rect $w x $h" }

    $stamp = Get-Date -Format 'HHmmss'
    $base = Join-Path $WorkDir "captures\$tag`_$stamp"
    $result = @()

    try {
        $bmp = New-Object System.Drawing.Bitmap $w, $h
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $hdc = $g.GetHdc()
        $ok = [AgentWin32]::PrintWindow($hwnd, $hdc, 2)
        $g.ReleaseHdc($hdc)
        $g.Dispose()
        $bmp.Save("$base`_pw.png", [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $result += "pw=$ok"
    } catch { $result += "pw-error=$($_.Exception.Message)" }

    try {
        $bmp2 = New-Object System.Drawing.Bitmap $w, $h
        $g2 = [System.Drawing.Graphics]::FromImage($bmp2)
        $g2.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size $w, $h))
        $g2.Dispose()
        $bmp2.Save("$base`_screen.png", [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp2.Dispose()
        $result += "screen=ok"
    } catch { $result += "screen-error=$($_.Exception.Message)" }

    return ("{0} size={1}x{2} rect=({3},{4})" -f ($result -join ' '), $w, $h, $r.Left, $r.Top)
}

function Send-Click([int]$x, [int]$y) {
    [AgentWin32]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 120
    [AgentWin32]::mouse_event([AgentWin32]::LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [AgentWin32]::mouse_event([AgentWin32]::LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
}

function Send-Key([int]$vk) {
    [AgentWin32]::keybd_event([byte]$vk, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [AgentWin32]::keybd_event([byte]$vk, 0, [AgentWin32]::KEYUP, [UIntPtr]::Zero)
}

$proc = Get-Process -Name WorldApart -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) {
    Write-Status 'starting game'
    $proc = Start-Process -FilePath (Join-Path $GameDir 'WorldApart.exe') -WorkingDirectory $GameDir -PassThru
}

$hwnd = Ensure-Window $proc
if ($hwnd -eq $null) {
    Write-Status "no window (exited=$($proc.HasExited))"
    exit 1
}

[AgentWin32]::ShowWindow($hwnd, 9) | Out-Null
[AgentWin32]::SetForegroundWindow($hwnd) | Out-Null
Write-Status ("window ready hwnd={0} pid={1}" -f $hwnd, $proc.Id)

# 等主菜单动画稳定
Start-Sleep -Seconds 15
Write-Status ("initial capture: " + (Save-WindowCapture $hwnd 'menu'))

$cmdFile = Join-Path $WorkDir 'command.txt'
$doneFile = Join-Path $WorkDir 'done.txt'

while ($true) {
    if ($proc.HasExited) {
        Write-Status "game exited code=$($proc.ExitCode)"
        break
    }

    if (Test-Path -LiteralPath $cmdFile) {
        $lines = Get-Content -LiteralPath $cmdFile -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $cmdFile -Force -ErrorAction SilentlyContinue
        $outputs = @()

        foreach ($line in $lines) {
            $line = $line.Trim()
            if ($line -eq '' -or $line.StartsWith('#')) { continue }

            try {
                if ($line -match '^capture\s+(\S+)$') {
                    $outputs += ("capture {0}: {1}" -f $matches[1], (Save-WindowCapture $hwnd $matches[1]))
                }
                elseif ($line -match '^click\s+(-?\d+)\s+(-?\d+)$') {
                    Send-Click ([int]$matches[1]) ([int]$matches[2])
                    $outputs += "click $($matches[1]),$($matches[2])"
                }
                elseif ($line -match '^key\s+(\d+)$') {
                    Send-Key ([int]$matches[1])
                    $outputs += "key $($matches[1])"
                }
                elseif ($line -match '^wait\s+(\d+)$') {
                    Start-Sleep -Milliseconds ([int]$matches[1])
                    $outputs += "wait $($matches[1])"
                }
                elseif ($line -eq 'status') {
                    $outputs += "hwnd=$hwnd exited=$($proc.HasExited)"
                }
                elseif ($line -eq 'stop') {
                    $outputs += 'stopping'
                    Set-Content -LiteralPath $doneFile -Value ($outputs -join "`n") -Encoding UTF8
                    exit 0
                }
                else {
                    $outputs += "unknown: $line"
                }
            }
            catch {
                $outputs += "error on '$line': $($_.Exception.Message)"
            }
        }

        Set-Content -LiteralPath $doneFile -Value ($outputs -join "`n") -Encoding UTF8
        Write-Status ("commands done: " + ($outputs -join '; '))
    }

    Start-Sleep -Milliseconds 500
}
