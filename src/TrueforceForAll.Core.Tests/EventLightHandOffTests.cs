// Event lighting's two rules that need neither SimHub nor a wheel
// (src/TrueforceForAll.Plugin/EventLightHandOff.cs), from the 2026-12-06 audit.
//
// The hand-off is what keeps the event worker from putting an event color into
// a slot between another writer's steps, which could get the event color backed
// up as the user's own. The retry spacing is what keeps a failed write-back of
// the user's colors as a debt without a slot write on every pass.

using System.Threading;
using System.Threading.Tasks;
using TrueforceForAll.Plugin;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    public class EventSlotHandOffTests
    {
        [Fact]
        public void ABeginHoldsTheWorkerUntilItsEnd()
        {
            var h = new EventSlotHandOff();
            Assert.False(h.WriterActive(1000));
            h.Begin(1000);
            Assert.True(h.WriterActive(1001));
            h.End();
            Assert.False(h.WriterActive(1002));
        }

        [Fact]
        public void OverlappingWritersNeedEveryEnd()
        {
            var h = new EventSlotHandOff();
            h.Begin(0);
            h.Begin(10);
            h.End();
            Assert.True(h.WriterActive(20));
            h.End();
            Assert.False(h.WriterActive(30));
        }

        [Fact]
        public void MoreEndsThanBeginsStayAtZero()
        {
            var h = new EventSlotHandOff();
            h.End();
            h.End();
            h.Begin(0);
            Assert.True(h.WriterActive(1));
            h.End();
            Assert.False(h.WriterActive(2));
        }

        [Fact]
        public void AWriterThatNeverEndsLetsGoAfterTheLimit()
        {
            var h = new EventSlotHandOff();
            h.Begin(100);
            Assert.True(h.WriterActive(100 + EventSlotHandOff.MaxMs - 1));
            Assert.False(h.WriterActive(100 + EventSlotHandOff.MaxMs));
            // A later writer starts the clock again.
            h.Begin(100 + EventSlotHandOff.MaxMs + 5);
            Assert.True(h.WriterActive(100 + EventSlotHandOff.MaxMs + 6));
        }

        [Fact]
        public void BeginsAndEndsFromManyThreadsBalance()
        {
            var h = new EventSlotHandOff();
            Parallel.For(0, 64, i =>
            {
                for (int k = 0; k < 1000; k++) { h.Begin(0); h.End(); }
            });
            Assert.False(h.WriterActive(1));
        }
    }

    public class EventPutBackRulesTests
    {
        [Fact]
        public void TheWaitDoublesThenSettles()
        {
            Assert.Equal(1000, EventPutBackRules.RetryMs(1, false));
            Assert.Equal(2000, EventPutBackRules.RetryMs(2, false));
            Assert.Equal(4000, EventPutBackRules.RetryMs(3, false));
            Assert.Equal(EventLookRules.HoldOffMs, EventPutBackRules.RetryMs(4, false));
            Assert.Equal(EventLookRules.HoldOffMs, EventPutBackRules.RetryMs(40, false));
        }

        [Fact]
        public void WhileDrivingOnAnotherPatternItWaitsLonger()
        {
            // Each attempt selects the owed slot for a moment, which shows.
            Assert.Equal(4000, EventPutBackRules.RetryMs(3, true));
            Assert.Equal(30000, EventPutBackRules.RetryMs(4, true));
        }

        [Fact]
        public void TheSettledWaitStillHoldsTheSaveOff()
        {
            // Measured on the wheel: 16 s of quiet did not save. Every attempt
            // starts with a select step, so two of them must fit inside that,
            // or an event color could be saved while the colors wait to go back.
            Assert.True(EventPutBackRules.RetryMs(4, false) * 2 <= EventLookRules.SaveQuietLoMs);
        }
    }
}
