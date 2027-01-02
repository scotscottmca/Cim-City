# CIM City, the rewrite

The rewrite on Godot 4 with C# (`docs/intent/INTENT.md`, `docs/intent/engine-choice.md`). Read `docs/godot-notes.md` before changing the code. Today's app is in `desktop/`. For now it's one window with the device as a city, a building for every class (#83, #84), beside a list of every WMI namespace and its classes (#80, #82). It chooses 3D or 2D (#81). The user can go inside every building whose class has instances: a house for one to four, a block of flats for 5 to 99, and a shop, a supermarket or a warehouse for 100 or more (#85). The computer itself has a tower in the centre of its city, which has a panel but no inside. The user can search for a class and go there at once or in a taxi (#86). Police, ambulances and fire crews come to the classes that something is wrong with (#90). What the device does is traffic on the city's roads (#88). The railway, the trams and the metro show which namespaces, classes and providers belong together (#87). Everything new on the device gets a building site, and the city grows by a building for each new class (#89). It gets dark with the clock (#144), and the weather shows how busy the device is (#143). The user can save the city and open it again later (#91).

| Path | What it is |
|---|---|
| `CimCity/` | The Godot project. `Main.cs` is the window, `Wmi.cs` reads WMI, `Region.cs` walks every namespace, `Unreadable.cs` says why something can't be read, `Drawing.cs` chooses 3D or 2D, `Settings.cs` keeps the user's choices, `Search.cs` finds classes by name, `Finder.cs` is the box and its results, `Saved.cs` writes a city to a file and reads it again, `Cities.cs` is the dialog with the saved cities, `Main.Saved.cs` and `CityView.Saved.cs` put one in the place of the live one, `Tour.cs` works out the taxi tour, `Main.Tour.cs` and `CityView.Tour.cs` show it, `Troubles.cs` has the rules for what the emergency services come for, `Looks.cs` reads what those need, `Patrol.cs` says when, `Emergency.cs` sends the vehicles and the garbage trucks, `Alarms.cs` is the list of it all, `Main.Emergency.cs` and `CityView.Emergency.cs` show it, `Activity.cs` turns what the device does into traffic, from `Pulse.cs` (the processes) and `Wires.cs` (connections, pipes, network, services and WMI's log), `Traffic.cs` drives the cars, `Main.Traffic.cs` and `CityView.Traffic.cs` show them, `Sights.cs` says where the taxi ranks, the districts' boards and the city's own services are, `Rails.cs`, `Trams.cs` and `Metro.cs` lay the railway, the tram lines and the metro, `Tracks.cs` finds the way for the first two, `Trains.cs` and `Transit.cs` run what drives on them, `Schema.cs` reads what they're made from, `Main.Transit.cs` and `CityView.Transit.cs` show them, `CityMap.cs` lays the city out with `Streets.cs`, `Subjects.cs` and `Dice.cs`, `CityView.cs` draws it, `Light.cs` says how light it is by day, by night and under each sky, `CityView.Light.cs` and `Main.Light.cs` put that over the city and follow the clock, `Load.cs` reads the processor and the memory, `Weather.cs` says which sky and how much water that is, `CityView.Water.cs` and `Main.Weather.cs` show it, `Scenery.cs` says which model stands where, `Art.cs` knows the models, `CityView.Inside.cs` flies into a building and opens it, `House.cs`, `Flats.cs` and `Shop.cs` say what stands in it, `CityView.Shop.cs` draws what's on the shelves, `Crowd.cs` sorts, counts and filters the instances of a big class, `Inside.cs` is the panel and the signs, with `Inside.Crowd.cs` for the shops, `Story.cs` says what's in them, `Resident.cs` is one instance, `Census.cs` counts the instances, `Pulse.cs` lists what runs every 2 seconds, `Changes.cs` finds the processes that started and the classes that came or went, `Sites.cs` has the building sites for what's new, with `Main.Construction.cs` and `CityView.Sites.cs`, `Crews.cs` drives the crews of those sites and of buildings that change size, `Lanes.cs` is how anything drives on the roads, `Names.cs` gives each class its friendly name, `AppLog.cs` writes the log, `Cleanup.cs` keeps a bug of Godot's from crashing the app when .NET cleans up, `Caches.cs` removes the renderer caches that Godot leaves in `%APPDATA%\CimCity` (#109) |
| `CimCity/art/` | Kenney's models, the free set, and what's recorded about each in `models.json` (#103). `docs/kenney-models.md` is the same record with pictures |
| `CimCity.Tests/` | The tests, run by GdUnit4Net |
| `check-app.ps1` | Checks the exported app from outside |
| `measure.ps1` | Measures the exported app's processor time and memory against statement 51, and fails above a ceiling |
| `check-classes.ps1` | Makes a real WMI class and deletes it while the exported app runs, and checks that the app notices. Only in CI |
| `check-troubles.ps1` | In CI only: makes real trouble on the runner, and checks that the emergency services come for it |
| `walk-namespaces.ps1` | Finds every namespace with PowerShell, for `check-app.ps1` to compare the app with |

What can't be read stays in the list and on the map, and hovering over it in either place shows the full reason:

- **Fenced off:** you don't have permission. As a standard user that's about a dozen namespaces. On the map there's a wooden fence round the plot, or round each group of plots of a namespace.
- **Roadworks:** anything else, such as a timeout or a provider that failed. On the map there are concrete barriers, striped lights and cones instead of the fence.

Double-click a class, or press Enter, to go to its building, and inside when it has instances. One that isn't counted yet is only checked: the list then says whether it can be read. Counting tries the classes by itself too (see below), but a class it couldn't count is only marked on the map, not in the list. It never reads a Windows Installer class such as `Win32_Product`, because that makes Windows check, and perhaps repair, every installed program.

It writes `%LOCALAPPDATA%\CimCity\app.log`, which holds the last launch only, and `%APPDATA%\CimCity\settings.json`, once you change something in Settings or choose the other way to a class. That file has `view` (`auto`, `3d` or `2d`), `search` (`tour` or `direct`), `time` (`clock`, `day` or `night`) and `weather` (`on` or `off`). Cities that you save go in `%LOCALAPPDATA%\CimCity\cities`, which doesn't roam.

## Search and the taxi tour

Press Ctrl+F, or use the box over the list, and type part of a class's friendly or raw name. Every result says which namespace it's in and has two buttons:

- **Go direct** arrives at once, with no animation.
- **Take the tour** goes by taxi, from the rank nearest to what you're looking at. It stops at `root`, the namespace, the district and the class, and takes 25 seconds at most. Escape ends it, and so does moving the map or searching again.

Enter takes the first result the way you chose last. The first time, that's the tour. Both end inside the building. When that stays shut, they end in front of it with its panel open, which says why. Where Windows is set to show no animations, the tour goes from stop to stop without the ride.

## Emergencies

Three services come to the building of the class that something is wrong with. They only show it: nothing in the app changes the device.

| Service | Comes for | How the app knows |
|---|---|---|
| **Police** | A program whose window doesn't respond, on two looks 4 seconds apart | Windows itself, for the windows of your own session |
| | A service that stays in starting or stopping for over 10 seconds without getting any further | The Service Control Manager, every 10 seconds |
| | A program that hung and was closed | Event log: Application Hang 1002, and hangs in Windows Error Reporting 1001 |
| **Ambulance** | An automatic service that isn't running | The Service Control Manager |
| | A service that failed to start, or stopped with an error or unexpectedly | Event log: Service Control Manager 7000, 7001, 7009, 7011, 7022 to 7024, 7031, 7034 and 7038 |
| | A program that crashed | Event log: Application Error 1000, and crashes in Windows Error Reporting 1001 |
| | A program or service that failed three times in an hour, or a program that ended with an error three times in ten minutes and was started again | Those events, and what runs every 2 seconds |
| **Fire crew** | A device with a problem code | `Win32_PnPEntity`, every 5 minutes |
| | A disk that isn't healthy, or says that it will fail soon | `MSFT_PhysicalDisk` and, for an administrator, `MSStorageDriver_FailurePredictStatus`, every 10 minutes |
| | Heat, on two looks 2 minutes apart: within 5 degrees of the PC's own limit, over 95 °C, or when Windows slows the PC down for it | Windows' performance counters for thermal zones and, for an administrator, `MSAcpi_ThermalZoneTemperature` |
| | A battery that Windows calls bad, that's almost empty, or that holds less than half of what it did when it was new | `Win32_Battery`, `BatteryStaticData` and `BatteryFullChargedCapacity`, every 5 minutes |

- **The list:** the button at the bottom of the window counts them, such as "Police 1 · Ambulance 2 · Fire 3". It opens a list that says what each one is, since when, and what you could do about it. **Go there** moves the map to its building. Pointing at the building, at a vehicle or at the hospital tells it too.
- **The vehicles** come from the nearest station, or from the middle of the town where there's none. All trouble of one service at one building has one vehicle. A police car or a fire engine stays until the trouble is over. An ambulance stands there for 8 seconds and takes the patient to hospital, where it stays in the list until it's better.
- **What happened in the last hour** counts as current, so a crash from before the app started is in the list too.
- **Nobody comes for these:** a service that something else has to start (it has triggers), one with a delayed start that ended without an error, such as an updater, any service in the first minutes after Windows starts, tools that come and go, CIM City itself, and `WmiPrvSE.exe`, because that's what fails when a read of the app's own goes wrong.
- **What can't be read is no trouble.** It gives one line in `app.log`, and the list says what the app couldn't look at.
- **When a class is deleted,** its building is boarded up, a garbage truck comes from the depot and takes it away, and its plot is a park from then on. `Main.Remove` starts that, and `CityMap.Removed` is the one place that says what's gone.

## Saved cities

**Saved cities**, at the bottom of the window, saves the city as it is now, and opens one that you saved before. The app always starts with the live device.

- **What's saved:** the layout itself with everything that grew or went, the railway, the trams and the metro, and each building's size, count and reason when it couldn't be read. The sky, the water in the tower and the light are saved too, so a city saved at night opens dark. It doesn't save who lives there, and no vehicle, building site or emergency is in it. A later version that lays cities out in another way still shows the same one.
- **What you see:** a frozen snapshot. A banner has its name and date for as long as it's open, and nothing is read from the device, and nothing moves but your taxi. Pointing at things, the search, the taxi tour and the underground view work as always. Only a provider's process isn't named, because that's about now. Every building stays shut, and its panel says what was known then.
- **Back to the live city:** it's where you left it, nothing is read again to draw it, and counting, the crews and the vehicles go on. Classes that came or went meanwhile arrive then.
- **The file:** a checksum and gzip with two lines of JSON, about 150 KB for 8,500 classes. It holds the names of the classes and of the computer, and the hash of the machine ID, never the ID. A file that's damaged, or from a newer version, says so and changes nothing. `Saved.cs` says how a new feature adds to it.
- **Deleting** asks first, and is for good.

## 3D or 2D

The app always starts in Godot's 3D renderer (Forward+) and looks at the graphics adapter it got. With a graphics card it stays there. With a software adapter, such as Microsoft Basic Render Driver, or none, it starts itself again once in Godot's Compatibility renderer and draws in 2D. It needs a new start because Godot can only change renderer at start. The line at the bottom of the window says which it is and why.

**Settings** offers Automatic, 3D and 2D, and restarts the app when you change it. 3D without a graphics card works, but it's slow, and the window stands still for about 10 seconds before the city first appears. It uses the Compatibility renderer too: it's more than twice as fast there as Forward+, which also crashes on Windows on Arm without a graphics card.

## Day and night

The city is light from 07:00 to 19:00 by the device's clock, and dark the rest of the time. It changes while the app is open, in about a second and a half, or at once without a graphics card and where Windows is set to show no animations. **Settings** has **Day and night**: Follow the clock, Always day or Always night. It applies at once, without a restart. Inside a building it's always as light as by day, because a dark room there means something else.

## The weather

The device as a whole shows over the city. It's read every 2 seconds, and not at all while the app is in the background.

- **The sky is how busy the processor is:** clear under 20%, cloudy from 20%, smog from 50%, and a storm from 90% in two readings running. It clears up again when the load is more than 5 points under that, so it does not flicker. The clouds' shadows and the rain move, but stand still without a graphics card and where Windows is set to show no animations. Without a graphics card the sky and the water also change every 10 seconds at most, because the processor has to draw them.
- **The water in the tower is the free memory.** The tower stands in the biggest city and runs dry as memory fills up. Point at it to see the numbers.
- **In words:** the line at the bottom of the window, such as "Smog: CPU 82%, memory 71% used (22.7 of 32.0 GB)". When Windows can't be asked, it says so, the sky is clear and the tower shows no water.
- **Settings** can turn the sky off. The line and the tower stay.
- **Inside a building** there's no weather.

## In the background

While the window is minimised, or another program is in use, the city stands still: nothing is drawn, no class is counted and no crew moves. It goes on where it was when you come back. Without a graphics card the processor draws the city, and a crew on the road would take a fifth of four cores at ten pictures a second. So the app watches its own share and draws what moves by itself less often, down to one picture every 2 seconds (`Pace.cs`). Dragging and zooming don't wait for that. `app/measure.ps1` holds the app to the limits in statement 51 of the intent, in CI and on any PC.

## The layout

Once every namespace has been read, `CityMap.Lay` places all of it on a grid of tiles. It's plain C#, with no Godot in it, and it takes under a second for 8,500 classes.

- **Settlements:** a namespace with 500 classes or more is a city, one with 50 or more is a town, and any other is a village. The name doesn't matter. The biggest is in the middle, and each of the others is placed near the namespace it's inside.
- **Districts:** each class goes to a district by subject, worked out from its name: hardware, networking, processes, services, security, storage, printing, software, system, events and performance. What fits none of them is in the Civic Centre, and so are subjects with fewer than four classes.
- **Streets:** they grow out from the centre one at a time. Each leaves an existing street and runs until it meets another, turns a corner or ends. Every plot is next to a street, and roads join all the settlements.
- **Railway:** each settlement has a station outside one of its gates, and the tracks between them are laid after the roads (see below).
- **Room to grow:** each district has at least three spare plots, which are parks: for a taxi rank, for a building of the city's own, and one for a new class. That takes one, and almost nothing else moves. Windows' own classes get their plots before those of other programs, so that a class that came while the app was running is usually in the same place after the next launch. It isn't when a taxi rank or one of the city's own buildings stood where it belongs, or when Windows' own class needs the plot. A district that outgrows its room is laid out again.
- **The same city every time:** everything comes from the namespaces, the classes and a seed made from Windows' `MachineGuid`. The ID is hashed with a salt before it's used, and only a fingerprint of the whole plan goes in the log. Reinstalling Windows changes the ID, and cloned machines that skipped sysprep share it.

## The city

- **Moving around:** drag, or use the arrow keys. Zoom with the wheel or with + and -. Choosing a row in the list goes to that namespace or class.
- **Pointing at a building** shows its class, namespace, district and number of instances.
- **Names:** every class has a friendly name, with the raw one underneath: "Signed Drivers Depot" over `Win32_PnPSignedDriver`. `Names.cs` works it out from the raw name: it drops the prefix, splits the words, spells out common abbreviations, and adds a kind of building for the class's district.
- **Size:** a class's number of instances gives its building one of eight sizes: 0, 1, 2 to 4, 5 to 19, 20 to 99, 100 to 499, 500 to 1,999, and 2,000 or more. Its name chooses between the models of that size. The licensed set's blocks of flats, for 5 to 99, have 17 sizes of their own, so that there's a flat for every instance. Its shops have five: two corner shops, up to 299 and 499, two supermarkets, up to 1,099 and 1,999, and the warehouse.
- **Counting** goes on in the background, the classes nearest the middle of the view first, and stops while the app is in the background. After each read it rests long enough to keep reading to 2% of the processor's time, so a device with 8,500 classes takes about 8 minutes on an 8-core PC. Then it goes round again for as long as the app is open, at the same pace, and every other class it counts is one near the middle of the view. No class is counted more often than every 30 seconds, and one that couldn't be read the first time isn't tried again, because Windows logs every failed read. It stops at 2,000 instances and gives up on a class after 5 seconds. Until a class is counted, its building has the smallest size.
- **Never counted:** abstract classes, associations, Windows Installer's classes, and the slow ones that today's app also leaves out, such as `CIM_DataFile`, the event log and the performance counters. They keep the smallest size.
- **Crews:** the first count sets a building's size at once. When a later count gives the class another size, a truck drives over from the nearest construction yard, closes half the road for 8 seconds while the building changes, and drives back. Where there's no yard, it comes from the middle of the town. At most six are out at a time, nearest the middle of the view first. They share them with the building sites: whichever of the two has fewer crews out gets the next one.
- **Building sites:** a class with something new gets a site at its building at once, and a crew drives there from the yard. With the crew come the scaffold and the crane, for 9 seconds at least. A sign says what's new, such as "3 new: notepad.exe, git.exe (2)", and so does pointing at it. Everything else that's new of the same class joins the site, and the crew leaves when nothing came for 8 seconds, or after a minute. So `Win32_Process` never has more than one site and one crew. At most 24 sites are open at a time, and what doesn't fit is left out, except for processes.
- **What counts as new:** a process, within about 2 seconds, unless it ended sooner. An instance of any other class when the class is counted again and has more than before, so that takes as long as counting does. A class, as soon as WMI says that its namespace's classes changed. For where it doesn't say so, every list of classes is read again in turn, which takes a few minutes for all of them. What came or went while the app was in the background gets no site, except for classes.
- **A new class** takes a park of its district. When the crew is halfway, its building stands there, and then it's counted and can be entered. It's in the list and the search at once. When its district has no park left, only the list has it until the next launch.
- **A class that's deleted** loses its building to the garbage truck (see Emergencies). When it comes back while the app is open, its building stays, or is built again on the same plot.
- **No animations in Windows:** nothing drives. Sites appear and go.
- **A count that hovers on the edge of a size** doesn't keep calling crews. A building shrinks only once its count is a tenth below that edge, and has one crew in ten minutes at most. The sign always shows the real count.
- **A read that fails later on** closes the building off and leaves its size alone.
- **Drawing:** the city is drawn into a picture of its own, only when something in it changes. In 3D each model is one `MultiMesh` in each block of 16 by 16 tiles. In 2D the same models are pictures from straight above, at half resolution on a software adapter.

### The railway, the trams and the metro

None of the three is laid out by what's near what. What they join comes from WMI, and the map only says where there's room (`Rails.cs`, `Trams.cs`, `Metro.cs`, and `Schema.cs` reads it).

- **The railway's main line** follows the namespaces: from each one to the ones inside it. So every settlement has a station, also one that's fenced off. Each namespace with others inside it is a part of the line with its own track, and two parts meet only at a station. Tracks cross roads straight on, and never run along one.
- **Its extra lines** join the namespaces that have the same WMI provider registered, which is the same CLSID, or the same name for a provider without one. Those registrations (`__Win32Provider`) are read before the city is laid out, in a third of a second for 90 namespaces, so the whole railway is part of the plan and its fingerprint.
- **Trains** live one at each station, go to the next station on one of their lines, stop there and come back. One waits until the whole way is free, and those in view go first.
- **Tram lines** each belong to a `CIM_*` class, and run from its building to the classes that inherit from it with no other `CIM_*` class between them. The biggest families have one: five in a city, three in a town, one in a village, and none with fewer than three classes. A line has ten stops at most, where they reach the most buildings. Its sign says how many it reaches.
- **The metro** has a station for each provider that answers for classes in a place, with an entrance at the kerb near the middle of their buildings. **Metro**, Ctrl+M or an entrance opens the underground view: the city goes dark and the lines show, one from each station to the building of every class that its provider serves. Choose a station to see its line alone. The same station again, the button or Escape goes back up. A station's sign names the provider, its DLL, and the `WmiPrvSE.exe` it's in now, where WMI tells this user.
- **When:** what classes inherit from and who provides them is read after the city is drawn, one namespace after every ten classes counted, out of the same 2% of the processor. The trams and the metro appear as that arrives, the biggest place first, and nothing else moves for them.
- **Signs:** point at a track, a station or an entrance. A class's own sign, and the panel of its building, name its provider, the class it inherits from and its tram line.
- **No animations:** where Windows is set to show none, trains and trams stand still.
- **Drawn by the engine:** the metro's lines and the spots on them. No pack has a model for them.

### Inside a house

- **Going in:** click the building of a class with one to four instances, or press Enter on its row in the list. The view glides down to the house, the roof lifts off and the two nearest walls go down. Trees and buildings in the way sink out of sight until the user leaves. **Back to the city** or Escape goes out again, to the same view as before.
- **The house** is ANIMPIC's own, from one of their demo streets, in four colours. The inside has the colours of the outside. It always faces south or west, away from its street if it has to, so that the viewer can see in.
- **Rooms:** each instance has a furnished room, and a class with one instance has the whole house. A sign says who lives there.
- **The panel** takes the place of the list. It shows totals, a row for each instance and links to the buildings of linked classes. Choose a row, a sign or a room to see every property, with the values as WMI has them.
- **Disks** (`Win32_LogicalDisk` and `Win32_Volume`): each cardboard box is a tenth of the disk that's in use. In every other class the furniture means nothing, and the panel says so.
- **Classes it knows:** those two and `Win32_Processor` have more in the panel (`Story.cs`). Any other class has its names and properties.
- **When it's read:** on the way in. If the class then has none, more than four, or can't be read, the roof stays on and the panel says why.
- **When the class changes:** the app counts the class whose building is open every 10 seconds. When the number is another one, a line at the bottom of the panel says so, and nothing moves. **Refresh** reads the class again, keeps the filters, and moves the view to the bigger or smaller building if a crew has built one meanwhile. When it can't be read again, what's inside stays as it was. It's the same in every building that opens. A change that leaves the number the same isn't noticed. Nor is one above 50,000 instances, or above 2,000 when counting them all takes more than 5 seconds.
- **At once:** on a software adapter, in 2D, and where Windows is set to show no animations, there's no flight. In 2D the house and what's near it are drawn in 3D while the user is inside.
- **No room models:** Kenney's set has none, so a build without the licensed models keeps the roof on and shows the panel alone.

### Inside a block of flats

A class with 5 to 99 instances. What isn't here is the same as in a house.

- **The block** is ANIMPIC's New York corner block, cut into entrances and storeys, in beige or brick. It has one to four entrances and 3 to 13 storeys, with stairs at each entrance and a flat on both sides on every floor. The front lifts off, with the steps and trees before it. The roof stays.
- **Flats:** one for each instance, from the ground up and from left to right. The ones left over are laundries on the lowest floors. They're dark, and the panel says that they aren't instances.
- **Lit and furnished, or dark and bare:** for three classes that says which instances are in use, and the panel says what it means:

  | Class | In use | How it's known |
  |---|---|---|
  | `Win32_NetworkAdapter` | Connected | `NetConnectionStatus` |
  | `Win32_DiskPartition` | Has a drive letter. The others are workrooms | `Win32_LogicalDiskToPartition` |
  | `Win32_LoadOrderGroup` | Has a driver or service in it | `Win32_LoadOrderGroupServiceMembers` |

  In any other class, or when the association can't be read, every flat is furnished and lit, and the panel says that the furniture means nothing.
- **Signs:** a block with one or two entrances has a sign on every flat. A bigger one has a sign beside each floor, such as "8 to 15", which are the numbers in the panel. Choosing a flat or a row there moves the view in to that flat, with signs on the ones round it. **Back to the building** or Escape shows the whole block again.
- **Too many for the block:** when the class has grown since it was counted, the front stays on and the panel says so.

### Filters in a house and in a block of flats

- **Show only** asks a question, as in a shop (below). It's there from two instances.
- **What matches** stays as it was, every other room goes dark, and nothing moves. The panel lists only what matches, and a dark room can't be chosen.

### A building that stays shut

The house of a class with no instances stays shut, because nobody lives there. Choosing it moves the view to it, and the panel lists the properties that an instance would have, with the kind of value in each, such as text or a number. That reads the class's definition only.

A class that's never counted, or that can't be read, works the same way: the panel says why it stays shut, and lists the properties when the definition can be read. Its fence or roadworks stay where they are. While its panel is open, a class that couldn't be read is tried again every 10 seconds, unless Windows denied it. When it can be read, the panel says so and **Refresh** opens the building.

### Inside a shop, a supermarket or a warehouse

A class with 100 instances or more: a corner shop up to 499, a supermarket up to 1,999, and a warehouse from 2,000. What isn't here is the same as in a house.

- **The buildings** are ANIMPIC's, from the outside in. The roof and the two nearest walls come off.
- **One product or box for each instance,** on shelves grouped by a property. **Shelved by** changes the property. The app starts with the one that tells most: for a class it knows, one that we chose, and for any other, one with a few groups of about the same size, in words. The biggest groups have a sign.
- **The warehouse** holds 5,040 boxes. For more instances than that, a box stands for 10 or 100 of them, and the panel says so.
- **Empty boxes and boxes on the floor** mean something for six classes only, and the panel says what. In any other class every product is full, and its kind only tells neighbours apart.

  | Class | Shelved by | Empty box | Cardboard box on the floor |
  |---|---|---|---|
  | `Win32_Process` | Name | | Uses over 1 GB |
  | `Win32_Thread` | Process name, looked up in `Win32_Process` | | |
  | `Win32_PnPEntity` | PNPClass | Switched off | Has a problem, such as no driver |
  | `Win32_Service`, `Win32_SystemDriver` | StartMode | Not running | Stopped with an error |
  | `MSFT_NetFirewallRule` | Direction | Switched off | |

- **Show only** asks a question: a property, a test (is, is not, contains, more than, less than) and a value, such as `WorkingSetSize` more than `1 GB`. With several, an instance has to match them all. What matches keeps its colour, everything else goes dark, and nothing moves. The filters work on what was read on the way in, and don't ask WMI again.
- **The panel** has the ten biggest groups and a button that lists the instances, at most 5,000 of them. Choose a group, a product or an instance in the list. In a supermarket or warehouse, choosing a group also moves the view in to it.
- **Limits:** the app reads at most 50,000 instances, for up to 45 seconds. When that takes too long, it reads the first 2,000. Either way the panel says that there are more.

### The models

There are two sets with the same names, and the app has one of them inside it:

| Set | Where it is | Used in |
|---|---|---|
| **ANIMPIC Studio's**, licensed | The private repository `scotscottmca/cim-city-art` | CI on this repository's own branches, and here once you've fetched it |
| **Kenney's**, free (CC0) | `CimCity/art/` | The stand-in for every other build: a fork, a Dependabot pull request, or a clone without the licensed set |

**The licensed set must never be public.** The licence allows it inside the app, but not in a public repository. Don't commit any of it here, and don't upload a build or a picture of it from CI unencrypted, because anyone who is signed in to GitHub can download that. Git ignores `licensed/` and any `.glb` outside `CimCity/art/`, and a test fails if one of its models is in `CimCity/art/`.

To build with it here, if you have access:

```powershell
gh repo clone scotscottmca/cim-city-art licensed
```

The build uses `licensed/art` whenever it's there. Delete the folder to go back to Kenney's. CI does the same with the secret `ART_KEY`, a key that can only read that repository, and encrypts what it uploads with `ART_PASSWORD`. To open a download:

```powershell
tar --passphrase (Get-Content ~/cim-city-art-password.txt) -xf CimCity.zip
```

A thing that no ANIMPIC pack has is CIM City's own, scripted and modelled in Blender (#104). Kenney's models are never mixed with ANIMPIC's. They only stand in for them, and no release is built with them. So that both kinds of build work, a new model goes into both sets under the same name:

- **ANIMPIC:** edit `models.json` in `cim-city-art` and run its `bake.mjs`. It also makes up to four simpler versions of each model, for far away. What's inside a building is in this set only: it's marked `room`, is in metres, and ends up in `rooms.json`. Every piece in the house and in the rooms of the flats was placed by hand, in `house.json` and `flats.json`, and nothing in the app arranges furniture. `Flats.cs` only puts the parts of a block together, and chooses which finished room goes in which flat. The shops' layouts are ours too, in `shops.json`, but there a script repeats the shelves, and `Shop.cs` puts the products on them. Rails, stops, the hospital and the other buildings of the city itself, the water tower, scaffolding and hoardings are laid out from their pieces in `civic.json`. Push the result there, then put its commit in `ref` in `.github/workflows/app.yml`, because CI builds with exactly that one.
- **Kenney:**
  1. Edit its entry in `CimCity/art/models.json`: the kit, the file, how wide it is on its plot, what it's used for and what it looks like. A model that no file has as it is can be put together from several files of one kit, with `parts` (the top of `tools/art/bake-app.mjs`).
  2. Run `node tools/art/bake-app.mjs` with `KENNEY_PACK` set to the path of Kenney Game Assets All-in-1 3.9.0. It copies the models, measures them, draws the 2D pictures and writes `docs/kenney-models.md`.
  3. Look at the new pictures and check the description against them. A test fails when a model has no complete record.

Whatever isn't a class's building faces **south** in its file: vehicles, stations and the city's own buildings. A few models only work together:

- **Rails and tram tracks** are centred on their tile, so a tile's piece goes where the tile is. `tram-rail-*` and `rail-crossing` go on top of a road tile, at the same height as the road, and reach just over it. Trams keep to the lanes, .17 from the middle, and a bend is an arc round the north-west corner of its tile: .33 and .67 from it for trams, .5 for the railway.
- **`water`** is what's in `water-tower`. For a level from 0 to 1 in 3D, scale its height by the level, and put its origin `Low × Scale × (1 - level)` over the tower's foot, so that it stays on the tank's floor. In 2D, draw its picture over the tower's, as wide as the level, round the same middle.
- **`scaffold`** goes round a building of up to .84 of a plot, and the next lift stands on the one below, its own height further up.

## Traffic

There are always cars, as many as there is going on. There's no switch for it, and no building is tinted. A busy one has busy roads, and its sign says why, such as "Busy: chrome.exe 35% of a core, 12 MB/s".

| What | Where it's read, and how often | The cars go between |
|---|---|---|
| Processor time of each process | Windows' list of processes, every 2 seconds | `Win32_Process` and `Win32_Processor`, and round `Win32_Process` |
| Bytes each process reads and writes | The same list. Windows counts files, the network and devices together | `Win32_Process` and `Win32_LogicalDisk` or `Win32_DiskDrive`, in trucks |
| The same for services | The same, with the services' process IDs from the service manager, every 4 seconds | `Win32_Service` and those |
| Bytes over the network | The adapters' counters, every 4 seconds | `Win32_Process` or `Win32_Service` and `Win32_NetworkAdapter` |
| TCP connections | Windows' table of connections, with the process of each, every 4 seconds | `Win32_Process` and `MSFT_NetTCPConnection`, and for those within this device `Win32_Service` |
| Pipes | How many there are, every 4 seconds. None is opened | `Win32_Process` and `Win32_Service` |
| WMI queries | WMI's log in Windows, as soon as something is added to it | `Win32_Process` and the class that was asked for |
| Work of WMI's providers | The processor time of `WmiPrvSE.exe` above the 2% that our own counting may use | `Win32_Process` and `Msft_Providers` |
| Processes that start and end, and classes whose count changes | The same list, and our counting | Round the building |

**What Windows doesn't tell a standard user,** and so isn't shown as if it were known:

- who is at the two ends of a pipe. Only the number of pipes counts, and how it changes.
- RPC calls. None of them is counted.
- WMI queries that succeed. Windows logs only the ones that fail and the programs that wait for events, and that's what the cars to a class mean.
- how many bytes each process sends over the network. They're divided between programs and services by their number of connections.

CIM City's own processor time, connections and queries are left out. A source that can't be read is absent, with one line in `app.log`, and that log never says what was read. While the app is in the background nothing is read, and the cars stand still.

**The cars** drive on the right at 2 tiles a second, keep their distance, give way, wait where a crew has closed the lane, and stand at the kerb for a moment where they leave and arrive. A crossroads has traffic lights: 6 seconds green, a second of amber, and a second of red on all sides. There are at most 150 cars, all near the view. With more going on than that, every road has proportionally fewer. Crews and taxis don't stop for the lights yet.

**Where Windows is set to show no animations,** the cars stand still in the streets, as many as there would be, and are put there anew every 30 seconds.

**In 2D** the cars, crews and taxis are drawn over the finished picture of the city, so that the city isn't drawn again when they move. In 3D the city is drawn again each time, at most 30 times a second. Without a graphics card, what moves is drawn as often as the app's limit for the processor allows (`Pace.cs`), from 10 times a second down to once every 2 seconds, and then a car jumps.

## Build and test

You need the .NET 10 SDK, Godot 4.8 .NET (with `GODOT_BIN` set to its `Godot_v4.8-stable_mono_win64.exe`) and, for the export, its export templates and the C++ build tools of Visual Studio. Those build `no-controllers.dll`, which stops Godot from looking for game controllers: Windows would add registry keys for each one.

```
dotnet test app/CimCity.Tests/CimCity.Tests.csproj --settings app/CimCity.Tests/tests.runsettings
dotnet test app/CimCity.Tests/CimCity.Tests.csproj --settings app/CimCity.Tests/tests-3d.runsettings --filter FullyQualifiedName~SceneTest
pwsh app/build-no-controllers.ps1
& $env:GODOT_BIN --headless --path app/CimCity --import
& $env:GODOT_BIN --headless --path app/CimCity --export-release "Windows Desktop" <folder>\CimCity.exe
pwsh app/check-app.ps1 -Exe <folder>\CimCity.exe
pwsh app/measure.ps1 -Exe <folder>\CimCity.exe
```

Without them, take the export from CI: the `CimCity-beta-win-x64` artifact of any Desktop run, which is usually encrypted (see The models). `docs/test-plan.md` says what each layer checks.
