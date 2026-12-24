# Duplicate Finder

Find files with identical content in a folder, and move the extra copies to the Recycle Bin.
Part of Windows Utility Hub. One small `.exe`, no installer.

## Features
| Action | Notes |
|---|---|
| Choose folder | Refuses the top of the Windows drive, Windows, Program Files, Program Files (x86) and ProgramData (and everything below them). |
| Options | Include sub-folders (on), ignore files smaller than N KB (default 1 KB), skip hidden and system files (on). |
| Find duplicates | Groups files by size, then by a hash of the first 64 KB, then by a full SHA-256 for what is left. Shows progress and can be cancelled. |
| Results | One group per set of identical files, with path relative to the chosen folder, size and modified date, plus the total wasted space. |
| Select helpers | "Select all but the newest" and "Select all but the oldest" in every group. Every copy of a group can never be selected at once. |
| Move to Recycle Bin | Confirmation shows count and size. Each file's size and SHA-256 are checked again first; changed files are skipped and reported. Recycle Bin only. |
| Open file location | Opens File Explorer with the file selected (also on double-click). |

## How it works
- Core logic (`source/Core`) is plain .NET and unit tested. `Sys/RecycleBin.cs` is the only place that touches the Recycle Bin (`Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile` with `SendToRecycleBin`, part of .NET Framework).
- Junctions and symbolic links are not followed and counted. Unreadable files and folders are skipped and counted.
- Before any file is moved, at least one copy that stays is verified to still match.

## Security
- Only local file reads and Recycle Bin moves. No network requests, no telemetry, nothing stored.

## Build and test
```powershell
cd source; dotnet build -c Release            # bin\Release\net48\DuplicateFinder.exe
cd ..\tests; dotnet run -c Release            # unit and temp-folder tests
dotnet run -c Release -- --live               # also moves one dummy temp file to the real Recycle Bin
```
Tests only touch temp folders they create and delete.

## Screenshots
`WUH_SAMPLE=1` shows made-up files so screenshots never reveal real folders.

## Download and verify
- Download `DuplicateFinder.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/DuplicateFinder/releases/latest).
- Check the file before running it: `(Get-FileHash .\DuplicateFinder.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/duplicate-finder

## Licence
[MIT](LICENSE).
