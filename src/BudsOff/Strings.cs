using System;
using System.Globalization;

namespace BudsOff
{
    public enum Lang { En, Zh }

    /// <summary>
    /// Every user-facing text, in English and Simplified Chinese side by side, so a translation can't go missing.
    /// Pure code (no Win32), linked into the unit tests.
    /// </summary>
    public static class Strings
    {
        public static Lang Current { get; set; } = Lang.En;

        /// <summary>Language setting: "auto" (follow Windows display language), "en" or "zh".</summary>
        public static Lang Resolve(string setting, CultureInfo uiCulture)
        {
            switch ((setting ?? "auto").Trim().ToLowerInvariant())
            {
                case "en": return Lang.En;
                case "zh": return Lang.Zh;
                default:
                    return uiCulture != null && uiCulture.TwoLetterISOLanguageName == "zh" ? Lang.Zh : Lang.En;
            }
        }

        private static string P(string en, string zh) => Current == Lang.Zh ? zh : en;
        private static string F(string en, string zh, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, P(en, zh), args);

        // ---------- app ----------
        public static string AppName => "BudsOff";

        // ---------- tray menu ----------
        public static string MenuHeader => P("Click a headphone to turn its audio on or off (pairing is kept)",
                                             "点击设备名开启/关闭音频（配对保留）");
        public static string NoPairedDevices => P("No paired Bluetooth devices", "没有已配对的蓝牙设备");
        public static string NoHeadphones => P("No headphones found", "没有找到耳机类设备");
        public static string AudioOn => P("Audio on", "音频开");
        public static string AudioOff => P("Audio off", "音频关");
        public static string Connected => P("connected", "已连接");
        public static string DeviceItem(string name, string audioState, bool connected) => connected
            ? F("{0} ({1}, {2})", "{0}（{1}，{2}）", name, audioState, Connected)
            : F("{0} ({1})", "{0}（{1}）", name, audioState);
        public static string ReadDevicesFailed(string error) => F("Couldn't read Bluetooth devices: {0}", "读取蓝牙设备失败：{0}", error);
        public static string SwitchingWait => P("Switching, please wait…", "正在切换，请稍候…");
        public static string ShowAllDevices => P("Show all paired devices", "显示所有已配对设备");
        public static string AutoDisconnect => P("Disconnect headphones that connect while audio is off",
                                                 "音频关时自动断开耳机的连接");
        public static string StartWithWindows => P("Start with Windows", "开机自动启动");
        public static string OpenBluetoothSettings => P("Open Windows Bluetooth settings", "打开 Windows 蓝牙设置");
        public static string Language => P("Language", "语言");
        public static string LanguageAuto => P("Follow Windows", "跟随系统");
        public static string LanguageEnglish => "English";
        public static string LanguageChinese => "中文";
        public static string Quit => P("Quit", "退出");
        public static string OpenWindow => P("Open window", "打开主窗口");
        public static string Settings => P("Settings", "设置");
        public static string ConnectedCap => P("Connected", "已连接");
        public static string NotConnected => P("Not connected", "未连接");
        public static string WontAutoConnect => P("Won't auto-connect", "不会自动连接");

        // ---------- restore all ----------
        public static string RestoreAll => P("Restore all headphones", "恢复所有耳机音频");
        public static string RestoreAllSub => P("Turn audio back on for every headphone this app turned off. Use this before deleting the app.",
                                                "把本工具关过的耳机音频全部重新打开。删除本工具前请先点一次。");
        public static string RestoreAllConfirm => P("Turn audio back on for every headphone this app turned off?\nThey may start auto-connecting to this PC again.",
                                                    "要把本工具关过的耳机音频全部重新打开吗？\n之后它们可能又会自动连上这台电脑。");
        public static string RestoreNothing => P("No headphones need restoring.", "没有需要恢复的耳机。");
        public static string RestoreDone(int count) => F("Audio is back on for {0} headphone(s).", "已恢复 {0} 副耳机的音频。", count);
        public static string RestorePartial(string failed) => F("Couldn't restore: {0}", "未能恢复：{0}", failed);
        public static string RestoreButton => P("Restore", "恢复");

