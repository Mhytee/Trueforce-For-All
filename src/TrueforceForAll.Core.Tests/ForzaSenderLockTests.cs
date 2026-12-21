using TrueforceForAll.Core;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    // One sender at a time on the Forza port (ForzaSenderLock.cs).
    public class ForzaSenderLockTests
    {
        private const long F = 1000;   // ticks per second: 1 tick = 1 ms

        [Fact]
        public void FirstSenderTakesTheLock_AndASecondIsIgnored()
        {
            var l = new ForzaSenderLock();
            Assert.True(l.Accept("A", false, 0, F, out var from, out _));
            Assert.Equal("", from);
            Assert.False(l.Accept("B", false, 10, F, out _, out bool ignored));
            Assert.True(ignored);
            Assert.True(l.Accept("A", false, 20, F, out from, out _));
            Assert.Null(from);
        }

        [Fact]
        public void APreferredSender_WinsOverAnotherOne()
        {
            var l = new ForzaSenderLock();
            l.Accept("mod", false, 0, F, out _, out _);
            Assert.True(l.Accept("bridge", true, 10, F, out var from, out _));
            Assert.Equal("mod", from);
            Assert.False(l.Accept("mod", false, 20, F, out _, out _));
        }

        [Fact]
        public void APreferredSendersOtherPackets_StillCount()
        {
            // A sender stays preferred through packets that do not show why
            // (an empty packet while its game is paused, say).
            var l = new ForzaSenderLock();
            l.Accept("bridge", true, 0, F, out _, out _);
            Assert.True(l.Accept("bridge", false, 10, F, out _, out _));
            Assert.False(l.Accept("mod", false, 20, F, out _, out _));
        }

        [Fact]
        public void ASilentSender_HandsOverAfterASecond()
        {
            var l = new ForzaSenderLock();
            l.Accept("A", true, 0, F, out _, out _);
            Assert.False(l.Accept("B", false, 900, F, out _, out _));
            Assert.True(l.Accept("B", false, 1100, F, out var from, out _));
            Assert.Equal("A", from);
        }

        [Fact]
        public void Reset_ForgetsTheSender()
        {
            var l = new ForzaSenderLock();
            l.Accept("A", false, 0, F, out _, out _);
            l.Reset();
            Assert.True(l.Accept("B", false, 1, F, out _, out _));
            Assert.Equal("B", l.Sender);
        }
    }
}
