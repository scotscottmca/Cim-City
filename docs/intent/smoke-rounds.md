# Engine smoke test rounds for the test devices (#79)

| Test | Device | State |
|---|---|---|
| A (GPU, 3D) and D (forced 2D on a GPU) | WIN-48VHO3RF3R4, RTX 2060 SUPER | Done on 26 December 2026 |
| B (no GPU over RDP, 2D) and C (forced 3D, no GPU) | DEVLAB, a Hyper-V virtual machine | Done on 28 December 2026, both pass |
| E (no UAC prompt, files, registry) | Both | Done, passes in part. The rewrite fixed what was left (#109, #110) |

**None of these is open**, but one of the rewrite's is, below. B had to pass before work on #83 starts (the owner's condition for choosing Godot, 27 December 2026), and it did. The steps stay here for another device.

Results go in `docs/intent/engine-choice.md`. A Hyper-V virtual machine without a GPU counts as the server, if you reach it over Remote Desktop.

Running the script on WIN-48VHO3RF3R4 itself doesn't cover B or C: it has a GPU. That was tried in full on 27 December, and the script reported them as not run.

# The rewrite's rounds for 3D or 2D (#81, #140)

Rounds 1 and 2 need someone to sign in, so CI can't do them. `app/renderer-round.ps1` does the checking. It starts the exported app three times (as it is, with 3D chosen and with 2D chosen), takes a picture of each, and compares your registry before and after. It takes about 2 minutes, installs nothing, needs no administrator and sends no mouse or keyboard input.

| Round | Machine | State |
|---|---|---|
| A PC with a graphics card, 3D | WIN-48VHO3RF3R4, over Remote Desktop | Done on 1 January 2027: 3D by itself, and the override works both ways |
| Remote Desktop to a server with no graphics card, 2D | DEVLAB, Windows Server 2025, a Hyper-V virtual machine | Done on 1 January 2027: 2D by itself, and the override works both ways |
| A session that gets no graphics card on a server that has one, 2D | WIN-48VHO3RF3R4, with the policy of a Session Host | Later: #140, before version 1 ships |

The app is in `C:\CimCity-81` on WIN-48VHO3RF3R4, with the script beside it. It has the licensed models in it, so don't pass it on, and delete the folder afterwards.

## Round 1: DEVLAB

