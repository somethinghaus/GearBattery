// Todos os textos que o utilizador vê. Um language pack futuro só precisa de substituir estes valores.
namespace GearBattery
{
    static class Strings
    {
        public const string AppName = "GearBattery";
        public static string NoDevices = "No devices connected";
        public static string Learning = "learning…";
        public static string FullyCharged = "fully charged";
        public static string Charging = "charging";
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
        public static string ReminderText = "Plug it in when you have a moment.";
        public static string FullTitle = "{0} is fully charged";
        public static string FullText = "You can unplug it now.";
        public static string Quit = "Quit";
        public static string HotkeyOff = "Off";
        public static string Shortcut = "Keyboard shortcut";
        public static string ShortcutSub = "Opens GearBattery from anywhere. Click, then press the keys; Backspace turns it off";
        public static string PressKeys = "Press keys…";
        public static string ShortcutHint = "Use Ctrl or Alt + another key";
        public static string ShortcutTaken = "Used by another app";
        public static string SettingsMenu = "Settings…";
        public static string SettingsTitle = "Settings";
        public static string General = "General";
        public static string Theme = "Theme";
        public static string ThemeSystem = "Use Windows setting";
        public static string ThemeDark = "Dark";
        public static string ThemeLight = "Light";
        public static string ShowTimes = "Show time estimates";
        public static string ShowTimesSub = "Time left on battery and time until full";
        public static string Alerts = "Alerts";
        public static string LowBatterySub = "The icon turns orange below this level";
        public static string RemindSub = "A silent notification, never while a game or video is full screen";
        public static string NotifyFull = "Tell me when fully charged";
        public static string NotifyFullSub = "So you can unplug the cable";
        public static string DevicesTitle = "Devices";
        public static string ConnectedAt = "Connected · {0}%";
        public static string NotConnected = "Not connected";
        public static string DeviceName = "Name";
        public static string DeviceNameSub = "Leave empty to use the model name";
        public static string Picture = "Picture";
        public static string PictureSub = "PNG or JPG; a white background is removed";
        public static string ChooseShort = "Choose…";
        public static string DefaultShort = "Default";
        public static string SameAsGeneral = "Same as general ({0}%)";
        public static string OwnAlertSub = "For this device only";
        public static string ShowDevice = "Show in GearBattery";
        public static string ShowDeviceSub = "When off, it never appears or raises an alert";
        public static string About = "About";
        public static string AboutSub = "Free and open source. Icons: Material Symbols by Google (Apache 2.0).";
        public static string Reset = "Reset settings";
        public static string ResetShort = "Reset";
        public static string ResetSub = "Names, alerts, theme and hidden devices. Pictures are kept.";
        public static string ResetAsk = "Reset all GearBattery settings? Your device pictures are kept.";
    }
}
