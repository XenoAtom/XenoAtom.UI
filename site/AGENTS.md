---
discard: true # No page of the website
---

# The website

The public website, <https://xenoatom.github.io/ui>, built with [lunet](https://github.com/lunet-io/lunet). The rules for the whole repository are in [`../AGENTS.md`](../AGENTS.md).

## Where things are

| Path | What it is |
| :--- | :--- |
| `index.sbn-html` | The front page, in HTML |
| `docs/*.md` | The user guide |
| `controls/` | A page for each control, see below |
| `samples/` | A page for each sample, see below |
| `docs/menu.yml`, `menu.yml` | The menu of the guide, and the one at the top. A new page needs an entry |
| `img/samples/` | The icons of the samples. `../eng/site/Shots` draws them |
| `img/shots/` | The pictures of apps. `../eng/site/Shots` takes them. Nobody edits one by hand |
| `fonts/` | Recursive, the font of the framework, from `../artifacts/timbre`, and Outfit, the font of the logo, for headings |
| `.lunet/layouts`, `.lunet/css`, `.lunet/js` | The look, over the [template of XenoAtom](https://github.com/XenoAtom/lunet_template). The page is white, or dark, with one accent from [Timbre](../artifacts/timbre/DESIGN.md) for links and buttons. Other colors come from the pictures and from the bands of the logo |
| `.lunet/includes/bill.sbn-html`, `looks.sbn-html` | The code on the front page. `eng/site/Shots` writes them from `HomeShots.cs`, which also makes the pictures |
| `.lunet/includes/screens.sbn-html`, `.lunet/data/screens.json` | The row of screens on the front page, and its texts. `eng/site/Shots` writes the texts from `ScreenShots.cs` |
| `.lunet/includes/bands-*.html` | The bands on the front page. `node ../eng/site/bands.mjs` writes them |
| `config.scriban` | The name, the address, and the packages of the API reference with a line about each |

How the library works inside, and how to work on it, is in [`../doc`](../doc/readme.md). It does not belong here.

## Build

```sh
cd site
lunet --define skip_api=true build   # the pages without the API reference, in seconds
node ../eng/site/serve.mjs 4100      # http://localhost:4100/ui/ shows what was built. A second session takes another port
lunet build                          # the whole site, in .lunet/build/www
node ../eng/site/markdown.mjs        # after it: the same pages as plain Markdown and llms.txt, for agents
node ../eng/site/check.mjs           # after it: whether each link and picture is there, and a page shows each picture
```

`lunet --define skip_api=true serve` also builds after each change, always on port 4000.

## Publish

A push of `site/` builds and checks the website, but does not publish it. The repository [XenoAtom/ui](https://github.com/XenoAtom/ui) does that from `main`, when somebody starts it:

```sh
gh workflow run site -R XenoAtom/ui
```

## Pictures

A page names the light picture of a shot: `![Files with a folder of photos](../img/shots/files-light.webp)`. The layout adds the dark one, and a reader sees the one of their mode. The text in the brackets says what the picture shows.

```sh
dotnet run --project eng/site/Shots -c Release -- take              # from the root of the repository: all pictures, in half a minute. It needs the program cwebp
dotnet run --project eng/site/Shots -c Release -- take files look   # only these shots
dotnet run --project eng/site/Shots -c Release -- data              # no pictures, only the data and the menus of the controls and the samples, and the code on the front page
dotnet test src/XenoAtom.UI.Site.Tests -c Release    # fails for a picture that is old, missing or that no page shows
```

When a control changes how it looks, the test names the pictures to take again, with the command. Look at them before you commit them. The test compares the colors in `../eng/site/Shots/colors.json`, which the same command writes: the average of each small block, with a tolerance for the rounding of a new version of XenoAtom.Drawing.

### The screens of the front page

`../eng/site/Shots/ScreenShots.cs` has the row of screens. For a new one, or another order:

1. Add an entry to `Screens`: the name of a shot, a name, a sentence, what the picture shows, and where to read more. The words of the link come from its address.
2. When no shot has its picture yet, add a line to `All` in the same file. The window has the shape of the others, as small as its content allows, so that its texts can be read on the page.
3. Run `take <name of the shot>`, then `data`.

Keep to ten or so, and begin with a light one: the first two or three load with the page.

## The controls

`eng/site/Shots/ControlList.cs` names each control with its classes. The rest of its page comes from what is there already:

| What | From |
| :--- | :--- |
| Summary, icon, code, forms and keys | Its page in `samples/Gallery` |
| Properties | The first sentence of their XML docs |
| Pictures of the states | `One` in the list |
| Picture at the top | The sample, or `Main` in the list when the sample opens in a moment that shows little |
| Picture in the overview | The same, or `Card` in the list when it is too large |
| Group | The group of its page in `samples/Gallery`. `Group` in the list gives it a usual name for the website, and `controls.sbn-html` has the order and a line about each |
| Short code, when the sample has more than 20 lines | The first block of `controls/<name>.md`, by hand: at most 15 lines, and the sample is folded below it |
| What a screen reader gets | The tree of the picture at the top |
| Which control fits better | `controls/<name>.md`, by hand |

A new control needs an entry in the list and this file. The test fails until both are there.

## The samples

`../eng/site/Shots/SampleList.cs` names each sample with its picture and its icon. The layout `sample.sbn-html` shows them with the summary and the command, and `samples/<name>.md` has what is written by hand: what to try, two to four short pieces of its code, and where to read more. Mark each piece with `<!-- file: … -->`, so that a test finds it in the sample.

A new sample needs a project in `../src/Demos`, an entry in the list and this file. Then run `take <its shot>`, `icons` and `data`. The test fails until all are there.

The packages are not on nuget.org yet. Once they are, `demos-before-release.sbn-html` and `gallery-before-release.md` in `.lunet/includes` can go, with their uses and the sentence in `front.sbn-html`.

## Parts of the guide

A `separator` in `docs/menu.yml` starts a part. Its title stands in the menu and above the heading of each page.

The comments for the test of the code (`<!-- given: … -->`, `<!-- file: … -->`, `<!-- in: … -->`) are not in the page that a reader gets.

## Writing

- **Write for someone who uses the library.** Say what they can do and how, not how the library does it.
- **Start a page with one sentence** that says what it is for, then the smallest complete example with its picture.
- **Short sentences, one idea each.** Use `you` and active verbs. Prefer common words.
- **Code before prose.** All C# compiles in a test.
- **A list has up to six points.** Use a table to choose between things.
- **Length:** 300 to 1,000 words. Above 1,300, split the page or cut it.
- **No praise and no promise.** A number comes from a test, a benchmark or `../doc/comparison.md`, with a link. What nobody has tried is not called tested.
- **Front matter** has a `title`. The first heading repeats it.
- **Titles** of pages and parts are the usual terms of a user guide, such as *State and data binding* or *Accessibility and localization*. A reader knows from the menu alone what is there.
- **Headings** start with a letter and have only letters, digits, spaces, commas and hyphens. Their links are then the same on GitHub and on the website.
- **Links between pages** are relative, with `.md`.
