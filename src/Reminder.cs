// Lembrete para carregar: uma vez por descarga, nunca com um jogo à frente (fica guardado para depois).
// Lógica pura aqui; o aviso e a deteção do jogo estão no App.
using System.Collections.Generic;
using Microsoft.Win32;

namespace GearBattery
{
    static class Reminder
    {
        public static bool Enabled = true;   // "Remind me to charge" no menu
        const string Key = @"Software\GearBattery", Value = "RemindCharge";
        const int Rearm = 5;                  // só volta a avisar depois de carregar ou de subir 5 pontos acima do limite
        static readonly Dictionary<string, bool> reminded = new Dictionary<string, bool>();

        public static void Load()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    object v = k == null ? null : k.GetValue(Value);
                    if (v is int) Enabled = (int)v != 0;
                }
            }
            catch { }
        }

        public static void Save(bool on)
        {
            Enabled = on;
            try { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Value, on ? 1 : 0, RegistryValueKind.DWord); }
            catch { }
        }

        internal static void ResetForTest() { reminded.Clear(); }

        // os dispositivos a lembrar agora (e marca-os); com um jogo à frente não devolve nenhum
        public static List<Device> Due(IEnumerable<Device> devices, bool gaming)
        {
            var due = new List<Device>();
            foreach (var d in devices)
            {
                if (!d.Connected) continue;
                bool done;
                reminded.TryGetValue(d.Key, out done);
                if (!Risk.IsAtRisk(d))
                {
                    if (done && (d.Charging || d.Full || d.Level >= Risk.Threshold + Rearm)) reminded[d.Key] = false;
                    continue;
                }
                if (done || !Enabled || gaming) continue;
                reminded[d.Key] = true;
                due.Add(d);
            }
            return due;
        }

        // há um lembrete à espera (para voltar a ver quando o jogo fechar)
        public static bool Pending(IEnumerable<Device> devices)
        {
            if (!Enabled) return false;
            foreach (var d in devices)
            {
                bool done;
                reminded.TryGetValue(d.Key, out done);
                if (!done && Risk.IsAtRisk(d)) return true;
            }
            return false;
        }
    }
}
