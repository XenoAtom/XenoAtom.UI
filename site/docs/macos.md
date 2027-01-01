---
title: Publishing for macOS
---

# Publishing for macOS

On a Mac, users expect an `.app` that they can drag to their applications. A script of the repository creates it.

```sh
dotnet publish Letters -c Release -r osx-arm64

./macos.sh Letters/bin/Release/net11.0/osx-arm64/publish out \
  --program Letters --name Letters --id com.example.letters \
  --version 1.0.0 --icon icon.png \
  --license license.txt --license third-party-notices.txt
```

Copy [`macos.sh`](https://github.com/XenoAtom/XenoAtom.UI/blob/main/eng/ship/macos.sh) into your project. It is a single file, and it needs nothing but the tools of macOS.

| Option | What it is |
| :--- | :--- |
| `--program` | The file name of the program |
| `--name` | What the user sees in the Finder and in the menu |
| `--id` | The same id as in `ApplicationInfo` |
| `--version` | Three numbers |
| `--icon` | A square PNG with at least 512 pixels |
| `--languages` | The [languages](languages.md) of your app, such as `en,de`. First the one of `Texts.resx`. Without this option, macOS only offers `en` to the app, and your other texts never appear |
| `--license` | A license text. You can use it more than once |

`third-party-notices.txt` is in the [package `XenoAtom.UI`](publish.md#licenses). The script adds the texts for SDL, MoltenVK and AccessKit by itself.

Without an `.app`, such as during development or as a [tool for dnx](publish.md#a-tool-for-dnx), the Dock shows the `Icon` of `ApplicationInfo`.

## Apple silicon and Intel

`osx-arm64` is for Macs with Apple silicon, and `osx-x64` for those with Intel. Publish once for each. XenoAtom.UI is not tested on a Mac with Intel, so try your app there before you ship it.

## The graphics card

With macOS 26 and Apple silicon, `Desktop.Default` draws with Metal. On other Macs it uses Vulkan, which macOS does not have. So the package brings a library, MoltenVK, that translates it for the system. Neither you nor your users have to install anything, and the script puts its license into the app.

If your app only uses `Desktop.Metal`, or `Desktop.Software`, which draws with the CPU, you can leave the library out. Write this in your project file:

```xml
<XenoAtomGraphicsMoltenVK>false</XenoAtomGraphicsMoltenVK>
```

## Sign it

Without a signature, macOS warns everybody who downloads your app. You need a membership in Apple's developer program, which gives you a certificate:

```sh
./macos.sh … --sign "Developer ID Application: Your Name (TEAMID)"
```

After that, Apple has to check the app once. This is called [notarizing](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution), and the script does not do it for you.

## The menu bar

The app gets the menus that belong on a Mac, with "About" and "Quit". A [`MenuBar`](menus.md) in your window moves to the top of the screen by itself.

Shortcuts with `KeyGesture.Primary` use <kbd>⌘</kbd>, so you do not have to change them.

## Next step

Shipping for more systems? Go on with [Windows](windows-os.md) or [Linux](linux.md). Otherwise, read about [safety](safety.md).
