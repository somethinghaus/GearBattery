// What Windows shows under Properties > Details. The version lives in App.Version and nowhere else.
using System.Reflection;

[assembly: AssemblyTitle("GearBattery")]              // Task Manager shows this name
[assembly: AssemblyProduct("GearBattery")]
[assembly: AssemblyDescription("Battery levels of wireless mice, headsets and keyboards in one tray icon")]
[assembly: AssemblyCompany("GearBattery contributors")]
[assembly: AssemblyCopyright("Copyright (c) 2026 the GearBattery contributors. MIT License.")]
[assembly: AssemblyVersion(GearBattery.App.Version + ".0")]
[assembly: AssemblyFileVersion(GearBattery.App.Version + ".0")]
[assembly: AssemblyInformationalVersion(GearBattery.App.Version)]
