# macOS

```sh
dotnet publish Letters -c Release -r osx-arm64
./macos.sh Letters/bin/Release/net11.0/osx-arm64/publish out \
  --program Letters --name Letters --id com.example.letters \
  --version 1.0.0 --icon icon.png --languages en,de \
  --license license.txt --license third-party-notices.txt \
  --sign "Developer ID Application: Your Name (TEAMID)"
```

`macos.sh` is one file to copy into your project: <https://github.com/XenoAtom/XenoAtom.UI/blob/main/eng/ship/macos.sh>. It makes the `.app`.

- **`--id`** is the `AppId` of `ApplicationInfo`. **`--icon`** is a square PNG of at least 512 pixels. **`--version`** has three numbers.
- **Without `--sign`** macOS warns everybody who downloads it. The certificate needs a membership in Apple's developer program.
- **Notarize** after signing, which the script does not do:

```sh
ditto -c -k --keepParent out/Letters.app Letters.zip
xcrun notarytool submit Letters.zip --keychain-profile <profile> --wait
xcrun stapler staple out/Letters.app
```

- **`--languages`** has all languages of the app, first the one of `Texts.resx`. Without it the app is in English for everybody, also with a `Texts.de.resx`. `dotnet run` does not show this. The option writes `CFBundleLocalizations`, which an `Info.plist` of your own needs too.
- **Warnings of `dsymutil`** in the publish, about a "duplicate name" and `.pcm` files, come from the libraries of .NET. They change nothing in the app.
- **Intel:** publish again with `osx-x64`. It is not tested by the library.
- **Graphics:** `Desktop.Default` draws with Metal on macOS 26 with Apple silicon, and otherwise with Vulkan through MoltenVK, which is in the package. Only `Desktop.Metal` or `Desktop.Software`? Leave it out with `<XenoAtomGraphicsMoltenVK>false</XenoAtomGraphicsMoltenVK>`.
- **Menus** "About", "Hide" and "Quit" are there, in English only. A `MenuBar` of the window moves to the top of the screen.
- **`Application.Run` on the main thread,** never after an `await`: macOS allows windows only there.

More: <https://xenoatom.github.io/ui/docs/macos.md>
