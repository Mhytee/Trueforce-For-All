using System.Collections.Generic;
using System.Net;
using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // The pure decisions behind the Forza port fix (ForzaPortFix.cs): where
    // SimHub moves, and when a SimHub forward would make the route a loop.
    public class ForzaPortFixTests
    {
        [Fact]
        public void PicksTheFirstFreePortAboveTheGamePort()
            => Assert.Equal(10000, ForzaPortFix.PickSimHubPort(9999, null, p => true));

        [Fact]
        public void SkipsPortsToAvoid_AndPortsInUse()
        {
            var inUse = new HashSet<int> { 10001 };
            int p = ForzaPortFix.PickSimHubPort(9999, new[] { 10000, 5300 }, x => !inUse.Contains(x));
            Assert.Equal(10002, p);
        }

        [Fact]
        public void NeverPicksTheGamePortItself()
            => Assert.NotEqual(9999, ForzaPortFix.PickSimHubPort(9999, null, p => true));

        [Fact]
        public void NothingFree_ReturnsZero()
            => Assert.Equal(0, ForzaPortFix.PickSimHubPort(9999, null, p => false));

        [Fact]
        public void TopOfTheRange_WrapsToRegisteredPorts()
        {
            int p = ForzaPortFix.PickSimHubPort(65535, null, x => true);
            Assert.Equal(1024, p);
        }

        [Fact]
        public void AThrowingProbe_CountsAsTaken()
        {
            int calls = 0;
            int p = ForzaPortFix.PickSimHubPort(9999, null, x => { if (calls++ == 0) throw new System.Exception(); return true; });
            Assert.Equal(10001, p);
        }

        [Fact]
        public void InvalidGamePort_ReturnsZero()
        {
            Assert.Equal(0, ForzaPortFix.PickSimHubPort(0, null, p => true));
            Assert.Equal(0, ForzaPortFix.PickSimHubPort(70000, null, p => true));
        }

        [Fact]
        public void ALocalForwardToThePort_IsALoop()
        {
            Assert.True(ForzaPortFix.ForwardsTo(new[] { new IPEndPoint(IPAddress.Loopback, 9999) }, 9999));
            Assert.True(ForzaPortFix.ForwardsTo(new[] { new IPEndPoint(IPAddress.Parse("127.0.0.2"), 9999) }, 9999));
            Assert.True(ForzaPortFix.ForwardsTo(new[] { new IPEndPoint(IPAddress.Any, 9999) }, 9999));
        }

        [Fact]
        public void OtherPortsOrHosts_AreNoLoop()
        {
            Assert.False(ForzaPortFix.ForwardsTo(new[] { new IPEndPoint(IPAddress.Loopback, 9998) }, 9999));
            Assert.False(ForzaPortFix.ForwardsTo(new[] { new IPEndPoint(IPAddress.Parse("192.168.1.50"), 9999) }, 9999));
            Assert.False(ForzaPortFix.ForwardsTo(null, 9999));
        }
    }
}
