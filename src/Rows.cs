// Risk rule and popup rows: pure logic, no drawing.
using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace GearBattery
{
    enum Accent { Normal, Charging, Risk }

    static class Risk
    {
        public static readonly int[] Choices = { 5, 10, 15, 20, 25 };
        public static int Threshold = 15;   // at risk below this % (chosen in the tray menu)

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
            return Prefs.Visible(d) && !d.Unsupported && !d.LevelUnknown && !d.Charging && !d.Full && d.Level < ThresholdFor(d);
        }

        public static int ThresholdFor(Device d)
        {
            int own = Prefs.Device(d.Key).Threshold;
            return own > 0 ? own : Threshold;
        }

        public static bool Any(IEnumerable<Device> ds)
        {
            foreach (var d in ds) if (IsAtRisk(d)) return true;
            return false;
        }
    }

    class Row
    {
        public string Key, Name, Model, Detail;
        public DeviceKind Kind;
        public int Level;
        public Accent Accent;
        public bool Unsupported, Opens;   // Opens: a click shows its history
        // while the popup moves: level on screen (-1 = Level), pointer over it, pressed (0 to 1), chosen with the keyboard
        public double Shown = -1, Hot, Press;
        public bool Focus;
    }

    static class Rows
    {
        // what a screen reader says
        public static string Spoken(Row r)
        {
            return r.Model + (r.Level < 0 ? "" : ", " + r.Level + "%") + (string.IsNullOrEmpty(r.Detail) ? "" : ", " + r.Detail);
        }

        public static List<Row> Build(IEnumerable<Device> ds, Func<Device, string> estimate)
        {
            var rows = new List<Row>();
            foreach (var d in ds)
            {
                if (!Prefs.Visible(d)) continue;
                string e;
                if (d.Unsupported) e = Strings.Unsupported;
                else if (d.Full) e = Strings.FullyCharged;
                else if (!Prefs.ShowTimes || (d.LevelUnknown && d.Charging)) e = d.Charging ? Strings.Charging : "";
                else e = estimate(d) ?? Strings.Learning;
                rows.Add(new Row
                {
                    Key = d.Key, Name = d.Name, Model = Prefs.DisplayName(d), Kind = d.Kind, Level = d.Unsupported || d.LevelUnknown ? -1 : d.Level, Detail = e, Unsupported = d.Unsupported, Opens = !d.Unsupported,
                    Accent = d.Charging ? Accent.Charging : Risk.IsAtRisk(d) ? Accent.Risk : Accent.Normal
                });
            }
            return rows;
        }
    }
}
