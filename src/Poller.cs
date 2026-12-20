// One background thread for all periodic work: the 30 s poll, the 2.5 s "no answer" check and on-demand jobs.
// The thread pool retires its idle thread between 30 s polls and starts a new one each time; every dead thread
// kept its thread handle and 4 events until a garbage collection, which this app almost never triggers.
using System;
using System.Collections.Generic;
using System.Threading;

namespace GearBattery
{
    sealed class Poller
    {
        readonly Action tick, late;
        readonly int periodMs, lateMs;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Queue<Action> jobs = new Queue<Action>();
        readonly object gate = new object();
        DateTime nextTick, lateDue = DateTime.MaxValue;
        volatile bool stop;
        Thread thread;

        public Poller(Action tick, int periodMs, Action late, int lateMs)
        {
            this.tick = tick; this.periodMs = periodMs; this.late = late; this.lateMs = lateMs;
        }

        public void Start(int firstTickMs)
        {
            nextTick = DateTime.UtcNow.AddMilliseconds(firstTickMs);
            thread = new Thread(Loop) { IsBackground = true, Name = "poller" };
            thread.Start();
        }

        public void Stop() { stop = true; wake.Set(); if (thread != null) thread.Join(2000); }

        // run the "no answer" check lateMs from now; arming again moves it, it never runs twice
        public void ArmLate()
        {
            lock (gate) lateDue = DateTime.UtcNow.AddMilliseconds(lateMs);
            wake.Set();
        }

        // run a job on the poller thread as soon as it is free
        public void Post(Action job)
        {
            lock (gate) jobs.Enqueue(job);
            wake.Set();
        }

        void Loop()
        {
            while (!stop)
            {
                Action job = null; bool runLate = false, runTick = false; int wait;
                lock (gate)
                {
                    var now = DateTime.UtcNow;
                    if (jobs.Count > 0) job = jobs.Dequeue();
                    else if (now >= lateDue) { runLate = true; lateDue = DateTime.MaxValue; }
                    else if (now >= nextTick) { runTick = true; nextTick = now.AddMilliseconds(periodMs); }
                    DateTime due = lateDue < nextTick ? lateDue : nextTick;
                    wait = job != null || runLate || runTick ? 0 : (int)Math.Max(1, Math.Min(int.MaxValue, (due - now).TotalMilliseconds));
                }
                if (wait > 0) { wake.WaitOne(wait); continue; }
                try { if (job != null) job(); else if (runLate) late(); else tick(); }
                catch { }   // one failed poll must not end the polling
            }
        }
    }
}
