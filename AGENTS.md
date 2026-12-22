# AGENTS.md: BudsOff

Notes for contributors and coding agents.

## Scope
- A small Windows tray app that switches a Bluetooth headphone's audio services on or off per device (`BluetoothSetServiceState`). Pairing is kept.
- Auto-disconnect: while the app runs, it checks every 2 seconds and drops headphones that connect although this app turned their audio off (`IOCTL_BTH_DISCONNECT_DEVICE`). It can be turned off in Settings.
- No background Windows service, no driver, no changes to the adapter, pairing or other devices.
- On first run the app takes over settings saved under its old name, `BtAudioToggle`.

## Layout
- `src/BudsOff`: .NET Framework 4.8 WinForms app (the runtime ships with Windows 10 and 11).
  - `Native.cs` P/Invoke; `BluetoothServices.cs` pure logic; `DeviceManager.cs` switching; `ServiceStore.cs` record of the services that were on; `Program.cs` entry point and command line.
  - `Strings.cs` all UI text, English and Chinese side by side; `AppSettings.cs` HKCU settings; `DeviceController.cs` the only place that switches devices and runs the 2-second timer; `TrayApp.cs` tray icon.
  - `UI/` owner-drawn Material 3 style UI. `Screenshots.cs` implements `--render-ui`.
  - `Assets/` icons from `tools/make_icons.py` and font subsets from `tools/make_fonts.py`. Rerun the font script when Chinese text changes.
- `tests/BudsOff.Tests`: net8.0 xunit, links only the platform-neutral files, so it also runs on Linux.

## Build and test
- `dotnet build src/BudsOff -c Release` (also works on Linux)
- `dotnet test tests/BudsOff.Tests`
- CI builds and tests on Windows. Pushing a `v*` tag publishes a release.
- CI runs `BudsOff.exe --render-ui screenshots` and prints the images into the log as base64; `tools/fetch_screenshots.sh <job-id> <dir>` extracts them. Review light/dark and English/Chinese after UI changes.
- Don't add `UseWindowsForms` to the csproj: the Linux SDK lacks the WindowsDesktop targets.

## Conventions
- UI text goes in `Strings.cs` in both languages. Code comments and commit messages are in English.
- When a Win32 struct changes, update the size checks in `NativeLayoutTests`.