Done on 1 January 2027, with the build of [run 53161676093](https://github.com/scotscottmca/Cim-City/actions/runs/53161676093). All ten checks passed. The adapter was Microsoft Basic Render Driver, and no registry keys were added.

| Start | It drew | City drawn in |
|---|---|---|
| By itself | 2D (automatic) | 0.7 s |
| 3D chosen in Settings | 3D, in the Compatibility renderer | 11.4 s |
| 2D chosen in Settings | 2D | 0.6 s |

The steps stay here for another device:

1. On WIN-48VHO3RF3R4, copy `C:\CimCity-81` to the clipboard, sign in to DEVLAB over Remote Desktop, and paste it there as `C:\CimCity-81`.
2. On DEVLAB, in a normal PowerShell window (not as administrator), run this. Keep the session connected, unlocked and not minimised until it ends.

   ```powershell
   powershell -ExecutionPolicy Bypass -File C:\CimCity-81\renderer-round.ps1 -Exe C:\CimCity-81\CimCity\CimCity.exe -Expect 2D -Out C:\CimCity-81\devlab
   ```

3. Copy `C:\CimCity-81\devlab` back into `C:\CimCity-81` on WIN-48VHO3RF3R4. The last line of `report.txt` should be "All passed".

## Round 2: a session without the graphics card, on WIN-48VHO3RF3R4 (#140)

Do this one before version 1 ships, with the build that's going to ship in `C:\CimCity-81\CimCity`.

A Session Host gives its sessions a software adapter unless a policy says otherwise. This sets that policy to Disabled, without installing the role, so it's close to the real case and not the same. Your own session stays as it is: the policy counts for sessions that start after it.

1. In PowerShell as administrator, make a user for the test. It asks you for a password.

   ```powershell
   New-LocalUser cimcity-round -Password (Read-Host 'A password for the test user' -AsSecureString) | Add-LocalGroupMember -Group 'Remote Desktop Users'
   ```

2. Set the policy "Use hardware graphics adapters for all Remote Desktop Services sessions" to Disabled.

   ```powershell
   New-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services' bEnumerateHWBeforeSW -Value 0 -PropertyType DWord -Force
   ```

3. Sign in as `.\cimcity-round`.

   ```powershell
   mstsc /v:127.0.0.2
   ```

4. In that session, in PowerShell:

   ```powershell
   powershell -ExecutionPolicy Bypass -File C:\CimCity-81\renderer-round.ps1 -Exe C:\CimCity-81\CimCity\CimCity.exe -Expect 2D -Out C:\CimCity-81\session
   ```

5. Sign out of that session (Start, the user, Sign out). Then undo both, in the administrator's PowerShell:

   ```powershell
   Remove-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services' bEnumerateHWBeforeSW
   ```

   ```powershell
   Get-CimInstance Win32_UserProfile | Where-Object LocalPath -like '*\cimcity-round*' | Remove-CimInstance
   ```

   ```powershell
   Remove-LocalUser cimcity-round
   ```

If the session gets the real graphics card, the app draws 3D and the script says FAIL. That isn't necessarily a fault: statement 47 goes by the adapter the app gets. It's then the owner's decision which is right.

# The engine's rounds

## The round for the server with no GPU

One script, `no-gpu-round.ps1`, comes with the build and does the whole round. It takes about 10 minutes. It installs nothing, sends no mouse or keyboard input and changes no settings. It closes only the programs it starts.

**Before you start**

- Run `hostname` and check that you're on the server with no GPU, not on the machine you connect from.
- Sign in over Remote Desktop. Keep the session connected, unlocked and not minimised until the script ends: a disconnected session has no screen to check.
- Use a normal PowerShell window, not "Run as administrator". The script stops if it's elevated.
- Close heavy programs, so the CPU figures aren't skewed. Leave the mouse and keyboard alone while it runs, because it takes pictures of the app's window.

**Steps** (paste them into PowerShell there, or give this section to a Claude Code session on that server)

1. Get the build, from Engine smoke run 52097174315. It expires on 1 January 2027.

   ```powershell
   gh run download 52097174315 -R scotscottmca/Cim-City -n CimCitySmoke -D "$env:USERPROFILE\Downloads\CimCitySmoke-79"
   ```

   Without `gh`: download `CimCitySmoke` from the [run's page](https://github.com/scotscottmca/Cim-City/actions/runs/52097174315) while signed in to GitHub, choose Unblock in the zip's Properties, and extract it to that folder.

2. Get today's app, which E is compared with. This round used the v0.9.0 release, which has since been deleted. For a new round, download `CimCity-zip-win-x64` from a [Desktop run](https://github.com/scotscottmca/Cim-City/actions/workflows/desktop.yml).

   ```powershell
   gh release download v0.9.0 -R scotscottmca/Cim-City -p CimCity-win-x64.zip -D "$env:USERPROFILE\Downloads\CimCity-79"
   ```

   ```powershell
   Expand-Archive "$env:USERPROFILE\Downloads\CimCity-79\CimCity-win-x64.zip" "$env:USERPROFILE\Downloads\CimCity-79\app"
   ```

3. Run the round.

   ```powershell
   powershell -NoProfile -File "$env:USERPROFILE\Downloads\CimCitySmoke-79\no-gpu-round.ps1" -Baseline "$env:USERPROFILE\Downloads\CimCity-79\app\CimCity.Desktop.exe"
   ```

   If today's app is open already, the script leaves it alone and skips the comparison. Without step 2, leave out `-Baseline`.

4. Look at `window-b3.png` and `window-c.png` in `Downloads\cimsmoke-results`. Do they show the city? The script can tell a blank window from a drawn one, but not whether the drawing is right.

5. Send back `report.txt` from the same folder, and the answer to step 4. The report names the device and your Windows user name, so check it before posting it publicly. `other-registry-entries.txt` holds what other programs added meanwhile: don't post that one.

Optional: with a `kits` folder beside `CimCitySmoke.exe`, holding the `Models\GLB format` folders of Kenney's City Kit Commercial and Car Kit, run C loads real 3D models. Without it, it shows flat pictures of them, which is a lighter test. Say which it was.

**What it runs**

| Run | Options | For |
|---|---|---|
| b1 | none | B: which renderer comes up, the relaunch into 2D, and the cost with every sprite drawn every frame |
| b2 | `--cache` | B: buildings drawn once and kept |
| b3 | `--cache --half` | **B's result.** Kept buildings and half resolution, the design the rewrite would use |
| b4 | `--cache --half --fps 20` | B: what the decision rule tries next if b3 is over 20% |
| c | `--force-3d` | C |

**Reading the result** (the full decision rule is in `docs/intent/engine-choice.md`)

- b1 to b4 show the 2D city and b3 is under 20% CPU, C draws or fails with a message, and E adds nothing but the known DirectInput entries (#110) and renderer caches (#109): nothing here speaks against Godot. The condition on #83 is met.
- No window, a black window or a crash in b1 to b4: start it once directly in the 2D renderer, `CimCitySmoke.exe --rendering-method gl_compatibility --rendering-driver opengl3_angle -- --view 40 --min 10`. If that fails too, the engine is open again: build the same test in MonoGame before going on.
- b3 over 20% but b4 under: 20 fps has to be part of the design. Both over: statement 51 needs another look for servers, whichever engine it is.
- "(not run)" for B and C, and their lines in brackets: the device has a GPU, or it wasn't a Remote Desktop session. The report says which.

**How far the script itself is tested.** Every Engine smoke run tries it on a GitHub runner with no GPU, in short runs from the uploaded build. It was also tried on WIN-48VHO3RF3R4, where it reports B and C as not run. Neither counts as a result for B or C.

**If the build has expired**, push any change to a file in `tests/engine-smoke` on a new branch from `main`, wait for the Engine smoke run to pass, and use its run ID in step 1.

## Round 1, 26 December 2026

Run on WIN-48VHO3RF3R4 only, for tests A, D and its half of E, with builds 52018629288 and 52022456918. Its steps were done by hand and are in this file's history. The script above replaces them.
