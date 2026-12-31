param([string]$App)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { Write-Host "res: $_" }
Start-Sleep 3
$data = Join-Path $App 'c0n50le_Data'; New-Item -ItemType Directory -Force $data | Out-Null
$logo = Join-Path $data 'logo.png'
$b = [Drawing.Bitmap]::new(900, 300); $g = [Drawing.Graphics]::FromImage($b)
$g.DrawString('TEST LOGO', [Drawing.Font]::new('Arial', 100, [Drawing.FontStyle]::Bold), [Drawing.Brushes]::Orange, 0, 60); $g.DrawRectangle([Drawing.Pens]::Orange, 0, 0, 899, 299)
$b.Save($logo)
$text = ((1..14 | ForEach-Object { "Sentence number $_ of a long description that tells what happens in this game." }) -join ' ')
function Shot([string]$name, [double]$scale, [bool]$withLogo) {
    @{ installBrowser = $false; offlineTranslation = $false; intro = $false; tourDone = $true; checkUpdates = $false; music = $false; sounds = $false; closeToTray = $false
       showPresets = $false; scanSteam = $false; scanEpic = $false; language = 'en-US'; heroScale = $scale; panelUrl = 'http://localhost:8123/api/webhook/test'
       manual = @(@{ id = 'g1'; name = 'Test Game'; path = 'C:\Windows\System32\notepad.exe'; source = 'manual' })
       art = @{ g1 = @{ description = $text; catalogId = 'launchbox:1'; catalogTitle = 'Test Game'; hasCatalogMedia = $true; mediaVersion = 4; logo = $(if ($withLogo) { $logo } else { '' })
                info = @{ genre = 'Adventure'; year = '2026'; developer = 'Studio'; players = '1'; rating = 'T - Teen'; platform = 'Windows' } } }
    } | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $data 'preferences.json')
    Start-Process (Join-Path $App 'C0n50le.exe'); Start-Sleep 25
    $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $i = [Drawing.Bitmap]::new($s.Width, $s.Height); [Drawing.Graphics]::FromImage($i).CopyFromScreen(0, 0, 0, 0, $i.Size)
    $f = Join-Path $env:RUNNER_TEMP "$name.jpg"
    $c = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
    $p = [Drawing.Imaging.EncoderParameters]::new(1); $p.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]70)
    $i.Save($f, $c, $p)
    $t = [Convert]::ToBase64String([IO.File]::ReadAllBytes($f))
    for ($k = 0; $k -lt $t.Length; $k += 4000) { Write-Host "SHOT:${name}:$($t.Substring($k, [Math]::Min(4000, $t.Length - $k)))" }
    Get-Process C0n50le -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2
}
$server = Start-Job { $l = [Net.HttpListener]::new(); $l.Prefixes.Add('http://localhost:8123/'); $l.Start(); while ($true) { $c = $l.GetContext(); $c.Response.StatusCode = 200; $c.Response.Close() } }
Start-Sleep 3
Shot 'on' 1.0 $true
Stop-Job $server; Remove-Job $server -Force
Shot 'off' 1.3 $false
Get-Content (Join-Path $data 'c0n50le.log') | Select-Object -Last 30
