# NetBar: Internet Speed Meter for the Windows 11 Taskbar

NetBar is a free network speed monitor for Windows 11 x64. See live download and upload speeds beside your taskbar icons, then click to check daily data usage, ping, jitter and packet loss. The portable EXE runs without an installer or account.

**[Preview all four taskbar layouts](https://cmontianofiberhome-tech.github.io/NetBar/)** | [Setup guide](https://cmontianofiberhome-tech.github.io/NetBar/#setup) | [Frequently asked questions](https://cmontianofiberhome-tech.github.io/NetBar/#faq)

**[Download NetBar.exe for Windows 11 x64](https://github.com/cmontianofiberhome-tech/NetBar/releases/latest/download/NetBar.exe)** &nbsp; · &nbsp; [SHA-256 checksum](https://github.com/cmontianofiberhome-tech/NetBar/releases/latest/download/NetBar.exe.sha256) &nbsp; · &nbsp; [All releases](https://github.com/cmontianofiberhome-tech/NetBar/releases)

## Windows 11 taskbar widget styles

![NetBar in Stacked, Inline, Compact and Bars layouts](docs/images/taskbar.png)

## Dashboard and settings

| Traffic and connection quality | Appearance and placement |
|:---:|:---:|
| ![NetBar dashboard with a live graph, daily totals, ping, jitter and loss](docs/images/dashboard.png) | ![NetBar settings with live preview, style, font size, spacing, transparency and color controls](docs/images/settings.png) |

The screenshots show the NetBar interface with sample readings. The left and right placement options use available space around taskbar controls.

## How to show internet speed on the Windows 11 taskbar

1. Download **NetBar.exe** and put it in a folder you plan to keep. The build is unsigned, so Windows may show a publisher warning. You can compare the file hash with the checksum above using `Get-FileHash .\NetBar.exe -Algorithm SHA256` in PowerShell.
2. Run **NetBar.exe**. A console, account and browser extension are not required. If there is no space beside the taskbar buttons, open NetBar from the notification area.
3. Click the speeds and select **Settings**. Choose a style, preview the changes, then select **Apply**.
4. Optional: to start at sign-in, press **Win + R**, enter `shell:startup`, and place a shortcut to the EXE in that folder. Add ` --startup` after the quoted path in the shortcut's **Target** to launch silently.

To remove the standalone version, quit NetBar from its tray menu, remove any shortcut you created, and delete the EXE. Your local data stays on your PC.

## Features

- The green down arrow shows received traffic. The blue up arrow shows sent traffic. Units are decimal bits per second. **--** means no current sample; zero means measured idle traffic.
- Click the widget or its tray icon to see the last minute and totals for Today, 7 Days or 30 Days. Hover over the live graph for values. The measured time below the totals shows how much of each period is covered.
- Open **Settings** for a live preview of either side and horizontal spacing. Apply saves the position; Cancel discards the preview. The widget uses a tray fallback if there is not enough room. Right-click to quit.
- **Settings** also controls the taskbar font (9 to 16 px), download and upload colors, background color and transparency. Click a color swatch to choose a custom color. System colors restores theme-aware colors. Reset appearance restores the original look without moving the widget. High contrast uses the Windows palette and an opaque background.
- Stacked shows two full rates, Inline puts them on one line, Compact shortens the units to K/M/G (bits per second), and Bars adds a logarithmic activity meter for each direction. Apply keeps changes. Back, Cancel, Escape and clicking away discard the preview.
- **Text spacing** adjusts the distance between the two readings from -8 to +8 logical pixels. Zero restores the original spacing. It moves the rows vertically or the Inline columns horizontally. The available height limits spacing at large fonts. **Taskbar spacing** separately controls the gap to neighboring apps.
- A router or Cloudflare ping is attempted every five seconds while connected. The last minute of results is kept in memory. Jitter is the mean absolute difference between consecutive replies. A timeout is a missed reply, not proof that your Internet is out.
- **Run Speed Test** opens Cloudflare in your browser only on request. The service receives your public IP and may use up to 200 MB. Use **Save result** to enter the readings manually. Select a row in **History** to edit it. Test traffic is counted once by Windows. Typing a result does not affect traffic totals.

## Live network speed vs. a speed test

The taskbar shows **current traffic**, not the maximum speed of your internet plan. A quiet connection can show 0 Mbps even when it is working normally. To measure available bandwidth, click **Run Speed Test** in the dashboard. The optional test opens in your browser.

## Measurement and privacy

NetBar samples physical Ethernet and Wi-Fi counters on this PC, including LAN transfers. It does not capture packet contents or browsing history. It reads taskbar button geometry to find space for the widget. Virtual copies and VPN tunnel counters are excluded. Results may differ from provider totals, especially with virtual switches, bridged adapters, sleep or a connection change. The chart shows observed time; intervals without valid samples are excluded from averages. Hourly data uses local time. Repeated clock hours are combined.

NetBar saves data in %LOCALAPPDATA%\NetBar: usage.json (last 30 calendar days), settings.json and tests.json (manual entries). Replacement keeps a backup. Unexpected exits can lose the last 30 seconds of unsaved observations. Quit before backing up these files.

## Build and install from source

Use Windows PowerShell from the repository root on Windows 11 x64. The build uses the .NET Framework compiler and Windows desktop assemblies. Close any copy running from the build directory first.

    .\build.ps1 -Test
    .\install.ps1

The current-user Startup shortcut starts NetBar silently on sign-in. Use NetBar in the Start menu to open the panel. The installed executable lives in %LOCALAPPDATA%\Programs\NetBar. No changes to Explorer or other monitors are needed.

## Remove a script installation

    .\install.ps1 -Remove

This stops the installed monitor and removes its executable and both shortcuts. It preserves local history, manual entries and settings.
