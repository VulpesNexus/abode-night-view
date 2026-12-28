# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 Vixen420
#
# Abode Night View is free software: you may redistribute it and/or modify it
# under the terms of the GNU General Public License as published by the Free
# Software Foundation, either version 3 of the License, or (at your option) any
# later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
# <https://www.gnu.org/licenses/>, for the full text.

# =============================================================================
#  Abode Night View - produce the distributable binary
# -----------------------------------------------------------------------------
#  One command, from a clean checkout, no IDE:
#
#      .\build-release.ps1
#
#  Produces  dist\AbodeNightView.exe  and nothing else. That single file is the
#  whole distribution: the overlay engine, the Adobe target adapters, the tray
#  application, configurable hotkeys, the diagnostics report, the Adobe probe
#  and the verifier are all inside it. So is the artwork: the application icon
#  as a Win32 resource, and the two notification icons as managed resources.
#
#  Toolchain
#      csc.exe from %WINDIR%\Microsoft.NET\Framework64\v4.0.30319, which is a
#      Windows OS component -- present on every Windows 10 and 11 install. There
#      is nothing to download and no SDK to match versions with.
#
#  Determinism
#      The output is not bit-for-bit reproducible: the C# compiler stamps an
#      MVID and a build timestamp into every assembly. Everything else is fixed
#      by this script -- source list, compiler, flags, architecture, icon,
#      version metadata -- so two builds of the same source differ only in those
#      stamps. The SHA-256 printed at the end is what identifies the binary that
#      was actually shipped; record it with the release.
# =============================================================================

param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = Split-Path -LiteralPath $MyInvocation.MyCommand.Path

Write-Host ""
Write-Host "Abode Night View release build" -ForegroundColor Cyan
Write-Host "==============================" -ForegroundColor Cyan

# 1. Clean, so nothing stale can survive into the artifact.
$dist = Join-Path $root 'dist'
if (Test-Path -LiteralPath $dist) {
    try { Remove-Item -LiteralPath $dist -Recurse -Force -ErrorAction Stop }
    catch {
        # A previously built copy may still be running from dist\, which holds a
        # write lock on it -- and on any earlier copy that was already renamed
        # aside for the same reason. Windows always permits renaming a running
        # exe, so move whatever cannot be deleted out of the way under a name
        # nothing will look for, and let a later build sweep it up once the
        # process holding it has exited.
        #
        # This used to assume the one locked file was called AbodeNightView.exe,
        # and threw on the second release build in a row with a copy running.
        foreach ($item in Get-ChildItem -LiteralPath $dist -File) {
            try { Remove-Item -LiteralPath $item.FullName -Force -ErrorAction Stop }
            catch {
                # Strip any prefix a previous run added, so repeated release
                # builds against one running copy do not grow the name each time.
                $bare  = $item.Name -replace '^locked-[0-9a-f]{8}-', ''
                $aside = 'locked-' + [Guid]::NewGuid().ToString('N').Substring(0,8) + '-' + $bare
                Rename-Item -LiteralPath $item.FullName -NewName $aside
                Write-Host "  ($($item.Name) is locked by a running copy; renamed it aside)" -ForegroundColor Yellow
            }
        }
    }
}

# 2. Delete every generated icon, so the shipped binary cannot carry artwork
#    left over from an earlier edit of a source PNG. build.ps1 regenerates each
#    one it finds missing, from the sources in the repository, which is what
#    makes a clean checkout produce a byte-identical resource.
#
#    Deleted here and regenerated there, rather than regenerated here, so the
#    size ladder for each icon is written down in exactly one place. This block
#    used to repeat "-Sizes 32,48,64,96" next to build.ps1's own copy of the
#    same list, which is a release script quietly overriding the build it is
#    about to run -- and it would have shipped 1.4.0 without the small entries
#    the tray icon needs.
foreach ($generated in 'assets\AbodeNightView.ico',
                       'assets\state-off.ico',
                       'assets\state-on.ico') {
    $g = Join-Path $root $generated
    if (Test-Path -LiteralPath $g) { Remove-Item -LiteralPath $g -Force }
}

# 3. Compile.
& (Join-Path $root 'build.ps1') -Release
if ($LASTEXITCODE -ne 0) { throw "compile failed" }

$exe = Join-Path $dist 'AbodeNightView.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "dist\AbodeNightView.exe was not produced" }

