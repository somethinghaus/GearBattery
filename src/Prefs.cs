// Definições do utilizador: gerais e por dispositivo. Ficam em HKCU\Software\GearBattery; nada sai do PC.
using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace GearBattery
{
    enum ThemeMode { System = 0, Dark = 1, Light = 2 }

    class DevicePrefs
    {
        public string Name = "";     // vazio = nome do modelo
        public bool Hidden;
        public int Threshold;        // 0 = o alerta geral
    }

    static class Prefs
    {
        const string Key = @"Software\GearBattery", DevKey = @"Software\GearBattery\Devices";
        public static ThemeMode Theme = ThemeMode.System;
        public static bool ShowTimes = true, NotifyFull = true;
        public static string Language = "";   // "" = a língua do Windows
        public static System.Windows.Forms.Keys Hotkey = System.Windows.Forms.Keys.None;   // atalho; desligado por defeito
        static readonly Dictionary<string, DevicePrefs> devices = new Dictionary<string, DevicePrefs>();

        public static DevicePrefs Device(string key)
        {
            DevicePrefs p;
            if (!devices.TryGetValue(key, out p)) devices[key] = p = new DevicePrefs();
            return p;
        }

        public static string DisplayName(Device d)
        {
            string n = Device(d.Key).Name;
            return string.IsNullOrEmpty(n) || n.Trim().Length == 0 ? d.Model : n.Trim();
        }

        public static bool Visible(Device d) { return d.Connected && !Device(d.Key).Hidden; }

        internal static void ResetForTest() { devices.Clear(); Theme = ThemeMode.System; ShowTimes = true; NotifyFull = true; Language = ""; Hotkey = System.Windows.Forms.Keys.None; }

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

        // volta tudo ao início (o arranque com o Windows fica como está; as fotos próprias são apagadas à parte)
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
