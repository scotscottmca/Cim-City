---
description: "Phase 1 of the rewrite, 'Explore the city': what each issue promised, what proves it, and a first resource baseline."
---

# Phase 1: what it promised and what proves it

Checked on 1 January 2027, for the milestone "Explore the city". **CI** means the tests in `app/CimCity.Tests`, which run in 2D and in 3D, and `app/check-app.ps1` on the exported app, all part of the required check `desktop-windows`. Both model sets were run: ANIMPIC's and the free one. **By hand** means the exported app on WIN-48VHO3RF3R4 (Windows Server 2025, i7-9700K, RTX 2060 SUPER, over Remote Desktop), used with mouse and keyboard.

## Each issue's "done when"

| Issue | Requirement | What proves it | Result |
|---|---|---|---|
| #79 | The document records the results and names the engine | `engine-choice.md`: Godot, tests A to E | Pass |
| #80 | Starts as a standard user from a read-only folder on clean Windows 11 and on a server, with nothing installed | `check-app.ps1` as a new standard user, on Windows Server 2025 and Windows 11 (arm64, under emulation) | Pass |
| #80 | Lists the classes of `root\cimv2` | `TheClassesOfCimv2AreListed`, `NoClassIsMissing`, and `check-app.ps1` against PowerShell's own list | Pass |
| #80 | Writes only to its two folders, and only settings in `%APPDATA%` | `check-app.ps1`: "it writes only its log", "%APPDATA%\CimCity holds only settings" | Pass |
| #81 | A PC with a graphics card draws 3D | `renderer-round.ps1` by hand | Pass |
| #81 | Remote Desktop to a server with no graphics card draws 2D | CI's runners have none, and draw 2D: `check-app.ps1`, `ItsRendererFitsTheAdapter`. A real server: round 1 in `smoke-rounds.md`, on DEVLAB | Pass |
| #81 | A Session Host session on a server with a graphics card draws 2D | Round 2 in `smoke-rounds.md`, with the policy alone | Not checked. Moved to #140 (v1, P4) by the owner, to do before version 1 ships |
| #81 | The override works in each case | `SettingsKeepTheChoiceAndRestart`, `TheAdapterDecidesUnlessTheUserHas`, `check-app.ps1 -View 3d`, and both ways on WIN-48VHO3RF3R4 and DEVLAB | Pass in both. The Session Host case is part of #140 |
| #82 | Every namespace is a town or fenced off | `EveryNamespaceOnThisDeviceIsATownOrFencedOff`, and `check-app.ps1` against PowerShell's own walk | Pass |
| #82 | No read error sends police or an ambulance | `ADeniedNamespaceIsFencedAndAnyOtherFailureIsRoadworks`, `WhatCannotBeReadIsClosedOffOnTheMap`. The app has no police or ambulance at all yet | Pass |
| #83 | The kind of settlement follows the class count | `TheClassCountMakesItAVillageATownOrACity` | Pass |
| #83 | `Win32_*` classes fall into subject districts | `Cimv2sWin32ClassesFallIntoSubjects`, `AClassGoesToTheDistrictOfItsSubject` | Pass |
| #83 | Two launches give the same city | `TheSameDeviceGivesTheSameCity`. By hand, the same city at every launch | Pass |
| #83 | Two machines on one Windows build differ visibly | `AnotherDeviceGivesAVisiblyDifferentCity` | Pass |
| #83 | `MachineGuid` is never written or sent | `TheMachineIdIsOnlyEverAHash`, and `check-app.ps1`: "the machine ID is in nothing it wrote". The app has no network code | Pass |
| #84 | No family of classes has a fixed or capped size | `TheNumberOfInstancesChoosesTheSizeBand`, `EachBandIsTallerAndWiderThanTheOneBefore`, `ItsBuildingsHaveTheSizeOfTheirClassAndSayWhatTheyAre`. Associations aren't counted, by the owner's decision (statement 12) | Pass |
| #84 | Crossing a band calls a crew, and hovering on its edge doesn't | `ACrewComesWhenItsClassGrows`, `ACountOnTheEdgeOfABandDoesNotKeepCallingCrews` | Pass |
| #84 | Both names wherever a class is named | `EveryPlaceThatNamesAClassShowsBothNames`, `EveryClassOfThisDeviceHasOne` | Pass |
| #85 | `Win32_LogicalDisk`, `Win32_NetworkAdapter` and `Win32_Process` open to the inside that matches | `ThisDevicesOwnOpenToTheInsideThatMatches`, `TheRoomsAreThoseOfTheHouseOnTheMap`, `TheBlockThatOpensIsTheOneOnTheMap`, `MoreInstancesHaveAWiderShopAndThenAWarehouse`, and by hand | Pass |
| #85 | Every instance is inside | `EveryResidentHasARoomOfItsOwn`, `EveryInstanceHasAFlatOfItsOwn`, `EveryInstanceIsInTheShopOnce` | Pass |
| #85 | Filter `Win32_Process` by name inside | `AShopHasAProductForEachProcess` | Pass |
| #85 | In 3D and in 2D | The scene tests run each case in both, in both renderers, and by hand | Pass |
| #85 | The tower is in its city's centre and nowhere else | `TheComputersTowerStandsInTheCentreOfItsCity`, `NoTowerStandsOutsideACity`, `ThereIsOneTowerThoughTwoCitiesHaveTheClass` | Pass in CI and by hand, after a fix: this PC had two |
| #85 | A class that's never counted or can't be read, and one that changes while open (statement 39) | `AClosedClassSaysWhyAndWhatAnInstanceWouldTell`, `AnOpenHouseSaysWhenItsClassHasChanged`, `AWarehouseSaysWhenItsClassHasChanged`, `AClassThatOutgrowsItsBuildingMovesOnRefresh`, `AClassThatCanBeReadAgainSaysSo` | Pass in CI. By hand, the news appeared for `Win32_Process` and `Win32_Thread`, and **Refresh** read both again |
| #86 | A search finds either name and says which namespace | `AClassIsFoundByEitherName`, `ASearchFindsAClassInEveryNamespace`, and by hand | Pass |
| #86 | "Go direct" has no animation | `GoingDirectSkipsTheFlight`, and by hand | Pass |
| #86 | The tour leaves from the nearest rank, stays on the roads, and makes its four stops in order | `TheTourLeavesFromTheNearestRank`, `ItStaysOnTheRoadsInItsOwnLaneAndNeverDrivesBackwards`, `ItStopsAtRootNamespaceDistrictAndClassInThatOrder`, and by hand on a graphics card | Pass |
| #86 | The choice survives a restart and a damaged file | `TheLastWayThereIsTheNextOne`, `TheWayThereIsKeptBesideTheChoice`, `ADamagedSettingsFileMeansAutomatic` | Pass |
| #86 | A tour can be ended, and the keyboard is enough | `TheUserCanEndATour`, `SearchWorksWithTheKeyboardAlone` | Pass |
| #86 | In 3D and 2D, and the exported app passes | The scene tests in both renderers, and `check-app.ps1` | Pass |
| #86 | With Windows' animations off, the tour goes from stop to stop | `WithoutAnimationsItGoesFromStopToStop`, and by hand both ways | Pass |
| #100 | The way to drive the app and the manual checks are written down | `docs/test-plan.md` | Pass |
| #100 | CI is a required check, and one check runs the real app with nobody there | `desktop-windows`, `check-app.ps1` | Pass |
| #103 | A Kenney model with no complete entry fails a test | `EveryModelInTheAppHasACompleteRecord` | Pass |
| #109 | Only settings in `%APPDATA%\CimCity`, on a graphics card and on a software adapter | `check-app.ps1` and `RenderersCachesAreRemovedAndSettingsAreKept` in CI, and by hand on the card | Pass |
| #110 | A first run adds no registry keys | `check-app.ps1` as a new user: 5 keys without the fix, none with it, and every run checks that it still notices. By hand on this PC, which has such devices: 41 keys before and after | Pass |