        // ---------- first-run tour ----------
        public static string WelcomeTitle1 => P("Keep your headphones off this PC", "别让耳机抢连这台电脑");
        public static string WelcomeBody1 => P("Multipoint headphones keep auto-connecting to this PC and steal the audio from your phone. Turn a headphone's audio off here and Windows leaves it alone. Pairing stays, so you can turn it back on any time.",
                                               "多点连接的耳机总会自动连上电脑，把手机的声音抢走。在这里关掉耳机的音频，Windows 就不会再连它。配对保留，随时可以再打开。");
        public static string WelcomeTitle2 => P("Try it on your headphones", "试试你的耳机");
        public static string WelcomeBody2 => P("Flip the switch off. When you want to use them with this PC, flip it back on.",
                                               "把开关关掉。想在这台电脑上用时，再打开就行。");
        public static string WelcomeTitle3 => P("It lives in the tray", "它在任务栏托盘里");
        public static string WelcomeBody3 => P("Look for the headphone icon at the bottom right of the taskbar. It may be hidden under ^, so drag it out to keep it visible. Click it for the menu, or double-click to switch your last headphone.",
                                               "在任务栏右下角找耳机图标。它可能藏在 ^ 里，可以拖出来常驻。单击打开菜单，双击切换上次用的耳机。");
        public static string Skip => P("Skip", "跳过");
        public static string Next => P("Next", "下一步");
        public static string GetStarted => P("Get started", "开始使用");
        public static string ShowTour => P("Show the welcome tour", "重新查看引导");

        // ---------- main window ----------
        public static string MainSubtitle => P("Turn a headphone's audio off and it stops auto-connecting to this PC. Pairing is kept.",
                                               "关掉耳机的音频后，它就不会再自动连上这台电脑。配对保留。");
        public static string Headphones => P("Headphones", "耳机");
        public static string AllDevices => P("Paired devices", "已配对设备");
        public static string TrayShortcutHint => P("Double-click the tray icon to switch", "双击托盘图标即可切换");
        public static string EmptyTitle => P("No paired headphones yet", "还没有已配对的耳机");
        public static string EmptyBody => P("Pair your headphones in Windows Bluetooth settings first, then come back here.",
                                            "请先在 Windows 蓝牙设置里配对耳机，再回到这里。");
        public static string ErrorTitle => P("Can't read Bluetooth devices", "读取不到蓝牙设备");
        public static string BluetoothSettingsButton => P("Bluetooth settings", "蓝牙设置");
        public static string ShowAllButton => P("Show all paired devices", "显示所有已配对设备");
        public static string ShowHeadphonesOnlyButton => P("Show headphones only", "只显示耳机");
        public static string Back => P("Back", "返回");
        public static string AutoDisconnectTitle => P("Auto-disconnect", "自动断开");
        public static string AutoDisconnectSub => P("If headphones with audio off connect anyway, disconnect them within seconds. Works while this app is running.",
                                                    "音频已关的耳机如果仍连上，几秒内断开。仅在本程序运行时生效。");
        public static string StartWithWindowsSub => P("Run in the tray when you sign in.", "登录 Windows 后在托盘运行。");
        public static string General => P("General", "常规");
        public static string About => P("About", "关于");
        public static string VersionText(string version) => F("Version {0}", "版本 {0}", version);
        public static string StillRunningTitle => P("Still running in the tray", "仍在托盘运行");
        public static string StillRunningText => P("Double-click the headphone icon to switch, or click it for the menu.",
                                                   "双击耳机图标切换，单击打开菜单。");

        // ---------- tray tooltip ----------
        public static string TipState(string name, bool on) => on
            ? F("{0}: audio on (double-click to toggle)", "{0}：音频开（双击切换）", name)
            : F("{0}: audio off (double-click to toggle)", "{0}：音频关（双击切换）", name);
        public static string TurningOn(string name) => F("Turning on {0}…", "正在开启 {0}…", name);
        public static string TurningOff(string name) => F("Turning off {0}…", "正在关闭 {0}…", name);