# 4. Prove the artifact runs and reports itself correctly. A release that has
#    never been executed once is not a release.
if (-not $SkipTests) {
    Write-Host ""
    Write-Host "Smoke test" -ForegroundColor Cyan
    $tmp = Join-Path $env:TEMP ("abodenv-smoke-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $tmp | Out-Null
    try {
        Copy-Item -LiteralPath $exe -Destination $tmp
        $app = Join-Path $tmp 'AbodeNightView.exe'

        # Start-Process copies the inherited environment into a case-sensitive
        # dictionary. A host that supplies both PATH and Path therefore makes a
        # release gate fail before the artifact runs. Start the process directly
        # with redirected output instead.
        function Invoke-Artifact([string]$argument) {
            $start = [Diagnostics.ProcessStartInfo]::new()
            $start.FileName = $app
            $start.Arguments = $argument
            $start.UseShellExecute = $false
            $start.RedirectStandardOutput = $true
            $start.RedirectStandardError = $true
            $start.CreateNoWindow = $true
            $process = [Diagnostics.Process]::Start($start)
            $text = $process.StandardOutput.ReadToEnd()
            $error = $process.StandardError.ReadToEnd()
            $process.WaitForExit()
            if ($process.ExitCode -ne 0) {
                throw "$argument exited $($process.ExitCode): $error"
            }
            return $text
        }

        $ver = (Invoke-Artifact '--version').Trim()
        if (-not $ver) { throw "--version produced no output" }
        Write-Host "  $ver" -ForegroundColor DarkGray

        $diag = Invoke-Artifact '--diagnostics'
        foreach ($needle in 'Abode Night View diagnostics', 'DPI awareness applied', 'Monitors',
                            'Rendering', 'Adobe applications') {
            if ($diag -notmatch [regex]::Escape($needle)) { throw "--diagnostics missing '$needle'" }
        }
        Write-Host "  --diagnostics produced a complete report" -ForegroundColor DarkGray

        $probe = Invoke-Artifact '--probe'
        foreach ($needle in 'Adobe InDesign', 'Adobe Illustrator', 'Adobe InCopy',
                            'Adobe Photoshop', 'Adobe Acrobat') {
            if ($probe -notmatch [regex]::Escape($needle)) { throw "--probe missing '$needle'" }
        }
        Write-Host "  --probe reports every supported product" -ForegroundColor DarkGray

        # Portable-first: from a writable folder the binary must choose to keep
        # its settings BESIDE itself, not in AppData. The diagnostic subcommands
        # do not write the file (they are read-only on purpose), so what is
        # checked is the decision, which --diagnostics reports.
        #
        # The directory is compared by identity, not by spelling. %TEMP% can be
        # an 8.3 short path -- on GitHub's hosted Windows runners it is
        # C:\Users\RUNNER~1\AppData\Local\Temp -- while Windows hands a process
        # the long form of its own module path. String-comparing the two is
        # comparing two spellings of one directory, and fails on a machine that
        # is behaving perfectly. A marker file settles it without knowing
        # anything about how either side chose to spell the path.
        $said = ($diag -split "`n" | Where-Object { $_ -match 'settings file' } |
                 Select-Object -First 1)
        if (-not $said) { throw "--diagnostics has no 'settings file' row" }
        $reported = ($said -replace '^\s*settings file\s+', '').Trim()
        if ([IO.Path]::GetFileName($reported) -ne 'AbodeNightView.ini') {
            throw "the settings file is not named AbodeNightView.ini; --diagnostics said '$reported'"
        }

        $marker = 'smoke-' + [Guid]::NewGuid().ToString('N') + '.marker'
        New-Item -ItemType File -Path (Join-Path $tmp $marker) | Out-Null
        # The report writes %USERPROFILE% and %APPDATA% in place of the account's
        # folders, so expand them back before looking for the marker.
        $reportedDir = Split-Path -Parent ([Environment]::ExpandEnvironmentVariables($reported))
        if (-not $reportedDir -or -not (Test-Path -LiteralPath (Join-Path $reportedDir $marker))) {
            # Quote both sides: an assertion that only says "it did not match"
            # cannot be diagnosed from a build log on a machine nobody can
            # reach, which is exactly where this one first failed.
            throw ("settings do not resolve beside the executable" +
                   "`n    the executable is in  $tmp" +
                   "`n    --diagnostics says    $reported")
        }
        if ($diag -notmatch 'settings mode\s+portable') {
            throw "settings did not resolve as portable from a writable folder"
        }
        Write-Host "  settings resolve beside the executable (portable)" -ForegroundColor DarkGray

        # The per-user copy an update starts from has to be named in the report
        # without the account in its path, since the report is what people attach
        # to a public issue; and --portable has to switch it off.
        if ($diag -notmatch 'per-user copy\s+%APPDATA%\\AbodeNightView\\AbodeNightView\.ini') {
            throw "--diagnostics does not name the per-user copy as %APPDATA%\AbodeNightView\AbodeNightView.ini"
        }
        $portable = Invoke-Artifact '--diagnostics --portable'
        if ($portable -notmatch 'per-user copy\s+off \(--portable\)' -or
            $portable -notmatch 'settings mode\s+portable only') {
            throw "--portable did not switch the per-user copy off"
        }
        Write-Host "  the per-user copy is reported, and --portable switches it off" -ForegroundColor DarkGray
    }
    finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}

# 4b. What the binary itself says.
#
# A removed feature is only removed when it is not in the artifact. The menu is
# the one surface with no mechanical test -- it exists only while a human holds
# the mouse still -- so the closest thing to asserting "Greyscale is not in the
# tray menu" is asserting that the string is not in the file. Literals are UTF-16
# in the metadata and can start on an odd byte, so both alignments are searched.
$bytes = [IO.File]::ReadAllBytes($exe)
$text  = [Text.Encoding]::Unicode.GetString($bytes) + "`0" +
         [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)

foreach ($gone in 'Warm  (approximate)', 'Greyscale (experimental)', 'Shader (experimental)',
                  '(experimental)', '--warm=') {
    if ($text.Contains($gone)) { throw "removed feature still present in the binary: '$gone'" }
}
Write-Host "  no removed mode appears in the shipped binary" -ForegroundColor DarkGray

foreach ($needed in 'Abode Night View: [', 'Enabled', 'Disabled',
                    'Vibecoded by Vixen420 in August 2026.') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}
Write-Host "  tray states and the About attribution are present" -ForegroundColor DarkGray

