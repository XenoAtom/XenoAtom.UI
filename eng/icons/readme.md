# Icons

`generate.sh` writes `src/XenoAtom.UI/Theming/Icons.cs`, a class with one property for each icon, and the list of them that the gallery shows. The result is in git, and a test fails when it is not the one of the sources:

- the 67 icons of the design system, in `artifacts/timbre/components/icon.json`
- the others in `svg/`, one file for each

## A new icon

1. Copy a file of `svg/` and draw with its attributes: a grid of 16, one line of 1.4 units, round ends and joins, only `<path>`.
2. Keep 1.3 units free around it. Put long horizontal and vertical lines on a half unit, such as `3.5`, and leave 4 units between them. Then they are sharp at 16 pixels.
3. When it shows a direction of reading, such as *next*, write `data-mirror='true'` on the `<svg>`. It is mirrored from right to left. A mark that means the same in all languages, such as *play* or a check, is not.
4. Run `eng/icons/generate.sh`, then the tests. `IconTests` makes a new picture with all icons.
5. Look at it at 14, 16, 20 and 32 pixels, at scale 1 and 2. When it is not clear at 14 pixels, leave out details.

## Your own set

The tool is one file and needs only the .NET SDK:

```sh
dotnet run eng/icons/generate.cs -- --output AppIcons.cs --namespace MyApp --class AppIcons icons/
```

It takes files and folders of SVG, with any square `viewBox`. An icon is one or more paths that are all filled or all have the same line. The tool refuses other shapes, groups and transforms, and says which file has them: let your editor turn them into paths.
