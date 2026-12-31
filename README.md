<img src="https://img.shields.io/badge/Language-C%23-blue" alt="Language: C#"> <img src="https://img.shields.io/badge/Platform-Windows%20x64-blue" alt="Platform: Windows x64"> <img src="https://img.shields.io/badge/Framework-.NET%2010-blue" alt="Framework: .NET 10"> <img src="https://img.shields.io/badge/Editor-SIMPL%2B-blue" alt="Editor: SIMPL+"> <img src="https://img.shields.io/badge/License-GPL%20v3-green" alt="License: GPL v3">

# Tims S+ WorkBench

Version 0.4.13

A standalone Windows editor and IDE for Crestron SIMPL+ programming, written in C# using WPF and AvalonEdit. It uses the compiler and help system that are already installed on your computer, so you can still compile and use your modules in SIMPL Windows.

![Tims S+ WorkBench editor](AppExample.webp)

For instructions on using the editor, compiling modules and configuring preferences, see the [User Guide](USER_GUIDE.md).

## Why I wrote this

OK, why did I create this? First and foremost, the SIMPL+ editor hurts my eyes. There is no dark mode, and I use 4K and ultrawide monitors, something the old editor just doesn't handle well.

OK, but we have plugins for VS Code, and VS Code is for the 1337 programmers! Why not use that? Because sometimes VS Code is way too much when all you want to do is write some SIMPL+ code, compile it, and get it done. The VS Code extension doesn't give me the template support I want, and the old S+ editor doesn't do well with templates anymore because it expects them to be in Program Files, and there is no way to change that folder. I want modern syntax highlighting and matching bracket colors. The list can go on for a while. Honestly, VS Code has become bloated, and I've had some weird issues with it compiling S+ that forced me to go back to the old S+ editor just to get the compiler to run.  Note this is not the fault of the VSCode extension that incredibly talented programmers wrote out there.    It's a fault of VSCode, there is limits that it puts on what you can do.

One other thing WorkBench doesn't do that VS Code does. It doesn't reach out to the internet to check for updates, download them, or send telemetry. There is no account to sign in to and no extension marketplace to deal with. If I release a new version, YOU decide if and when you want to download it. If the version you have works, keep using it. Once you have the Crestron tools installed, you can use WorkBench without an internet connection. That matters when you are on a job site working on a control system on an isolated network.

VS Code is designed to be a development environment for a LOT of different languages and types of projects, and there is nothing wrong with that if that's what you need. But when I'm working in SIMPL+, I want to open a .usp file, write some code, hit F12 and see the results from the compiler. I don't want to set up a workspace, configure build tasks, deal with extension compatibility or answer a workspace trust prompt just to edit a module. Yes, you can configure a lot of that in VS Code, including turning off automatic updates, but that is exactly my point. Why should I have to configure all of that to do something as simple as writing a SIMPL+ module?

I don't need my S+ editor to send emails, have an FTP client, or do a hundred other things that have nothing to do with SIMPL+. I want a code editor for a single language that brings modern editing features and works well on modern Windows and hardware. The compiler is already installed, the help file is already installed, so why not just use them? It just does its job.

Oh and yes I did leverage AI.  I am a control systems and embedded programmer NOT a desktop application programmer.  I dont have a clue how to write WPF or Avalonia interfaces and do not have time to figure out how to.  so I leveraged Claude to help me with that.   I checked the code, I understand what it wrote, and from reading what it created for the UI I am going to explore writing that stuff myself more at my own pace.

Oh and most people will probably use the new Construct Simpl Plus Editor when it comes out.  Cool for them, I know it will be great,  I still want this because I want to code my own way and this fits my style better.

## Features

### The editor

