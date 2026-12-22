using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using BudsOff;
using Xunit;

public class SwitchAllTests
{
    private static readonly Guid[] Services = BluetoothServices.AudioServices.ToArray();

    [Fact]
    public void RunsAllServicesAtTheSameTime()
    {
        using (var allStarted = new CountdownEvent(Services.Length))
        {
            // Each call waits until every other call has started, so one-by-one calls would time out.
            var codes = BluetoothServices.SwitchAll(Services, g =>
            {
                allStarted.Signal();
                return allStarted.Wait(TimeSpan.FromSeconds(10)) ? 0 : 1460;
            });
            Assert.All(codes, c => Assert.Equal(0, c));
        }
    }

    [Fact]
    public void ReturnsCodesInOrderAndRetriesOnlyUnexpectedFailures()
    {
        var calls = new ConcurrentDictionary<Guid, int>();
        var codes = BluetoothServices.SwitchAll(Services, g =>
        {
            int n = calls.AddOrUpdate(g, 1, (_, c) => c + 1);
            if (g == Services[1]) return Native.ERROR_SERVICE_DOES_NOT_EXIST;
            if (g == Services[2]) return Native.ERROR_ACCESS_DENIED;
            if (g == Services[3]) return n == 1 ? 170 : 0; // busy the first time
            if (g == Services[4]) return 31;               // keeps failing
            return 0;
        });
        Assert.Equal(new[] { 0, Native.ERROR_SERVICE_DOES_NOT_EXIST, Native.ERROR_ACCESS_DENIED, 0, 31 }, codes);
        Assert.Equal(new[] { 1, 1, 1, 2, 2 }, Services.Select(g => calls[g]));
    }
}
