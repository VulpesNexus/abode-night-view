# Test fixtures

*AbodeNightView-1.4.3.ini* was written by the 1.4.3 release binary, not by hand. It was produced on 2026-09-17 by starting *AbodeNightView-1.4.3.exe* beside a schema 2 settings file with non-default values and the withdrawn *Ctrl+Alt+N* default. 1.4.3 upgrades such a file on launch and writes it back whole, so this is exactly what 1.4.3 leaves on a disk. It is kept byte for byte, CRLF line endings included (see *.gitattributes*).

`Audit.exe --selftest` uses it to prove that a new version unpacked next to 1.4.3 carries every one of those settings over. See [Settings](../../docs/usage.md#settings).