- Open multiple SIMPL+ modules (.usp) and libraries (.usl) in separate tabs. Thank god Tabbed editor not a pile of windows.
- File > Recent files remembers the last five unique files opened, with the most recently opened file at the top. Opening a file that is already in a tab switches to that tab instead of opening another copy.
- Start with a blank module, a new module from a selected template, or no open document.
- Open .usp and .usl files directly from Windows File Explorer when WorkBench is selected as the default application.
- SIMPL+ syntax highlighting for keywords, data types, compiler directives, built-in functions, strings and comments.
- Highlight user-defined function names and event handler identifiers wherever they are used in the current source file.
- Treat everything between `#HELP_BEGIN` and `#HELP_END` as help text, not source code.
- Matching colors for nested braces, parentheses and square brackets, with a contrasting blue, amber, green and magenta sequence.
- Optional automatic closing of brackets and wrapping selected code in bracket pairs.
- Optional K&R (same line) or Allman (next line) curly brace formatting as you type, independent of automatic bracket closing. Disabled by default.
- Member completion when typing a period after a TCP_CLIENT, TCP_SERVER, UDP_SOCKET or user-defined structure variable. Supports indexed arrays, multiple declarations, local and global variables, and nested structure members declared in the same source file. Select a member with Enter or Tab. Turn it off under Preferences > Settings.
- Line numbers, undo and redo, and go to a specific line.
- Configurable tab size and optional vertical indentation guides.
- Tools > Code Cleanup previews indentation and whitespace corrections, including compiler directives and global declarations. Choose formatting only or formatting and light syntax correction in Preferences > Settings. The syntax option can add a missing semicolon after a structure definition or an input, output or parameter declaration, including declarations spread across multiple lines. Approve the changes before applying them in one undoable operation.
- Find and Replace in the entire document or just the selected block of code (F9).
- Add Category picker for the SIMPL symbol tree categories, including custom category 46.
- Preserve existing common source file encodings and line endings when saving.
- Optional autosave for files that have already been named, with intervals of 1, 2, 5, 10, 15 or 30 minutes.

### File picker and window placement

WorkBench has its own file picker rather than using the old Windows file dialog. It follows the application theme, including imported Visual Studio colors when **Whole WorkBench** is selected. I really dont like the windows file picker as it can revert to the horrible one that has been lurking in windows cince Windows ME.

- Open and save SIMPL+ files, import themes, browse for the Crestron compiler and help file, and select a template folder using the same file picker.
- Back, forward, up and refresh navigation, plus direct path entry for local drives, mapped drives and UNC network shares.
- Quick access to common folders, recent folders and user-defined favorites.
- Compact file list with the S+ WorkBench icon on .usp and .usl files, Windows file-type icons for other extensions, and folder icons. Filter by type or name, sort by name, date modified, type or size, and select multiple files to open in separate tabs.
- Create folders, choose the source file extension when saving, and confirm before replacing an existing file.
- Remember the last browsed folder for each operation independently, even when the picker is canceled. Opening a module from Recent Files or File Explorer also updates the source Open location. Locations are written immediately and do not depend on closing the main editor.
- Directory listings are read in the background. File-type icons are cached by extension rather than loading the actual files or their previews.
- Remember the main window and file picker size and position between sessions, including the main window's maximized state. If the saved monitor is no longer connected or the saved position is not reachable, the window opens centered on the primary display.

### Look and feel

- Light and dark modes.
- Select your own editor font and size.
- Import editor colors from Visual Studio .vssettings and .vstheme files.
- Preview your editor appearance before applying it.
- Remember your preferences between sessions.

Under Preferences > Look and Feel, import a Visual Studio theme and choose **Editor only** or **Whole WorkBench**. Editor only keeps the selected Light or Dark appearance for the rest of the application. Whole WorkBench uses supported interface colors from the theme and fills in missing colors using the editor palette. The preview shows the editor and a sample toolbar before you save. The selection is remembered between sessions.

Use default colors removes the imported theme and restores the built-in appearance. The custom file picker follows the application theme. Windows still controls native title bars and some system message boxes separately.

### Compiling SIMPL+ code

- Build and Rebuild using Crestron's installed SPlusCC.exe command line compiler.
- Select any combination of 2-Series, 3-Series and 4-Series from the Target dropdown. Build and Rebuild compile all selected generations in a single compiler invocation.
- Restore each module's previously compiled targets from its existing .ush header. New modules and modules without recognizable header metadata use the default compile targets from Preferences > Settings > Editor and build (4-Series by default).
- Keep each open module's target selection independent; changing the toolbar does not change the global defaults.
- Live compiler output in a collapsible Build Output panel at the bottom of the editor. Copy Output copies the complete log to the clipboard for sharing or bug reports.
- Color-coded build results: green for a clean build, red for errors, and orange-yellow for warnings. Repeated diagnostics across multiple compile targets count once. Multi-target builds include separate results for each generation, and the original compiler output is retained.
- Option to automatically open the Build Output panel when compiling or leave it collapsed and show an animated progress bar.
- Escape collapses Build Output from the source editor. Optional auto-collapse after a successful compile with a configurable delay of 0 to 60 seconds.
- Compiler error line numbers displayed in bold **red** with a dark red background until the next build. I hate the long squiggly in VS Code.
- Double-click a recognized compiler error to jump to the line in the source code.

