using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using BudsOff;
using Xunit;

public class BluetoothServicesTests
{
    [Fact]
    public void ShortUuidsMatchBluetoothSigBase()
    {
        Assert.Equal(new Guid("0000110b-0000-1000-8000-00805f9b34fb"), BluetoothServices.AudioSink);
        Assert.Equal(new Guid("0000111e-0000-1000-8000-00805f9b34fb"), BluetoothServices.Handsfree);
        Assert.Equal(new Guid("0000110e-0000-1000-8000-00805f9b34fb"), BluetoothServices.AvRemoteControl);
    }

    [Theory]
    [InlineData("AC:80:0A:12:34:56", 0xAC800A123456UL)]
    [InlineData("ac-80-0a-12-34-56", 0xAC800A123456UL)]
    [InlineData("AC800A123456", 0xAC800A123456UL)]
    public void ParsesAddresses(string text, ulong expected)
    {
        Assert.True(BluetoothServices.TryParseAddress(text, out var a));
        Assert.Equal(expected, a);
        Assert.Equal("AC:80:0A:12:34:56", BluetoothServices.FormatAddress(a));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AC:80:0A:12:34")]
    [InlineData("ZZ:80:0A:12:34:56")]
    public void RejectsBadAddresses(string text) => Assert.False(BluetoothServices.TryParseAddress(text, out _));

    [Fact]
    public void AudioStateUsesCoreServicesOnly()
    {
        Assert.False(BluetoothServices.HasAudioEnabled(new[] { BluetoothServices.AvRemoteControl }));
        Assert.True(BluetoothServices.HasAudioEnabled(new[] { BluetoothServices.Handsfree }));
    }

    [Fact]
    public void EnablesSavedSetOrAllAudioServices()
    {
        var saved = new[] { BluetoothServices.Handsfree, BluetoothServices.AudioSink, BluetoothServices.FromShort(0x1101) };
        Assert.Equal(new[] { BluetoothServices.AudioSink, BluetoothServices.Handsfree }, BluetoothServices.ServicesToEnable(saved));
        Assert.Equal(BluetoothServices.AudioServices.ToList(), BluetoothServices.ServicesToEnable(null));
    }

    [Fact]
    public void HeadphoneClassOfDeviceIsAudio()
    {
        Assert.True(BluetoothServices.IsAudioDeviceClass(0x240404));   // Audio/Video, wearable headset
        Assert.False(BluetoothServices.IsAudioDeviceClass(0x7A020C));  // phone
    }
}

public class ServiceStoreTests
{
    [Fact]
    public void RoundTripsThroughFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        try
        {
            var s = new ServiceStore(path);
            s.Set(0xAC800A123456UL, new[] { BluetoothServices.AudioSink, BluetoothServices.Handsfree });
            var again = new ServiceStore(path);
            Assert.Equal(new[] { BluetoothServices.AudioSink, BluetoothServices.Handsfree }, again.Get(0xAC800A123456UL));
            Assert.Empty(again.Get(1));
        }
        finally { File.Delete(path); }
    }
}

public class NativeLayoutTests
{
    // Sizes from the Windows SDK headers on x64 (BLUETOOTH_DEVICE_INFO = 560 bytes).
    [Fact]
    public void DeviceInfoMatchesWin32Size() =>
        Assert.Equal(560, Marshal.SizeOf<Native.BLUETOOTH_DEVICE_INFO>());

    [Fact]
    public void SearchParamsMatchesWin32Size() =>
        Assert.Equal(40, Marshal.SizeOf<Native.BLUETOOTH_DEVICE_SEARCH_PARAMS>());

    [Fact]
    public void AddressIsAtOffset8() =>
        Assert.Equal(8, Marshal.OffsetOf<Native.BLUETOOTH_DEVICE_INFO>("Address").ToInt32());
}

public class IoctlTests
{
    // CTL_CODE(FILE_DEVICE_BLUETOOTH=0x41, 0x03, METHOD_BUFFERED=0, FILE_ANY_ACCESS=0)
    [Fact]
    public void DisconnectIoctlCode() =>
        Assert.Equal((0x41u << 16) | (0u << 14) | (0x03u << 2) | 0u, Native.IOCTL_BTH_DISCONNECT_DEVICE);

    [Fact]
    public void StoreListsAddresses()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.Guid.NewGuid() + ".txt");
        try
        {
            var s = new ServiceStore(path);
            s.Set(42, new[] { BluetoothServices.AudioSink });
            Assert.Equal(new ulong[] { 42 }, s.Addresses);
        }
        finally { System.IO.File.Delete(path); }
    }
}
