using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BudsOff;
using Xunit;

// Strings.Current is global state, so these tests must not run in parallel with each other.
[Collection("Strings")]
public class StringsTests
{
    [Theory]
    [InlineData("auto", "zh-CN", Lang.Zh)]
    [InlineData("auto", "zh-TW", Lang.Zh)]
    [InlineData("auto", "en-US", Lang.En)]
    [InlineData("auto", "de-DE", Lang.En)]
    [InlineData(null, "zh-CN", Lang.Zh)]
    [InlineData("en", "zh-CN", Lang.En)]
    [InlineData("zh", "en-US", Lang.Zh)]
    [InlineData(" ZH ", "en-US", Lang.Zh)]
    public void ResolvesLanguage(string setting, string culture, Lang expected) =>
        Assert.Equal(expected, Strings.Resolve(setting, new CultureInfo(culture)));

    /// <summary>Calls every public string property and method of Strings with dummy arguments.</summary>
    private static (string member, string text)[] RenderAll(Lang lang)
    {
        var saved = Strings.Current;
        Strings.Current = lang;
        try
        {
            var t = typeof(Strings);
            var props = t.GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.PropertyType == typeof(string))
                .Select(p => (p.Name, (string)p.GetValue(null)));
            var methods = t.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.ReturnType == typeof(string) && !m.IsSpecialName)
                .Select(m => (m.Name, (string)m.Invoke(null, m.GetParameters().Select(Dummy).ToArray())));
            return props.Concat(methods).ToArray();
        }
        finally { Strings.Current = saved; }
    }

    private static object Dummy(ParameterInfo p) =>
        p.ParameterType == typeof(int) ? 5 : p.ParameterType == typeof(bool) ? (object)true : "X";

    private static bool HasCjk(string s) => s.Any(c => c >= 0x3000 && c <= 0x9FFF || c >= 0xFF00 && c <= 0xFFEF);

    [Fact]
    public void EnglishHasNoChinese()
    {
        var all = RenderAll(Lang.En);
        Assert.True(all.Length > 40);
        foreach (var (member, text) in all.Where(x => x.member != "LanguageChinese"))
            Assert.False(HasCjk(text), $"{member}: {text}");
    }

    [Fact]
    public void EveryTextExistsInBothLanguages()
    {
        foreach (var (member, text) in RenderAll(Lang.Zh).Concat(RenderAll(Lang.En)))
            Assert.False(string.IsNullOrWhiteSpace(text), member);
    }

    [Fact]
    public void FormattedTextKeepsArguments()
    {
        foreach (var lang in new[] { Lang.En, Lang.Zh })
        {
            Strings.Current = lang;
            Assert.Contains("WH-CH720N", Strings.TipState("WH-CH720N", true));
            Assert.Contains("42", Strings.AdminFailed(42));
        }
        Strings.Current = Lang.En;
    }
}

public class ServiceStoreReloadTests
{
    [Fact]
    public void PicksUpChangesFromAnotherProcess()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".txt");
        try
        {
            var tray = new ServiceStore(path);
            Assert.False(tray.ReloadIfChanged());

            // Simulates the elevated "--off" run writing its own copy.
            var elevated = new ServiceStore(path);
            elevated.Set(7, new[] { BluetoothServices.AudioSink });
            System.IO.File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));

            Assert.True(tray.ReloadIfChanged());
            Assert.Equal(new ulong[] { 7 }, tray.Addresses);
            Assert.False(tray.ReloadIfChanged());
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public void TakesOverTheOldNamesRecordOnlyOnce()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString());
        string oldPath = System.IO.Path.Combine(dir, "old", "services.txt"), newPath = System.IO.Path.Combine(dir, "new", "services.txt");
        try
        {
            ServiceStore.CopyIfMissing(oldPath, newPath); // nothing to take over
            Assert.False(System.IO.File.Exists(newPath));

            new ServiceStore(oldPath).Set(7, new[] { BluetoothServices.AudioSink });
            ServiceStore.CopyIfMissing(oldPath, newPath);
            Assert.Equal(new[] { BluetoothServices.AudioSink }, new ServiceStore(newPath).Get(7));

            new ServiceStore(newPath).Set(8, new[] { BluetoothServices.AudioSink });
            ServiceStore.CopyIfMissing(oldPath, newPath); // must not overwrite newer data
            Assert.Equal(new ulong[] { 7, 8 }, new ServiceStore(newPath).Addresses.OrderBy(a => a));
        }
        finally { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
    }
}

