// Dispositivos: estado comum a todas as marcas.
using System;

namespace GearBattery
{
    enum DeviceKind { Mouse, Headset, Keyboard }

    enum DevState { NoReceiver, Off, Sleep, Ok }

    class Device
    {
        public string Key, Name, Model;   // Key: identificação estável (histórico), ex. "lg-sl2"
        public DeviceKind Kind;
        public bool IsMouse { get { return Kind == DeviceKind.Mouse; } set { Kind = value ? DeviceKind.Mouse : DeviceKind.Headset; } }
        public bool Connected { get { return State == DevState.Ok; } }
        public DevState State = DevState.NoReceiver;
        public int Level;
        public bool Charging, Full;
        public DateTime LastQuery, LastReply;
        int pending = -1, pendingCount;

        // Suaviza a leitura: a bateria oscila entre passos vizinhos (ex.: 30 ↔ 40).
        // Sem carregar, uma descida precisa de 2 leituras iguais seguidas e uma subida de 3.
        public void Accept(int raw, bool charging, bool full)
        {
            bool wasOk = State == DevState.Ok;
            bool chargeChanged = charging != Charging || full != Full;
            Charging = charging; Full = full;
            if (!wasOk || charging || full || chargeChanged || raw == Level)
            {
                Level = raw; pending = -1; pendingCount = 0;
                return;
            }
            if (raw == pending) pendingCount++; else { pending = raw; pendingCount = 1; }
            if (pendingCount >= (raw > Level ? 3 : 2)) { Level = raw; pending = -1; pendingCount = 0; }
        }

        public string StatusText
        {
            get
            {
                switch (State)
                {
                    case DevState.NoReceiver: return "Receiver não ligado";
                    case DevState.Off: return IsMouse ? "Desligado" : "Desligados";
                    case DevState.Sleep: return IsMouse ? "A dormir" : "Em repouso";
                }
                if (Full) return Model + " · carga completa";
                if (Charging) return Model + " · a carregar";
                return Model;
            }
        }
    }
}
