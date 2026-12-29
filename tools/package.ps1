# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 Vixen420
#
# =============================================================================
#  Abode Night View - assemble dist\Abode Night View <version>\ and its .zip
# -----------------------------------------------------------------------------
#      .\build-release.ps1        produces dist\AbodeNightView.exe
#      .\tools\package.ps1        wraps that same binary with its license, its
#                                 changelog and its manual
#
#  In that order. Step 1 of build-release.ps1 empties dist\, so packaging first
#  is packaging into a folder that is about to be deleted. This script never
#  compiles anything: the binary is not bit-for-bit reproducible (the C#
#  compiler stamps an MVID and a timestamp into every assembly), so the file
#  that ships in the zip has to be the same file that ships on its own, not a
#  rebuild of the same source.
#
#  Why there are two release assets rather than one. The .exe is still the whole
#  distribution and still what most people should download; nothing here changes
#  that, and the About box carries the GPL notice on its own. What a bare binary
#  cannot do is travel with a copy of the license, which is what the GPL asks of
#  anyone conveying object code, and what the other three repositories here have
#  always done -- Subgroup ships LICENSE and LICENSE-EXCEPTION.txt, CSPS ships
#  LICENSE.txt and LICENSE-clip_to_psd.txt. The zip is where LICENSE, the
#  changelog and the manual go, for the reader who wants them.
#
#  Nothing is assembled by hand: every file the zip carries is either a tracked
#  file copied verbatim or the README.txt written below. That is the property
#  that stops a shipped document drifting from the repository without anything
#  noticing -- the failure Subgroup's tools\package.ps1 was written to make
#  impossible, and this is the same script for this repository.
#
#  This file is deliberately pure ASCII and carries no byte-order mark, for the
#  reason build-release.ps1 gives about itself: PowerShell 5.1 reads a BOM-less
#  file in the machine's ANSI codepage, so a dash typed literally here would
#  reach README.txt as mojibake. Any character that has to be real in the
#  README is built from its code point.
# =============================================================================

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$REPO = 'https://github.com/VulpesNexus/abode-night-view'

$dash   = [string][char]0x2014      # em dash
$utf8   = New-Object System.Text.UTF8Encoding($false)

Write-Host ""
Write-Host "Abode Night View package" -ForegroundColor Cyan
Write-Host "========================" -ForegroundColor Cyan

# 1. Version, and the one failure this script exists to make impossible:
#    packaging a binary from an earlier version because the rebuild was
#    forgotten. src\AssemblyInfo.cs is where the version is written down; the
#    exe in dist\ is what will actually ship. They have to agree.
$info = Get-Content -LiteralPath (Join-Path $root 'src\AssemblyInfo.cs') -Raw
if ($info -notmatch 'AssemblyFileVersion\("(\d+\.\d+\.\d+)(?:\.\d+)?"\)') {
    throw "src\AssemblyInfo.cs carries no AssemblyFileVersion"
}
$version = $Matches[1]

$exe = Join-Path $root 'dist\AbodeNightView.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    throw "no binary at dist\AbodeNightView.exe -- run .\build-release.ps1 first"
}
$built = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
if ($built -notmatch "^$([regex]::Escape($version))(\.\d+)?$") {
    throw ("dist\AbodeNightView.exe is $built but src\AssemblyInfo.cs says " +
           "$version. Rebuild before packaging.")
}
Write-Host ("  version       {0}, and the binary in dist\ agrees" -f $version)

# GitHub releases have always named the direct-download asset by version. Keep
# the build output unversioned for the smoke checks, then make the release copy
# here, after the version check has established that the bytes are the right
# ones. The ZIP below deliberately continues to contain the ordinary portable
# filename, AbodeNightView.exe.
$releaseExe = Join-Path $root "dist\AbodeNightView-$version.exe"
Copy-Item -LiteralPath $exe -Destination $releaseExe -Force

# 2. What ships beside it.
#
#    The manual and the changelog; not the research. FEASIBILITY.md, the design
#    notes, the internals, and the development notes are archaeology -- they are
#    why the program is the way it is, which is a question for the repository
#    and not for the folder somebody just unzipped. docs\compatibility.md is
#    left out for a duller reason: products.jpg is 277 KB and would nearly
#    double the package for one picture.
#
#    README.md does not ship either. It opens with a CI build badge and an
#    <img> pointing into docs\, both of which are holes in an extracted folder;
#    the README.txt written below says the same things in the form a text file
#    can keep. CSPS's build-release.ps1 generates its README.txt for the same
#    reason.
$FILES = @(
    'LICENSE',
    'CHANGELOG.md',
    'docs\usage.md',
    'docs\about.png',
    'docs\schedule.png',
    'docs\shortcuts.png',
    'docs\strength.png'
)