public class RestoreAllTests
{
    [Fact]
    public void RestoresOnlyHeadphonesThisToolTurnedOff()
    {
        var paired = new (ulong, bool)[] { (1, false), (2, true), (3, false), (4, false) };
        // 1: ours and off -> restore; 2: ours but already on; 3: off but not ours; 5: ours but unpaired.
        var stored = new ulong[] { 1, 2, 5, 4 };
        Assert.Equal(new ulong[] { 1, 4 }, BluetoothServices.DevicesToRestore(paired, stored));
    }

    [Fact]
    public void NothingStoredMeansNothingToRestore() =>
        Assert.Empty(BluetoothServices.DevicesToRestore(new (ulong, bool)[] { (1, false) }, new ulong[0]));
}

public class HeadphoneDetectionTests
{
    private static readonly System.Guid[] AvrcpOnly = { BluetoothServices.AvRemoteControl, BluetoothServices.AvRemoteControlTarget };

    [Fact]
    public void PhoneWithOnlyAvrcpIsNotAHeadphone() =>
        Assert.False(BluetoothServices.IsHeadphone(0x5A020C /* phone, smartphone */, AvrcpOnly));

    [Fact]
    public void HeadphoneClassCountsEvenWithAudioOff() =>
        Assert.True(BluetoothServices.IsHeadphone(0x240404, new System.Guid[0]));

    [Fact]
    public void AudioSinkServiceCountsForOddClasses() =>
        Assert.True(BluetoothServices.IsHeadphone(0x000000, new[] { BluetoothServices.AudioSink }));
}

[Collection("Strings")]
public class EmbeddedFontCoverageTests
{
    private static string FontsDir()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "AGENTS.md"))) dir = dir.Parent;
        return System.IO.Path.Combine(dir.FullName, "src", "BudsOff", "Assets", "Fonts");
    }

    private static System.Collections.Generic.HashSet<int> Chars(string file) =>
        new System.Collections.Generic.HashSet<int>(System.IO.File.ReadAllText(System.IO.Path.Combine(FontsDir(), file))
            .Split(',').Select(h => System.Convert.ToInt32(h, 16)));

    /// <summary>If this fails, a Chinese text was added: re-run tools/make_fonts.py to rebuild the font subset.</summary>
    [Theory]
    [InlineData("BtATSC.chars")]
    [InlineData("BtATSCMedium.chars")]
    public void ChineseFontCoversEveryUiText(string file)
    {
        var have = Chars(file);
        var saved = Strings.Current;
        Strings.Current = Lang.Zh;
        try
        {
            var t = typeof(Strings);
            var texts = t.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(string))
                .Select(p => (string)p.GetValue(null))
                .Concat(t.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.ReturnType == typeof(string) && !m.IsSpecialName)
                    .Select(m => (string)m.Invoke(null, m.GetParameters().Select(pi =>
                        pi.ParameterType == typeof(int) ? 5 : pi.ParameterType == typeof(bool) ? (object)true : "X").ToArray())));
            var missing = texts.SelectMany(s => s).Where(c => c >= 0x20 && c != '\n' && !have.Contains(c)).Distinct().ToList();
            Assert.True(missing.Count == 0, "Missing: " + new string(missing.ToArray()));
        }
        finally { Strings.Current = saved; }
    }

    [Fact]
    public void LatinFontCoversEnglishUiText()
    {
        var have = Chars("BtATSans.chars");
        foreach (var c in "BudsOff · Won't auto-connect …") Assert.Contains((int)c, have);
    }
}
