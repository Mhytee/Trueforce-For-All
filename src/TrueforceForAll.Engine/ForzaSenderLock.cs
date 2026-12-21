// One sender at a time on the Forza port.
//
// Two programs can end up sending to the same port, two copies of a game or a
// game and another tool's Forza-format export. Mixed together the packets
// alternate between sources every few milliseconds (real bumps one packet,
// zero the next), which the effects feel as twitching and SimHub, fed through
// our forward, sees as a car that changes its mind.
//
// So the listener reads one sender. A sender the listener marks as preferred
// wins over one that is not; otherwise the first one heard keeps it. The lock
// moves only when its sender has been silent for a second (it closed, or its
// game did). Every UDP packet carries the sender's address, which is what
// identifies a sender here.

namespace TrueforceForAll.Core
{
    public sealed class ForzaSenderLock
    {
        /// <summary>Silence after which another sender may take over.</summary>
        public const double HandOverAfterMs = 1000;

        private string _sender;
        private bool _preferred;
        private long _lastTicks;

        /// <summary>The sender being read, or null before the first packet.</summary>
        public string Sender => _sender;

        /// <summary>Whether to read this packet. <paramref name="switchedFrom"/>
        /// is set (to the previous sender, or "" for the first) when the lock
        /// moves to <paramref name="sender"/>; <paramref name="ignored"/> when
        /// another sender's packet is turned away. A sender is preferred once
        /// any of its packets was.</summary>
        public bool Accept(string sender, bool preferred, long nowTicks, long ticksPerSecond,
                           out string switchedFrom, out bool ignored)
        {
            switchedFrom = null;
            ignored = false;
            bool lockStale = _sender == null
                || (nowTicks - _lastTicks) * 1000.0 / ticksPerSecond > HandOverAfterMs;
            if (sender == _sender)
            {
                _lastTicks = nowTicks;
                if (preferred) _preferred = true;
                return true;
            }
            if (lockStale || (preferred && !_preferred))
            {
                switchedFrom = _sender ?? "";
                _sender = sender;
                _preferred = preferred;
                _lastTicks = nowTicks;
                return true;
            }
            ignored = true;
            return false;
        }

        /// <summary>Forget the sender, as a fresh listener starts.</summary>
        public void Reset()
        {
            _sender = null;
            _preferred = false;
            _lastTicks = 0;
        }
    }
}