# The default shortcuts were withdrawn in 1.3. Their absence cannot be asserted
# by string search -- Settings.cs still names all four, because a settings file
# written by 1.2 has to be recognized in order to have them removed. What CAN be
# asserted from outside is that the binary tells the user nothing is bound, and
# that the schedule that replaces the toggle-by-hand workflow is in there.
foreach ($needed in 'No shortcut is bound out of the box', 'Abode Night View (Schedule)') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}
Write-Host "  ships with no bound shortcut, and with the schedule" -ForegroundColor DarkGray

# Wording reported as wrong, and its replacement. Both directions,
# because "the new sentence is in there" says nothing about whether the old one
# is still in there beside it, on a code path nobody looked at.
# This script is deliberately pure ASCII. It has no byte-order mark, and
# PowerShell 5.1 reads a BOM-less file in the machine's ANSI codepage -- so an en
# dash typed literally here becomes two mojibake characters, and a "this wording
# is gone" assertion then passes because it is searching for a string that could
# not be in the binary either way. As a code point it means the same thing on
# every machine.
$dash = [string][char]0x2013

foreach ($gone in ('Off ' + $dash + ' switch it on and off yourself'),
                  'can only be known by trying it',
                  'No schedule: the tray item',
                  ($dash + ' no document open'),
                  ($dash + ' unsupported version')) {
    if ($text.Contains($gone)) { throw "superseded wording still in the binary: '$gone'" }
}
foreach ($needed in 'Schedule is currently off.', 'Dimming is set to switch on at ',
                    '<i>Esc</i>', '<i>Backspace</i>', 'By default, nothing is bound.') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}
Write-Host "  the schedule and shortcut wording is the current one" -ForegroundColor DarkGray

# Spacing. The reported fault was a run of spaces in the middle of a line --
# "Photoshop 2026  - no document open", "Strength  (55%)" -- and every one of
# them came from a separator padded by hand at the point of use. The label text
# now comes from TrayState and is asserted by Audit.exe --selftest; what is
# asserted HERE is the shape of what shipped, because a string literal with two
# spaces in it is visible in the artifact whether or not anything calls it.
foreach ($gone in 'Strength  (', 'Schedule  (', 'Targets  (', '%   (k = ', 'Custom...   (',
                  '% dim     white') {
    if ($text.Contains($gone)) { throw "a padded separator is still in the binary: '$gone'" }
}
Write-Host "  no hand-padded separator survives in a label" -ForegroundColor DarkGray

# The strength readout, and the hover text's reason for dimming nothing. Both
# were reported against a shipped binary, so both are asserted
# against the artifact. 'white 255 becomes' is the superseded wording; it is
# checked as plain ASCII because the string it came from carried en dashes and
# the point here is to catch the phrase, not the punctuation around it.
foreach ($gone in 'white 255 becomes',
                  '% dim | 255 (pure white) displays as ',
                  '{0}% dim') {
    if ($text.Contains($gone)) { throw "a superseded strength readout is still in the binary: '$gone'" }
}
foreach ($needed in '{0}% (k = {1:0.00})', '255 (pure white) now displays as {0}.',
                    'nothing to dim') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}
Write-Host "  the strength readout and the hover reasons are the current ones" -ForegroundColor DarkGray

# "No document open" is the Targets menu's per-product note. It stopped being
# one of the hover's reasons, but the hover built that suffix at run time from
# " | " + the reason, so there is no literal here to find the absence of: the
# assertion that the hover has stopped saying it lives in Audit.exe --selftest,
# which can call IdleReason and read null back. What the artifact CAN say is
# that the menu still has the words at all.
if (-not $text.Contains('no document open')) {
    throw "the Targets menu's per-product note is missing from the binary"
}
Write-Host "  the Targets menu can still name an empty document window" -ForegroundColor DarkGray

# The off state says only that it is off. Both formats used to be built by
# substituting "ON"/"OFF" into one composite format string, which is what put a
# strength on a hover for a screen that was not being dimmed. Those two literals
# are the evidence the substitution is gone: while either survives in the
# artifact, something is still assembling a percentage around the state word.
foreach ($gone in 'Abode Night View: [{0}] | {1}%', '[{0}] {1}% (k = {2:0.00})') {
    if ($text.Contains($gone)) {
        throw ("the state word is still being substituted into a format that carries " +
               "a strength, so the off state can still show one: '$gone'")
    }
}
foreach ($needed in 'Abode Night View: [OFF]', 'Abode Night View: [ON] | {0}%', '[ON] {0}% (k = {1:0.00})') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}
Write-Host "  switched off, the hover and the notification carry no strength" -ForegroundColor DarkGray

# What can be dimmed besides the documents: the switches, and what is promised about them.
# All three are off as it comes.
foreach ($needed in 'Also dim', 'Previews in dialogs', 'Navigator panel', 'Page thumbnails', '--previews=on', '--navigator=on', '--thumbnails=on', 'no dialog is looked at') {
    if (-not $text.Contains($needed)) { throw "expected string missing from the binary: '$needed'" }
}