        // ---------- notifications ----------
        public static string NoDeviceYetTitle => P("No headphone chosen yet", "还没有选过设备");
        public static string NoDeviceYetText => P("Pick a headphone in the menu once. After that, double-click the icon to toggle it.",
                                                  "先在菜单里点一次耳机，之后双击图标即可一键切换它。");
        public static string SwitchFailed => P("Couldn't switch", "切换失败");
        public static string SwitchFailedFor(string name) => F("{0}: couldn't switch", "{0} 切换失败", name);
        public static string SwitchIncomplete(string name) => F("{0}: not fully switched", "{0} 切换未完成", name);
        public static string AudioOnDone => P("Audio is on. If it doesn't connect by itself, connect it from the headphones or Bluetooth settings.",
                                              "音频已开启。如未自动连接，请在耳机上或蓝牙设置里点连接。");
        public static string AudioOffDone => P("Audio is off. Pairing is kept, and it won't auto-connect to this PC.",
                                               "音频已关闭，配对保留，不会再自动连这台电脑。");
        public static string AudioOnAdmin => P("Audio is on (as administrator).", "音频已开启（管理员模式）");
        public static string AudioOffAdmin => P("Audio is off (as administrator).", "音频已关闭（管理员模式）");
        public static string AdminFailed(int code) => F("Didn't work as administrator either (exit code {0}).",
                                                        "管理员模式也未成功（退出码 {0}）。", code);
        public static string AskElevate => P("Windows refused this change (administrator rights needed).\nTry again as administrator?",
                                             "Windows 拒绝了这次修改（需要管理员权限）。\n是否以管理员身份重试一次？");
        public static string GuardDisconnected => P("It connected while audio was off, so it was disconnected.",
                                                    "音频关闭状态下检测到连接，已自动断开。");
        public static string GuardFailTitle(string name) => F("{0}: auto-disconnect failed", "{0} 自动断开失败", name);
        public static string GuardFailText(string error, int code) =>
            F("{0} (code {1}). Windows will still drop the link in about a minute.",
              "{0}（代码 {1}）。Windows 约一分钟后仍会自行断开。", error, code);

        // ---------- toggle result ----------
        public static string AlreadyOn => P("Audio services were already on.", "音频服务本来就是开启的。");
        public static string AlreadyOff => P("Audio services were already off.", "音频服务本来就是关闭的。");
        public static string TurnedOnList(string list) => F("Turned on: {0}", "已开启：{0}", list);
        public static string TurnedOffList(string list) => F("Turned off: {0}", "已关闭：{0}", list);
        public static string FailedList(string list) => F("Failed: {0}", "失败：{0}", list);
        public static string NoHeadphoneServices => P("This device has no headphone audio services to turn on.",
                                                      "这个设备没有可开启的耳机音频服务。");
        public static string ListSeparator => P(", ", "、");
        public static string ErrorSeparator => P("; ", "；");
        public static string ServiceError(string service, string error, int code) =>
            F("{0} ({1}, code {2})", "{0}（{1}，代码 {2}）", service, error, code);

        // ---------- service names ----------
        public static string SvcA2dp => P("A2DP audio", "A2DP 音频");
        public static string SvcHfp => P("HFP hands-free", "HFP 免提");
        public static string SvcHsp => P("HSP headset", "HSP 耳麦");
        public static string SvcAvrcp => P("AVRCP remote", "AVRCP 遥控");
        public static string SvcAvrcpTarget => P("AVRCP remote target", "AVRCP 遥控目标");

        // ---------- device errors ----------
        public static string EnumFailed => P("Couldn't list Bluetooth devices (is Bluetooth on?)", "无法枚举蓝牙设备（蓝牙是否已开启？）");
        public static string DeviceGone => P("Device not found. It may have been unpaired.", "找不到该设备，可能已取消配对。");

        // ---------- command line ----------
        public static string CliDisconnected => P("Disconnected", "已断开");
        public static string CliDisconnectFailed(string error, int code) =>
            F("Disconnect failed: {0} (code {1})", "断开失败：{0}（代码 {1}）", error, code);
        public static string CliNotFound(string target) => F("Device not found: {0}", "找不到设备：{0}", target);
        public static string CliAmbiguous(string target) =>
            F("Several devices have this name, use the address instead: {0}", "有多个同名设备，请用地址：{0}", target);
        public static string CliUsage => P(
            "Usage: BudsOff.exe [--list | --on ADDRESS|NAME | --off ADDRESS|NAME | --restore-all | --disconnect ADDRESS]",
            "用法：BudsOff.exe [--list | --on 地址或名称 | --off 地址或名称 | --restore-all | --disconnect 地址]");
    }
}
