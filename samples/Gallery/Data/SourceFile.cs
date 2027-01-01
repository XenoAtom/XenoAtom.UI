// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;

namespace Gallery.Samples;

/// <summary>What has happened to a file since the last commit.</summary>
internal enum GitState
{
    Same,
    Changed,
    New,
    Staged,
    Deleted,
    Ignored,
}

/// <summary>A file or a folder of a small web shop.</summary>
internal sealed partial class SourceFile(string name, GitState state = GitState.Same, params SourceFile[]? files)
{
    public BindableList<SourceFile>? Files { get; } = files is null or [] ? null : new BindableList<SourceFile>(files);

    [Bindable]
    public partial string Name { get; set; } = name;

    [Bindable]
    public partial GitState State { get; set; } = state;


    public static void Mark(IReadOnlyList<SourceFile> files, GitState state)
    {
        foreach (var file in files)
        {
            file.State = state;
        }
    }

    public static BindableList<SourceFile> CreateProject() => new(
    [
        Folder("src",
            Folder("Basket",
                new("Basket.cs", GitState.Changed),
                new("BasketLine.cs"),
                new("Discount.cs", GitState.New),
                new("PriceRules.cs", GitState.Changed)),
            Folder("Catalog",
                Folder("Import",
                    new("CsvReader.cs"),
                    new("SupplierFeed.cs", GitState.Staged)),
                new("Product.cs"),
                new("ProductSearch.cs", GitState.Staged),
                new("Category.cs")),
            Folder("Pages",
                new("Checkout.razor", GitState.Changed),
                new("Home.razor"),
                new("OldCheckout.razor", GitState.Deleted),
                new("Product.razor")),
            new("Program.cs"),
            new("Shop.csproj")),
        Folder("data",
            new("001-products.sql"),
            new("002-discounts.sql", GitState.New),
            new("prices.csv"),
            new("local.db", GitState.Ignored)),
        new("bin", GitState.Ignored,
            new("Shop.dll", GitState.Ignored),
            new("Shop.pdb", GitState.Ignored)),
        Folder("wwwroot",
            new("shop.css", GitState.Changed),
            new("logo.svg"),
            new("bicycle-bell.jpg")),
        new("appsettings.json"),
        new("appsettings.local.json", GitState.Ignored),
        new("license.txt"),
        new("readme.md", GitState.Staged),
    ]);

    private static SourceFile Folder(string name, params SourceFile[] files) => new(name, GitState.Same, files);
}