# 4c. Promises that nobody would notice being broken.
#
# First, what the program can ask Windows for at all: the functions it imports, read
# back out of the artifact. That number is in docs\safety.md.
$imports = 'dwmapi DwmGetWindowAttribute DwmIsCompositionEnabled',
           'gdi32 BitBlt CreateCompatibleDC CreateDIBSection DeleteDC DeleteObject GdiFlush SelectObject',
           'kernel32 AllocConsole AttachConsole GetCurrentThreadId GetModuleHandleW MoveFileExW',
           'ntdll RtlGetVersion',
           'shcore GetDpiForMonitor SetProcessDpiAwareness',
           'shell32 Shell_NotifyIconW',
           ('user32 AttachThreadInput ClientToScreen EnumChildWindows EnumDisplayMonitors EnumWindows FindWindowEx ' +
            'GetAncestor GetClassNameW GetClientRect GetDC GetDpiForSystem GetDpiForWindow GetForegroundWindow ' +
            'GetKeyboardLayout GetLayeredWindowAttributes GetMonitorInfoW GetParent GetSystemMetrics GetUpdateRect ' +
            'GetWindow GetWindowLong GetWindowLongPtrW GetWindowRect GetWindowTextW GetWindowThreadProcessId ' +
            'IsHungAppWindow IsIconic IsWindow IsWindowEnabled IsWindowVisible LoadImageW MapVirtualKeyExW ' +
            'MonitorFromPoint MonitorFromWindow RegisterHotKey ReleaseDC SetForegroundWindow SetLayeredWindowAttributes ' +
            'SetProcessDPIAware SetProcessDpiAwarenessContext SetWinEventHook SetWindowDisplayAffinity SetWindowLongPtrW ' +
            'SetWindowPos ShowWindow ToUnicodeEx UnhookWinEvent UnregisterHotKey WindowFromPoint') |
           ForEach-Object { $dll, $names = $_ -split ' '; $names | ForEach-Object { "$dll $_" } }
$every = [Reflection.BindingFlags]'Public, NonPublic, Static, Instance, DeclaredOnly'
$found = [Reflection.Assembly]::Load($bytes).GetTypes() | ForEach-Object { $_.GetMethods($every) } |
         Where-Object { $_.Attributes -band [Reflection.MethodAttributes]::PinvokeImpl } |
         ForEach-Object {
             $import = [Runtime.InteropServices.DllImportAttribute]($_.GetCustomAttributes([Runtime.InteropServices.DllImportAttribute], $false)[0])
             '{0} {1}' -f ($import.Value.ToLowerInvariant() -replace '\.dll$', ''), $import.EntryPoint
         } | Sort-Object -Unique
$changed = Compare-Object $imports $found
if ($changed) {
    throw ("the program imports other functions than the known ones: " +
           (($changed | ForEach-Object { $(if ($_.SideIndicator -eq '=>') { 'new: ' } else { 'gone: ' }) + $_.InputObject }) -join ', '))
}
$safetyText = [IO.File]::ReadAllText((Join-Path $root 'docs\safety.md'))
if (-not $safetyText.Contains("The whole Win32 surface is $($found.Count) imports")) { throw "docs\safety.md does not say that the program imports $($found.Count) functions" }
Write-Host "  it imports $($found.Count) functions of Windows, all of them known, as docs\safety.md says" -ForegroundColor DarkGray

# What is read, what is left alone, and what a report contains is said in many places. More
# than once, a sentence was corrected in one of them and stayed as it was in another. None of
# these is true any more. tools\package.ps1 asks the same of the README.txt in the ZIP.
$pages = @('README.md', 'FEASIBILITY.md', 'src\Diagnostics.cs' | ForEach-Object { Get-Item -LiteralPath (Join-Path $root $_) }) +
         @('docs', 'measurements', '.github' | ForEach-Object { Get-ChildItem -LiteralPath (Join-Path $root $_) -Recurse -File } |
           Where-Object { '.md', '.yml' -contains $_.Extension })
foreach ($page in $pages) {
    $said = [regex]::Replace([IO.File]::ReadAllText($page.FullName), '[\s/#]+', ' ')
    foreach ($old in 'open Photoshop dialog', 'window rectangles alone', 'to open, place, and save files', 'thumbnails are found by their place',
                     'other than the application frames', "anything other than the target application's frame",
                     'Left alone in these four', 'The two do not differ in any of them', 'which is the same there', 'Photoshop is the exception: with') {
        if ($said.Contains($old)) { throw "$($page.Name) still says '$old', which is not true any more" }
    }
}
Write-Host "  what it reads is said in the same way in $($pages.Count) texts" -ForegroundColor DarkGray

# Then the source. The program sends no message to anybody's window. Only two files look
# at pixels: DialogPicture.cs copies the picture of one dialog, and Verify_Overlay.cs
# photographs the screen for --verify, --baseline, or --shot.
#
# All of this compares text. It does not say that the program keeps its promises, which
# is for Audit.exe to try. It says that the places they depend on are as they were when
# that was last done, and that there is no other way in. Whoever changes one of them on
# purpose has to change it here as well.
$devOnly = 'Audit.cs', 'AuditPreviews.cs', 'Harness.cs', 'MadeUpDialogs.cs', 'SelfTest.cs',
           'TestTarget.cs', 'ProtoA_HwndInspector.cs', 'Transfer_Curve.cs', 'VerifyMain.cs'
$source = @{}
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs') {
    if ($devOnly -contains $file.Name) { continue }
    $source[$file.Name] = [regex]::Replace([IO.File]::ReadAllText($file.FullName).Replace("`r`n", "`n"), '(?m)^\s*//.*\n', '')
}

# Every line of these files that matches has to be one of those given, and each of those
# has to be there once.
function Assert-Lines([string]$pattern, [string[]]$known, [string]$broken, [string[]]$files = $source.Keys) {
    $lines = @($files | ForEach-Object { $source[$_] -split "`n" } | Where-Object { $_ -cmatch $pattern } | ForEach-Object { $_.Trim() })
    $changed = Compare-Object @($known) $lines -CaseSensitive
    if ($changed) { throw ("$broken`n    " + (($changed | ForEach-Object { $(if ($_.SideIndicator -eq '=>') { 'new:  ' } else { 'gone: ' }) + $_.InputObject }) -join "`n    ")) }
}
# This has to be in the file, once. Spaces and line breaks count as one space.
function Assert-Text([string]$file, [string]$text, [string]$broken) {
    $squeezed = [regex]::Replace($source[$file], '\s+', ' ')
    if ([regex]::Matches($squeezed, [regex]::Escape($text)).Count -ne 1) { throw "$broken`n    $file does not say once: $text" }
}

