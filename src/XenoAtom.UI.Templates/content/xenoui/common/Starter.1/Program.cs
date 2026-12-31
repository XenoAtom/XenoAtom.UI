using Starter._1;
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;
//-:cnd:noEmit
#if DEBUG
using System.Diagnostics;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;
#endif
//+:cnd:noEmit

// The id names the folder of the app and groups its windows. Take a name of your own, and do not change it any more.
var info = new ApplicationInfo { AppId = "com.example.starter-id", Name = "Starter.1" };
Application.Run(Desktop.Default.WithScreenReaders(), info, static () =>
{
//-:cnd:noEmit
#if DEBUG
    // The warnings of the framework go to the console too.
    Trace.Listeners.Add(new ConsoleTraceListener());

    // An agent can see and drive the app, and F12 shows what each frame costs. A release build has nothing of both.
    McpEndpoint.Start(Application.Current);
    AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
//+:cnd:noEmit
    return MainWindow.Create();
});
