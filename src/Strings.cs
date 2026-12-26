// All the text the user sees, in English (US). It is the fallback: each language in lang\<code>.txt
// overrides these values (Lang.Apply). A new key here must be added to every file in lang\
// (the test T_Lang_EveryLanguageIsComplete fails until then).
namespace GearBattery
{
    static class Strings
    {
        public const string AppName = "GearBattery";   // the brand name is never translated

        public static string LanguageName = "English (United States)";

        // popup
        public static string NoDevices = "No devices connected";
        public static string Learning = "learning…";
        public static string FullyCharged = "fully charged";
        public static string Charging = "charging";
        public static string Unsupported = "not supported yet · click to report";
        public static string FullIn = "full in {0}";        // {0}: time, e.g. "~1 h 10"
        public static string Left = "{0} left";              // {0}: time, e.g. "~14 h"
        public static string History = "History";     // battery history of a device (popup title)
        public static string Back = "Back";
        public static string Hours24 = "24 h";
        public static string Days7 = "7 days";
        public static string Days30 = "30 days";
        public static string NoHistory = "No history yet";
        public static string Minutes = "~{0} min";
        public static string Hours = "~{0} h";
        public static string HoursMinutes = "~{0} h {1}";    // {1}: minutes with 2 digits

        // menu
        public static string Open = "Open GearBattery";
        public static string SettingsMenu = "Settings…";
        public static string Quit = "Quit";

        // notifications
        public static string ReminderTitle = "{0} at {1}%";            // {0}: device, {1}: level
        public static string ReminderText = "Plug it in when you have a moment.";
        public static string FullTitle = "{0} is fully charged";
        public static string FullText = "You can unplug it now.";

        // settings
        public static string SettingsTitle = "Settings";
        public static string General = "General";
        public static string StartWithWindows = "Start with Windows";
        public static string Language = "Language";
        public static string LanguageSystem = "Use Windows language";
        public static string Theme = "Theme";
        public static string ThemeSystem = "Use Windows setting";
        public static string ThemeDark = "Dark";
        public static string ThemeLight = "Light";
        public static string ShowTimes = "Show time estimates";
        public static string ShowTimesSub = "Time left on battery and time until full";
        public static string Animations = "Popup animations";
        public static string Shortcut = "Keyboard shortcut";
        public static string ShortcutSub = "Opens GearBattery from anywhere. Click, then press the keys; Backspace turns it off";
        public static string HotkeyOff = "Off";
        public static string PressKeys = "Press keys…";
        public static string ShortcutHint = "Use Ctrl or Alt + another key";
        public static string ShortcutTaken = "Used by another app";
        public static string KeyCtrl = "Ctrl";
        public static string KeyAlt = "Alt";
        public static string KeyShift = "Shift";
        public static string KeySpace = "Space";
        public static string KeyEnter = "Enter";
        public static string KeyPageUp = "Page Up";
        public static string KeyPageDown = "Page Down";
        public static string KeyNum = "Num {0}";
        public static string Alerts = "Alerts";
        public static string LowBatteryAlert = "Low battery alert";
        public static string LowBatterySub = "The icon turns orange below this level";
        public static string Below = "Below {0}%";
        public static string RemindMe = "Remind me to charge";
        public static string RemindSub = "A silent notification, never while a game or video is full screen";
        public static string NotifyFull = "Tell me when fully charged";
        public static string NotifyFullSub = "So you can unplug the cable";
        public static string DevicesTitle = "Devices";
        public static string ConnectedAt = "Connected · {0}%";
        public static string AirPods = "Show AirPods and Beats";
        public static string AirPodsSub = "Listens for their Bluetooth signal, only while they are connected. Steps of 10%; the same model nearby could be mistaken for yours";
        public static string NotConnected = "Not connected";
        public static string DeviceName = "Name";
        public static string DeviceNameSub = "Leave empty to use the model name";
        public static string Picture = "Picture";
        public static string PictureSub = "PNG or JPG; a white background is removed";
        public static string ChooseShort = "Choose…";
        public static string DefaultShort = "Default";
        public static string ChoosePicture = "Choose picture…";
        public static string PictureFilter = "Pictures (PNG, JPG)";
        public static string PictureFailed = "Could not use this picture";
        public static string PictureTooLarge = "The file is too large (max 20 MB).";
        public static string PictureNoDevice = "Could not find the device in this picture.";
        public static string PictureUnreadable = "This file is not a picture Windows can open.";
        public static string SameAsGeneral = "Same as general ({0}%)";
        public static string OwnAlertSub = "For this device only";
        public static string ShowDevice = "Show in GearBattery";
        public static string ShowDeviceSub = "When off, it never appears or raises an alert";
        public static string About = "About";
        public static string AboutSub = "Free and open source. Icons: Material Symbols by Google (Apache 2.0).";
        public static string Reset = "Reset settings";
        public static string ResetShort = "Reset";
        public static string ResetSub = "Names, alerts, theme, language and hidden devices. Pictures are kept.";
        public static string ResetAsk = "Reset all GearBattery settings? Your device pictures are kept.";
    }
}