# A function can be imported under another name, as LoadImage is, so its own name counts
# in quotation marks as well.
Assert-Lines '\b(SendMessage|PostMessage|PostThreadMessage|SendNotifyMessage|PrintWindow|SendInput|WM_GETOBJECT|AccessibleObjectFrom|AutomationElement)' @() `
             'the shipped source sends a message to a window'
$looks = '(GetDC|GetDCEx|GetWindowDC|CreateDC|CreateIC|BitBlt|StretchBlt|MaskBlt|PlgBlt|TransparentBlt|AlphaBlend|GetPixel|GetDIBits)[AW]?|' +
         'CopyFromScreen|FromHwnd\w*|FromHdc\w*|DrawToBitmap|GetDelegateForFunctionPointer'
Assert-Lines "\b($looks)\s*\(|`"($looks)`"" @() 'pixels are looked at outside DialogPicture.cs and Verify_Overlay.cs' `
             @($source.Keys | Where-Object { 'DialogPicture.cs', 'Verify_Overlay.cs' -notcontains $_ })

# Who may ask for a look, and when: PreviewWatch.cs, at a dialog that somebody has
# switched this on for and that its application has painted. And the photographs of the
# screen are commands of their own.
$off = 'something besides the documents is dimmed, or looked at, without being asked for'
Assert-Text 'ProductPrefs.cs' 'public static bool DimPreviews { get { return Config.Bool(PreviewsKey, false); } }' $off
Assert-Text 'ProductPrefs.cs' 'public static bool DimNavigator { get { return Config.Bool(NavigatorKey, false); } }' $off
Assert-Text 'ProductPrefs.cs' 'public static bool DimThumbnails { get { return Config.Bool(ThumbnailsKey, false); } }' $off
Assert-Lines '\b_dim(Previews|Navigator|Thumbnails)\s*=[^=]|\b(ref|out)\s+_dim(Previews|Navigator|Thumbnails)\b' @(
    '_dimPreviews = on;', '_dimNavigator = on;', '_dimThumbnails = on;', '_dimPreviews = ProductPrefs.DimPreviews;', '_dimNavigator = ProductPrefs.DimNavigator;',
    '_dimThumbnails = ProductPrefs.DimThumbnails;', 'else if (a.StartsWith("--thumbnails=")) _dimThumbnails = Config.Switch(a.Substring(13)) == true;',
    'else if (a.StartsWith("--previews=")) _dimPreviews = Config.Switch(a.Substring(11)) == true;',
    'else if (a.StartsWith("--navigator=")) _dimNavigator = Config.Switch(a.Substring(12)) == true;') $off
Assert-Lines '\bSet(Previews|Navigator|Thumbnails)\s*\(' @('private void SetPreviews(bool on)', 'private void SetNavigator(bool on)', 'private void SetThumbnails(bool on)',
    'previews.Click += delegate { SetPreviews(!_dimPreviews); };', 'navigator.Click += delegate { SetNavigator(!_dimNavigator); };',
    'thumbnails.Click += delegate { SetThumbnails(!_dimThumbnails); };') $off
Assert-Lines '\bAddThumbnails\s*\(' @('if (_dimThumbnails) AddThumbnails(wanted, wantedVp);',
    'private void AddThumbnails(List<KeyValuePair<FrameTrack, Native.RECT>> wanted, List<IntPtr> ids)') $off
Assert-Lines '\b_previews\.(Opened|Follow)\s*\(' @('if (dialog != null) { _previews.Opened(dialog); Sync(false); return; }',
    'if (dialogs == null) _previews.Clear(); else _previews.Follow(dialogs);') $off
Assert-Text 'AbodeNightView.cs' 'private DetectedDialog DialogOf(IntPtr hwnd) { if (!_enabled || !_dimPreviews) return null;' $off
Assert-Text 'AbodeNightView.cs' 'DetectedDialog dialog = DialogOf(hwnd); if (dialog != null) { _previews.Opened(dialog);' $off
Assert-Text 'AbodeNightView.cs' 'var dialogs = _dimPreviews ? new List<DetectedDialog>() : null;' $off
Assert-Lines '\bVerify\.' @('return Leave(Verify.Run(argv));') 'the screen is photographed without being asked to'
Assert-Text 'AbodeNightView.cs' 'if (Has(argv, "--verify") || Has(argv, "--watch") || Has(argv, "--baseline")) { EnsureConsole(); return Leave(Verify.Run(argv)); }' 'the screen is photographed without being asked to'

$early = 'a dialog is looked at that is to be left alone, or before its application says that it has painted it'
Assert-Lines '\bDialogPicture\.Read\b' @('string failure = DialogPicture.Read(h, pid, product, w, height, leftOut, only, px);') $early
Assert-Text 'PreviewWatch.cs' ('if (d.Quiet < 2) { if (IsToBePainted(d)) d.Quiet = 0; else if (d.Quiet == 0) { d.Quiet = 1; d.QuietAt = now; } ' +
    'else if (!d.PaintedAt.HasValue || unchecked(now - d.QuietAt) >= ResizedMs) d.Quiet = 2; if (d.Quiet < 2) { if (d.Quiet == 1) d.DueAt = now; ' +
    'd.Note.Found = new PreviewReading { Failure = "its program has yet to paint it, so it is not looked at" }; d.Note.Last = DateTime.Now; return changed; } d.PaintedAt = now; d.Proven = false; }') $early
