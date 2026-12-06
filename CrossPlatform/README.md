# Command hub native desktop preview

This is the first step in the WPF-to-Avalonia migration. The WPF project and its releases remain unchanged on main. The preview compiles the existing data models, layout rules and logic from the same source files (not copied implementations).

## Ubuntu development

Install the .NET 10 SDK using the official Microsoft instructions for your Ubuntu release. On a typical Ubuntu desktop, install native Avalonia dependencies if they are missing:

```sh
sudo apt install libx11-6 libx11-xcb1 libice6 libsm6 libfontconfig1 libxkbcommon0 libgl1
git clone --branch linux-port https://github.com/rayyme6/CommandHub.git
cd CommandHub
dotnet run --project CrossPlatform/Desktop/CommandHub.Desktop.csproj
```

Run the portable tests:

```sh
dotnet test CrossPlatform/Tests/CommandHub.Core.Tests.csproj
```

The Cross-platform preview workflow builds/tests on Linux and Windows and packages a self-contained linux-x64 tarball as an Actions artifact if successful. Extract it and launch `./CommandHub.Desktop` in a graphical desktop session. This is not a stable release, AppImage or DEB.

## Data safety

The preview deliberately uses a separate `CommandHub-preview/data.json` folder under the OS application-data directory (normally ~/.config on Ubuntu). To try existing data, close the preview, back up your Windows data, and copy only the backup of data.json into the preview directory. Do not point both applications at the same file. The preview does not load Windows add-on DLLs. Study data remains read-only; set COMMANDHUB_STINT_DATA to a copy of the Stint log if it is stored elsewhere.

## Status

Implemented in the preview: native window, saved page navigation and tile positioning, seven theme palettes, greeting, clock, time progress, quick notes, basic to-do editing, today's habit checkboxes, opening existing links, countdown display, upcoming planner items, read-only Stint summary, Linux CPU/RAM/root disk/battery/uptime, cached weather. Data writes reuse the existing data store.

Not yet migrated: original visual fidelity, drag-and-drop and tile management, full Planner/Study/Money/Journal pages, full link/countdown/habit editors, live weather and RSS, add-on API and all add-ons, autostart, notifications, single-instance handling, backup UI, automatic updates and installer packaging. The existing Windows UI remains on WPF until feature parity is established.

Build and GUI behavior must be validated by CI and an actual Ubuntu desktop before release.
