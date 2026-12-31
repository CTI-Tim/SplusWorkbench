# Tims S+ WorkBench v0.4.13

## File picker improvements

- Added the S+ WorkBench icon to .usp and .usl files and Windows file-type and folder icons to the file list.
- Reduced row spacing and improved the distinction between SIMPL+ modules, libraries and other files.
- The picker now remembers the last browsed folder when closed, including Cancel, without waiting for the editor to exit. Recent Files and Explorer opens also update the source Open folder.

## Changes included from v0.4.12

This release includes the file picker and window placement changes, along with the compiler and editor improvements from versions 0.4.10 and 0.4.11.

## New features

- Replaced the old Windows file dialog with a custom themed picker for opening and saving files, importing themes and selecting installation and template folders. Includes favorite and recent folders, navigation history, sorting, name filtering, multi-selection and direct path entry.
- WorkBench remembers the main window and file picker size and location. If a monitor is no longer connected or a saved position is no longer reachable, the window opens centered on the primary monitor.
- Type a period after a native socket or user-defined structure variable to see its available members. Member completion can be turned off in Preferences.
- F1 on TCP_CLIENT, TCP_SERVER or UDP_SOCKET opens the Direct Socket Access Functions Overview.
- Copy Output in the Build Output panel copies the entire compiler log.
- Optional K&R or Allman curly brace formatting, with an option to disable it.
- More contrasting colors for nested braces, parentheses and square brackets.

## Compiler fix

SPlusCC sometimes returns exit code 116 when compiling a SIMPL# module for both 3-Series and 4-Series, even though both compile successfully. WorkBench accepts this particular result only when both targets report complete totals of zero errors and zero warnings. The actual exit code remains visible in the build log. Genuine compiler failures are still reported.

## Building from source

Close the running editor and help window, then run `publish.cmd` from the project root on a Windows machine with the .NET 10 SDK installed. The standalone executable is written to `publish\SPlusWorkbench.exe`.

Crestron's SIMPL+ development tools must already be installed to compile modules and access the language reference. This release does not distribute any proprietary Crestron tools.

See the README and User Guide for the complete feature list, requirements and operating instructions.

Licensed under GPL v3. This is an independent project, not a Crestron product, and is provided without warranty.
