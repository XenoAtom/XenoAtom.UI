# Names of the icons

All are properties of `Icons`. There are no others.

`Accessibility`, `Agent`, `AlignCenter`, `AlignLeft`, `AlignRight`, `Archive`, `Attach`, `Battery`, `Bell`, `Block`, `Bluetooth`, `Bold`, `Bolt`, `Book`, `Bookmark`, `Box`, `Branch`, `Brush`, `Bug`, `Calculator`, `Calendar`, `Camera`, `Card`, `ChartBar`, `ChartLine`, `ChartPie`, `Check`, `Checklist`, `ChevronDown`, `ChevronLeft`, `ChevronRight`, `ChevronUp`, `Chip`, `Clock`, `Close`, `Cloud`, `Code`, `Collapse`, `Columns`, `Commit`, `Compass`, `Contrast`, `Copy`, `Crop`, `Cursor`, `Cut`, `Display`, `Download`, `Drop`, `Edit`, `Error`, `ExitFullScreen`, `External`, `Eye`, `EyeOff`, `Eyedropper`, `Faders`, `FastForward`, `File`, `FilePlus`, `Filter`, `Flag`, `Flip`, `Folder`, `FolderOpen`, `FolderPlus`, `FullScreen`, `Gauge`, `Globe`, `Grid`, `Grip`, `Headphones`, `Heart`, `Help`, `History`, `Home`, `Image`, `Inbox`, `Indent`, `Info`, `Italic`, `Justify`, `Key`, `Keyboard`, `Laptop`, `Layers`, `Left`, `Link`, `List`, `ListNumbered`, `Lock`, `Log`, `Mail`, `Maximize`, `Menu`, `Message`, `Metronome`, `Microphone`, `MicrophoneOff`, `Minus`, `Mobile`, `Moon`, `More`, `MoreVertical`, `Mouse`, `Mute`, `Network`, `Note`, `Ok`, `Outdent`, `Overview`, `Palette`, `Panel`, `Paste`, `Pause`, `Piano`, `Pin`, `Place`, `Play`, `Plug`, `Plus`, `Power`, `Print`, `Quote`, `Record`, `Redo`, `Repeat`, `Reply`, `Restore`, `Rewind`, `Right`, `Save`, `Search`, `Send`, `Services`, `Settings`, `Share`, `Shield`, `Shuffle`, `Sidebar`, `SignIn`, `SignOut`, `SkipBack`, `SkipForward`, `Sort`, `Sound`, `Spark`, `Split`, `Star`, `Stop`, `Storage`, `Strike`, `Sun`, `Swap`, `Sync`, `Table`, `Tag`, `Target`, `Terminal`, `Text`, `Timer`, `Tool`, `Trash`, `Tree`, `Underline`, `Undo`, `Unlock`, `Up`, `UpDown`, `Update`, `Upload`, `User`, `UserPlus`, `Users`, `Video`, `Warning`, `Wave`, `Wifi`, `Wrap`, `ZoomIn`, `ZoomOut`

| Use | |
| :--- | :--- |
| In a command | `new Command("Save", Save) { Icon = Icons.Save }`: each button and menu item of it has the icon |
| A button with only an icon | `Button.IconOnly(command)`. It has the tooltip and the name |
| Alone | `new Icon(Icons.Warning).Color(ThemeColor.CautionInk)`, 16 × 16 units |
| Another size | `new Icon(Icons.Folder) { Width = 32, Height = 32 }` |
| For a file | `FileIcons.Get("holiday.jpg")` |
| Your own | `new IconData("M4 3 L13 8 L4 13 Z")`, an SVG path in 16 × 16 units, in a static property |

An icon on its own, which means something, needs a `Name`.
