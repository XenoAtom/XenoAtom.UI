// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using Tint.Grammars;
using XenoAtom.UI;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace Editor.Model;

/// <summary>What the app knows about files with the same ending: a name, a color and a sign, and how their text is read.</summary>
public sealed class FileKind
{
    private static readonly List<FileKind> s_all = [];
    private static readonly Dictionary<string, FileKind> s_byEnding = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, FileKind> s_byName = new(StringComparer.OrdinalIgnoreCase);

    private FileKind(string name, ThemeColor hue, IconData sign, params ReadOnlySpan<string> endings)
    {
        (Name, Hue, Sign) = (name, hue, sign);
        s_all.Add(this);
        foreach (var ending in endings)
        {
            // A name begins with a slash here, because an ending has no name before it.
            _ = ending[0] == '/' ? s_byName[ending[1..]] = this : s_byEnding[ending] = this;
        }
    }

    private static string[] CSharpWords =>
    [
        "abstract", "and", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "double", "else", "enum",
        "event", "explicit", "extern", "false", "file", "finally", "fixed", "float", "for", "foreach", "get", "global", "goto", "implicit", "init", "int", "interface", "internal", "lock", "long", "nameof",
        "namespace", "new", "not", "null", "object", "operator", "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "required", "return", "sbyte",
        "scoped", "sealed", "set", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield",
    ];

    /// <summary>Code in C#.</summary>
    public static FileKind CSharp { get; } = new("C#", ThemeColor.Chart5, FileSigns.Hash, ".cs", ".csx") { Colorizer = CSharpColorizer.Default, LineComment = "//", IsCode = true, CompletesWords = true, Keywords = CSharpWords };

    /// <summary>JSON.</summary>
    public static FileKind Json { get; } = new("JSON", ThemeColor.Chart4, FileSigns.Braces, ".json", ".webmanifest", ".map") 
    {
        Colorizer = JsonColorizer.Default, Quotes = "\"", TabSize = 2, CompletesWords = true, Checker = static text => JsonChecker.Check(text),
    };

    /// <summary>JSON with one value for each line.</summary>
    public static FileKind JsonLines { get; } = new("JSON lines", ThemeColor.Chart4, FileSigns.Braces, ".jsonl", ".ndjson")
    {
        Colorizer = JsonColorizer.Default, Quotes = "\"", TabSize = 2, CompletesWords = true, Checker = static text => JsonChecker.Check(text, hasManyValues: true),
    };

    /// <summary>JSON with comments, and with a comma after the last value.</summary>
    public static FileKind JsonWithComments { get; } = new("JSON with comments", ThemeColor.Chart4, FileSigns.Braces, ".jsonc", "/appsettings.json", "/tsconfig.json", "/launchSettings.json", "/global.json")
    {
        Colorizer = JsonColorizer.Default, Quotes = "\"", LineComment = "//", TabSize = 2, CompletesWords = true, Checker = static text => JsonChecker.Check(text, isRelaxed: true),
    };

    /// <summary>XML, also that of projects.</summary>
    public static FileKind Xml { get; } = new("XML", ThemeColor.Chart2, FileSigns.Angles, ".xml", ".csproj", ".fsproj", ".vbproj", ".props", ".targets", ".slnx", ".xaml", ".axaml", ".config", ".nuspec", ".resx", ".xsd", ".svg", ".plist", ".manifest", ".ruleset")
    {
        Colorizer = XmlColorizer.Default, Brackets = "<>", TabSize = 2, CompletesWords = true, Checker = XmlChecker.Check,
    };

    /// <summary>Text for people.</summary>
    public static FileKind Words { get; } = new("Text", ThemeColor.Chart1, FileSigns.Lines, ".md", ".txt", ".rst", ".adoc", ".tex", ".log", ".csv", ".tsv", "/license", "/readme", "/changelog", "/authors") { Brackets = "()[]", Quotes = "", IndentsAsBefore = true };

    /// <summary>Scripts.</summary>
    public static FileKind Script { get; } = new("Script", ThemeColor.Chart6, FileSigns.Prompt, ".sh", ".zsh", ".bash", ".fish", ".ps1", ".psm1", ".py", ".rb", ".lua", ".pl", "/dockerfile", "/makefile") { LineComment = "#", IsCode = true, CompletesWords = true };

