<p align="center"><img src="Brand/CLIPTAV-logo.png" alt="CLIPTAV" width="600"></p>

<p align="center"><strong>Your clipboard, ready when you are.</strong><br>A free, multilingual text clipboard manager for Windows.</p>

<p align="center"><a href="https://github.com/booltvch-rgb/CLIPTAV/releases">Download for Windows</a> · <a href="docs/quick-start.txt">Quick start</a> · <a href="https://github.com/booltvch-rgb/CLIPTAV/issues">Report an issue</a></p>

![CLIPTAV clipboard history and keyboard workflow](docs/graphics/01-your-clipboard.png)

## What it does

CLIPTAV saves copied text locally so you can find and reuse it. Open the panel with **Ctrl+M**, type to search, move with the arrow keys and press **Enter** to select. You can change the opening shortcut in Settings.

- **Exact deduplication:** copying identical text updates the existing item. Whitespace, capitalization and line breaks are preserved.
- **Permanent pins:** keep useful replies, links and signatures until you unpin or delete them.
- **A shortcut for each favourite:** assign a unique global shortcut to a pinned item.
- **Recent and frequent text:** the latest copied or reused item comes first; other entries balance recency and frequency.
- **History without losing pins:** 40 entries per page, search across all pages, and a configurable rolling limit for unpinned items. Pins are never evicted by that limit.
- **Keyboard workflow:** arrow navigation, Enter selection and optional automatic paste into the previously focused app.
- **Background operation:** system tray, optional Windows sign-in startup, pause capture, individual deletion and history clearing.
- **Six languages:** English, Hebrew, Arabic, Russian, French and Spanish. The default follows your Windows display language; Hebrew and Arabic use RTL layouts.

![Pinned entries and individual keyboard shortcuts](docs/graphics/02-pin-and-reuse.png)

## Download and run

1. Download **CLIPTAV-Portable.zip** from [Releases](https://github.com/booltvch-rgb/CLIPTAV/releases).
2. Extract it into a permanent folder and run `CLIPTAV.exe`.
3. Copy some text, press **Ctrl+M**, search and select.

Windows 10/11 and .NET Framework 4.8 are recommended. No installer, administrator privileges or CLIPTAV account are required. This is a portable executable; history is stored in your Windows user profile, not beside the EXE.

The initial public release is a **preview**. The executable is currently unsigned. See [release notes and test limits](docs/release-notes.txt) before using it with important clipboard content.

## Settings and languages

Choose an interface language, opening shortcut, unpinned history limit, automatic paste and sign-in startup in Settings. Automatic language selection follows the Windows display language and falls back to English for unsupported languages. Changing the language restarts CLIPTAV.

![Language selection and personal settings](docs/graphics/03-settings-and-languages.png)

## Privacy and storage

History is encrypted locally for the current Windows account using Windows DPAPI. CLIPTAV does not upload clipboard history or use a cloud clipboard service.

Any copied text can be captured, including sensitive text. **CLIPTAV does not automatically detect or exclude passwords.** Pause capture before copying content you do not want stored. You can delete individual entries or clear history, with separate choices for pinned items and the current Windows clipboard. These controls do not manage Windows Win+V history.

New users store history under `%LOCALAPPDATA%\CLIPTAV`. Existing history from the earlier ClipboardMate build is reused in its original folder when no CLIPTAV history exists. Close the earlier version from its tray menu before running CLIPTAV.

Automatic paste can be blocked by Windows when the target app has higher privileges. The selected text stays available for manual **Ctrl+V**. Text only: images, files and rich formatting are not captured.

## Build from source

On Windows with the .NET Framework C# compiler available:

```powershell
& .\Source\build.ps1
```

This regenerates the original brand assets and builds `CLIPTAV.exe` without downloading packages. You can also open `Source\CLIPTAV.csproj` in Visual Studio with .NET Framework 4.8 support.

Self-checks:

```powershell
$p = Start-Process .\CLIPTAV.exe -ArgumentList '--self-test', 'test-results.txt' -PassThru -Wait
$p.ExitCode
Get-Content .\test-results.txt
```

The development Windows run passed **61 automated checks**. Native DPAPI was unavailable in the restricted development account, so file persistence checks used an injected test cipher. The shipped app always uses DPAPI. Native encryption under an ordinary Windows profile, automatic paste into third-party apps, actual sign-in startup and manual tray interaction still require desktop acceptance testing. No independent security audit or third-party malware-scanner approval is claimed.

## Support continued development

Settings includes an optional link to [Perfume Is A Weapon](https://www.perfumeisaweapon.com/) so users can support ongoing development by shopping with our partner. The link opens the browser only when clicked. No purchase is required to use CLIPTAV.

## License and development

[MIT License](LICENSE.txt). Published by **booltvch-rgb**. Report reproducible problems through [GitHub Issues](https://github.com/booltvch-rgb/CLIPTAV/issues), including your Windows version, selected interface language and steps to reproduce. Do not attach private clipboard history.

This project was developed with AI assistance. Source code, build instructions, test details and current limitations are provided for review.
