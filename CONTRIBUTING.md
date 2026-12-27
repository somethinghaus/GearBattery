# Contributing

The most useful thing you can do is test a device we don't own.

## Report a device

- **It works, or shows a wrong value:** open a *Device report* issue with the model, how it is connected, and what the brand's own app says at the same moment.
- **It says "not supported yet":** click the row. GearBattery copies the name and USB IDs, never the serial number, and opens an issue with them filled in.

## Fix a translation

Each language is one file in [`lang/`](lang/), one `Key = Text` per line. Change the text, keep `{0}` and `{1}` as they are, and send it. All translations still need a native speaker's eye.

To see it without building, copy the file to `%LOCALAPPDATA%\GearBattery\lang\` and restart the app. `build.cmd dev` and then `GearBattery.exe --langcheck <folder>` finds text that is cut off.

## Change the code

You only need Windows; the compiler ships with it.

```powershell
.\tests\run.cmd      # unit tests
.\build.cmd          # GearBattery.exe
```

The rules that hold the app together:

1. **Safe next to anti-cheat.** No hooks, injection, drivers, overlays or access to other processes. Only battery queries go to a device; no setting is ever changed.
2. **No network.** The only thing that leaves the PC is what a person sends in an issue.
3. **Almost nothing runs at rest.** After touching a timer, look at the CPU time and handle count of an idle copy over several minutes.
4. **A bug gets a test that failed before the fix.**
5. **No brand photos** in the app or the code. They belong to the brands. The trailer lives on its own `media` branch.
6. **No new dependencies.** One small exe is the point.

A new brand goes in [`src/Brands.cs`](src/Brands.cs) when it is one request and one answer. Write your own code from documented facts, and check the licence of anything you read.

## Make a release

1. Set `App.Version` in [`src/App.cs`](src/App.cs) and add a `## x.y.z` section at the top of [CHANGELOG.md](CHANGELOG.md).
2. Tag it: `git tag vx.y.z`, then push the tag. The workflow tests, builds and prepares a **draft** release with the exe and its SHA-256.
3. Download that exe, run it, and scan it with Microsoft Defender.
4. Send it to [Microsoft for analysis](https://www.microsoft.com/wdsi/filesubmission) as a software developer. New unsigned programs are sometimes flagged by mistake.
5. Publish the draft.
