@echo off
set "SCRIPT=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$c=[IO.File]::ReadAllText($env:SCRIPT); $i=$c.IndexOf('#PSSTART'+'#'); iex $c.Substring($i)"
pause
exit /b
#PSSTART#
$dir  = Split-Path -Parent $env:SCRIPT
$file = Join-Path $dir 'NewEnglishProcess.xlsx'

if (-not (Test-Path -LiteralPath $file)) {
    Write-Host "NewEnglishProcess.xlsx was not found in: $dir"
    Write-Host "Put checkpercentage.bat in the same folder as the file."
    return
}

Add-Type -AssemblyName System.IO.Compression
# Open with shared access so it still works if the file is open in Excel
$fs  = [IO.File]::Open($file, 'Open', 'Read', 'ReadWrite')
$zip = New-Object IO.Compression.ZipArchive($fs, [IO.Compression.ZipArchiveMode]::Read)

function Read-XmlEntry($entry) {
    $sr = New-Object IO.StreamReader($entry.Open(), [Text.Encoding]::UTF8)
    $xml = New-Object Xml.XmlDocument
    $xml.PreserveWhitespace = $true
    $xml.LoadXml($sr.ReadToEnd())
    $sr.Close()
    return $xml
}

# Shared strings table
$shared = New-Object System.Collections.Generic.List[string]
$ssEntry = $zip.GetEntry('xl/sharedStrings.xml')
if ($ssEntry) {
    $ssDoc = Read-XmlEntry $ssEntry
    foreach ($si in $ssDoc.GetElementsByTagName('si')) {
        $nodes = $si.SelectNodes(".//*[local-name()='t'][not(ancestor::*[local-name()='rPh'])]")
        $sb = New-Object Text.StringBuilder
        foreach ($t in $nodes) { [void]$sb.Append($t.InnerText) }
        $shared.Add($sb.ToString())
    }
}

# First worksheet
$sheetEntry = $zip.GetEntry('xl/worksheets/sheet1.xml')
if (-not $sheetEntry) {
    $sheetEntry = $zip.Entries | Where-Object { $_.FullName -match '^xl/worksheets/sheet\d+\.xml$' } | Select-Object -First 1
}
$sheet = Read-XmlEntry $sheetEntry

$colA = @{}
$colB = @{}
foreach ($c in $sheet.GetElementsByTagName('c')) {
    $ref = $c.GetAttribute('r')
    if ($ref -notmatch '^([A-Z]+)(\d+)$') { continue }
    $col = $Matches[1]
    $row = [int]$Matches[2]
    if ($col -ne 'A' -and $col -ne 'B') { continue }

    $type = $c.GetAttribute('t')
    $val = $null
    if ($type -eq 'inlineStr') {
        $sb = New-Object Text.StringBuilder
        foreach ($t in $c.SelectNodes(".//*[local-name()='t']")) { [void]$sb.Append($t.InnerText) }
        $val = $sb.ToString()
    } else {
        $v = $c.SelectSingleNode("*[local-name()='v']")
        if ($v) {
            if ($type -eq 's') { $val = $shared[[int]$v.InnerText] } else { $val = $v.InnerText }
        }
    }
    if ($col -eq 'A') { $colA[$row] = $val } else { $colB[$row] = $val }
}
$zip.Dispose(); $fs.Dispose()

$totalLines = 0; $convLines = 0
$totalChars = 0; $convChars = 0

foreach ($row in $colA.Keys) {
    if ($row -eq 1) { continue }                      # header row
    $old = $colA[$row]
    if ([string]::IsNullOrEmpty($old)) { continue }   # no old English text
    $len = $old.Length                                # weight = old English characters only
    $totalLines++; $totalChars += $len
    $new = $colB[$row]
    # Converted = the NewEnglish cell has text, even if the wording is unchanged
    if (-not [string]::IsNullOrWhiteSpace($new)) { $convLines++; $convChars += $len }
}

if ($totalChars -eq 0) { Write-Host "No old English text found."; return }

$pctChars = 100.0 * $convChars / $totalChars
$pctLines = 100.0 * $convLines / $totalLines

Write-Host ("{0:N2}%" -f $pctChars)