## The statements behind them

Statements of `INTENT.md` that the issues name and that the table doesn't already show.

| Statement | What proves it | Result |
|---|---|---|
| 10, 11: streets like a real town, and a road to every building | `TheStreetsAreNotAGrid`, `EveryBuildingIsReachableByRoad` | Pass |
| 16: save a city and load it again | Not in phase 1: #91 | Later |
| 30 to 32: both ways on every result, the tour first, several ranks | `ASearchFindsAClassInEveryNamespace`, `TheLastWayThereIsTheNextOne`, `TheRanksAreOnSparePlotsAllOverTheMap` | Pass |
| 40: read-only questions from inside | `EveryFilterDoesWhatItSays`. They're filters on what was read | Pass |
| 49, 68: real models only, each with a record | `EveryModelHasItsFile`, `OnlyFreeModelsAreInTheRepository`, `EveryModelInTheAppHasACompleteRecord` | Pass |
| 53: no class is read more often than every 2 seconds | `ItLeavesAClassAloneForAWhile`, `TheClassTheUserIsInIsCountedMoreOften` | Pass |
| 55: no administrator | `check-app.ps1`: "it asks for no elevation" | Pass |
| 67: tests first, and the real app in CI | #100 above | Pass |

## A resource baseline for #92

Measured on 1 January 2027 on WIN-48VHO3RF3R4, over Remote Desktop, with the exported app and ANIMPIC's models: 101 namespaces and 8,491 classes, in a window of 1,280 x 720. **This isn't the ordinary 4-core office PC that statement 51 names.** It has 8 cores and a graphics card.