    /// <summary>Settings of tools.</summary>
    public static FileKind Settings { get; } = new("Settings", ThemeColor.Chart3, FileSigns.Sliders, ".yml", ".yaml", ".toml", ".ini", ".cfg", ".conf", ".editorconfig", ".gitignore", ".gitattributes", ".gitmodules", ".env", ".properties", ".sln") { LineComment = "#", TabSize = 2, CompletesWords = true };

    /// <summary>Code in another language.</summary>
    public static FileKind Code { get; } = new("Code", ThemeColor.Chart6, FileSigns.Angles, ".c", ".h", ".cc", ".cpp", ".hpp", ".m", ".mm", ".rs", ".go", ".java", ".kt", ".swift", ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".css", ".scss", ".glsl", ".hlsl", ".vert", ".frag", ".comp", ".metal", ".slang", ".fs", ".php", ".dart", ".zig", ".proto")
    {
        LineComment = "//", IsCode = true, CompletesWords = true,
    };

    /// <summary>A page of the web.</summary>
    public static FileKind Page { get; } = new("HTML", ThemeColor.Chart2, FileSigns.Angles, ".html", ".htm", ".razor", ".cshtml") { Brackets = "(){}[]<>", TabSize = 2, CompletesWords = true };

    /// <summary>A picture, a font or a sound. The app does not show it.</summary>
    public static FileKind Media { get; } = new("Picture or sound", ThemeColor.Chart3, FileSigns.Picture, ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".ico", ".icns", ".tif", ".tiff", ".avif", ".psd", ".wav", ".mp3", ".ogg", ".flac", ".mp4", ".mov", ".webm", ".ttf", ".otf", ".woff", ".woff2");

    /// <summary>All others.</summary>
    public static FileKind Other { get; } = new("Plain text", ThemeColor.InkFaint, FileSigns.Lines) { Brackets = "(){}[]" };

    /// <summary>Finds a kind by its <see cref="Name"/>. For one that nobody knows it is <see cref="Other"/>.</summary>
    /// <param name="name">The name.</param>
    public static FileKind Find(string? name) => s_all.Find(kind => kind.Name == name) ?? Other;

    /// <summary>Gets the name that the user reads.</summary>
    public string Name { get; }

    /// <summary>Gets the color. It is the same everywhere, and never the only sign.</summary>
    public ThemeColor Hue { get; }

    /// <summary>Gets the sign.</summary>
    public IconData Sign { get; }

    /// <summary>Gets the scanner shared by all files of this kind, or null when the name determines the grammar.</summary>
    public ITextColorizer? Colorizer { get; private init; }

    /// <summary>Uses the small scanners for C#, JSON and XML, and the TextMate grammar of the file for other languages.</summary>
    internal ITextColorizer? GetColorizer(string name) => Colorizer ?? Languages.All.Find(name);

    // Keep this separate from guessing the file kind: listing a folder should never need any grammars.
    private static class Languages
    {
        public static TintLanguages All { get; } = new TintLanguages()
            .Add(TintGrammars.Python).Add(TintGrammars.PythonRegexp)
            .Add(TintGrammars.Rust).Add(TintGrammars.Go).Add(TintGrammars.Java).Add(TintGrammars.Swift)
            // Embedded grammars can advertise the same extensions as the main one. Register the main grammar last.
            .Add(TintGrammars.C).Add(TintGrammars.CPlatform).Add(TintGrammars.CppMacro).Add(TintGrammars.Cpp)
            .Add(TintGrammars.ShellScript).Add(TintGrammars.PowerShell).Add(TintGrammars.Batch)
            .Add(TintGrammars.Lua).Add(TintGrammars.Perl).Add(TintGrammars.Ruby).Add(TintGrammars.Dart)
            .Add(TintGrammars.Makefile, "Makefile").Add(TintGrammars.Dockerfile, "Dockerfile", "Containerfile")
            .Add(TintGrammars.Ini).Add(TintGrammars.Dotenv).Add(TintGrammars.Ignore)
            .Add(TintGrammars.Yaml).Add(TintGrammars.Yaml10).Add(TintGrammars.Yaml11)
            .Add(TintGrammars.Yaml12).Add(TintGrammars.Yaml13).Add(TintGrammars.YamlEmbedded)
            .Add(TintGrammars.Html).Add(TintGrammars.HtmlBasic).Add(TintGrammars.Css).Add(TintGrammars.Scss)
            .Add(TintGrammars.Less).Add(TintGrammars.Sassdoc).Add(TintGrammars.Razor)
            .Add(TintGrammars.JavaScript).Add(TintGrammars.JavaScriptReact).Add(TintGrammars.JavaScriptRegexp)
            .Add(TintGrammars.TypeScript).Add(TintGrammars.TypeScriptReact)
            .Add(TintGrammars.JsDocJavaScriptInjection).Add(TintGrammars.JsDocTypeScriptInjection)
            .Add(TintGrammars.Sql).Add(TintGrammars.PhpSource).Add(TintGrammars.Php)
            .Add(TintGrammars.FSharp).Add(TintGrammars.Hlsl).Add(TintGrammars.Diff)
            .Add(TintGrammars.Markdown).Add(TintGrammars.CSharp).Add(TintGrammars.Xml)
            .Add(TintGrammars.Json).Add(TintGrammars.Jsonc).Add(TintGrammars.JsonLines);
    }

