# Setup

## The server, for your agent

```json
{
  "mcpServers": {
    "xenoatom-ui": {
      "command": "dnx",
      "args": ["--yes", "XenoAtom.UI.Mcp.Tool"]
    }
  }
}
```

Where it goes depends on the agent, for example `.mcp.json` in the folder of the project. The agent has to start again to see the tools.

## The app

`dotnet new xenoui` has both. Otherwise:

```xml
<PackageReference Include="XenoAtom.UI.Mcp" Version="*" Condition="'$(Configuration)' == 'Debug'" />
```

```csharp
Application.Run(Desktop.Default, static () =>
{
#if DEBUG
    McpEndpoint.Start(Application.Current);
#endif
    return new Window("Counter");
});
```

- Without this call nothing listens. Each program of the same user can control the app after it, so only in Debug: a Release build gives the warning `XUI100`.
- `new McpEndpointOptions { IsReadOnly = true }` lets others look only.
- `offline` of `app_start` needs the package, and a build with .NET, not a native one.

## The inspector, for a person

```sh
dnx XenoAtom.UI.Mcp.Tool inspect
```

A window with the tree, each property and where its value comes from, a time line of the frames, and recordings. It works beside an agent on the same app.

## A panel in the app

```csharp
#if DEBUG
AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
```

F12 shows the times of the frames, and Shift+F12 a frame around each part that was drawn again.

More: <https://xenoatom.github.io/ui/docs/agents.md>, <https://xenoatom.github.io/ui/docs/inspector.md>
