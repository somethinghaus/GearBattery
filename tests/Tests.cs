// Testes sem framework: cada teste é um método; o programa imprime PASS n ou FAIL <nome> e sai com 0/1.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace GearBattery.Tests
{
    static class Program
    {
        static int Main()
        {
            int pass = 0, fail = 0;
            foreach (var m in typeof(Program).GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
            {
                if (!m.Name.StartsWith("T_")) continue;
                try { m.Invoke(null, null); pass++; }
                catch (TargetInvocationException e) { fail++; Console.WriteLine("FAIL " + m.Name.Substring(2) + ": " + e.InnerException.Message); }
            }
            Console.WriteLine(fail == 0 ? "PASS " + pass : "FAILED " + fail + " of " + (pass + fail));
            return fail == 0 ? 0 : 1;
        }

        static void Eq<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(what + ": expected " + expected + ", got " + actual);
        }
        static void True(bool c, string what) { if (!c) throw new Exception(what); }

        // ---------------------------------------------------------------- Task 1
        static void T_History_MigratesOldKeys()
        {
            Eq("aula-x5", History.MigrateKey("M"), "M");
            Eq("mchose-v9", History.MigrateKey("H"), "H");
            Eq("lg-sl2", History.MigrateKey("lg-sl2"), "lg-sl2");
        }

        static void T_Device_ConnectedOnlyWhenOk()
        {
            foreach (DevState s in new[] { DevState.Off, DevState.Sleep, DevState.NoReceiver })
                True(!new Device { State = s }.Connected, s + " should not be connected");
            True(new Device { State = DevState.Ok }.Connected, "Ok should be connected");
        }
    }
}
