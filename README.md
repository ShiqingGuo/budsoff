# BudsOff: stop Windows from stealing your Bluetooth headphones

[中文说明](#中文说明budsoff)

A small Windows tray app that stops multipoint Bluetooth headphones from auto-connecting to your PC, without unpairing them.

- **Audio off**: turns off the headphone's A2DP audio, HFP/HSP hands-free and AVRCP services for this PC. Pairing is kept and Bluetooth stays on, so your phone keeps the headphones and other Bluetooth devices are untouched.
- **Audio on**: turns the same services back on. The headphones connect again without re-pairing.
- Same effect as unticking the services in *Devices and Printers → headphone → Properties → Services*, in one click.
- **Auto-disconnect**: with audio off, some headphones still call the PC when they power on, and Windows takes about a minute to drop them. While the app runs it drops them within seconds (Settings, on by default). Only for headphones turned off by this app.
- No background service, no driver, no changes to other devices.

## Use

1. Download `BudsOff.exe` and put it in any folder. Windows 10 and 11 already include the .NET Framework it needs.
2. Run it. The window lists your paired headphones: flip a switch to turn that headphone's audio off or on. The first run shows a short tour.
3. Closing the window keeps the app in the tray (the headphone icon at the bottom right, maybe under `^`). Click the icon for the menu, **double-click** it to switch the headphone you used last.
4. Settings: auto-disconnect, start with Windows, language (follows Windows by default; English or Chinese).

If Windows refuses a change, the app offers to retry as administrator (one UAC prompt).

## Command line

```
BudsOff.exe --list
BudsOff.exe --off "WH-CH720N"
BudsOff.exe --on  AC:80:0A:12:34:56
BudsOff.exe --restore-all
BudsOff.exe --disconnect AC:80:0A:12:34:56
```

Exit code 0 means the device is now in the requested state; 5 means administrator rights are needed.

## Restore and uninstall

- **Settings → Restore all headphones** (or `--restore-all`) turns audio back on for every headphone this app turned off. Do this before deleting the app.
- Quitting the app does not turn audio back on: keeping headphones off is the point.
- Data: the services that were on before turning off are in `%APPDATA%\BudsOff\services.txt`; settings are in `HKCU\Software\BudsOff`.
- Uninstall: restore all, quit, turn off *Start with Windows*, then delete the exe and the two places above.

## Development

See [AGENTS.md](AGENTS.md). `BudsOff.exe --render-ui DIR` draws the UI with sample headphones into PNG files; CI does this on every build.

The app embeds subsets of Google Sans Flex and Noto Sans SC, both under the SIL Open Font License (texts in `src/BudsOff/Assets/Fonts`).

---

## 中文说明：BudsOff

Windows 托盘小工具：按设备一键关闭或开启蓝牙耳机（如 Sony WH-CH720N）的音频服务，让多点连接的耳机不再自动连上电脑，配对保留。

- **关闭**：关掉该耳机在这台电脑上的 A2DP 音频、HFP/HSP 免提、AVRCP 服务。配对保留，电脑蓝牙照常开着，手机继续用耳机，其他蓝牙设备不受影响。
- **开启**：把关闭前开着的服务原样打开，耳机可直接连接，不用重新配对。
- 效果等同于“设备和打印机 → 耳机属性 → 服务”里取消/勾选，只是变成一键操作。
- **自动断开**：音频关闭后，有的耳机开机仍会呼叫电脑，Windows 要约一分钟才断开。程序运行时会在几秒内断开（设置里可关，默认开启）。只对用本工具关过音频的耳机生效。
- 不装后台服务，不装驱动，不改其他设备。

### 使用

1. 下载 `BudsOff.exe`，放到任意文件夹。Windows 10/11 自带所需运行库，无需安装。
2. 运行后主窗口列出已配对的耳机，拨动开关即可关闭/开启音频。第一次运行会有简短引导。
3. 关闭窗口后程序留在托盘（右下角耳机图标，可能藏在 `^` 里）。单击图标打开菜单，**双击**切换上次用的耳机。
4. 设置：自动断开、开机自动启动、语言（默认跟随系统，可选英文或中文）。

如果 Windows 拒绝修改，会提示以管理员身份重试（弹一次 UAC）。

### 恢复与卸载

- **设置 → 恢复所有耳机音频**（或命令行 `--restore-all`）会把本工具关过的耳机音频全部重新打开。删除本工具前先点一次。
- 退出程序不会自动恢复音频，因为保持阻断就是本工具的用途。
- 关闭前开着的服务记录在 `%APPDATA%\BudsOff\services.txt`；设置在注册表 `HKCU\Software\BudsOff`。
- 卸载：恢复全部，退出程序，关掉“开机自动启动”，再删除 exe 和上面两处记录。
