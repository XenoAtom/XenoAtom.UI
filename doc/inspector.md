# Inspector

The inspector is a window that shows a running app from outside: its tree, the properties of each visual, where their values come from, and what each frame costs. It is a program of its own, so it does not draw in the app and does not change its frames.

```sh
dnx XenoAtom.UI.Mcp.Tool inspect            # the only app that runs, or a list of them
dnx XenoAtom.UI.Mcp.Tool inspect Counter    # by its name, or by the number of its process
dnx XenoAtom.UI.Mcp.Tool inspect slow.xaui-recording
```

There is no release yet. In a build of this repository, build `src/XenoAtom.UI.Mcp.Tool` and `src/XenoAtom.UI.Inspector`, and start `dotnet src/XenoAtom.UI.Mcp.Tool/bin/Release/net11.0/XenoAtom.UI.Mcp.Tool.dll inspect`.

The button with the name of the app has the menu with other apps and recordings, and Ctrl+K finds each command.

The app needs the same version of the packages as the inspector, and the [endpoint for agents](agents.md#in-the-app), which belongs only into a Debug build. The inspector uses the same way as an agent, with the same rules, and both can use an app at the same time.

## Several apps

A recording or another app opens in a tab beside the one that is there, for example to compare an app with a recording of yesterday. **New tab** (Ctrl+N) has the list of the apps. With one tab, the window has none in its title bar.

- **A tab** has the color of its app, and a sign for whether the app runs, is recorded, or is a recording. Two processes of the same program have their numbers.
- **The keys** are those of each [`TabView`](https://xenoatom.github.io/ui/docs/navigation/#tabs): Ctrl+Tab goes to the next tab, and Ctrl+W closes the open one. It asks first when a recording would go with it, as closing the window does.
- **A hidden tab** asks its app for nothing. Only **Record** goes on in it.

## The tree

- **Visuals** has each visual. **Semantics** has what a person perceives, as a screen reader tells it.
- **Find** (Ctrl+F) goes to the next node whose type, role, name or `Id` has the text. Enter goes on.
- **Pick** (Ctrl+P) selects the node on which the pointer rests in the app for 0.4 seconds. So nothing else is picked on the way back to the inspector.

The icon of a node and its color tell what it is: a window, a layout, a text, something to press, something to fill in, a list or a picture.

## A node

At the top is the way from the window to the node, and a press on a part of it goes there.

| Tab | Shows |
| :--- | :--- |
| Properties | What follows a value, with orange names, what is set, with blue names, and the rest. The name of a property tells its type and its default when the pointer rests on it |
| Layout | Its margin, its padding and its size as boxes, its place, the part that can be seen, the size that it wants, and what turns it off or covers it |
| Why | Where each value comes from, what the layout has read, and what has led to its last runs. A number such as `[12]` goes to this node, and a place such as `MainWindow.cs:42` is copied, for the search of your editor |
| Picture | The window with a frame around the node. A click selects what is there. In a wide window it is beside the details all the time, and needs no tab. **Agents** there shows the [pointers of the agents](#agents) |

- **To change a property,** write a value and press Enter. It is set as code does, and a `State` that it follows gets the value too. A property that follows a function gets another value for a while, and the dot at its name ends this.
- **When the app refuses a value,** the row says why.
- **An app with `IsReadOnly`** can only be looked at.
- **A secret** is never shown, and a picture covers it.

## Agents

An agent and you can use the inspector on the same app, and see each other.

- **Who is connected** stands below the picture, with the name and the color of each [agent](agents.md#the-user-sees-the-agent) and the last three things that it has done. A press on a node there selects it. In a smaller window and in the time line, the button with the drops in the title bar opens the same list.
- **Agents** at the picture shows their pointers. The picture then follows them as they move, and goes to the window in which one of them works. This also works with an app that [runs without a window](agents.md#without-a-window): it is the way to watch an agent there.
- **The time line** gets a fifth row with what each agent did, in its color, and a selected frame tells it with the name.
- **What an agent has written** is in no list, only that it has.

## The time line

**Time line** (Ctrl+L) has the frames that the app has drawn since the inspector is connected, and **Tree** (Ctrl+T) goes back. At the top are the numbers of the last 300 frames, each one the time in the middle. Below them, each frame is a bar as high as its work, and a line that a frame should not reach: the time between two pictures of the display. A bar with a gap at its top goes on above it. Then come the frames in four rows, and a fifth one when [agents](#agents) use the app:

| Row | Shows |
| :--- | :--- |
| UI thread | The handlers of an input, then measure, arrange and record. A frame that only moves something has nothing here |
| Window | The drawing, and how long the window system took the picture |
| GPU | How long the GPU worked. Its start is not known, so the block stands behind the one of the window |
| Display | When the picture was there to see |

- **The times of the GPU and the display** come some frames later, and some computers never tell them. Their place stays empty then.
- **A late frame** is red. The display had to show the picture before it once more, because the drawing or the GPU took longer than the time between two pictures.
- **To move,** press or drag in the bars, drag or turn the wheel, and turn it with Ctrl to see more or less time. **Newest** follows the app again. Two lines stand for a rest that is left out.
- **The rows below** are the same frames for the keyboard and for screen readers. **Only late** leaves out the others.
- **The selected frame** tells its steps, the groups that were drawn again, and what has led to it. The app keeps its last 1,000 changes, so the cause of an old frame is gone. While **Record** (Ctrl+E) is on, the inspector keeps them.
- **The inspector keeps** the last 100,000 frames of each window, also after the window has closed or the app has ended.

## A recording

**Save a recording** (Ctrl+S) writes a file that somebody can open on another computer with **Open a recording** (Ctrl+O), for example to find out why a frame of a user is slow. Turn **Record** on before you do what is slow: then the file has up to 100,000 frames and changes, and not only the last 1,000 that the app keeps.

| In the file | |
| :--- | :--- |
| Always | The name of the app, the size of its windows, the times of the frames, what has changed, and the type and the place of each visual |
| As you choose | The ids of the visuals and the names that the app has given to values, such as a `State`. The values that have changed, with the keys that were pressed. The exceptions and warnings |
| Never | A secret, a picture, the names and values in the tree, and the path of the program |

- **Before it is saved,** the inspector shows each text that you can choose. Only the ids and names are chosen at first.
- **A value can become a secret later,** when a field for a password begins to follow it. So the inspector asks the app again right before it writes, and leaves out what the app does not tell any more. That is also why an app that has ended gives no values and no messages, and why old changes have no values.
- **A file of somebody else** cannot do harm by its size or its content: the inspector reads at most 32 MB packed and 256 MB unpacked, and refuses a wrong file as a whole.
- **The format** is JSON packed with gzip. It begins with `format` and `version`. An inspector refuses a newer version, and ignores a member that it does not know.

An agent records, saves and opens the same files with [`ui_record`](agents.md#record-an-app).

## When the app hangs or ends

The last state stays, and a line above it says what is wrong. An app that ends hands over its last frames and changes, also after an exception. It waits at most half a second for this, and a process that is killed does not do it. When the UI thread hangs in an input or an action, the line has its name. After the end of the app, the inspector connects by itself when the same program starts again, and selects the node with the same `Id`. It does not while **Record** is on, because the recording would be lost, and not to an app that another tab shows. **Connect again** (Ctrl+R) does it now, and asks before a recording goes.

## What it costs the app

- **An app at rest stays at rest.** The app tells when something has changed, at most four times a second, and nothing asks it again and again.
- **A look at the tree** costs what is open in the inspector, and not the whole tree. After each look the inspector waits 19 times as long as the look took, so it takes at most a twentieth of the time. What you select is read at once.
- **The picture** is only asked for while it is shown: in its tab, or beside the details in a wide window. In a smaller window the app draws none for the inspector. With **Agents** on, and only while one of them does something, it is asked for up to 25 times a second.
- **The frames** are only asked for while the time line is open, and this does not need the UI thread of the app.
- **The list of the agents** does not need the UI thread either, and is asked for when one of them has done something.
- **Looking for apps** asks none of them. The system tells of an app that starts or ends, but can do so late or never. So while somebody can see the list of the apps, or an app that has ended, the inspector also reads the folder with the running apps every two seconds, and at once when its window comes back into view. Otherwise no timer runs.
- **The [log of changes](diagnostics.md#why-did-this-happen)** is on while the inspector is connected, as with an agent. Measure memory without it.