# Every one of them is tracked. A package assembled from whatever happened to be
# on disk is a package that can ship something nobody reviewed.
Push-Location -LiteralPath $root
try { $tracked = @(& git ls-files) } finally { Pop-Location }
if ($LASTEXITCODE -ne 0) { throw "git ls-files failed" }
$trackedSet = @{}
foreach ($t in $tracked) { $trackedSet[$t.Replace('/', '\')] = $true }
foreach ($f in $FILES) {
    if (-not $trackedSet.ContainsKey($f)) { throw "$f is not tracked by git" }
}

# 3. Stage.
$stage = Join-Path $root "dist\Abode Night View $version"
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $stage 'docs') -Force | Out-Null

Copy-Item -LiteralPath $exe -Destination (Join-Path $stage 'AbodeNightView.exe')
foreach ($f in $FILES) {
    Copy-Item -LiteralPath (Join-Path $root $f) -Destination (Join-Path $stage $f) -Force
}

# 4. Links that leave the package.
#
#    usage.md points at the design notes twice and CHANGELOG.md points at
#    FEASIBILITY.md, neither of which ships. A relative link to a file that is
#    not there is a dead end with no browser to say so, so it is rewritten to
#    the repository at this tag -- the document as it was for this version,
#    rather than as it is now.
#
#    An <img> is not rewritten. A blob URL serves an HTML page rather than an
#    image, and a reader with no network gets nothing either way, so a picture
#    that is not in the package is a packaging mistake and is thrown for.
$rewrote = 0
foreach ($page in (Get-ChildItem -LiteralPath $stage -Recurse -Filter '*.md')) {
    $text = [IO.File]::ReadAllText($page.FullName)
    $rel  = $page.FullName.Substring($stage.Length + 1)
    $sub  = if ($rel -like '*\*') { (Split-Path $rel -Parent).Replace('\', '/') + '/' } else { '' }
    $dir  = Split-Path -Parent $page.FullName

    foreach ($m in ([regex]::Matches($text, '<img[^>]*\ssrc="([^"]+)"'))) {
        $src = $m.Groups[1].Value
        if ($src -match '^(?:https?:|data:)') { continue }
        if (-not (Test-Path -LiteralPath (Join-Path $dir $src))) {
            throw ("$rel shows <img src=""$src"">, which is not in the package. " +
                   "Add it to `$FILES or the page ships with a hole in it.")
        }
    }

    # Back to front, so an earlier rewrite cannot move a later offset.
    $links = @([regex]::Matches($text, '\]\(([^)\s]+)\)'))
    for ($i = $links.Count - 1; $i -ge 0; $i--) {
        $m = $links[$i]
        $target = $m.Groups[1].Value
        if ($target -match '^(?:https?:|mailto:|#)') { continue }
        $file = ($target -split '#')[0]
        if ($file -and (Test-Path -LiteralPath (Join-Path $dir $file))) { continue }
        $url  = "$REPO/blob/v$version/$sub$target"
        $text = $text.Substring(0, $m.Index) + "]($url)" +
                $text.Substring($m.Index + $m.Length)
        $rewrote++
    }
    [IO.File]::WriteAllText($page.FullName, $text, $utf8)
}
Write-Host ("  links         {0} rewritten to the repository at v{1}" -f $rewrote, $version)

# 5. README.txt. Written here rather than copied, so it carries the version and
#    can say the one thing the repository's own README cannot: which of these
#    files you actually need.
$readme = @"
Abode Night View $version
$('=' * ("Abode Night View $version").Length)

    A display-only dimmer for the document viewport in Adobe's desktop
    applications, for late-night sessions.

    Please turn it off before print preparation or color proofing.


WHAT IT IS
    It parks a black, click-through, layered window over each Adobe document
    canvas and lets the Windows compositor multiply it down. The panels, the
    menus, the toolbars, and everything else on the desktop are untouched $dash
    one overlay per visible document viewport, not per application. Some other
    places can be dimmed as well, if you switch that on: the previews in
    dialogs, the page in the Navigator panel of Photoshop and Illustrator, and
    the page thumbnails in Acrobat.

    It never modifies a document. It reads window geometry and paints its own
    windows. It does not open, script, message, hook, or inject into any Adobe
    application, and nothing it does can reach a saved file or an export.

    As it comes, it looks at nothing that another program has drawn. Only with
    "Previews in dialogs" switched on does it look at the picture of an open
    dialog of a ticked product (never in Acrobat), to find the preview in it: in
    memory only, and nothing of it is kept, written, or sent. The Navigator and
    the page thumbnails are dimmed by their place, without a look.

    Targets: InDesign, Illustrator, InCopy, Photoshop, and Acrobat.


WHAT TO COPY
    AbodeNightView.exe, on its own. Everything else in this folder is
    documentation. There is no installer and nothing to register: put the
    executable wherever you like and run it.


WHAT IT NEEDS
    Nothing to download. .NET Framework 4.x is an in-box component of every
    Windows 10 and 11 install. Administrator rights are not required, and no
    Adobe application has to be configured, scripted, or restarted.

    The binary is unsigned, so SmartScreen warns on first run:
    More info > Run anyway.


HOW TO USE IT
    AbodeNightView.exe        start it; a certain fish appears in the tray
    tray > Enabled            on and off
    tray > Strength           how far down the page goes
    tray > Schedule           on and off by the clock, on a range you set
    tray > Targets            which applications are dimmed
    tray > Region             how much of each window the overlay covers
    tray > Also dim           "Previews in dialogs", "Navigator panel", and
                              "Page thumbnails", all off as it comes
    tray > Shortcuts          bind your own; nothing is bound out of the box

    AbodeNightView.exe --diagnostics    what this build is, and what it sees
    AbodeNightView.exe --probe          which Adobe applications are running
    AbodeNightView.exe --version        one line
    AbodeNightView.exe --help           everything else

    No keyboard shortcut is bound out of the box, on purpose: a global hotkey
    is taken from every program on the machine, not just from Adobe. The
    editor in tray > Shortcuts tells you what each combination would cost you
    on your own keyboard layout.

    Settings live in AbodeNightView.ini beside the executable, so the folder is
    portable. If that folder is not writable they go to
    %APPDATA%\AbodeNightView\ instead, rather than silently losing changes.

    UPDATING: every change is also copied to
    %APPDATA%\AbodeNightView\AbodeNightView.ini, and a new version with no
    AbodeNightView.ini of its own starts from that copy. Unzipping a new
    version into a folder of its own therefore keeps your settings. Coming
    from 1.4.3 or earlier, which kept no copy, unzip the new version next to
    the old one and it starts from the old folder's settings. Start it with
    --portable to keep everything in this folder instead.

    The manual is docs\usage.md, and the release history is CHANGELOG.md.


LICENSE
    Free software under the GNU General Public License, version 3 or later,
    with ABSOLUTELY NO WARRANTY. The full text is in LICENSE beside this file,
    and the About box states the notice without opening anything.

    Source: $REPO
"@
# The menu it describes has to be the one in the program. It named an item once that had
# been taken out in the meantime.
$bytes = [IO.File]::ReadAllBytes($exe)
$strings = [Text.Encoding]::Unicode.GetString($bytes) + "`0" + [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
$items = @([regex]::Matches($readme, '(?m)^    tray > (\S+(?: \S+)*)') | ForEach-Object { $_.Groups[1].Value })
$also = 'Previews in dialogs', 'Navigator panel', 'Page thumbnails'
foreach ($item in $items + $also) {
    if (-not $strings.Contains($item)) { throw "README.txt names '$item' in the tray menu, which is not in the program" }
}
# And it has to say what is looked at, in which products. Line breaks count as spaces.
$squeezed = [regex]::Replace($readme, '\s+', ' ')
foreach ($needed in @('Also dim', 'all off as it comes', 'the page thumbnails in Acrobat', 'the picture of an open dialog of a ticked product (never in Acrobat)') + $also) {
    if (-not $squeezed.Contains($needed)) { throw "README.txt does not say '$needed'" }
}
foreach ($old in 'Photoshop dialog', 'both in Photoshop', 'places in Photoshop') {
    if ($squeezed.Contains($old)) { throw "README.txt still says '$old', but it is not only Photoshop's dialogs that are looked at" }
}

[IO.File]::WriteAllText((Join-Path $stage 'README.txt'),
                        (($readme + "`n") -replace "`r?`n", "`r`n"), $utf8)

# 6. Zip.
$zip = Join-Path $root "dist\AbodeNightView-$version.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal

# 7. Say exactly what was produced.
Write-Host ""
Write-Host "Contents" -ForegroundColor Cyan
foreach ($item in (Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName)) {
    Write-Host ("  {0,9:N0}  {1}" -f $item.Length,
                $item.FullName.Substring($stage.Length + 1))
}
Write-Host ""
Write-Host "Artifact" -ForegroundColor Cyan
Write-Host ("  {0}" -f $stage)
Write-Host ("  {0}  {1:N0} bytes" -f (Split-Path $zip -Leaf), (Get-Item -LiteralPath $zip).Length)
Write-Host ("  exe sha256 {0}" -f (Get-FileHash -LiteralPath $releaseExe).Hash)
Write-Host ("  zip sha256 {0}" -f (Get-FileHash -LiteralPath $zip).Hash)
Write-Host ""
Write-Host ("Attach BOTH to the tag: AbodeNightView-$version.exe first, then " +
            "AbodeNightView-$version.zip.") -ForegroundColor Green
Write-Host ("The .exe stays the headline download; the zip is for the reader " +
            "who wants the license and the manual.") -ForegroundColor DarkGray
