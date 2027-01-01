# Linux

```sh
dotnet publish Letters -c Release -r linux-x64
./linux.sh Letters/bin/Release/net11.0/linux-x64/publish out \
  --program letters --name Letters --id com.example.letters \
  --version 1.0.0 --icon icon.svg --icon icon.png \
  --categories Office \
  --license license.txt --license third-party-notices.txt
```

`linux.sh` is one file to copy into your project: <https://github.com/XenoAtom/XenoAtom.UI/blob/main/eng/ship/linux.sh>. It makes an archive for the home folder of the user, with the entry for the menu:

```sh
tar -xzf letters-1.0.0-linux-x64.tar.gz -C ~/.local
```

- **The name of the program is a command:** `<AssemblyName>letters</AssemblyName>` in lower case.
- **The icon of a window** is found by the id: the same `AppId` in `ApplicationInfo` and `--id`.
- **glibc** 2.27 or later, 2.34 on x64 with screen readers, and at least that of the computer that has built it.
- **X11 or Wayland.** An app cannot place its windows on Wayland, and `IsAlwaysOnTop` does nothing there.
- **Vulkan 1.3** of the driver. Without it `Desktop.Default` draws with the CPU.
- **In a container without a display** run tests with `XenoAtom.UI.Testing`, not the app.

More: <https://xenoatom.github.io/ui/docs/linux.md>