Assert-Text 'PreviewWatch.cs' ('const int around = PreviewFinder.Around; List<Native.RECT> proof = PreviewFinder.PlacesOfProof(controls, w, height, dpi), ' +
    'near = d.Places.ConvertAll(p => { p.Left -= around; p.Top -= around; p.Right += around; p.Bottom += around; return p; }); near.AddRange(proof); ' +
    'var steps = new List<List<Native.RECT>> { d.Places.Count == 0 ? null : near }; ' +
    'if (isNew && !d.Proven) steps.Insert(0, proof);') $early
Assert-Text 'PreviewWatch.cs' 'if (d.Track.Adapter.HasPreviewWindows) return "its previews are windows, so there is nothing to look for";' $early
Assert-Lines '\bHasPreviewWindows\b' @('public virtual bool HasPreviewWindows { get { return false; } }', 'public override bool HasPreviewWindows { get { return true; } }',
    'if (d.Track.Adapter.HasPreviewWindows) return "its previews are windows, so there is nothing to look for";') $early
Assert-Lines '\bProven\s*=[^=]' @('d.Proven = false;', 'if (found.Failure == null) d.Proven = true;') $early
Assert-Lines '\bQuiet\s*(=[^=]|\+\+|\+=)' @('if (d.Covers.Resize(client.W, client.H, Environment.TickCount)) { d.Touched = true; d.Quiet = 0; }',
    'if (d.PartlyAway && OnDisplay(Native.ClientRectOnScreen(h)) == null) { d.PartlyAway = false; d.Quiet = 0; d.DueAt = now; }',
    'if (d.PartlyAway && !client.Same(d.Client)) d.Quiet = 0;', 'if (d.Covers.Resize(client.W, client.H, now)) d.Quiet = 0;',
    'if (IsToBePainted(d)) d.Quiet = 0;', 'else if (d.Quiet == 0) { d.Quiet = 1; d.QuietAt = now; }',
    'else if (!d.PaintedAt.HasValue || unchecked(now - d.QuietAt) >= ResizedMs) d.Quiet = 2;') $early
Assert-Text 'PreviewWatch.cs' 'private const int ResizedMs = 300;' $early
Assert-Text 'PreviewWatch.cs' 'if (d.Alone != null) return d.Alone + ", which is left alone on purpose";' $early
Assert-Text 'Targets.cs' '{ return cls.StartsWith("CR", StringComparison.Ordinal) ? "Camera Raw" : null; }' $early
Assert-Text 'Targets.cs' 'public override bool HasOnlyViews(string dialogClass) { return dialogClass == "PSFilter_WindowClass"; }' $early
Assert-Text 'Targets.cs' 'return cls == Standard && inside == Drover &&' $early
Assert-Text 'Targets.cs' ('return cls == Standard && inside.Class == "Edit" && !at.IsEmpty && at.Left >= 0 && at.Top >= 0 && at.Bottom <= h && ' +
    '5 * at.Right <= w && (4 * at.Bottom <= h || 4 * at.Top >= 3 * h);') $early
Assert-Text 'Targets.cs' ('List<DialogControl> inside = Native.Descendants(h).FindAll(Native.IsWindowVisible).ConvertAll(c => DialogControl.Of(c, client)); ' +
    'if (!t.IsDialogOf(cls, style, client.W, client.H, dpi, display.rcWork, inside, c => Native.GetParent(c.Window) == h)) return null;') $early
Assert-Lines '\bIsDialogOf\s*\(' @('if (!t.IsDialogOf(cls, style, client.W, client.H, dpi, display.rcWork, inside, c => Native.GetParent(c.Window) == h)) return null;',
    'public virtual bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)',
    'public override bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)',
    'return base.IsDialogOf(cls, style, w, h, dpi, room, inside, directly) &&',
    'public override bool IsDialogOf(string cls, uint style, int w, int h, int dpi, Native.RECT room, List<DialogControl> inside, Predicate<DialogControl> directly)',
    '{ return base.IsDialogOf(cls, style, w, h, dpi, room, inside, directly) || (style & Native.WS_SYSMENU) == 0 && Photoshop.IsDialogOf(cls, style, w, h, dpi, room, inside, directly); }') $early
Assert-Text 'Targets.cs' ('return inside.Exists(c => directly(c) && IsDialogBy(cls, style, w, h, dpi, room, c.Class, c.Rect)) && ' +
    'inside.Exists(c => IsToldBy(cls, w, h, dpi, c));') $early
# New Document of InDesign and Illustrator, which shows somebody's files, can be resized, and
# has a system menu. Of those that can be, only the one that is known by its size and by its
# text field is looked at, and none that has a system menu, whatever its size is.
Assert-Text 'Targets.cs' '{ return inside == Drover && at.Left == 0 && at.Top == 0 && at.Right == w && at.Bottom == h; }' $early
Assert-Text 'Targets.cs' '(KnownDialogs.Length == 0 || HasKnownPreviews(cls, style) || PlacesIn(cls, style, w, h, inside).Count > 0);' $early
Assert-Text 'Targets.cs' ('public bool HasKnownPreviews(string dialogClass, uint style) ' +
    '{ return KnownDialogs.Length > 0 && IsCommon(dialogClass) && (style & (Native.WS_THICKFRAME | Native.WS_SYSMENU)) == 0; }') $early