The total error and warning counts are for unique diagnostics, not the sum of the counts for each selected processor. If SPlusCC reports a total without enough individual messages to identify duplicates, WorkBench indicates that the unique count may be incomplete.

SPlusCC can return exit code 116 when both 3-Series and 4-Series are selected for a module referencing a SIMPL# library, even though both targets report zero errors and warnings. WorkBench accepts this specific result only when both targets have complete, clean totals. It retains the actual exit code, runs API generation and still reports genuine failures. Other nonzero exit codes are not ignored.

### Help

F1 opens the installed SIMPL+ Language Reference at the topic for the word under your cursor when a matching topic is found just like S+editor. The help viewer runs in a separate process so it does not block the editor. Pressing F1 again uses the same help window rather than opening a new one every time.

F1 on TCP_CLIENT, TCP_SERVER or UDP_SOCKET opens the Direct Socket Access Functions Overview, which documents the native socket types and their members.

The full SIMPL+ Language Reference is also available from the Help menu.

### SIMPL# library APIs

When you reference a SIMPL# library in your module using a directive such as:

```c
#USER_SIMPLSHARP_LIBRARY "MyLibrary"
```

Workbench uses Crestron's installed header generation utility after a successful compile to generate the .api file when the referenced library is available locally. This is a separate step from running the SIMPL+ compiler.

Once the .api file exists in the compiler's work folder (SPlsWork), you can open it from Tools > SIMPL# Library APIs or by right-clicking in the editor just like S+editor. You can have the API open in a separate window or dock it on the right side of the editor, with tabs for multiple libraries. The docked viewer can be collapsed when you do not need it.

The API viewer is read-only and has its own search function. API generation failures are reported separately from SIMPL+ compiler errors.

## Requirements

- A 64-bit Windows PC.
- The Crestron SIMPL+ editor and its associated development tools must already be installed.
- The installed SIMPL+ command line compiler (SPlusCC.exe), SIMPL+ Language Reference (.chm), and the DLLs and other files used by the Crestron toolchain.
- Windows PowerShell and the installed Crestron SPlusUtilities.dll for SIMPL# API generation.

This is a replacement for the EDITOR, not a replacement for the Crestron compiler. None of the Crestron compiler binaries, DLLs or help files are distributed with this project. You still need the existing Crestron software installed.

The standalone EXE includes the .NET runtime, so a separate .NET installation is not required to run it.

## Getting started

