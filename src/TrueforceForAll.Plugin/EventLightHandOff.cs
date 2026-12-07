// Two small rules of the event lighting engine (TrueforcePlugin.EventLights.cs),
// kept apart from SimHub and the wheel so they can be tested on their own.

using System.Threading;

namespace TrueforceForAll.Plugin
{
    /// <summary>Another writer (a pattern pick, a car's colors, a slot being
    /// given back) is working on one of the wheel's slots. While it is, the
    /// event worker stands still and a preview gives way.
    ///
    /// Without it the worker could act between the other writer's steps: put
    /// an event color back into a slot just before that writer read the slot
    /// and kept what it found as the user's own colors (audit, 2026-12-06).
    ///
    /// A count, because two writers can overlap, and a time limit, so a
    /// writer that never says it finished cannot stop event lighting for
    /// good. Safe to read from any thread.</summary>
    public sealed class EventSlotHandOff
    {
        /// <summary>The longest a writer holds the worker still. A slot write
        /// with its backup and read-back takes well under a second.</summary>
        public const int MaxMs = 8000;

        private int _count;
        private long _untilMs;

        public void Begin(long nowMs)
        {
            Interlocked.Exchange(ref _untilMs, nowMs + MaxMs);
            Interlocked.Increment(ref _count);
        }

        /// <summary>One writer finished. More ends than begins stay at zero.</summary>
        public void End()
        {
            int c;
            do
            {
                c = Volatile.Read(ref _count);
                if (c <= 0) return;
            }
            while (Interlocked.CompareExchange(ref _count, c - 1, c) != c);
        }

        /// <summary>True while a writer that began is still at work.</summary>
        public bool WriterActive(long nowMs)
            => Volatile.Read(ref _count) > 0 && nowMs < Interlocked.Read(ref _untilMs);
    }

    /// <summary>When to try again after the user's own colors could not be
    /// written back into their slot. The debt is kept until a write is
    /// acknowledged; this only spaces the attempts, so a wheel that stops
    /// answering is not sent a slot write on every pass.</summary>
    public static class EventPutBackRules
    {
        /// <summary>The wait after the <paramref name="fails"/>th failed attempt
        /// in a row: 1, 2, 4, then 8 s. 8 s keeps a select step going out well
        /// inside the shortest quiet the wheel was seen to save after, so an
        /// event color is not saved while it waits. 30 s instead when the
        /// wheel is on another pattern while driving: each attempt selects the
        /// owed slot for a moment, which shows on the rim.</summary>
        public static int RetryMs(int fails, bool awayWhileDriving)
        {
            if (fails <= 1) return 1000;
            if (fails == 2) return 2000;
            if (fails == 3) return 4000;
            return awayWhileDriving ? 30000 : EventLookRules.HoldOffMs;
        }
    }
}
