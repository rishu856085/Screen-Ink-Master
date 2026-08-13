# Build and run

## Always report the final exe path

After making any code change, build the project and end the reply with the full
path of the exe the user should run. Without it the user cannot tell a stale
build from a fresh one, and has silently run an old exe before.

Report the path like this:

```
Run: e:\screen marking softweres\Ink-Canvas-master\ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe
```

## Build all three outputs

The project has three output folders and the user may launch any of them. A
build of only one leaves the others stale, which looks like "the change did not
work". Build every configuration the user might run:

```
dotnet build ScreenInkMaster\ScreenInkMaster.csproj -c Debug   -p:Platform=x86
dotnet build ScreenInkMaster\ScreenInkMaster.csproj -c Release -p:Platform=x86
```

Outputs:

- `ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe` - the one to hand over
- `ScreenInkMaster\bin\x86\Debug\ScreenInkMaster.exe`
- `ScreenInkMaster\bin\Debug\ScreenInkMaster.exe` - AnyCPU, from a plain `dotnet build`

Confirm the timestamps are fresh before reporting, and remind the user to close
a running instance first: a locked exe makes the build silently keep the old
file.