Run the published SPlusWorkbench.exe. There is no installer. If you downloaded the source code instead of the executable, follow the instructions in [Compiling Workbench from source](#compiling-workbench-from-source).

Workbench does not require VS Code, an AI service, or a separate .NET runtime to run the published executable.

Under Preferences > Settings > Crestron installation, verify that Workbench has found your compiler and SIMPL+ help file. If it did not find them automatically, browse to their locations in your Crestron installation. Select one or more processor generations you are compiling for in the toolbar. WorkBench reads the existing .ush header when opening a previously compiled module; the compiler generates and updates that file when building.

Open an existing module or create a new one, then press F12 to compile it. Save changes to any included SIMPL+ libraries before compiling the module.

You can change your editor font and colors under Preferences > Look and Feel. The other editor options, including autosave, automatic bracket completion, default compile targets, build output behavior, API viewer docking, startup behavior and the template folder, are under Preferences > Settings. Settings and recent file history are stored in the current Windows user's local application data folder, under `%LOCALAPPDATA%\SPlusWorkbench`.

### Opening files from Windows

Right-click a .usp or .usl file in File Explorer, choose Open with, and select SPlusWorkbench.exe. Browse to the EXE if it is not listed, and select the option to always use that application if you want WorkBench to be the default. Do this separately for each file extension you want associated with WorkBench.

You can also pass a file path on the command line. Put quotes around paths containing spaces:

```bat
SPlusWorkbench.exe "C:\Projects\MyModule.usp"
```

Opening a file this way bypasses the startup document preference. Windows may start a separate WorkBench window if one is already open.

## Templates

One of the things I wanted was a simple way to use my own module templates without having to put them in the Crestron folder under Program Files.

By default Workbench looks for templates in your Windows Documents folder under:

```text
Documents\Crestron\S+Templates
```

You can change that location under Preferences > Settings > Startup and templates. Any file with a .tpl extension directly in that folder is available under File > New > From a template. You can preview the template before creating a new module from it. The new module is an unsaved copy, so you will not be overwriting your template every time you use it.

In the same settings tab you can choose what opens when WorkBench starts: no document, a blank module, or a new module created from a selected .tpl file. The template is not modified, and WorkBench opens a blank module if the chosen template becomes unavailable.

### Getting the default Crestron template

If you want the default module template from the Crestron SIMPL+ editor, you can still use it.

1. Open the original Crestron SIMPL+ editor.
2. Create a new empty module using the standard Crestron template.
3. Use Save As to save that module as `default.tpl` in your `Documents\Crestron\S+Templates` folder. Create the folder if it does not already exist, or open the template picker in Workbench to create it.
4. Make sure the filename is actually `default.tpl`, not `default.tpl.usp`. If the editor adds the .usp extension, rename the file in File Explorer.
5. In Workbench, go to File > New > From a template and select default.tpl.

You can create as many other templates as you want. I recommend making templates for the kinds of modules you write regularly instead of starting from scratch every time.

## Keyboard shortcuts

| Key | Function |
| --- | --- |
| F1 | Help for the word at the cursor |
| F9 | Find and Replace |
| F12 | Build |
| Ctrl+F12 | Rebuild |
| Ctrl+N | New blank module |
| Ctrl+O | Open file |
| Ctrl+S | Save |
| Ctrl+Shift+S | Save As |
| Ctrl+W | Close tab |
| Ctrl+F | Find |
| Ctrl+G | Go to line |
| Esc | Collapse Build Output when the source editor has focus |

## Compiling Workbench from source

The project is written in C# using .NET 10, WPF and AvalonEdit. You will need the .NET 10 SDK installed on your Windows development machine. If you are using Visual Studio, open the SPlusWorkbench.sln solution with the .NET desktop development workload installed.

You do not need Visual Studio to create the standalone EXE. I have included a command file that does the work for you.

1. Download or clone the source from GitHub.
2. Open a Windows command prompt in the root of the project, where publish.cmd is located.
3. Run:

```bat
publish.cmd
```

The script restores the NuGet dependencies as needed and publishes a self-contained, single-file Windows x64 release build. When it completes, the EXE will be located here:

```text
publish\SPlusWorkbench.exe
```

That is the EXE you can copy to another Windows x64 machine that already has the necessary Crestron software installed. You do not need to install the .NET runtime on that machine.

If you are compiling a newer version, close both Workbench and its Help window first. Windows will not allow the compiler to replace an EXE that is still in use. You can also publish to a different folder without closing the current version:

```bat
publish.cmd publish-test
```

This will place the new EXE in the publish-test folder.

For a GitHub release, publish on a Windows development machine and distribute the resulting executable with the project LICENSE and Licenses folder. The source repository does not need the bin, obj or publish folders.

## Credits

The editor uses [AvalonEdit](https://github.com/icsharpcode/AvalonEdit). I also referenced the [SIMPL+ VS Code extension](https://github.com/alvaroyurrita/SIMPL-Plus-VS-Code-Extension) for how the installed Crestron cross compiler is called, including compiling for multiple processor generations in one call.

## Reporting a problem

This is an early version of the editor. If a compiler call, help lookup or something else does not work on your machine, please include the Workbench version, your Windows version, and the details of what you were doing when you report the issue on GitHub. For compiler problems, use **Copy Output** in the Build Output panel to include the complete compiler output.

Include any error messages that were displayed. Check file and folder names in your examples before posting them publicly.

## License

Copyright (C) 2026 Tim Gray.

Tims S+ WorkBench is an independent open source project released under the GNU General Public License, version 3 (GPL v3). See the [LICENSE](LICENSE) file for the full license.

This project is not a Crestron product, and the GPL v3 license does not apply to the Crestron software, compiler, DLLs or documentation that it uses from your existing installation. Those remain subject to their respective licenses.

This software is provided without warranty. See the GPL v3 license for the full terms.

AvalonEdit, the .NET runtime and other third-party components retain their own licenses. Their notices are included in the [Licenses](Licenses/) folder.

## About the author

Tim Gray

- GitHub: [CTI-Tim](https://github.com/CTI-Tim)
- LinkedIn: [Tim Gray](https://www.linkedin.com/in/tim-gray-900569320/)
