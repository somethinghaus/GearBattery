// Todos os textos que o utilizador vê. Um language pack futuro só precisa de substituir estes valores.
namespace GearBattery
{
    static class Strings
    {
        public const string AppName = "GearBattery";
        public static string NoDevices = "No devices connected";
        public static string Learning = "learning…";
        public static string FullyCharged = "fully charged";
        public static string FullIn = "full in {0}";        // {0}: tempo, ex. "~1 h 10"
        public static string Left = "{0} left";              // {0}: tempo, ex. "~14 h"
        public static string Open = "Open GearBattery";
        public static string StartWithWindows = "Start with Windows";
        public static string LowBatteryAlert = "Low battery alert";
        public static string Below = "Below {0}%";
        public static string DevicePictures = "Device pictures";
        public static string ChoosePicture = "Choose picture…";
        public static string DefaultIcon = "Use default icon";
        public static string NoDevicesYet = "Connect a device first";
        public static string PictureFilter = "Pictures (PNG, JPG)|*.png;*.jpg;*.jpeg;*.bmp";
        public static string PictureFailed = "Could not use this picture";
        public static string RemindMe = "Remind me to charge";
        public static string ReminderTitle = "{0} at {1}%";            // {0}: dispositivo, {1}: nível
        public static string ReminderText = "Charge it before your next match.";
        public static string Quit = "Quit";
    }
}
