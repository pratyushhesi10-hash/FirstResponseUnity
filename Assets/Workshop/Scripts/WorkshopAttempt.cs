using System;
using System.Collections.Generic;

namespace FirstResponse.Workshop
{
    public enum RunMode { Training, Certification }
    public enum RunPhase { ModeSelect, Briefing, Running, Debrief }
    public enum RunEvent { Began, Pickup, Miss, Recovered, Completed, TimedOut, Abandoned, OutOfReach,
        CaseOpened, WipeTaken, SwabTaken, DressingTaken, OpenedPack, WrongTool, Discarded, Cleaned, Dried, Covered, SetDown }

    public sealed class WorkshopAttempt
    {
        public readonly struct Entry
        {
            public readonly RunEvent Kind;
            public readonly double Seconds;
            public Entry(RunEvent kind, double seconds) { Kind = kind; Seconds = seconds; }
        }

        private readonly List<Entry> events = new List<Entry>();
        private readonly double start;
        public IReadOnlyList<Entry> Events => events;
        public CareSequence Care { get; } = new CareSequence();
        public RunMode Mode { get; }
        public RunEvent? Outcome { get; private set; }
        public int Misses { get; private set; }

        public WorkshopAttempt(RunMode mode, double now)
        {
            Mode = mode;
            start = now;
            events.Add(new Entry(RunEvent.Began, 0));
        }

        public double Elapsed(double now) =>
            Outcome.HasValue ? events[events.Count - 1].Seconds : Math.Max(0, now - start);

        public void Record(RunEvent kind, double now)
        {
            if (Outcome.HasValue) return;
            events.Add(new Entry(kind, Elapsed(now)));
            if (kind == RunEvent.Miss) Misses++;
            if (kind == RunEvent.Completed || kind == RunEvent.TimedOut ||
                kind == RunEvent.Abandoned || kind == RunEvent.OutOfReach)
                Outcome = kind;
        }
    }
}