Assert-Text 'Targets.cs' 'if (IsCommon(dialogClass) && (style & Native.WS_SYSMENU) == 0) foreach (KnownDialog d in KnownDialogs)' $early
Assert-Text 'Targets.cs' 'if (!asWide || Math.Abs(d.H * k - h) >= 1 || d.Sizable != sizable || sizable && !d.HasField(inside, k)) continue;' $early
Assert-Text 'Targets.cs' 'return !f.IsEmpty && inside.Exists(c => c.Class == "Edit" && Math.Abs(c.Rect.Left - f.Left * k) <= 2 && Math.Abs(c.Rect.Top - f.Top * k) <= 2 &&' $early
Assert-Lines '\bAsDialog\s*\(' @('DetectedDialog d = AsDialog(h, cls, pid, t, open != null && open(h));',
    'public static DetectedDialog AsDialog(IntPtr h, string cls, uint pid, AdobeTarget t, bool open = false)', 'if (AsDialog(h, cls, pid, t) != null) continue;',
    'DetectedDialog d = TargetRegistry.AsDialog(hwnd, Native.ClassOf(hwnd), pid, f.Adapter);') $early
Assert-Text 'AbodeNightView.cs' 'TargetRegistry.Discover(ActiveAdapters(), dialogs, _dimNavigator ? _panelWindows : null, _previews.IsOpen);' $early

# What it reads: the dialog it is given, and in that, not a pixel of a window that is not
# known to be painted, because Windows can hand out what the screen shows there. The copy
# goes around those, and is given up if another one has appeared before or after it.
$wider = 'DialogPicture.cs reads something else than the painted parts of the dialog it is given'
$picture = @('DialogPicture.cs')
Assert-Lines '\bGetDC\b' @('[DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);', 'IntPtr from = GetDC(dialog);') $wider $picture
Assert-Lines '\bBitBlt\b|\bSRCCOPY\b' @('[DllImport("gdi32.dll", SetLastError = true)] private static extern bool BitBlt(',
    'private const uint SRCCOPY = 0x00CC0020, BLACKNESS = 0x00000042;',
    'if (!r.IsEmpty && !BitBlt(to, r.Left, r.Top, r.W, r.H, from, r.Left, r.Top, SRCCOPY))',
    'BitBlt(to, 0, 0, w, h, IntPtr.Zero, 0, 0, BLACKNESS);      // leave nothing in freed memory') $wider $picture
Assert-Text 'DialogPicture.cs' ('foreach (Native.RECT piece in Around(w, h, leftOut)) foreach (Native.RECT place in only) { ' +
    'Native.RECT r = Common(piece, place); if (!r.IsEmpty && !BitBlt(') $wider
Assert-Text 'DialogPicture.cs' 'default: if (c.Class == painted) continue; c.LeftOut = true; break;' $wider
if ([regex]::Matches($source['DialogPicture.cs'], 'if \(!IsAsBefore\(dialog, product, w, h, leftOut\)\) return ').Count -ne 2) { throw $wider }

# And what becomes of it. It is in an array and a bitmap, and what the search has written
# down about it is in its notes. All three are overwritten, the array goes to the finder
# and to nobody else, and of the three files that handle it, none writes anything
# anywhere or reads a title.
$kept = 'the picture of a dialog, or what was written down about it, goes elsewhere or is not overwritten after the search'
Assert-Lines '\b_?px\b' @('private int[] _px;', 'if (!_looking) _px = null;', 'int[] px = _px;',
    'if (_px == null || _px.Length < w * height) _px = new int[Math.Max(FewestPixels, w * height)];',
    'string failure = DialogPicture.Read(h, pid, product, w, height, leftOut, only, px);',
    ': PreviewFinder.Find(px, w, height, controls, dpi, isNew, onDisplay, odd, only == proof, known);',
    'finally { Array.Clear(px, 0, w * height); }                // the picture has done its work, and the finder has cleaned up') $kept @('PreviewWatch.cs')
Assert-Lines '\b(px|bits)\b' @('IntPtr dc, ref BITMAPINFOHEADER head, uint usage, out IntPtr bits, IntPtr section, uint offset);',
    'List<Native.RECT> only, int[] px)', 'IntPtr bits;', 'bitmap = CreateDIBSection(to, ref head, 0, out bits, IntPtr.Zero, 0);',
    'Marshal.Copy(bits, px, 0, w * h);') $kept $picture
Assert-Lines '\w\.\w+\s*\([^;]*\bpx\b' @() $kept @('Previews.cs')
Assert-Text 'Previews.cs' ('var notes = new Notes(); try { return Find(px, w, h, InPicture(controls, w, h), dpi, isNew, onDisplay, odd, onlyProof, known, notes); } ' +
    'finally { notes.Overwrite(); }') $kept
