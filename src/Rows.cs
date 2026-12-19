// Regra de risco e linhas do popup: lógica pura, sem desenho.
using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace GearBattery
{
    enum Accent { Normal, Charging, Risk }

    static class Risk
    {
        public static readonly int[] Choices = { 5, 10, 15, 20, 25 };
        public static int Threshold = 15;   // em risco abaixo deste % (escolhido no menu da tray)

        const string Key = @"Software\GearBattery", Value = "LowBattery";

        public static void Load()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    object v = k == null ? null : k.GetValue(Value);
                    if (v is int && Array.IndexOf(Choices, (int)v) >= 0) Threshold = (int)v;
                }
            }
            catch { }
        }

        public static void Save(int pct)
        {
            Threshold = pct;
            try { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Value, pct, RegistryValueKind.DWord); }
            catch { }
        }

        public static bool IsAtRisk(Device d)
        {
            return d.Connected && !d.Charging && !d.Full && d.Level < Threshold;
        }

        public static bool Any(IEnumerable<Device> ds)
        {
            foreach (var d in ds) if (IsAtRisk(d)) return true;
            return false;
        }
    }

    class Row
    {
        public string Name, Model, Detail;
        public DeviceKind Kind;
        public int Level;
        public Accent Accent;
    }

    static class Rows
    {
        public const string Empty = "No devices connected";
        public const string Learning = "learning…";

        public static List<Row> Build(IEnumerable<Device> ds, Func<Device, string> estimate)
        {
            var rows = new List<Row>();
            foreach (var d in ds)
            {
                if (!d.Connected) continue;
                string e = d.Full ? "fully charged" : estimate(d);
                if (e == null) e = Learning;
                rows.Add(new Row
                {
                    Name = d.Name, Model = d.Model, Kind = d.Kind, Level = d.Level, Detail = e,
                    Accent = d.Charging ? Accent.Charging : Risk.IsAtRisk(d) ? Accent.Risk : Accent.Normal
                });
            }
            return rows;
        }
    }
}
