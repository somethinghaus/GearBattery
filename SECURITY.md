# Security

Please report a vulnerability in private, not in an issue: open the repository's **Security** tab and choose **Report a vulnerability**. Only the maintainers can read it.

Say what an attacker could do, how to reproduce it, and the version (Settings, at the bottom). You get an answer in the same private report, and credit in the release notes if you want it.

Only the latest release gets fixes.

## What the app can reach

GearBattery opens the battery channel of your devices, its own settings in the registry and its own folder in `%LOCALAPPDATA%`. It makes no network connections, installs no driver and does not open other processes. Anything that breaks one of those statements is a security bug.
