// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View - settings file
// ----------------------------------------------------------------------------
//  Portable first: the .ini lives next to the executable so the whole thing is
//  one folder you can copy to a USB stick. If that folder is not writable --
//  Program Files, a network share, a read-only download -- it falls back to
//  %APPDATA%\AbodeNightView\ rather than silently losing every setting change.
//
//  That AppData file is also the per-user copy. Every save writes it beside the
//  file next to the executable, and every launch brings it up to date, so a copy
//  with no settings file of its own -- a new version unzipped into a folder of
//  its own, a download run from wherever the browser put it -- starts from the
//  settings the user already had instead of from defaults. A file beside the
//  executable always wins over it. --portable switches the copy off: nothing is
//  read from or written to AppData, which is how the audit harness runs, so its
//  sandboxed copy neither inherits nor overwrites the settings the user is
//  living with.
//
//  Every write goes to a temporary file that is flushed to the disk and then
//  renamed over the target, so on NTFS a crash or a power cut leaves the old
//  file or the new one, never a truncated or zero-filled one that loads as
//  defaults. When another program holds the file open, the rename is refused.
//  Most are through in a moment, so the write waits for that before it falls
//  back to weaker routes; WriteReplacing says which, and --diagnostics reports
//  it. If none is possible, DeferredSave tries the whole save again later. A
//  launch that cannot read the settings it should
//  start from saves nothing at all, so the defaults it runs with never replace
//  them. See LoadFailed.
//
//  1.4.3 and earlier wrote no per-user copy. A first launch on a machine that
//  has never had one looks for an earlier version's file in release-named
//  folders next to this copy; see PreviousVersionNearby.
//
//  The file is deliberately trivial (key=value, one per line) and every read is
//  defensive. A corrupted or hand-edited file must degrade to defaults, never
//  to a crash and never to a state the user cannot get out of: an out-of-range
//  strength, for instance, used to be written straight through to the alpha and
//  could produce a fully opaque black rectangle over the canvas.
//
//  Keys are namespaced so the file can grow without ambiguity:
//
//      schema=3                     bumped when a key changes MEANING
//      enabled / strength / mode    global
//      previews=1|0                 dim the preview pictures in dialogs
//      navigator=1|0                dim the page in the Navigator panel
//      thumbnails=1|0               dim small pages in Acrobat
//      schedule=1|0                 switch on and off by the clock
//      schedule.from / schedule.to  HH:mm, and the range may cross midnight
//      target.<product>=1|0         which products get an overlay
//      region.<product>=canvas|...  what is dimmed inside each one
//      hotkey.<action>=              empty: nothing bound. No defaults ship.
//
//  Unknown keys are preserved verbatim. Load() reads every line into the map
//  and Save() writes the whole map back, so a settings file written by a newer
//  version survives a round trip through an older one instead of being silently
//  truncated to the keys that version happened to know about.
//
//  Migration
//      Night View 1.0 stored NightView.ini with an InDesign-only "target=" key
//      whose values were region names. That file is imported once, in place,
//      and the original is left alone so downgrading is still possible.
//
//      Schema 3 withdrew the default shortcuts. Those were Ctrl+Alt+<key>,
//      which IS AltGr on every layout that has one, so a user on a German or
//      French keyboard was silently losing four characters for as long as the
//      utility ran. A file written by schema 2 or earlier therefore has those
//      exact four lines removed -- and only those exact four. A combination the
//      user typed in themselves was a choice and is left alone; a combination
//      they never touched was never a choice at all.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class Config
{
    public const string FileName = "AbodeNightView.ini";
    public const string LegacyFileName = "NightView.ini";
    public const string FolderName = "AbodeNightView";
    public const string LegacyFolderName = "NightView";
    public const int Schema = 3;

    private const string Header = "# Abode Night View settings. Delete this file to return to defaults.";
    private const string HeaderWithUserCopy =
        "# Abode Night View settings. To return to defaults, delete this file and " +
        "%APPDATA%\\AbodeNightView\\AbodeNightView.ini.";
    private const string UserCopyHeader =
        "# Abode Night View per-user settings. A copy of Abode Night View with no " +
        "AbodeNightView.ini beside it starts from these.";

    private static string _path;
    private static string _userPath;
    private static bool _userPathChosen;
    private static readonly Dictionary<string, string> _values =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public static bool LastSaveOk = true;
    public static string LastSaveError;

    /// <summary>Why the per-user copy was not written on the last attempt, or null.</summary>
    public static string LastUserCopyError;

    /// <summary>Another program had the per-user copy open, and the last change is not in it. Only then
    /// is it worth another try: a folder that is out of reach stays so for longer.</summary>
    private static bool _userCopyInUse;

    /// <summary>Is there nothing left to save? If not, <see cref="DeferredSave"/> tries it again.
    /// What could not be read at launch is not written over, however often that is tried.</summary>
    public static bool Saved { get { return LoadFailed || LastSaveOk && !_userCopyInUse; } }

    /// <summary>Set when the last save could not rename the settings file into place
    /// and had to take a route a power cut can interrupt: which route, and why. For
    /// --diagnostics; <see cref="LastUserCopyFallback"/> is the same for the copy.</summary>
    public static string LastWriteFallback;

    public static string LastUserCopyFallback;

    /// <summary>True when settings are stored beside the exe rather than in AppData.</summary>
    public static bool Portable { get; private set; }

    /// <summary>
    /// --portable: settings stay beside the executable even where that folder is
    /// read-only (the saves then fail, and say so), and the per-user copy is
    /// neither read nor written. Set from the command line before anything reads
    /// <see cref="Path"/>.
    /// </summary>
    public static bool PortableOnly;

    /// <summary>Set when a Night View 1.0 file was imported, for --diagnostics.</summary>
    public static string MigratedFrom;

    /// <summary>Set when a copy with no settings file of its own started from the
    /// per-user copy, or from an earlier version next to it, for --diagnostics and
    /// the startup notification.</summary>
    public static string SeededFrom;

    /// <summary>How many withdrawn default shortcuts this load removed, so the
    /// user can be told once why a key they were used to has stopped working.
    /// Silence would be the one unacceptable outcome here.</summary>
    public static int DroppedHotkeys;

    public static string Path
    {
        get { if (_path == null) _path = ChoosePath(); return _path; }
    }

    /// <summary>
    /// The per-user copy, %APPDATA%\AbodeNightView\AbodeNightView.ini, or null
    /// under --portable. It is the settings file itself when the executable's
    /// folder was not writable; <see cref="UserCopy"/> is null in that case.
    /// </summary>
    public static string UserPath
    {
        get
        {
            if (!_userPathChosen) { _userPath = ChooseUserPath(); _userPathChosen = true; }
            return _userPath;
        }
    }

    /// <summary>The per-user copy when it is a file of its own, otherwise null.</summary>
    public static string UserCopy
    {
        get
        {
            string user = UserPath;
            if (user == null) return null;
            try
            {
                if (string.Equals(System.IO.Path.GetFullPath(user), System.IO.Path.GetFullPath(Path),
                                  StringComparison.OrdinalIgnoreCase)) return null;
            }
            catch { return null; }
            return user;
        }
    }

    /// <summary>Whether the folder that holds the per-user copy's own folder -- the
    /// real AppData, normally -- is there to be read. It always is on a local
    /// profile; a redirected one can be offline.</summary>
    private static bool UserFolderReachable()
    {
        try
        {
            return Directory.Exists(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(UserCopy)));
        }
        catch { return false; }
    }

    /// <summary>Point the settings at a specific file. Used by the self-test so it
    /// can exercise the real loader against deliberately corrupted input without
    /// touching the settings the user is living with -- which is also why the
    /// per-user copy is switched off.</summary>
    public static void UseFile(string path) { UseFiles(path, null); }

    /// <summary>Point the settings file and the per-user copy at specific files, so
    /// the self-test can exercise the copy without going near the real one.</summary>
    public static void UseFiles(string path, string userPath)
    {
        _path = path;
        _userPath = userPath;
        _userPathChosen = true;
        MigratedFrom = null;
        SeededFrom = null;
    }

    /// <summary>Text as it can be shown in a report somebody may post: the AppData
    /// folder, which names the account, is written as %APPDATA% wherever it
    /// appears -- in a path, or inside an exception message that quotes one.</summary>
    public static string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        // AppData first: it is inside the profile, and the longer, more specific
        // name is the one a reader recognizes.
        text = Replace(text, AppDataDir(), "%APPDATA%");
        string profile = null;
        try { profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } catch { }
        return Replace(text, profile, "%USERPROFILE%");
    }

    private static string Replace(string text, string folder, string token)
    {
        if (string.IsNullOrEmpty(folder)) return text;
        folder = folder.TrimEnd('\\');
        if (folder.Length == 0) return text;
        var sb = new StringBuilder();
        int from = 0, at, search = 0;
        while ((at = text.IndexOf(folder, search, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            int end = at + folder.Length;
            // Only where the folder name ends: a profile named "bob" must not turn
            // the folder of a profile named "bobby" into %USERPROFILE%by.
            if (end < text.Length && "\\/'\"".IndexOf(text[end]) < 0) { search = at + 1; continue; }
            sb.Append(text, from, at - from).Append(token);
            from = search = end;
        }
        return sb.Append(text, from, text.Length - from).ToString();
    }

    // ------------------------------------------------------------ location

    private static string ExeDir()
    {
        try
        {
            string loc = typeof(Config).Assembly.Location;
            string dir = System.IO.Path.GetDirectoryName(loc);
            if (!string.IsNullOrEmpty(dir)) return dir;
        }
        catch { }
        return AppDomain.CurrentDomain.BaseDirectory ?? ".";
    }

    private static bool Writable(string dir)
    {
        try
        {
            string probe = System.IO.Path.Combine(dir, ".abodenv-write-probe.tmp");
            using (var fs = new FileStream(probe, FileMode.Create, FileAccess.Write,
                                           FileShare.None, 8, FileOptions.DeleteOnClose))
                fs.WriteByte(0);
            return true;
        }
        catch { return false; }
    }

    private static string AppDataDir()
    {
        try { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); }
        catch { return null; }
    }

    private static string ChooseUserPath()
    {
        if (PortableOnly) return null;
        // An empty folder path would make this a RELATIVE path, and the copy
        // would land in whatever the working directory happened to be.
        string appdata = AppDataDir();
        if (string.IsNullOrEmpty(appdata)) return null;
        try { return System.IO.Path.Combine(appdata, FolderName, FileName); }
        catch { return null; }
    }

    private static string ChoosePath()
    {
        string exeDir = ExeDir();
        string beside = System.IO.Path.Combine(exeDir, FileName);
        string besideOld = System.IO.Path.Combine(exeDir, LegacyFileName);

        // --portable means this folder and nothing else. A read-only folder then
        // fails its saves and reports it, rather than writing to AppData.
        if (PortableOnly) { Portable = true; return beside; }

        // An existing file next to the exe wins, so an established portable
        // install keeps working even if the folder later becomes read-only --
        // we would still read it, and only saves would fail (reported, not hidden).
        if (File.Exists(beside) || File.Exists(besideOld) || Writable(exeDir))
        { Portable = true; return beside; }

        try
        {
            string dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);
            Directory.CreateDirectory(dir);
            Portable = false;
            return System.IO.Path.Combine(dir, FileName);
        }
        catch
        {
            Portable = true;
            return beside;      // hopeless, but Save() reports the failure rather than throwing
        }
    }

    /// <summary>
    /// Where a Night View 1.0 file would be, given where we decided to store ours.
    /// Both the portable and the AppData location are checked, because a user could
    /// have been running 1.0 from Program Files (AppData) and 1.1 from a folder
    /// they can write (portable), or the other way round.
    /// </summary>
    internal static string LegacyBeside()
    {
        try
        {
            string dir = System.IO.Path.GetDirectoryName(Path);
            return string.IsNullOrEmpty(dir) ? null : System.IO.Path.Combine(dir, LegacyFileName);
        }
        catch { return null; }
    }

    /// <summary>
    /// The settings file of an earlier version unpacked next to this one, for the
    /// first launch on a machine that has never had a per-user copy -- which is
    /// every machine that only ever ran 1.4.3 or earlier, because those never
    /// wrote one.
    ///
    /// Only folders named the way a release names them are looked in, and only
    /// near this copy, so nothing else on the disk is read. A release lands in
    /// one of two shapes -- the zip's own folder, dragged out or extracted "here",
    /// or that folder inside the wrapper Explorer's Extract All adds -- and the
    /// old and new versions need not have landed in the same shape:
    ///
    ///   X\Abode Night View 1.4.3\                       dragged out
    ///   X\AbodeNightView-1.4.3\Abode Night View 1.4.3\  Extract All
    ///   X\Abode Night View 1.5.0\                       this copy, either shape
    ///   X\AbodeNightView-1.5.0\Abode Night View 1.5.0\
    ///
    /// So the search starts from this copy's parent folder, and also from the
    /// folder above it when the parent is a release-named wrapper. From each, it
    /// looks at the folder itself, its release-named children, and theirs. That
    /// also finds a new version unpacked inside the old one's folder.
    ///
    /// A download of the bare executable needs none of this: the next one lands
    /// in the same folder and finds the file beside it. The most recently written
    /// file wins.
    ///
    /// Not done at all under --portable, when the per-user copy is not in use (the
    /// self-test's UseFile, a settings file that is itself the per-user copy), or
    /// once the per-user copy's folder exists. That last one is what lets a person
    /// return to defaults by deleting both settings files: the folder stays, and
    /// an old version's file next door does not come back.
    /// </summary>
    internal static string PreviousVersionNearby()
    {
        if (PortableOnly) return null;
        string user = UserCopy;
        if (user == null) return null;
        try
        {
            if (Directory.Exists(System.IO.Path.GetDirectoryName(user))) return null;

            var self = new DirectoryInfo(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path)));
            DirectoryInfo parent = self.Parent;
            if (parent == null) return null;

            var starts = new List<DirectoryInfo> { parent };
            if (IsReleaseFolderName(parent.Name) && parent.Parent != null) starts.Add(parent.Parent);

            var found = new List<FileInfo>();
            foreach (DirectoryInfo start in starts)
            {
                if (IsReleaseFolderName(start.Name)) ConsiderRelease(start, self, found);
                foreach (DirectoryInfo child in ReleaseFolders(start))
                {
                    ConsiderRelease(child, self, found);
                    foreach (DirectoryInfo grandchild in ReleaseFolders(child))
                        ConsiderRelease(grandchild, self, found);
                }
            }

            FileInfo newest = null;
            foreach (FileInfo f in found)
                if (newest == null || f.LastWriteTimeUtc > newest.LastWriteTimeUtc) newest = f;
            return newest == null ? null : newest.FullName;
        }
        catch { return null; }
    }

    private static bool IsReleaseFolderName(string name)
    {
        return name.StartsWith("Abode Night View", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("AbodeNightView", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<DirectoryInfo> ReleaseFolders(DirectoryInfo under)
    {
        var list = new List<DirectoryInfo>();
        try
        {
            // The pattern keeps the enumeration to candidates in a folder that may
            // hold thousands of downloads. It also matches 8.3 short names, so each
            // long name is checked again.
            foreach (DirectoryInfo d in under.GetDirectories("Abode*"))
                if (IsReleaseFolderName(d.Name)) list.Add(d);
        }
        catch { }
        return list;
    }

    private static void ConsiderRelease(DirectoryInfo d, DirectoryInfo self, List<FileInfo> found)
    {
        if (string.Equals(d.FullName.TrimEnd('\\'), self.FullName.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return;
        FileInfo f = null;
        try
        {
            f = new FileInfo(System.IO.Path.Combine(d.FullName, FileName));
            if (!f.Exists) return;
            // Written by Save, not merely named like it.
            using (var reader = new StreamReader(f.FullName))
            {
                string first = reader.ReadLine();
                if (first == null || !first.StartsWith("# Abode Night View settings.", StringComparison.Ordinal)) return;
            }
            found.Add(f);
        }
        // Another program has it for itself just now. It counts all the same: the load waits for it
        // for a moment, and if that is not enough, it saves nothing, and the next launch finds it.
        // One that cannot be opened at all, such as one that is only in the cloud, does not count.
        // It would be the same at every launch, and nothing would ever be saved.
        catch (IOException e) { if (f != null && IsInUse(e)) found.Add(f); }
        catch { }
    }

    /// <summary>Is it only that another program has the file open, which can be over in a moment?</summary>
    private static bool IsInUse(Exception e)
    {
        int error = Marshal.GetHRForException(e) & 0xFFFF;
        return error == 32 || error == 33;     // a sharing violation, or a lock
    }

    /// <summary>The AppData half of <see cref="LegacyBeside"/>, or null under
    /// --portable, which reads nothing outside the executable's folder.</summary>
    internal static string LegacyInAppData()
    {
        if (PortableOnly) return null;
        string appdata = AppDataDir();
        if (string.IsNullOrEmpty(appdata)) return null;
        try { return System.IO.Path.Combine(appdata, LegacyFolderName, LegacyFileName); }
        catch { return null; }
    }

    // ---------------------------------------------------------------- read

    /// <summary>
    /// True when the settings this launch should have started from exist but
    /// could not be read: a file that is locked or unreadable, or a per-user
    /// folder that is not there at all, as when a redirected AppData is offline.
    /// What is in memory is then defaults, not the user's settings, and nothing
    /// is saved until a later launch reads them: not the per-user copy, which may
    /// be the only good copy left, and not the file beside the executable either,
    /// because a defaults file written there would win over the good settings on
    /// the next launch and be copied over them.
    /// </summary>
    public static bool LoadFailed { get; private set; }

    private static string _loadFailure;

    public static void Load()
    {
        _values.Clear();
        MigratedFrom = null;
        SeededFrom = null;
        DroppedHotkeys = 0;
        LoadFailed = false;
        _loadFailure = null;

        string from = Path;
        if (!SafeExists(from) && !SafeExists(LegacyBeside()) && UserCopy != null && !UserFolderReachable())
        {
            // Defaults would be a guess: the per-user copy may be sitting in a
            // folder that is only unreachable for now.
            LoadFailed = true;
            _loadFailure = "the per-user folder " + Redact(System.IO.Path.GetDirectoryName(
                               System.IO.Path.GetDirectoryName(UserCopy))) + " is not available";
            return;
        }
        if (!SafeExists(from))
        {
            // No settings file of its own. A Night View 1.0 file in the same folder
            // comes first: a file beside the executable always wins. Then the
            // per-user copy, which holds what the copy this one replaces last had.
            // Then an earlier version unpacked next to this one, which is where
            // the settings of 1.4.3 and earlier are, since they wrote no copy.
            // Then a 1.0 file in AppData, older than all of those.
            string besideLegacy = LegacyBeside();
            string user = UserCopy;
            string appdataLegacy = LegacyInAppData();
            string previous;
            if (SafeExists(besideLegacy)) { from = besideLegacy; MigratedFrom = besideLegacy; }
            else if (SafeExists(user)) { from = user; SeededFrom = user; }
            else if ((previous = PreviousVersionNearby()) != null) { from = previous; SeededFrom = previous; }
            else if (SafeExists(appdataLegacy)) { from = appdataLegacy; MigratedFrom = appdataLegacy; }
        }

        if (!ReadInto(from))
        {
            // Nothing was carried over or imported, whatever the file was.
            LoadFailed = true;
            _loadFailure = LastSaveError;
            SeededFrom = null;
            MigratedFrom = null;
        }
        // Before Migrate(), which stamps the current schema onto an imported
        // 1.0 file and would otherwise hide that file's own schema from this.
        Upgrade();
        if (MigratedFrom != null) Migrate();
    }

    /// <summary>
    /// Schema upgrades that are not a file rename. Applied to whatever was just
    /// read, keyed off the schema the file itself declares -- an absent schema
    /// key reads as 0, which is correct: it predates the numbering.
    /// </summary>
    private static void Upgrade()
    {
        int was = 0;
        string v;
        if (_values.TryGetValue("schema", out v))
            int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out was);

        if (was < 3)
        {
            // The 1.2 defaults, dropped only where they are still exactly what
            // 1.2 wrote. See the file header for why they were withdrawn.
            DropDefault("hotkey.toggle", "Ctrl+Alt+N");
            DropDefault("hotkey.brighter", "Ctrl+Alt+Up");
            DropDefault("hotkey.darker", "Ctrl+Alt+Down");
            DropDefault("hotkey.quit", "Ctrl+Alt+Q");
        }
    }

    private static void DropDefault(string key, string retiredDefault)
    {
        string v;
        if (!_values.TryGetValue(key, out v)) return;
        if (!string.Equals(v.Trim(), retiredDefault, StringComparison.OrdinalIgnoreCase)) return;
        _values[key] = "";
        DroppedHotkeys++;
    }

    private static bool SafeExists(string p)
    { try { return !string.IsNullOrEmpty(p) && File.Exists(p); } catch { return false; } }

    /// <summary>False when the file exists and could not be read. A file that does
    /// not exist is not a failure: it is a first run.</summary>
    private static bool ReadInto(string file)
    {
        for (int begun = Environment.TickCount; ; System.Threading.Thread.Sleep(PauseMs))
        {
            try
            {
                if (!SafeExists(file)) return true;
                foreach (string raw in File.ReadAllLines(file))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    _values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                return true;
            }
            catch (Exception e)
            {
                _values.Clear();
                // A scanner has the file for a moment. To give up on it means defaults until
                // the next launch, which looks like lost settings.
                if (unchecked(Environment.TickCount - begun) < PatienceMs) continue;
                // Unreadable settings are not a reason to refuse to start.
                LastSaveError = "load failed: " + e.Message;
                return false;
            }
        }
    }

    /// <summary>
    /// Bring a Night View 1.0 file forward. Only ONE key changed meaning: "target"
    /// used to name a region and applied to InDesign, the only product there was.
    /// Everything else -- strength, mode, warm, enabled, captures, zmode, hotkeys --
    /// keeps both its name and its meaning, so it is left exactly where it is.
    /// </summary>
    private static void Migrate()
    {
        string old;
        if (_values.TryGetValue("target", out old) && old.Length > 0)
        {
            string region = Region.Normalize(old);
            if (region != null) _values["region.indesign"] = region;
            _values.Remove("target");
        }
        _values["schema"] = Schema.ToString(CultureInfo.InvariantCulture);
    }

    public static IEnumerable<KeyValuePair<string, string>> All() { return _values; }

    public static bool Has(string key) { return _values.ContainsKey(key); }

    public static string Str(string key, string dflt)
    {
        string v;
        return _values.TryGetValue(key, out v) && v.Length > 0 ? v : dflt;
    }

    public static int Int(string key, int dflt, int lo, int hi)
    {
        string v; int n;
        if (!_values.TryGetValue(key, out v)) return dflt;
        if (!int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return dflt;
        return n < lo ? lo : (n > hi ? hi : n);      // clamp, never trust the file
    }

    public static bool Bool(string key, bool dflt)
    {
        // Anything but a word for on or off is corruption, not a preference. Fall
        // back rather than silently reading "banana" as false, which is what the
        // old code did.
        string v;
        return _values.TryGetValue(key, out v) ? Switch(v) ?? dflt : dflt;
    }

    /// <summary>What somebody may write for on and off, here and on the command line.
    /// Null for anything else.</summary>
    public static bool? Switch(string v)
    {
        switch (v.Trim().ToLowerInvariant())
        {
            case "1": case "on": case "true": case "yes": return true;
            case "0": case "off": case "false": case "no": return false;
        }
        return null;
    }

    // --------------------------------------------------------------- write

    public static void Set(string key, object value)
    {
        _values[key] = Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    public static void SetBool(string key, bool value) { _values[key] = value ? "1" : "0"; }

    /// <param name="patient">Whether to wait for a moment while another program has the file open.
    /// See <see cref="PatienceMs"/>.</param>
    public static void Save(bool patient = true)
    {
        if (LoadFailed)
        {
            // See LoadFailed. The file on disk still holds the settings; a restart
            // once whatever held them is gone reads them again.
            LastSaveOk = false;
            LastSaveError = "not saved: the settings could not be read at launch (" + _loadFailure +
                            "); restart Abode Night View to read them again";
            return;
        }
        _values["schema"] = Schema.ToString(CultureInfo.InvariantCulture);
        string user = UserCopy;

        try
        {
            WriteReplacing(Path, Render(user != null ? HeaderWithUserCopy : Header), patient, out LastWriteFallback);
            LastSaveOk = true; LastSaveError = null;
        }
        catch (Exception e)
        {
            LastSaveOk = false;
            LastSaveError = e.Message;
        }

        // Written even when the file above could not be: a read-only folder is a
        // reason that copy cannot keep the change, not a reason the next version
        // should not have it.
        if (user != null) WriteUserCopy(user, patient);
    }

    /// <summary>
    /// Bring the per-user copy up to date with what this copy loaded. A launch has
    /// to be enough, with no change made: settings configured once and then left
    /// alone are exactly the ones an update must not lose, and a copy that wrote
    /// the per-user file only when something changed would never write it for
    /// them. It is written only when it differs, so an ordinary launch writes
    /// nothing.
    /// </summary>
    public static void RefreshUserCopy()
    {
        string user = UserCopy;
        if (user == null) return;
        _values["schema"] = Schema.ToString(CultureInfo.InvariantCulture);
        if (!LoadFailed)
        {
            try
            {
                if (SafeExists(user) && File.ReadAllText(user) == Render(UserCopyHeader))
                { LastUserCopyError = null; return; }
            }
            catch { }
        }
        WriteUserCopy(user, true);
    }

    private static void WriteUserCopy(string user, bool patient)
    {
        if (LoadFailed)
        {
            LastUserCopyError = "not written: the settings could not be read at launch";
            return;
        }
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(user));
            WriteReplacing(user, Render(UserCopyHeader), patient, out LastUserCopyFallback);
            LastUserCopyError = null; _userCopyInUse = false;
        }
        catch (Exception e)
        {
            LastUserCopyError = e.Message;
            _userCopyInUse = IsInUse(e);
        }
    }

    private static string Render(string header)
    {
        var keys = new List<string>(_values.Keys);
        keys.Sort(StringComparer.OrdinalIgnoreCase);

        var sb = new StringBuilder();
        sb.AppendLine(header);
        foreach (string k in keys) sb.AppendLine(k + "=" + _values[k]);
        return sb.ToString();
    }

    private const int MOVEFILE_REPLACE_EXISTING = 0x1;
    private const int MOVEFILE_WRITE_THROUGH = 0x8;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileExW(string existing, string replacement, int flags);

    /// <summary>
    /// For how long the first two routes of <see cref="WriteReplacing"/> are tried again while they
    /// are refused, and how long it waits in between, in milliseconds. The same for a launch that
    /// cannot read the file.
    ///
    /// A scanner looks at a file that has just been written. In 2 % of 1,500 saves with a handle of
    /// another program on the file, that got in the way of both routes, and the same call worked 16
    /// ms later in the median, and 33 at most. And as long as a program reads the file and shares
    /// nothing but reading, as most do, the third route is refused as well: then the change was not
    /// on the disk, even if that took 5 ms.
    ///
    /// The thread that owns the overlays waits here, so it is not longer, and what DeferredSave
    /// tries again later on does not wait at all.
    /// </summary>
    private const int PatienceMs = 200, PauseMs = 10;

    /// <summary>
    /// Write a whole file so that it is never found half written, by a reader or
    /// after a crash. The text goes to a temporary file beside the target and is
    /// flushed to the disk rather than left in the cache. Only then does it take
    /// the target's place, by the best of three routes this moment allows, or a
    /// moment that is not far away:
    ///
    ///   1. MoveFileEx, renaming it over the target. On NTFS that is a single
    ///      journaled operation, so after a power cut the target is the old file
    ///      or the new one. It is refused -- measured, "Access is denied" -- while
    ///      any other handle is open on the target, even one that shares delete.
    ///   2. File.Replace, which can swap a file that is open with delete sharing,
    ///      because it moves the target aside first. That makes it two renames: a
    ///      power cut between them leaves no settings file under its name, and the
    ///      next launch starts from the per-user copy, which still holds the
    ///      settings from before this save. Worse than 1, far better than 3.
    ///   3. Copying over the target in place, flushed. This truncates the target
    ///      before writing it, which is the one thing this function exists to
    ///      avoid, so it is kept for a target held open WITHOUT delete sharing,
    ///      or a folder where the file may be changed but not deleted: losing the
    ///      change outright would be worse.
    ///
    /// FAT and exFAT, as on many USB sticks, journal nothing, and none of these
    /// can promise more there than the file system does.
    ///
    /// This used to write the temporary file and then COPY it over the target,
    /// with a comment saying a power loss would leave the old file intact. It did
    /// not: the copy truncates the target and writes it again in place, and
    /// neither write was flushed, so a power cut shortly after a change could
    /// leave a file of the right length full of zeros, which loads as defaults.
    /// </summary>
    /// <param name="patient">Whether to wait for a moment when another program has the temporary
    /// file open, or the first two are refused.</param>
    /// <param name="fallback">Null when route 1 worked; otherwise which route was
    /// taken and why the rename was refused, for --diagnostics.</param>
    private static void WriteReplacing(string path, string text, bool patient, out string fallback)
    {
        fallback = null;
        string tmp = path + ".tmp";
        byte[] bytes = new UTF8Encoding(false).GetBytes(text);
        int begun = Environment.TickCount;
        while (true)
        {
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                break;
            }
            // A save that failed has left one behind, and a scanner can be looking at that.
            catch (IOException) { if (!patient || unchecked(Environment.TickCount - begun) >= PatienceMs) throw; }
            System.Threading.Thread.Sleep(PauseMs);
        }

        string refused = null;
        while (true)
        {
            if (MoveFileExW(tmp, path, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return;
            refused = refused ?? new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, null, true);
                    fallback = "swapped in by ReplaceFile; the rename was refused: " + refused;
                    return;
                }
                catch { }
            }
            if (!patient || unchecked(Environment.TickCount - begun) >= PatienceMs) break;
            System.Threading.Thread.Sleep(PauseMs);
        }

        // If ReplaceFile failed after moving the target aside, the copy puts a
        // file back under its name. If the copy fails too, that is thrown and
        // reported as a failed save.
        File.Copy(tmp, path, true);
        fallback = "rewritten in place; the rename was refused: " + refused;
        try
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                fs.Flush(true);
        }
        catch { }
        try { File.Delete(tmp); } catch { }
    }
}

