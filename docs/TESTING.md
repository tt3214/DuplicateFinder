# Duplicate Finder: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-21 |
| Rights | Standard (not elevated) process |

## Automated tests
`cd tests; dotnet run -c Release -- --live`: 29 passed, 0 failed (28 without `--live`, plus 1 live).
- Folder guard: Windows drive root (also as `C:\.`), Windows and below (any case, with `..`), Program Files, Program Files (x86), ProgramData refused; Temp and Documents allowed; empty, blank, null and invalid paths rejected; look-alike name (`Windows` + `Old`) allowed.
- Hashing: known SHA-256 of "abc" and of an empty file, first-64 KB hash equals hash of a file of just those bytes, cancellation, reading a file another program has open.
- Finding (temp folders only): duplicates across sub-folders with relative paths; unique files ignored; same size and same first 64 KB but different ending is not a duplicate; same size different content; group sort by wasted space; minimum size and empty files; sub-folders off; hidden and system files skipped or included; hidden folder skipped; exclusively locked file counted as unreadable while the rest still works; directory junctions (including a loop back to the root) not followed and counted; missing folder; cancellation; progress stage and counters; non-ASCII names.
- Selection rules: all but newest / oldest keep exactly one, ties are stable; selecting every copy is detected and trimmed by `Enforce`; helper output never violates the rule; unknown paths dropped.
- Safe removal (with a stand-in delete): removes verified copies only; skips a changed file (same size, different bytes), a file with a changed size, a vanished file; removes nothing when the kept copy changed or is gone; a failing delete is counted and the rest continue; paths outside any group are ignored.
- Live: `RecycleBin.Send` through `SafeRemover` on two identical dummy temp files: one copy stayed, one left the folder (moved to the Recycle Bin). This leaves one dummy 2 KB file in the Recycle Bin.

## Manual checks
- [x] Sample data renders in light and dark mode without clipped text, with the helper selection shown (2026-12-21).
- [x] Release exe starts, shows the "Duplicate Finder" window and stays open (checked by process state, then closed) (2026-12-21).
- [x] Release exe: 90112 bytes, Microsoft Defender found no threats.

## Not tested
- [ ] Clicking through the real window: Find duplicates, Cancel, the confirmation dialog and Move selected to Recycle Bin were exercised through the Core functions only, not by clicking in the app. (The `Choose folder` dialog was not opened.)
- [ ] "Select all but the newest / oldest" buttons in the real window with a real search (the logic is unit tested; the buttons were shown only with sample data).
- [ ] Open file location (File Explorer launch).
- [ ] Recycle Bin behaviour on network drives, removable drives and OneDrive-synced folders; very long paths (over 260 characters).
- [ ] Large folders (tens of thousands of files, multi-GB files) for speed and memory.
- [ ] Cloud placeholder files (skipped as links by design, not tried).
- [ ] Windows 10. High DPI (150 % and above).