Assert-Lines '\bnew Notes\b' @('var notes = new Notes();') $kept
Assert-Lines '\b(File|\w*Stream|\w*Writer|MemoryMapped\w*|Bitmap|Clipboard|\w*Socket|Web\w*|Tcp\w*|Http\w*|TitleOf|GetWindowText\w*)\b' @() `
             'what has to do with the picture of a dialog can write or send something, or reads a title' @('DialogPicture.cs', 'PreviewWatch.cs', 'Previews.cs')
Write-Host "  the source sends no message to a window, and has one call that looks at a dialog and one that photographs the screen" -ForegroundColor DarkGray
Write-Host "  the first is behind the switch, which is off as it comes, and behind the wait for the paint; the second is a command" -ForegroundColor DarkGray
Write-Host "  what is read goes to the finder alone and is overwritten (all of this by comparing text; Audit.exe tries it)" -ForegroundColor DarkGray

# 4d. License and provenance.
#
# The GPL asks a program to be able to show its notice. Shipping a binary that
# cannot is not a cosmetic miss, and the About box is the only place it is said,
# so the three paragraphs are checked in the artifact rather than in the source.
foreach ($needed in 'is free software: you can redistribute it',
                    'either version 3 of the License',
                    'WITHOUT ANY WARRANTY',
                    'FITNESS FOR A PARTICULAR PURPOSE',
                    'You should have received a copy of the GNU General Public License',
                    'https://www.gnu.org/licenses/',
                    'https://github.com/VulpesNexus',
                    'https://github.com/VulpesNexus/abode-night-view') {
    if (-not $text.Contains($needed)) { throw "license or provenance missing from the binary: '$needed'" }
}
Write-Host "  the GPL notice and both repository links are in the About box" -ForegroundColor DarkGray

$license = Join-Path $root 'LICENSE'
if (-not (Test-Path -LiteralPath $license)) { throw "LICENSE is missing from the repository root" }
$licenseText = Get-Content -LiteralPath $license -Raw
if (-not ($licenseText.Contains('GNU GENERAL PUBLIC LICENSE') -and
          $licenseText.Contains('Version 3, 29 June 2007'))) {
    throw "LICENSE is not the GPL version 3 text"
}
Write-Host ("  LICENSE is the full GPLv3 text ({0:N0} bytes)" -f (Get-Item -LiteralPath $license).Length) -ForegroundColor DarkGray

# Icon.ToBitmap() cannot read a PNG-compressed .ico entry: it walks the payload
# as a DIB and returns noise. Every entry in this project's icons is PNG (see
# tools\make-icon.ps1), so a single call to it is a scrambled picture somewhere
# in the user interface -- which is exactly how it got into the About box and
# stayed there. Grep, because the failure is silent and looks like a rendering
# glitch rather than like a bug.
$offenders = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
             Select-String -Pattern '\.ToBitmap\(' -SimpleMatch:$false |
             Where-Object { $_.Line -notmatch '^\s*//' }
if ($offenders) {
    throw ("Icon.ToBitmap() cannot render this project's PNG icons; use Graphics.DrawIcon: " +
           ($offenders | ForEach-Object { "{0}:{1}" -f $_.Filename, $_.LineNumber }) -join ', ')
}
Write-Host "  no icon is drawn through Icon.ToBitmap()" -ForegroundColor DarkGray

# The state artwork, which is now what the tray icon is made of as well as the
# balloon. A -resource: flag quietly dropped from the build produces a binary
# that works and shows the wrong picture, which is exactly the class of fault a
# smoke test exists for. Managed resource NAMES are stored in the metadata as
# UTF-8, so they are searched in the byte stream as ASCII -- where the UTF-16
# string literals in the code cannot be mistaken for them.
$ascii = [Text.Encoding]::ASCII.GetString($bytes)
foreach ($res in 'state-off.ico', 'state-on.ico') {
    if (-not $ascii.Contains($res)) { throw "state artwork missing from the binary: '$res'" }
}
Write-Host "  both state icons are embedded" -ForegroundColor DarkGray

# ...and that they carry an entry the notification area can use. Embedding the
# resource is not enough: the sizes inside it are chosen by build.ps1, and an
# .ico whose smallest entry is 32 px is a tray icon the shell has to halve.
# Read back out of the generated containers rather than trusted from the list
# that generated them.
foreach ($container in 'assets\state-off.ico', 'assets\state-on.ico') {
    $raw = [IO.File]::ReadAllBytes((Join-Path $root $container))
    $count = [BitConverter]::ToUInt16($raw, 4)
    $widths = @()
    for ($i = 0; $i -lt $count; $i++) {
        $w = $raw[6 + $i * 16]
        $widths += $(if ($w -eq 0) { 256 } else { [int]$w })
    }
    foreach ($needed in 16, 20, 24, 32) {
        if ($widths -notcontains $needed) {
            throw ("$container has no ${needed}px entry, so the notification area " +
                   "would be shown a scaled icon (it carries " + ($widths -join ',') + ")")
        }
    }
}
Write-Host "  both carry 16/20/24/32 px for the notification area" -ForegroundColor DarkGray

# 5. Describe exactly what was produced.
$item = Get-Item -LiteralPath $exe
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$vi   = $item.VersionInfo

Write-Host ""
Write-Host "Artifact" -ForegroundColor Cyan
Write-Host ("  path          {0}" -f $item.FullName)
Write-Host ("  size          {0:N0} bytes" -f $item.Length)
Write-Host ("  product       {0} {1}" -f $vi.ProductName, $vi.ProductVersion)
Write-Host ("  file version  {0}" -f $vi.FileVersion)
Write-Host ("  architecture  x64 (see docs/internals.md: Architecture)")
Write-Host ("  runtime       .NET Framework 4.x - an in-box Windows component, nothing to install")
Write-Host ("  privileges    runs as the invoking user; no manifest requests elevation")
Write-Host ("  targets       InDesign, Illustrator, InCopy, Photoshop, Acrobat")
Write-Host ("  sha256        {0}" -f $hash)
Write-Host ""
Write-Host "Hand dist\AbodeNightView.exe to a tester. It needs no other file." -ForegroundColor Green
Write-Host "SmartScreen will warn on first run because the binary is unsigned - see README." -ForegroundColor DarkGray