    /// <summary>Gets what begins a comment to the end of the line, or <see langword="null"/>.</summary>
    public string? LineComment { get; private init; }

    /// <summary>Gets the brackets that belong together.</summary>
    public string Brackets { get; private init; } = "(){}[]";

    /// <summary>Gets the quotes that close themselves.</summary>
    public string Quotes { get; private init; } = "\"'";

    /// <summary>Gets how wide an indent is, when the file does not show it.</summary>
    public int TabSize { get; private init; } = 4;

    /// <summary>Gets whether words are offered while somebody writes. In a text for people they are not.</summary>
    public bool CompletesWords { get; private init; }

    /// <summary>Gets the words of the language.</summary>
    public IReadOnlyList<string> Keywords { get; private init; } = [];

    /// <summary>Gets what finds problems, or <see langword="null"/>.</summary>
    public TextChecker? Checker { get; private init; }

    /// <summary>Gets whether names in it are worth more than words.</summary>
    public bool IsCode { get; private init; }

    /// <summary>Gets whether it is text for people, whose long lines go on in the next row.</summary>
    public bool IndentsAsBefore { get; private init; }

    /// <summary>Finds the kind of a file.</summary>
    /// <param name="name">Its name or its path.</param>
    public static FileKind Get(ReadOnlySpan<char> name)
    {
        // The first use of a kind fills both tables, and this is one of them. A frame that draws a kind asks here, so it makes no strings.
        name = Path.GetFileName(name);
        if (s_byName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var kind) || s_byEnding.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(Path.GetExtension(name), out kind))
        {
            return kind;
        }

        return name.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? JsonWithComments : Other;
    }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>The signs of the kinds. They are read at 10 units, so they have fewer and thicker lines than the icons of the library.</summary>
internal static class FileSigns
{
    private const double Thick = 1.9;

    public static IconData Hash { get; } = new("M6.4 2.8 5 13.2M11 2.8 9.6 13.2M3 6h10.4M2.6 10H13") { LineWidth = Thick };

    public static IconData Braces { get; } = new("M6.4 2.6H5.2c-.9 0-1.3.5-1.3 1.3v2.4c0 .9-.6 1.7-1.6 1.7 1 0 1.6.8 1.6 1.7v2.4c0 .8.4 1.3 1.3 1.3h1.2M9.6 2.6h1.2c.9 0 1.3.5 1.3 1.3v2.4c0 .9.6 1.7 1.6 1.7-1 0-1.6.8-1.6 1.7v2.4c0 .8-.4 1.3-1.3 1.3H9.6") { LineWidth = Thick };

    public static IconData Angles { get; } = new("M5.6 4 1.8 8l3.8 4M10.4 4l3.8 4-3.8 4") { LineWidth = Thick };

    public static IconData Lines { get; } = new("M3 4h10M3 8h10M3 12h6") { LineWidth = Thick };

    public static IconData Prompt { get; } = new("M3 4l4 4-4 4M8.6 12.4H13") { LineWidth = Thick };

    public static IconData Sliders { get; } = new("M2.6 5.2h3M9 5.2h4.4M2.6 10.8H7M10.4 10.8h3M7.2 3.4v3.6M8.8 9v3.6") { LineWidth = Thick };

    public static IconData Picture { get; } = new("M2.4 12.6 6.2 7l2.6 3.4L10.6 8.4l3 4.2zM11 4.2h.01") { LineWidth = Thick };
}