Each row is an average over 60 seconds, or over the 333 seconds that the rest of the first count took. Shares are of all 8 cores, and in brackets what the same work would be of 4. "Reading WMI" is the WMI service and its provider hosts, for every program on the PC: without the app they took 0.2% (0.4 to 0.5%).

| State | App in 3D | Reading WMI | App in 2D | Reading WMI |
|---|---|---|---|---|
| In view and still, during the first count | 1.4% (2.9%) | 1.1% (2.3%) | 1.5% (3.1%) | 1.1% (2.1%) |
| Moving the map without a stop | 1.9% (3.8%) | 2.0% (3.9%) | 1.2% (2.4%) | 1.8% (3.6%) |
| In view, the rest of the first count | 1.2% (2.4%) | 1.9% (3.8%) | 1.3% (2.5%) | 2.0% (3.9%) |
| In view and still, counting again | 1.1% (2.2%) | 1.7% (3.3%) | 1.4% (2.7%) | 1.8% (3.5%) |
| Minimised | 0.1% (0.2%) | 0.2% (0.3%) | 0.4% (0.9%) | 0.3% (0.6%) |
| Memory at most: in use, and set aside for the app | 941 MB, 1,329 MB | | 361 MB, 440 MB | |

The city was drawn 14 seconds after the start, and the first count took 460 seconds in 3D and 458 in 2D.

Against statement 51:

- **Memory in 3D is over the target** of 1 GB when what's set aside for the app is counted, and under it when only what's in use is. It's under the ceiling of 2 GB either way.
- **Reading WMI is at its target** of 2% on this PC. As a share of 4 cores it would be over the target and just under the ceiling of 4%. The app rests longer between reads on a PC with fewer cores, so a real 4-core PC should come out lower. That hasn't been measured.
- **The app itself is well within its limits,** in view and minimised. In 3D and in 2D here the graphics card draws. Without one, the processor does.
- **In the background but not minimised, nothing pauses.** The app only notices that it's minimised, so what it takes then is what it takes in view, over the ceiling of 2% for that state as a share of 4 cores. Statement 52 wants it to stop drawing there too.

The fixes belong to #92.
