---
title: "UI 28: the Gallery as a package"
status: in-progress
created: 2027-01-01
summary: Everybody tries the controls with one command, dnx XenoAtom.UI.Gallery. Each page of the gallery leads to the website, and an app with a window gives the terminal back.
---

# UI 28: the Gallery as a package

When this plan is done, somebody who has .NET sees all controls with one command, without the repository. Each page leads to the website.

The user on 2027-01-01:

- "The Gallery should be a XenoAtom.UI.Gallery package that we will publish on NuGet so that user can run it easily via dnx (for 1.0.0)"
- "The Gallery is pointing at markdown files in each page, which is confusing because people don't have access to these files"
- "Also the Gallery is a blocking app on Windows when launched from a terminal which is unexpected, as we expect a Win app. (I haven't checked on other platforms)"

## 1. Links to the website

- [x] A page of a control has two links below its summary: the page of the control on the website, and the page of the guide about the subject. The other pages have the one of the guide. The words say what opens: "Button on the website", "Guide: Buttons, check boxes and sliders".
- [x] `samples/Gallery/Shell/Website.cs` has the address of the website and the pages of the guide, each with its title, once.
- [x] `GalleryLinkTests` of `XenoAtom.UI.Site.Tests` fails when an address has no page on the site, when a title is another one there, and when a page of the gallery and the list of the controls do not fit. It also reads the addresses in the code of the samples.

The links stand at the top, not at the end where the file names were: who looks for more sees them without scrolling.
