# Codex Usage Widget

Native Windows WPF widget, built with the installed .NET Framework compiler. No additional packages or API key needed.

The default view is a 220 × 190 DIP borderless desktop widget with rounded corners. Drag a label to move it. Open the ⋯ menu (or right-click) for detailed view, refresh, startup, keep-on-top, minimise, and quit. The running taskbar icon displays the whole-number percentage remaining in the five-hour window; the taskbar progress bar shows the same remaining fraction, and the taskbar title/preview includes the precise percentage. These reflect the latest local snapshot, refreshed every 30 seconds. A pending reset is marked in the widget and taskbar title. Detailed mode is 300 × 500 DIP.

Recent prompt cards include the observed account-wide percentage-point change between the first and last snapshots recorded during that prompt. This is not an exact per-prompt charge: it can omit initial work and include other chats. A missing window or crossed reset is shown as n/a.

- Large remaining percentage and remaining-capacity bars for the current and weekly windows.
- Toggle between simple and detailed views, saved across launches.
- Recent local prompts with input, cached input, output, and total tokens.
- Startup-at-sign-in switch and keep-on-top switch.
- Refreshes local Codex session logs every 30 seconds without reading authentication files or making network calls.

## Build

Run from this project folder in PowerShell:

```powershell
.\build.ps1
```

## Install

Only run after your Windows Application Control policy permits this executable. Installation copies the binary to LocalAppData and creates a Start menu shortcut. Startup is optional and can be toggled in the widget.

```powershell
.\install.ps1
```

To install with startup enabled instead:

```powershell
.\install.ps1 -AutoStart
```

There are no placeholders to replace. After launch, right-click its taskbar icon and choose **Pin to taskbar**. Windows controls taskbar pinning.

## Data limits

Reads `$env:CODEX_HOME\sessions`, falling back to `$env:USERPROFILE\.codex\sessions`. Scans the 24 most recently modified session files and displays their 20 latest prompts. Tokens are cumulative-counter differences, grouped by user-message events; repeated usage snapshots do not double-count. Output includes reasoning when Codex includes it in output_tokens. Cached input is a subset of input, not an additional charge.

Limit percentages are the latest account-wide Codex snapshot, not live server polling. The timestamp is displayed. After a reset time passes, the old remaining value is marked as pending a fresh snapshot; the app does not invent a reset value. If no snapshot exists, it displays a waiting state. Exact per-prompt limit consumption and cloud-only prompts are unavailable in these local logs. In-flight prompts may show partial counts. Prompt previews remain local.

## Verification and current installation status

Compilation and runtime checks succeeded on 18 November 2026 after the user resolved the Smart App Control block. The parser supports desktop response-item messages and skips subagent sessions. The runtime check found limits and 20 prompts with token data. Simple and detailed views were observed in the running installed app. The widget is installed in LocalAppData with a Start menu shortcut, and the auto-start entry points to this installed copy. Settings label contrast and simple-view height were improved. Taskbar pinning remains manual because Computer Use was stopped before that step. No Windows security settings were changed by the assistant.