// ---------------------------------------------------------------------------
//  The command line
// ---------------------------------------------------------------------------
/// <summary>
/// A value given on the command line holds for that launch, and the settings
/// file keeps the stored one. A save writes every setting, so without this the
/// first click in the tray after a start with --products=indesign switched the
/// other products off for good.
///
/// A value changed afterward, by hand or by the clock, is an ordinary change and
/// is saved from then on. Setting by hand exactly what the command line gave is
/// the one change this cannot see; the stored value stays, unless the caller
/// says so with Forget, as the Schedule menu does.
/// </summary>
internal sealed class LaunchValues
{
    private readonly Dictionary<string, string[]> _given = new Dictionary<string, string[]>();

    /// <summary>The settings before and after the command line was read.</summary>
    public void Note(IDictionary<string, string> stored, IDictionary<string, string> live)
    {
        foreach (var kv in live)
        {
            string was;
            if (stored.TryGetValue(kv.Key, out was) && was != kv.Value)
                _given[kv.Key] = new[] { was, kv.Value };
        }
    }

    /// <summary>This setting was just chosen by hand: save it whatever it is.</summary>
    public void Forget(string key) { _given.Remove(key); }

    /// <summary>What the settings file gets for a setting that is now
    /// <paramref name="live"/>.</summary>
    public string ToSave(string key, string live)
    {
        string[] g;
        if (!_given.TryGetValue(key, out g)) return live;
        if (live == g[1]) return g[0];
        _given.Remove(key);
        return live;
    }
}
