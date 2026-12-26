// Movement of the popup: springs that can change their mind halfway, drawn once per screen refresh.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace GearBattery
{
    // One value on a critically damped spring: fast start, soft landing, no bounce. A new target keeps the
    // place and the speed of that moment, so turning around never jumps.
    sealed class Motion
    {
        const double Eps = 0.002;   // of the distance: less than a pixel or a step of opacity
        double from, speed, start, omega, end;
        public double Target { get; private set; }

        public Motion(double value) { Target = value; }

        public void Go(double target, double omega, double now, bool animate)
        {
            if (animate && target == Target) return;
            double x = At(now), v = SpeedAt(now);
            Target = target;
            if (!animate || (x == target && v == 0)) { end = now; return; }
            from = x; speed = v; start = now; this.omega = omega;
            // when the distance left is negligible: found by stepping, at most 1 s
            double span = Math.Max(Math.Abs(x - target), Math.Abs(v) / omega);
            double t = 0.02; while (t < 1 && Bound(t) > Eps * span) t += 0.01;
            end = now + t;
        }

        double Bound(double t) { double d = from - Target, c = speed + omega * d; return (Math.Abs(d) + Math.Abs(c) * t) * Math.Exp(-omega * t); }

        public bool Settled(double now) { return now >= end; }

        public double At(double now)
        {
            if (Settled(now)) return Target;
            double t = Math.Max(0, now - start), d = from - Target, c = speed + omega * d;
            return Target + (d + c * t) * Math.Exp(-omega * t);
        }

        double SpeedAt(double now)
        {
            if (Settled(now)) return 0;
            double t = Math.Max(0, now - start), c = speed + omega * (from - Target);
            return (speed - omega * c * t) * Math.Exp(-omega * t);
        }

        public static double Now { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }

        // the choice in the settings, or Windows > Accessibility > Visual effects > Animation effects
        public static bool Allowed
        {
            get
            {
#if DEVTOOLS
                if (Force.HasValue) return Force.Value;
#endif
                int on; bool windows = true;
                try { windows = !SystemParametersInfo(0x1042, 0, out on, 0) || on != 0; } catch { }
                return Decide(windows);
            }
        }
        internal static bool Decide(bool windows) { return Prefs.Animations < 0 ? windows : Prefs.Animations == 1; }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int p, out int value, int f);
#if DEVTOOLS
        public static bool? Force;   // for the UI test
#endif
    }

    // Asks a window for a frame once per screen refresh until it answers that it is done. A WinForms timer manages
    // about 64 a second. The thread is made on the first movement and sleeps between movements. A sent message,
    // not Control.Invoke: that one leaves an event handle behind for every frame.
    static class Frames
    {
        public const int Message = 0x8000 + 71;   // WM_APP: the window draws a frame and returns 1 while it needs more
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        static readonly AutoResetEvent go = new AutoResetEvent(false);
        static readonly object gate = new object();
        static IntPtr target; static Thread thread;

        public static void Run(IntPtr window)
        {
            lock (gate)
            {
                target = window;
                if (thread == null) { thread = new Thread(Loop) { IsBackground = true, Name = "frames" }; thread.Start(); }
            }
            go.Set();
        }

        static void Loop()
        {
            while (true)
            {
                go.WaitOne();
                IntPtr h;
                lock (gate) h = target;
                bool more = true;
                while (more)
                {
                    long t = Stopwatch.GetTimestamp();
                    int hr; try { hr = DwmFlush(); } catch { hr = -1; }
                    if (hr != 0 || Stopwatch.GetTimestamp() - t < Stopwatch.Frequency / 2000) Thread.Sleep(1);   // never spin
                    more = SendMessage(h, Message, IntPtr.Zero, IntPtr.Zero) == (IntPtr)1;   // 0 when the window is gone
                }
            }
        }
    }
}
