// User settings: general and per device. Stored in HKCU\Software\GearBattery; nothing leaves the PC.
using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace GearBattery
{
    enum ThemeMode { System = 0, Dark = 1, Light = 2 }

    class DevicePrefs
    {
        public string Name = "";     // empty = model name
        public bool Hidden;
        public int Threshold;        // 0 = the general alert
    }

    static class Prefs
    {
        const string Key = @"Software\GearBattery", DevKey = @"Software\GearBattery\Devices";
        public static ThemeMode Theme = ThemeMode.System;
        public static bool ShowTimes = true, NotifyFull = true;
        public static bool AirPods;          // listen for AirPods and Beats; off by default
        public static int Animations = -1;   // -1 = as in Windows, 0 = off, 1 = on
        public static string Language = "";   // "" = the Windows language
        public static System.Windows.Forms.Keys Hotkey = System.Windows.Forms.Keys.None;   // hotkey; off by default
        static readonly Dictionary<string, DevicePrefs> devices = new Dictionary<string, DevicePrefs>();

        public static DevicePrefs Device(string key)
        {
            DevicePrefs p;
            lock (devices) if (!devices.TryGetValue(key, out p)) devices[key] = p = new DevicePrefs();
            return p;
        }

        // for the poller thread: looks without adding an entry
        public static bool IsHidden(string key)
        {
            DevicePrefs p;
            lock (devices) return devices.TryGetValue(key, out p) && p.Hidden;
        }

        public static string DisplayName(Device d)
        {
            string n = Device(d.Key).Name;
            return string.IsNullOrEmpty(n) || n.Trim().Length == 0 ? d.Model : n.Trim();
        }

        public static bool Visible(Device d) { return d.Connected && !Device(d.Key).Hidden; }

        internal static void ResetForTest() { devices.Clear(); Theme = ThemeMode.System; ShowTimes = true; NotifyFull = true; AirPods = false; Animations = -1; Language = ""; Hotkey = System.Windows.Forms.Keys.None; }

        static int ReadInt(RegistryKey k, string name, int def)
        {
            object v = k == null ? null : k.GetValue(name);
            return v is int ? (int)v : def;
        }

        public static void Load()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    int t = ReadInt(k, "Theme", 0);
                    Theme = t >= 0 && t <= 2 ? (ThemeMode)t : ThemeMode.System;
                    ShowTimes = ReadInt(k, "ShowTimes", 1) != 0;
                    NotifyFull = ReadInt(k, "NotifyFull", 1) != 0;
                    AirPods = ReadInt(k, "AirPods", 0) != 0;
                    int an = ReadInt(k, "Animations", -1);
                    Animations = an >= -1 && an <= 1 ? an : -1;
                    object lang = k == null ? null : k.GetValue("Language");
                    Language = lang is string && Lang.Codes().Contains((string)lang) ? (string)lang : "";
                    var hk = (System.Windows.Forms.Keys)ReadInt(k, "Hotkey", 0);
                    Hotkey = GearBattery.Hotkey.Valid(hk) ? hk : System.Windows.Forms.Keys.None;
                }
                using (var k = Registry.CurrentUser.OpenSubKey(DevKey))
                    if (k != null)
                        foreach (var name in k.GetSubKeyNames())
                            using (var dk = k.OpenSubKey(name))
                            {
                                var p = Device(name);
                                object n = dk.GetValue("Name");
                                p.Name = n as string ?? "";
                                p.Hidden = ReadInt(dk, "Hidden", 0) != 0;
                                int th = ReadInt(dk, "LowBattery", 0);
                                p.Threshold = th == 0 || Array.IndexOf(Risk.Choices, th) >= 0 ? th : 0;
                            }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    k.SetValue("Theme", (int)Theme, RegistryValueKind.DWord);
                    k.SetValue("ShowTimes", ShowTimes ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("NotifyFull", NotifyFull ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("AirPods", AirPods ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("Animations", Animations, RegistryValueKind.DWord);
                    k.SetValue("Language", Language ?? "", RegistryValueKind.String);
                    k.SetValue("Hotkey", (int)Hotkey, RegistryValueKind.DWord);
                }
                foreach (var e in devices)
                    using (var dk = Registry.CurrentUser.CreateSubKey(DevKey + "\\" + e.Key))
                    {
                        dk.SetValue("Name", e.Value.Name ?? "", RegistryValueKind.String);
                        dk.SetValue("Hidden", e.Value.Hidden ? 1 : 0, RegistryValueKind.DWord);
                        dk.SetValue("LowBattery", e.Value.Threshold, RegistryValueKind.DWord);
                    }
            }
            catch { }
        }

        // reset everything (startup with Windows is left as is; the user's own photos are deleted separately)
        public static void ResetAll()
        {
            ResetForTest();
            try { Registry.CurrentUser.DeleteSubKeyTree(DevKey, false); } catch { }
            Save();
            Risk.Save(15);
            Reminder.Save(true);
        }
    }
}
