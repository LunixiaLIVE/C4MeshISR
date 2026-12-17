# C4MeshISR

A Space Engineers programmable block script that links your grids into a mesh over IGC (inter-grid communication) and shows a shared picture of all of them on LCDs. This shared picture is often called a Common Operating Picture. Each grid in the mesh sends its identity, position, power, supplies, hull condition, enemy contacts and alerts to every other grid. Every grid sees the same picture.

Version 2.1.0 · by LunixiaLIVE · Licensed under [GPL-3.0](LICENSE)

---

## Contents

1. [Quick start](#quick-start)
2. [Requirements](#requirements)
3. [Programmable block settings](#programmable-block-settings)
4. [Screens](#screens)
5. [Dashboards](#dashboards)
6. [Columns and codes](#columns-and-codes)
7. [Threat board and GPS](#threat-board-and-gps)
8. [Nav board and GPS](#nav-board-and-gps)
9. [Colors and themes](#colors-and-themes)
10. [Alerts](#alerts)
11. [Combat detection (SALUTE)](#combat-detection-salute)
12. [The mesh](#the-mesh)
13. [Relays on other factions' stations](#relays-on-other-factions-stations)
14. [Safe zones](#safe-zones)
15. [EMCON](#emcon)
16. [COMSEC](#comsec)
17. [Commands](#commands)
18. [Event log](#event-log)
19. [Troubleshooting](#troubleshooting)

---

## Quick start

1. Place a programmable block (PB) and load the **C4MeshISR** script into it.
2. In the PB's terminal, set **Share with: Faction**.
3. Click **Run** once. The PB fills its own Custom Data with every setting.
4. Optional: open the PB's Custom Data and set a `Callsign` and `Role`.
5. Name an LCD `LCD [C4-Main]`. About 15 seconds later it shows the dashboard and its Custom Data holds its settings. Click **Run** with the argument `RELOAD` to skip the wait.
6. Repeat on every grid you want in the mesh. They find each other automatically.
7. Link your stations and ships with **laser antennas**. Radio works too, but see [Lasers for links, radio for convenience](#lasers-for-links-radio-for-convenience).

Optional extra screens: name LCDs with `[C4-Alerts]`, `[C4-Logs]` or `[C4-Setup]`.

---

## Requirements

**For grids to hear each other:**

| Requirement | Why |
|---|---|
| All grids in the **same faction** | The game only delivers IGC between grids whose owners are allowed to share. Enemies never receive it. |
| PB set to **Share with: Faction** (or All) | The game checks the sending PB's ownership and sharing. |
| A **laser antenna link** to the mesh on each station and ship (strongly recommended), or a broadcasting radio antenna | IGC travels over the antenna network. Grids relay for each other through antennas. See [Lasers for links, radio for convenience](#lasers-for-links-radio-for-convenience). |
| Grids linked to each other, directly or through relays | No link = no messages, and the grid eventually shows as LOST. |
| The same **Trunks** and the same **COMSEC** settings | Different trunks are separate networks. COMSEC on and COMSEC off can't talk. |

**Recommended blocks on each grid:**

| Block | Gives you |
|---|---|
| Cockpit, remote control, or other ship controller | Speed, mass, altitude, gravity, and whether someone is in control |
| Batteries, reactors, solar, wind | Power columns |
| Hydrogen and oxygen tanks | H2 and O2 columns |
| Cargo containers | Cargo fill |
| Jump drives | Jump charge and state |
| Turrets | Engagement detection (no tag needed) |
| Sensors named with `[C4-Sensor]` | Enemy contacts with detail, and friendly players nearby (`CREW` = PROX) |
| An **AI Offensive** block named with `[C4-Combat]` | Early warning of enemies (defensive AI blocks are not used) |

Tagged sensors and AI blocks are switched on and set up by the script. See [Combat detection](#combat-detection-salute).

---

## Programmable block settings

All settings are in the **PB's Custom Data**. On the first run the script writes every setting with its default value and a short reminder comment. This README has the details. Edit the values there.

- Changes are picked up automatically within about 15 seconds, or right away with the `RELOAD` command.
- Your values are never overwritten. The script only adds settings that are missing.
- After a script update, run `RESET ALL` to get the newest defaults and comments (see [Commands](#commands)).
- Sections that belong to other scripts are left alone.
- A value the script can't use (a typo, a word where a number belongs) is ignored, the default is used, and the setup screen says so, for example `PB: PurgeMode not valid, using AUTO`.
- If the whole Custom Data can't be read (for example a section header missing its `]`), the script keeps running on its previous settings and shows `CONFIG ERROR` with the line number on the PB's screen.

### `[C4 Identity]`

| Key | Default | Meaning |
|---|---|---|
| `Callsign` | blank | Short name shown everywhere for this grid. Blank = the grid's name. |
| `Role` | blank | What this grid is for: HQ, FOB, MINER, FIGHTER, HAULER, anything you like. |

### `[C4 Mesh]`

| Key | Default | Meaning |
|---|---|---|
| `Trunks` | `C4MeshISR` | The networks this grid joins, as a comma list. Think of them as radio channels. Grids only see grids that share at least one trunk. |
| `GarpInterval` | `10` | Seconds between "still here" broadcasts. |
| `NodeTimeout` | `60` | Seconds without hearing from a grid before it is marked **LOST**. |
| `PurgeMode` | `AUTO` | `AUTO` removes LOST grids after `PurgeAfter`. `MANUAL` keeps them on screen, greyed out with their last known data and position, until you run `PURGE`. |
| `PurgeAfter` | `600` | `AUTO` only: seconds a LOST grid stays (counted from when it went LOST), with its last position on the nav board. `0` = remove at once. |

### `[C4 COMSEC]`

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | Encrypt mesh traffic. Every grid in the mesh must have the same setting. |
| `Key` | blank | Passphrase. Case sensitive. Must match on every grid. |
| `Salt` | `C4MeshISR` | A second shared value. Case sensitive. Must match on every grid. |
| `FrameMaxAge` | `30` | Encrypted messages older than this many seconds are rejected. |

### `[C4 EMCON]`

| Key | Default | Meaning |
|---|---|---|
| `Mode` | `AUTO` | `AUTO` goes quiet when an enemy is detected. `ON` is always quiet. `OFF` is never quiet. The `EMCON` command changes this too. |
| `ClearDelay` | `60` | In AUTO, seconds without an enemy before EMCON lifts. |
| `Beacons` | `OFF` | During EMCON: `OFF` switches this grid's beacons off, `KEEP` leaves them. |
| `Radio` | `DARK` | During EMCON: `DARK` switches broadcasting off, so only laser links carry the mesh. `SHRINK` cuts the range to just reach your friendly grids. `KEEP` leaves radio antennas alone. See [Beacons and radio antennas](#beacons-and-radio-antennas). |
| `Range` | `1500` | Radio range in meters for `SHRINK` while a laser antenna link is up, or when no friendly grid is known. |
| `FleetRange` | `0` | In AUTO, also go quiet when a **friendly grid** reports an enemy within this many meters of this grid. `0` = off. See [Fleet EMCON](#fleet-emcon). |

### `[C4 Display]`

| Key | Default | Meaning |
|---|---|---|
| `TimeOffset` | `0` | Hours from UTC for the clock on every screen. `-5` = US Eastern, `+1` = Central Europe. |
| `RefreshCycles` | `10` | How often blocks and screens are re-scanned. 1 cycle = 1.5 s, so 10 = every 15 s. |
| `TagDashboard` | `[C4-Main]` | Tag for dashboard screens. |
| `TagAlerts` | `[C4-Alerts]` | Tag for alert screens. |
| `TagLogs` | `[C4-Logs]` | Tag for event log screens. |
| `TagSetup` | `[C4-Setup]` | Tag for setup/diagnostic screens. |
| `TagThreat` | `[C4-Threat]` | Tag for threat board screens. |
| `TagNav` | `[C4-Nav]` | Tag for nav board screens. |

### `[C4 Blocks]`

| Key | Default | Meaning |
|---|---|---|
| `TagCombat` | `[C4-Combat]` | Put this in the **name** of AI Offensive blocks to use them for early warning. AI Defensive blocks are ignored. |
| `TagSensor` | `[C4-Sensor]` | Put this in the **name** of sensor blocks to use them for contact detail. |
| `TagHook` | `[C4-Hook]` | Put this in the **name** or **Custom Data** of timer blocks to trigger them when EMCON starts or lifts. See [Hooks](#hooks-timer-blocks). |
| `CombatSetup` | `AUTO` | `AUTO`: the script sets up tagged AI Offensive blocks for C4. `MANUAL`: hands off, you set them up. See [AI blocks](#ai-blocks). |
| `ScanInterval` | `5` | Target Search Interval the script gives tagged AI Offensive blocks, in seconds. Only used with `CombatSetup=AUTO`. |
| `AiRange` | `2500` | How far an AI Offensive block searches, in meters. The game uses 2500 m; a script can't read it, so change this only if a mod changes it. Shown as `<2.5km` in `DIST`. |
| `SensorSetup` | `AUTO` | `AUTO`: the script sets up tagged sensors for C4 (max range, detection). `MANUAL`: hands off. See [Sensors](#sensors). |

### `[C4 Alerts]`

Alert levels, in percent. **Warn** shows yellow and **Crit** shows red. Each grid judges itself against its own levels, then sends its alerts to the whole mesh.

| Keys | Defaults (Warn / Crit) | Alerts when the value is |
|---|---|---|
| `HullWarn` / `HullCrit` | 75 / 50 | at or **below**: blocks still intact |
| `ThrustWarn` / `ThrustCrit` | 75 / 50 | at or **below**: thrusters still working |
| `GyroWarn` / `GyroCrit` | 75 / 50 | at or **below**: gyros still working |
| `BatteryWarn` / `BatteryCrit` | 20 / 10 | at or **below**: battery charge |
| `H2Warn` / `H2Crit` | 20 / 10 | at or **below**: hydrogen tanks |
| `O2Warn` / `O2Crit` | 20 / 10 | at or **below**: oxygen tanks |
| `CargoWarn` / `CargoCrit` | 80 / 95 | at or **above**: cargo space used |
| `PowerWarn` / `PowerCrit` | 90 / 100 | at or **above**: power in use vs. maximum output |

---

## Screens

There are six kinds of screen:

| Tag | Screen | Shows |
|---|---|---|
| `[C4-Main]` | Dashboard | A table with one row per grid in the mesh. See [Dashboards](#dashboards). |
| `[C4-Alerts]` | Alerts | Every active warning and critical alert from every grid, critical first. LOST grids are listed too. |
| `[C4-Logs]` | Event log | The latest 50 events, newest at the top. See [Event log](#event-log). |
| `[C4-Setup]` | Setup | This grid's mesh state, counters, and any setup problems (warnings). Put one up while you build. See [Setup warnings](#setup-warnings). |
| `[C4-Threat]` | Threat board | Every enemy contact reported anywhere in the mesh, nearest first, with GPS lines to copy. See [Threat board and GPS](#threat-board-and-gps). |
| `[C4-Nav]` | Nav board | Every friendly grid you share a trunk with, this grid on top, with GPS lines to copy. See [Nav board and GPS](#nav-board-and-gps). |

### Setup warnings

Everywhere this readme says "the setup screen warns" or "the setup screen lists", the warning text goes into the setup screen's **own Custom Data, below a `---` line**, the same way the threat and nav boards keep their GPS lists:

```
[C4-Setup]
...settings...
---
WARNINGS: 2
1) Beacon: range over 1500 m
2) SAT runs v2.0.0, this grid v2.1.0
```

The screen itself only shows one line: `NO WARNINGS`, or `[WARN] 2: see Custom Data`. Edit settings **above** the `---` only; the script rewrites everything below it, and only when the warnings change.

The warnings are listed on the screen instead when the script can't use that space: the block's Custom Data isn't INI, or the same block also holds a threat or nav board.

### Many screens: drawing over several ticks

Drawing screens is the heaviest thing the script does. The game crashes a script that uses more than about 50,000 instructions in one run, so the script budgets its drawing:

- It measures what each screen costs to draw and draws as many as fit in **40%** of that limit per tick. The rest wait for the next tick (about 0.17 s later). With a few screens, everything draws in one tick as usual.
- **A dashboard made of several LCDs is drawn as one**, in the same tick, so a wall never shows two different moments. If it doesn't fit in what's left of a tick, it goes first in the next one, and smaller screens fill the gap meanwhile.
- **Busy server:** if the last run took over 1 ms, the budget is halved, so drawing spreads further and each tick stays light.
- The setup screen's `INSTR 1m` row ends with how many ticks drawing took, for example `draw 1 tick(s)`. More ticks only means screens update a little later; it isn't a problem.
- A single screen or dashboard that needs more than a whole tick's budget is still drawn, alone, and the setup screen warns, for example `COMBAT view: drawing uses 45% of a tick`. Give it fewer columns or LCDs, or a smaller font.

### Performance: the last minute

The setup screen (and the PB's own terminal text) shows the script's cost over the **last 60 seconds**, so a slow moment doesn't vanish before you can read it:

| Row | Example | Meaning |
|---|---|---|
| `RUN 1m` | `avg 0.030ms, peak 0.150ms (RENDER)` | Average and highest run time. In brackets: the part of the script that took that long. |
| `INSTR 1m` | `peak 8234 = 16% (RENDER), draw 1 tick(s)` | Highest instruction count in one run, as a share of the game's limit (crash at 100%), and which part used it. |

The parts are the script's steps: `IDENT`, `POWER`, `LOGI`, `HULL`, `COMBAT` (detection and EMCON), `ALERT`, `XMIT` (sending), `MESH` (node table), `RENDER` (screens). `IGC` is a run woken by incoming mesh traffic, `CMD` a command. A peak that keeps pointing at the same part tells you where to look: `RENDER` = screens, `IGC` = heavy mesh traffic.

**Run time:** what servers watch is the average milliseconds per run. Under 0.1 ms is excellent and under 0.3 ms is good. On busy servers, admins often slow down or switch off scripts that average around 0.5–1 ms or more.

### Turning a screen on

Either:

- put the tag in the block's **name**, for example `LCD Bridge [C4-Alerts]`, **or**
- put the tag on its own line as a **section** in the block's **Custom Data**.

Within about 15 seconds the script writes that screen's settings into its Custom Data under the tag, with short reminder comments. Edit them there. Your edits are kept, also across script recompiles and world reloads.

**To turn a screen off**, delete its section from the Custom Data **and** remove the tag from the name, if it's there. A name tag on its own brings the section back.

### Settings on every screen

| Key | Default | Meaning |
|---|---|---|
| `Surface` | `0` | Which screen of the block to draw on. Cockpits, button panels and some LCDs have several. 0 = the first. |
| `FontSize` | `0.5` | Text size. Smaller fits more. |
| `ShowTitle` | `true` | Show the title bar. |
| `ShowClock` | `true` | Show the date and time line. |
| `ShowStatus` | `true` | Show the antenna/mesh line. |
| `Theme` | `BLUE` | Color theme. See [Colors and themes](#colors-and-themes). |
| `ColorBackground` … `ColorLost` | blank | Single color overrides. Blank = the theme's color. |

**Also on dashboards and alert screens:** `ShowFooter` (default `true`), the bottom line; and `NameMax` (default 16), the longest name shown before it's cut short; 0 = no limit.

**Also on dashboards, alert and setup screens:** `Padding` (default 2), the blank characters between columns.

### Cockpits and other multi-screen blocks

One block can hold several sections, one per screen, each with its own `Surface`. Example for a cockpit with a dashboard on its center screen and alerts on its left screen:

```ini
[C4-Main]
Surface=1
View=COMBAT

[C4-Alerts]
Surface=2
```

The script fills in the remaining settings of both sections.

### Top bar

Every screen starts with the same three lines:

```
C4MeshISR | MAIN
2026-12-15 14:02:33 UTC-5
ANT R:2 L:1  MESH R:9 L:3  N:5
```

- **Line 1:** script name and the screen's view.
- **Line 2:** date and time, shifted by `TimeOffset`.
- **Line 3:** antennas on **this grid** (`R` = radio, `L` = laser), antennas across the **whole mesh**, and `N` = grids in the mesh that are not LOST. This line turns **yellow while EMCON is active**.

Each line can be hidden on each screen with `ShowTitle`, `ShowClock` and `ShowStatus`. If all three are hidden, the separator under them goes too and the content starts at the very top. If the status line is hidden, the **title bar** turns yellow during EMCON instead. With both hidden, that screen has no EMCON indicator.

### Footer

Dashboards and alert screens have a footer line pinned to the **bottom edge** of the screen. Dashboards show which rows the screen holds and its position, for example `MAIN 1-12/20 [0,0]`. Alert screens show the number of active alerts. Hide it with `ShowFooter=false`.

---

## Dashboards

A dashboard is a table: one **row** per grid in the mesh (your own grid first, then the others by name) and the **columns** you choose.

### Dashboard settings

| Key | Default | Meaning |
|---|---|---|
| `View` | `MAIN` | Which dashboard this screen shows. `MAIN`, `SUSTAIN`, `COMBAT` and `COMMS` are presets. Any other name creates your own; then set `Columns`. |
| `Index` | `0` | Position across when several screens join. 0 = left. |
| `Page` | `0` | Position down when several screens join. 0 = top. |
| `Columns` | blank | Blank = the view's preset. Otherwise a comma list of column IDs and/or group names. |
| `Network` | blank | Only show grids heard on these trunks (comma list). Blank = all. |
| `FontSize`, `Padding`, `NameMax`, `Theme`, colors | | As on every screen. |

### Presets

| View | Columns | Use |
|---|---|---|
| `MAIN` | CALL FAC CREW SPD GRAV | Who is out there and what they're doing |
| `SUSTAIN` | CALL LOAD BAT H2 O2 CGO JMP HULL | Supplies and condition |
| `COMBAT` | CALL ENMY SHP PLY DIST CONT SEEN | Enemy contacts across the mesh |
| `COMMS` | CALL STAT AGE RAD LSR RNG DOCK VER | Link health, antennas and docking |

### Choosing columns

```ini
Columns=CALL,ROLE,POWER,HULL
```

- List column IDs and/or group names, comma separated, in the order you want.
- A group adds all of its columns. For example `POWER` = LOAD BAT BST RNW.
- `CALL` is always the first column, even if you leave it out.
- Unknown names are skipped and listed on the setup screen.
- The comment above `Columns=` shows the current view's preset columns. All columns and groups are listed under [Columns and codes](#columns-and-codes).

### Joining several screens into one display

Screens with the **same `View`** join into one big display:

- **Columns** that don't fit on a screen continue on the screen at the next `Index` (to the right).
- **Rows** that don't fit continue on the screen at the next `Page` (below).

```
 Index=0 Page=0 | Index=1 Page=0
 Index=0 Page=1 | Index=1 Page=1
```

The **`Index=0 Page=0`** screen is the anchor. Its settings (columns, font, theme, shown lines, …) apply to the whole view, so the other screens only get `View`, `Index`, `Page` and `Surface`. If something still doesn't fit (for example no screen exists at `Page=2`), the setup screen says how many rows or columns are not shown.

Overflow screens show the same top lines and footer as their anchor, so rows stay lined up across screens. Each dashboard screen's footer shows which rows it holds and its position, for example `MAIN 1-12/20 [0,0]`.

---

## Columns and codes

`-` in any cell means "none" or "not available", for example no tanks or no cockpit.

### IDENT

| ID | Header | Shows |
|---|---|---|
| `CALL` | CALL | Callsign, or the grid name if there is none |
| `GRID` | GRID | Grid name |
| `FAC` | FAC | Faction tag of the PB's owner |
| `ROLE` | ROLE | Role from `[C4 Identity]` |
| `CLS` | CLS | Class: `STA` station, `LG` large grid ship, `SG` small grid ship |
| `CREW` | CRW | `YES` someone is in control (seated in a cockpit, or using a remote control). `PROX` your own or a faction player is near a `[C4-Sensor]` sensor. `NO` nobody detected. |
| `SPD` | SPD | Speed |
| `GRAV` | GRV | Gravity; see the codes below |
| `ALT` | ALT | Altitude above the planet surface |
| `PST` | PST | Posture; see the codes below |
| `SIZE` | SIZE | Length of the grid's longest side |
| `MASS` | MASS | Total mass (needs a cockpit or remote control) |
| `VER` | VER | Script version. Yellow if it differs from this grid's: recompile that grid. The setup screen also warns about it. |
| `UP` | UP | How long the script has been running |

**Gravity codes (`GRAV`):** always 5 characters.

| Code | Meaning |
|---|---|
| `0.98N` | Natural gravity (planet or moon), in g. The highest reading wins. |
| `1.00A` | Artificial gravity only (gravity generators), in g. Only shown when there is no natural gravity. |
| `ZEROG` | No gravity of either kind |
| `INOP ` | The grid has cockpits/remotes, but none are working |
| `UNKWN` | No cockpit or remote control on the grid, so gravity can't be measured |

**Posture codes (`PST`):** checked in this order.

| Code | Meaning |
|---|---|
| `STAT` | Station: the grid is static |
| `DOCK` | Connected to something by a connector |
| `LAND` | Landing gear locked |
| `PARK` | Not moving, handbrake on |
| `HOLD` | Not moving, handbrake off |
| `UWAY` | Under way, moving |

### COMMS

| ID | Shows |
|---|---|
| `STAT` | Link state: `SELF` this grid, `UP` hearing it, `STALE` our last message to it didn't get through, `LOST` nothing heard for `NodeTimeout` seconds |
| `AGE` | Time since we last heard from this grid |
| `RAD` | Radio antennas on that grid (yellow if none) |
| `LSR` | Laser antennas on that grid |
| `RNG` | Its longest radio antenna range |
| `DOCK` | Where a ship is docked by connector: the **callsign** of the mesh grid, `YES` for a grid outside the mesh, `-` not docked. Stations always show `-`. |

### POWER

| ID | Shows |
|---|---|
| `LOAD` | Power in use as a percentage of maximum output |
| `BAT` | Battery charge |
| `BST` | Battery state: `CHG` charging, `DIS` discharging, `MIX` some of each, `IDLE` neither |
| `RNW` | Current solar and wind output |

### LOGI

| ID | Shows |
|---|---|
| `H2` | Hydrogen tank fill |
| `O2` | Oxygen tank fill |
| `CGO` | Cargo space used |
| `AMMO` | Rounds loaded in weapons |
| `JMP` | Jump drive charge |
| `JST` | Jump state: `RDY` all drives ready, `CHG` charging, `JMP` jumping |

### STRUCT

| ID | Shows |
|---|---|
| `HULL` | Blocks still intact, compared to the most this grid has had |
| `THR` | Working thrusters / total, for example `10/12` |
| `GYR` | Working gyros / total |

`HULL`, `THR` and `GYR` compare against the highest counts the script has seen, so destroyed blocks count against them. After **removing blocks on purpose**, run `RELOAD` to set the current counts as the new 100%.

### SALUTE (combat)

| ID | Shows |
|---|---|
| `ENMY` | Enemy state: `CLR` clear, `DET` detected, `ENG` engaging (a turret has an enemy targeted) |
| `SHP` | Enemy grids detected |
| `PLY` | Enemy players (characters) detected |
| `DIST` | Distance to the nearest enemy. `<2.5km` means only an AI block detected it: no exact position, but within its search range (`AiRange`). |
| `CONT` | Nearest contact: `LG-48213` / `SG-48213` for enemy grids (see [Threat board](#threat-board-and-gps)), a player's name, or `-` |
| `TYP` | Nearest contact's type: `LG` large grid, `SG` small grid, `PLR` player |
| `SEEN` | Time since an enemy was last detected |

### Cell colors

- **Green:** good.
- **Yellow:** warning level reached.
- **Red:** critical level reached.
- Levels come from `[C4 Alerts]` on **your** PB.
- **Grey row:** that grid is LOST and its last known data is shown.

---

## Threat board and GPS

Tag a screen with `[C4-Threat]`. It lists every enemy contact reported by any grid in the mesh, numbered, **nearest to this grid first**:

| Column | Shows |
|---|---|
| `#` | The contact's ID (`T1`, `T2`...). Its GPS point is named with the same ID. See [GPS IDs](#gps-ids). |
| `CONTACT` | Enemy grids: `LG-48213` / `SG-48213`, large or small grid plus the last 5 digits of its entity ID (see below). Players: their name. `UNKNOWN` when only an AI block saw it. Red while it's still being detected. |
| `DIST` | Distance from **this grid**. `~` in front: only an AI block saw it, so it's somewhere within 2.5 km of the grid that reported it. |
| `BY` | The grid that reported it |
| `SEEN` | How long ago |

**Things to know:**
- Each grid reports only its **nearest** contact, so the board has at most one contact per reporting grid. Two grids that report the same contact are shown once. Contacts are matched by the game's entity ID, so two different ships with the same name stay separate. A grid still running a script older than 2.1 sends no ID, so its contact gets its own line and is never merged.
- Contacts drop off after `MaxAge` seconds without being seen (screen setting, default 600).

**GPS:** the screen's own Custom Data holds its settings, then a `---` line, then one line per contact:

```
[C4-Threat]
...settings...
---
GPS:T1 LG-48213:12500:-3400:880:#FFFF4040:
T2 UNKNOWN - no position, AI block only
```

Copy the lines you want, then use **New from clipboard** on the GPS screen. Edit settings **above** the `---` only; the script rewrites everything below it. A contact appearing, disappearing or being renamed is written at once. A moving contact is only rewritten after it moves about 100 m, and at most every 10 seconds, so the list doesn't keep changing while you copy it.

**Why `LG-48213` and not a name:** the game never tells a script an enemy grid's real name. Sensors and turrets report every enemy or neutral grid as just "Large Grid" or "Small Grid". What they do give is the grid's entity ID, a long number unique to that grid. The board shows its last 5 digits:
- It's the **same on every grid** in the mesh and survives reloads, so "LG-48213" means the same ship to the whole fleet. (`T` numbers are local to each grid's board.)
- If two contacts on the board end in the same 5 digits, both are shown with 8, for example `SG-00107001` and `SG-00007001`.
- The dashboard `CONT` column uses the same label.

Threat GPS points come in **red**, so they never get mixed up with the green friendly points from the nav board.

---

## Nav board and GPS

Tag a screen with `[C4-Nav]`. It lists every friendly grid in the mesh with its position. **This grid is always row 0.** The rest are ordered so that grids near each other sit together: after this grid comes the grid nearest to it, then the grid nearest to *that* one, and so on.

| Column | Shows |
|---|---|
| `#` | The grid's ID: `F0` is always this grid, the others `F1`, `F2`... Its GPS point is named with the same ID. See [GPS IDs](#gps-ids). |
| `CALL` | Callsign |
| `TYP` | `LG`, `SG`, `STA` (station) |
| `DIST` | Distance from **this grid** |
| `GAP` | Distance from the grid in the row above. Small gaps = a group of grids together. |
| `STAT` | `SELF`, `UP`, `STALE`, `LOST`, or `DOCK` plus the callsign it's docked to (just `DOCK` if that grid isn't in the mesh) |
| `SEEN` | How long since it was last heard |

**Who is listed:** only grids whose reports this grid can read, so they share a trunk **and** the same COMSEC key. A grid that only carries traffic on its antennas, or uses a different key, never shows up. Add `Network=` to the screen's settings to list one trunk's grids only, for example a nav board in the briefing room that shows only `Network=Fleet`.

**LOST grids** keep their last known position, greyed out, so you can go find a ship that went quiet. They stay until `PurgeAfter` runs out (`PurgeMode=AUTO`) or until you run `PURGE` (`PurgeMode=MANUAL`). They survive a recompile or world reload.

**Docked grids** stay on the list with their own GPS line.

**GPS:** same as the threat board: settings, a `---` line, then one line per grid, named by its ID and callsign and coloured green (grey when LOST):

```
[C4-Nav]
...settings...
---
GPS:F0 HUB:12000:-3000:900:#FF40FF40:
GPS:F2 MINER1:12450:-3100:870:#FF40FF40:
GPS:F1 SCOUT:48000:5000:-200:#FF808080:
```

A grid joining, leaving or going LOST is written at once. Moving grids are only rewritten after moving about 100 m, and at most every 10 seconds, so the list doesn't change under you while you copy it.

### GPS IDs

Every row on both boards has an ID that **doesn't change while it stays on the board**, so the screen, the Custom Data line and a GPS point you pasted earlier always match:

- **Threats** `T1`, `T2`... A contact gets the next number when it first shows up and keeps it until it drops off the board (`MaxAge`). Rows are still sorted nearest first, so the IDs won't be in order. Sensors and turrets give the contact's entity ID, so the number follows the ship itself: the same ship seen by different grids keeps one number.
- **Friendly grids** `F0` is always this grid. Others get `F1`, `F2`... in the order they joined, and keep it until they're purged.
- **Numbers are never reused**, so an old pasted `T3` can't end up pointing at a different contact. They just keep climbing.
- **`RESET IDS`** starts both counters over (run it twice to confirm, like the other resets). After it, friendly grids are numbered again in join order and contacts nearest first.
- **Reloads:** friendly `F` IDs are saved in the PB, so they survive a recompile, a world reload or a server restart. Threat `T` IDs start over, since old contacts are stale after a reload anyway.
- **AI-only contacts** (`UNKNOWN`) get one ID per grid that reports them. An AI block only tells the script which single **block** it's aiming at, never the grid, and that changes as it picks new blocks. So when a sensor or turret later sees the ship, it shows up as a new numbered contact with a name and GPS point, and the `UNKNOWN` line drops off.

> **OPSEC:** anyone who can open this screen's terminal (faction-shared access, or someone who boards you) can read every friendly grid's position from its Custom Data. Put the nav board on a block only you control, and use `Network=` to keep it to a need-to-know trunk.

---

## Colors and themes

Each screen has its own `Theme`:

| Theme | Look |
|---|---|
| `BLUE` | Blue on black (default) |
| `AMBER` | Amber on black, old terminal style |
| `GREEN` | Green on black, phosphor style |
| `RED` | Dim red on black, easy on the eyes in a dark cockpit |
| `MONO` | White and grey on black |

Change single colors with the `Color…` keys, written as `R,G,B` from 0 to 255. Blank = the theme's color.

| Key | Colors |
|---|---|
| `ColorBackground` | Behind everything |
| `ColorTitle` | Title bar |
| `ColorText` | Normal values |
| `ColorLabel` | Column headers, labels, footer, clock |
| `ColorHighlight` | Names, newest log line |
| `ColorLine` | Separator lines |
| `ColorGood` | Status OK |
| `ColorWarn` | Status warning |
| `ColorCrit` | Status critical |
| `ColorLost` | LOST grids |

Example, an amber screen with an orange title bar:

```ini
Theme=AMBER
ColorTitle=255,128,0
```

---

## Alerts

Each grid checks itself every cycle against its **own** `[C4 Alerts]` levels and sends its alerts to the mesh. Every grid's alert screen shows the alerts of the **whole mesh**, and every grid logs them.

| Alert | Level | When |
|---|---|---|
| ENGAGING | Critical | A turret on that grid has an enemy target |
| ENEMY | Warning | An enemy has been detected but is not being engaged |
| HULL, THRUST, GYRO | Warning / Critical | Too few intact blocks, thrusters or gyros |
| BATTERY, HYDROGEN, OXYGEN | Warning / Critical | Too low |
| CARGO, POWER | Warning / Critical | Too high |
| NODE LOST | Warning | A grid hasn't been heard from for `NodeTimeout` seconds |

ENEMY and ENGAGING show the number of contacts, for example `3 CT`. They show `? CT` when only an AI Offensive block raised the alarm, because it can't count enemies.

---

## Combat detection (SALUTE)

The script uses three kinds of block, from long range and little detail to close range and full detail:

1. **AI Offensive blocks** named with `[C4-Combat]`. Early warning: they notice that an enemy is near, but give no detail.
2. **Sensors** named with `[C4-Sensor]`. Count, type, name, and position of every **enemy** in range. They also report your own and faction players nearby for the `CREW` column (`PROX`).
3. **Turrets and Custom Turret Controllers**, all of them; no tag needed. One with an enemy target makes the grid **ENGAGING** and gives that target's name, type and distance. This includes modded turrets built on the game's turret blocks, and modded weapons on rotor turrets run by a Custom Turret Controller. Weapon Core turrets use their own system and are not read.

| Source | Range | What it tells C4 |
|---|---|---|
| AI Offensive block | 2500 m (`AiRange`) | That an enemy is there. `DIST` shows `<2.5km`. |
| Sensor | Its field; AUTO sets it to the maximum | Every enemy in the field: name, type, exact distance, count |
| Turret / turret controller | Its Range setting | Its current target: name, type, exact distance |

The setup screen's `DETECT` line shows the reach of each kind on this grid, for example `AI 2.5km / sensor 87m / turret 800m`. Sensor reach is to the farthest corner of its field.

The script only **reads** turrets. It never changes what they target, because a turret shoots what it targets.

### AI blocks

C4 uses **AI Offensive** blocks named with `[C4-Combat]`. It searches for enemies with its AI Behavior **off**, so it never takes control of the ship. It can sit anywhere, even surrounded by armor: your own grid, and anything attached to it, doesn't block its view.

What **does** block it: planets, asteroids, characters, and **any other grid, friendly ones included**. A ship docked in front of a station's AI block blinds it in that direction. If terrain or docked ships shadow part of the sky, add a second tagged AI block on the other side; the script combines all of them. With Target Characters on it finds players as well as grids.

**AI Defensive blocks are never used or changed**, even if they carry the tag.

| Setting | For C4 |
|---|---|
| **AI Behavior** | Off. It searches anyway. Turn it on only if you want the AI to fly an attack with an AI Move block. |
| **Target Characters** (detect players) | On |
| **Target Search Interval** | 5 seconds (`ScanInterval`) |
| **Target lock** | Enemies. Despite its name, this setting is what the block searches for. With "Enemies and neutrals", a neutral grid would count as a detection and could trigger EMCON, so AUTO sets it to Enemies only. |

With `CombatSetup=AUTO` (the default), the script applies these settings to every tagged AI Offensive block on each scan, about every 15 seconds. It also switches the block itself on. AI Behavior is never changed. If you change one of these settings in the terminal, the script changes it back on the next scan. A block you just placed or renamed is set up on the next scan; run `RELOAD` to do it at once. If the terminal panel was already open, close and reopen it to see the new values. Set `CombatSetup=MANUAL` to manage the blocks yourself; the table is then a checklist.

The AI block only says **that** an enemy was found, not where, what, or how many. That's why its alerts show `? CT`. For detail, add tagged sensors; turrets also add detail when they engage.

### Sensors

With `SensorSetup=AUTO` (the default), on each scan the script sets every tagged sensor up for C4:

- switched on
- **maximum range in all six directions** (left, right, top, bottom, front, back)
- detecting players, owner, friendly, enemy, small ships, large ships and stations
- **not** detecting asteroids, floating objects or subgrids. C4 doesn't use them, and after a fight debris can fill the sensor's list.
- Neutral is left as you set it. C4 doesn't count neutrals either way.

A tagged sensor that also opens doors or starts timers will trigger on all of this too, so use a separate sensor for C4. Detecting players and owner/friendly is needed for `CREW` = `PROX`, and detecting enemies is needed for contacts. With `SensorSetup=MANUAL` the script leaves sensors alone, and you set range and detection yourself.

A sensor's field reaches through your own blocks, so it can sit deep inside the ship. Its range comes from the block, so modded sensors with a longer range work too.

The nearest contact's position, name and type are kept after it disappears, so `DIST`, `CONT`, `TYP` and `SEEN` show the last known contact.

Only blocks on the PB's own grid (and anything joined to it by rotors, pistons or hinges) are used. Grids docked by connector are not included.

---

## The mesh

- Grids announce themselves on their trunks (`GarpInterval`) and ask "who's out there" when they start up. A new grid is found within a few seconds, and it learns about all the others just as fast.
- Every grid sends its full report straight to every other grid it knows, about every 1.5 seconds.
- A grid that hasn't been heard from for `NodeTimeout` seconds becomes **LOST**. In `AUTO` purge mode it is removed after `PurgeAfter` seconds (default 600). In `MANUAL` it stays, greyed out, until `PURGE`.
- A LOST grid that is heard again shows as **REJOINED** in the log.
- **Recompiles and world reloads:** every grid this one knew about is saved in the PB with its last report, position and `F` ID. After a reload they show as LOST until they're heard from again, usually within seconds, and come back without a REJOINED line. Grids that didn't come back keep their last position, and `PurgeAfter` counts from when they were last heard, including time the world wasn't running.
- **Trunks** split the mesh: a grid only sees grids that share a trunk with it. A grid can be on several trunks, for example `Trunks=Fleet,Base`, to link two groups. A dashboard's `Network=` shows only one trunk's grids.
- Messages that claim to come from a different grid than the one that actually sent them are dropped, and so are old repeated messages. These drops are counted on the setup screen.

### Lasers for links, radio for convenience

**Use laser antennas for every permanent link between stations and ships, whatever the distance.** Think of broadcasting radio as Wi-Fi: handy, but everyone nearby can see it.

| | Laser antenna | Broadcasting radio antenna |
|---|---|---|
| Shows on enemy HUDs | No | Yes, anywhere inside its range |
| Who it reaches | Only the antenna it's locked onto | Everyone inside its range |
| Voice chat | Carried only to the linked antenna | Can be overheard inside its range |
| During EMCON (default `Radio=DARK`) | Keeps working | Switched off |
| Use it for | Every station-to-station and ship-to-station link | Convenience only: a small bubble around a station for players and small craft nearby |

- A grid whose only link is radio **drops off the mesh** during EMCON. The setup screen warns about a grid with no laser antenna, or with no laser link up.
- Keep station radios short: just enough for the players and ships working around the station.
- Laser antennas need a clear line of sight. Use relay satellites to go around planets and moons. Set **Permanent connection** on, so a link comes back by itself after it drops.
- EMCON means **no broadcasting at all**: beacons off (`Beacons=OFF`) and radio off (`Radio=DARK`), both the default. Only the lasers keep talking.

---

## Relays on other factions' stations

You can put a C4 relay on a station owned by another faction, for example a sister faction that lets you use its station as a relay. No script changes are needed. It all comes down to who owns which block.

### How the game decides (from the game's code)

| Check | What passes |
|---|---|
| **PB to PB** (sending PB against the receiving PB's owner) | Same owner, or same faction **with the sending PB on Share with: Faction**. Another faction does **not** pass, not even one marked Friends. Same faction with Share with: None does **not** pass. |
| **Each antenna along the way** (against the sending PB's owner) | Anything except **Neutral** and **Enemies**: your own, your faction's, a faction marked **Friends** with yours, unowned, or Share with: All. **Accepting peace only makes two factions Neutral**, which does not pass. |
| **Laser lock** (each laser against the other laser's owner) | Same as antennas. |
| **The grid's owner** | Never checked. Only each block's owner counts. Antennas on the same grid, or on grids joined by rotor or connector, link to each other automatically. |

Only the sender is checked, so a link can work one way and not the other.

What this means:

- **Your own antennas and PB on their station** always carry your mesh, even if the two factions go to war. Only grinding, power loss or a blocked line of sight stops them.
- **Their antennas** carry your mesh only if the two factions are **Friends**. Peace isn't enough: accepting peace in the faction screen only makes the factions Neutral. The vanilla faction screen can't make two player factions Friends; that takes a mod or an edit to the save. So in practice, plan on **your own antennas** on their station.
- **Their PBs can never read your mesh traffic**, even if the factions are Friends.
- Your PB can only reach blocks you own, blocks your faction shares, blocks set to Share with: All, and unowned blocks. Their PBs can reach yours on the same terms. Neither side can switch the other's blocks on or off.

### Build it as your own subgrid

- Majority ownership and server cleanup are worked out **per grid**. Put the relay on a **subgrid you own** (on a rotor or hinge), so your blocks don't count on the host's grid.
- **Own the rotor or hinge base, and lock it.** Whoever owns the base can click Detach. A connector can be unlocked by either side, so use a rotor instead.
- Power passes through the rotor, so the relay runs on the host's power.
- Cleanup treats the whole attached structure as one. If one grid in it still counts as worth keeping (it has an active owner and passes the server's other cleanup rules), the station and your module stay. If cleanup removes it, both go. Cleanup plugins on modded servers may work differently.

### Checklist

**Blocks**

- Relay subgrid, its rotor base, antennas and PB all owned by you. No unowned blocks.
- PB on **Share with: Faction**. Never All, or it sends your traffic to other factions' PBs.
- Antennas on Faction or None. Never All, or enemies can relay through them.
- Laser antennas: Permanent connection on, targets set.

**PB Custom Data**

- `[C4 Identity]` `Role=RELAY`, and a `Callsign` that names the host, for example `RLY-SIS-1`.
- `[C4 COMSEC]` `Enabled=true` with the mesh's `Key` and `Salt`. Required on **every** grid once any relay sits on another faction's station. Their PBs, and ships docked to their station, count as the same construct as your relay. Any of them set to Share with: All could otherwise send fake messages on your trunks.
- Optional: an AI Offensive block named with `[C4-Combat]` and sensors named with `[C4-Sensor]`, so the relay also gives early warning.

**Agree with the host**

- Permission to weld and repair (check their safe zone and build settings).
- They don't grind or detach your module and don't cut its power.
- Who updates the script, and when.

### When a relay goes LOST

- Host station still fine: check power, then line of sight, then whether your blocks are still there.
- Several of the host faction's grids LOST at the same moment: probably a diplomacy change. Your own relay keeps working. If the factions were Friends, their antennas stop carrying your traffic.
- A rebuilt relay PB shows up as a new grid. The old entry goes LOST and is purged as normal.

---

## Safe zones

Safe zones don't stop the script, but they do change what **turrets** report. Everything below is from the game's own code. It assumes the zone's **Shooting** permission is off, the usual setup; a zone that allows shooting changes nothing.

| Part of C4 | In or near a safe zone |
|---|---|
| Programmable block, screens, Custom Data, commands | Work normally |
| Mesh: radio and laser antennas | Work normally. The safe zone bubble doesn't block a laser antenna's line of sight. |
| AI Offensive block | Detects normally, including enemies inside a safe zone |
| Sensors | Detect normally, including enemies inside a safe zone |
| EMCON switching beacons and antennas | Works normally |
| **Turrets and Custom Turret Controllers** | **Ignore any target inside a no-shooting safe zone**, whether it's yours or theirs. Those enemies never make the grid ENGAGING, and turrets give no name or distance for them. |
| **Turrets inside your own safe zone** | Can still lock onto an enemy outside the zone, so the grid shows ENGAGING, but **can't fire**. Treat ENGAGING here as "tracking". |
| Server setting that turns shooting off everywhere | Turrets never pick a target, so there's never ENGAGING |

What this means in practice:

- An enemy parked inside a safe zone still raises **ENEMY**, from the AI block or a sensor, and still triggers EMCON. It just never causes ENGAGING.
- For **name and distance** of enemies near a safe zone, rely on sensors. Turrets won't give them.
- A safe zone also shields its blocks from **EMP** discharges, so your PB, antennas and screens keep running.

---

## EMCON

EMCON (emission control) makes a grid stop **announcing** itself.

- **While EMCON is active:**
  - The grid sends no announcements and no "who's out there" requests. Its reports to grids it already knows continue, so the mesh doesn't lose it.
  - The status line on every screen turns **yellow**. Where the status line is hidden, the title bar turns yellow instead.
- **Modes:**
  - `AUTO` (default): EMCON turns on when this grid detects an enemy, and off again after `ClearDelay` seconds without one.
  - `ON` and `OFF`: always on or always off.
- **Changing the mode:** with the `EMCON` command or in the PB's Custom Data.
- **A grid that starts up with EMCON already on** still joins: it listens for the others' announcements and answers them directly.

### Beacons and radio antennas

Enemy players see a beacon, or a broadcasting radio antenna, on their HUD from anywhere inside its range. EMCON can hide them:

- **Beacons** (`Beacons=OFF`, the default): every beacon on this grid that is on is switched off.
- **Radio antennas** (`Radio`):
  - `DARK` (default): broadcasting off. The grid stays in the mesh only through laser antennas. Laser antennas are never changed and show nothing on enemy HUDs. See [Lasers for links, radio for convenience](#lasers-for-links-radio-for-convenience).
  - `SHRINK`: broadcast range is cut down to what the mesh still needs:
    - **A laser antenna link is up:** the lasers carry the mesh, so radio drops to the fixed `Range` (default 1500 m).
    - **Radio only:** just enough to reach the **farthest friendly grid that isn't LOST**, plus 10%. It follows them as they move. No friendly grids known: `Range`.
    - Never more than the antenna's own range from before EMCON. A friendly grid that moves out of reach shows this grid as LOST.
    - Voice chat uses the same antennas, so it shrinks too (except between faction members when the world has Faction voice chat on).
  - `KEEP`: untouched. The mesh keeps working, but enemies inside the antenna's range see it.

Grids set up with an older copy of the script, when the default was `KEEP`, still have `Radio=KEEP` in their Custom Data, because the script never overwrites your values. Set `Radio=DARK` by hand, or run `RESET PB` to get the new defaults.

**Restoring:** when EMCON lifts, the script puts back exactly what it changed: the same beacons on, the same ranges, broadcasting on again. Blocks that were already off stay off. The list of changes is saved in the PB, so a recompile or a game reload during EMCON still restores everything. `EMCON OFF` restores straight away.

The script acts **once**, when EMCON starts. If you switch a beacon back on during EMCON, it stays on. A radio range you change during EMCON is overwritten by the original when EMCON lifts.

### Fleet EMCON

With `FleetRange` set, a grid in AUTO also goes quiet when a **friendly grid** reports an enemy within `FleetRange` meters of **this** grid. It measures to the contact if the reporting grid knows where it is, or to the reporting grid if only its AI block saw it. It lifts after `ClearDelay` like normal.

Use it so grids go dark **before** the enemy reaches their own detection range. A picket that spots a raider 4 km out takes the base quiet with it. The log says why, for example `EMCON ACTIVE (SAT-1 contact 3.2km)`.

A good starting point is a few kilometers: about how far an enemy can fly in the time it takes you to react.

### Hooks: timer blocks

Tag a **timer block** with `[C4-Hook]`, in its name or Custom Data. The script adds `When=` to its Custom Data:

| `When` | Triggers the timer |
|---|---|
| `ACTIVE` (default) | When EMCON starts |
| `LIFTED` | When EMCON lifts |

The timer runs its own toolbar actions immediately: close blast doors, sound an alarm, switch off lights, switch turrets on, anything. Use one timer for each event; tag as many as you like. The timer must be switched on.

Hooks fire once per real change. A recompile or game reload during EMCON doesn't fire them again. Each one is logged as `HOOK <timer name>`.

**Beacon range: 1500 m or less.** AUTO only reacts once an AI block or sensor detects the enemy. The AI block reaches 2500 m, but it searches every 5 seconds and the script needs up to 1.5 s more. A ship at 100 m/s covers about 650 m in that time. With a beacon at 1500 m, enemies are detected well before they can see it. The setup screen warns about beacons over 1500 m. The AI block also needs line of sight and the beacon doesn't, so an enemy behind an asteroid can see a long-range beacon without being detected.

---

## COMSEC

COMSEC is optional. It encrypts all mesh traffic.

- Turn it on with `Enabled=true` and set the same `Key` and `Salt` on **every** grid.
- A grid with a different key, or with COMSEC off, can't join and can't read the traffic. Its messages are dropped and counted on the setup screen.
- The setup screen warns if COMSEC is on with a blank key.

---

## Commands

Run these on the programmable block: type the command in the **Argument** box and click **Run**. You can also put the PB on a toolbar or button panel with **Run** and the argument.

| Command | Does |
|---|---|
| `EMCON ON` | Turn EMCON on. Saved to the PB's Custom Data. |
| `EMCON OFF` | Turn EMCON off. Saved. |
| `EMCON AUTO` | EMCON follows enemy detection. Saved. |
| `PURGE` | Remove all LOST grids now. |
| `RELOAD` | Re-read all Custom Data, re-scan blocks and screens, and set the current hull/thruster/gyro counts as 100%. |
| `RESET SCREENS` | All C4 screens on this grid go back to default settings. |
| `RESET PB` | The PB's settings go back to defaults. |
| `RESET ALL` | Both of the above. |
| `RESET IDS` | Restart the `T`/`F` GPS ID numbers on the threat and nav boards. Settings aren't touched. See [GPS IDs](#gps-ids). |

### RESET details

- **Confirm by running it twice.** The first run only logs `RUN 'RESET …' AGAIN WITHIN 10s TO CONFIRM` and shows a confirm line on the PB's screen. Run the same command again within 10 seconds to do it.
- **`RESET PB` keeps** `Callsign`, `Role`, `Trunks`, and the COMSEC `Enabled`, `Key` and `Salt`, so the grid stays in its mesh.
- **`RESET SCREENS` keeps** each screen's `Surface`, `View`, `Index` and `Page`, so every screen stays where it is.
- Other scripts' sections in the same Custom Data are never touched.
- If the PB's Custom Data can't be read, `RESET PB` does nothing and logs `RESET PB FAILED: fix Custom Data line N first`.

---

## Event log

Events are logged with time and grid name; the latest 50 are kept, newest first.

| Event | Meaning |
|---|---|
| `SCRIPT START` | The script started (world load, recompile) |
| `NODE JOINED` | A new grid was found |
| `NODE LOST` | A grid hasn't been heard from for `NodeTimeout` seconds |
| `NODE REJOINED` | A LOST grid was heard again |
| `PURGED n LOST NODE(S)` | Lost grids were removed |
| `GPS IDS RESET` | `RESET IDS` was confirmed |
| `WARN …` / `CRIT …` | An alert started or got worse, on any grid in the mesh |
| `CLEAR …` | An alert ended |
| `EMCON ACTIVE` / `EMCON CLEAR` | EMCON turned on or off. The reason is in brackets: `own contact` or another grid's contact (Fleet EMCON). |
| `EMCON: … BEACON OFF, … RADIO …` / `EMCON: BEACONS/RADIO RESTORED` | What EMCON switched off, and putting it back |
| `HOOK …` | A hook timer was triggered |
| `EMCON MODE …` | EMCON mode changed by command |
| `RELOADED` | `RELOAD` was run |
| `RESET …` | A reset was done (or is waiting for confirmation) |
| `CONFIG ERROR …` | The PB's Custom Data couldn't be read |
| `UNKNOWN CMD …` / `USAGE: …` | A command was mistyped |

---

## Troubleshooting

**Put up a `[C4-Setup]` screen first.** Most problems are listed there as `[WARN]` lines.

| Problem | Check |
|---|---|
| Grids don't see each other | Same faction? PBs set to Share with: Faction? Antennas on, broadcasting, and in range? Same `Trunks`? Same COMSEC settings? |
| A grid keeps going LOST | It's at the edge of antenna range, or its PB stopped. Raise `NodeTimeout` if the link is just slow. |
| Setup screen shows drops (`bad` / `DAI` / `foreign`) | `bad`: mismatched COMSEC or damaged messages. `DAI`: a message claimed to be from a different grid. `foreign`: another script uses the same IGC tag; change `Trunks`. |
| Screen shows nothing | Is the tag in the name or Custom Data? Is the screen on this grid (not a connector-docked one)? Is `Surface` right? On a joined dashboard, is there an `Index=0 Page=0` screen? A joined screen that isn't needed (everything fits on the others) is not drawn. |
| Screen settings were never written | The screen's Custom Data can't be read (setup screen: `Custom Data isn't INI`). It's often a broken section header, for example `[C4-Logs` with the `]` on the next line, or another script's text. Clear the Custom Data, or fix it, and keep the name tag. |
| A setting has no effect | The setup screen lists values it couldn't use (`… not valid, using …`). On joined dashboards, only the `Index=0 Page=0` screen's settings count. |
| `GRAV` shows `UNKWN` and `MASS`/`ALT` show `-` | The grid has no cockpit or remote control. |
| `CREW` never shows `PROX` | It needs a sensor named with `[C4-Sensor]` whose field covers where people stand. Only your own and faction players count. |
| Turrets never cause ENGAGING | Is the enemy inside a safe zone? Turrets ignore targets in a zone that blocks shooting. See [Safe zones](#safe-zones). |
| AI block never raises ENEMY | Is it an **AI Offensive** block (defensive ones are ignored), named with `[C4-Combat]`, and is the enemy inside its search range? See [AI blocks](#ai-blocks). |
| Hook timer doesn't run | Is it switched on? Check `When=` in its Custom Data, and the `HOOK` lines in the event log. The setup screen's `HOOKS` row counts tagged timers. |
| Setup screen: `<grid> runs v2.0.0, this grid v2.1.0` | That grid's PB runs an older (or newer) copy of the script. Recompile it so both match. Older grids still work, but miss newer features. |
| Nav board is missing a friendly grid | It doesn't share a trunk with this grid, uses a different COMSEC key, or the screen's `Network=` leaves it out. |
| Threat board GPS list is missing | The screen's Custom Data isn't readable INI (setup screen warns). Keep the settings above the `---` line. |
| `DOCK` shows `YES` instead of a callsign | The grid it's docked to isn't in the mesh, or its connector is on a subgrid. |
| Setup screen: `no … setting` | A game update renamed one of the AI block settings. Set that block up by hand until the script is updated. |
| My change to an AI block or sensor keeps reverting | `CombatSetup` / `SensorSetup` is `AUTO`. Set it to `MANUAL` in the PB's Custom Data. |
| `HULL` below 100% after rebuilding the ship smaller | Run `RELOAD` to set the current block count as 100%. |
| Script feels heavy, or a server admin complains | Check `RUN 1m` and `INSTR 1m` on the setup screen. The part in brackets is the cause: `RENDER` = fewer/smaller screens, `IGC` = lots of mesh traffic, `COMBAT` = many sensors or turrets. |
| Setup screen: `… drawing uses n% of a tick` | That screen or dashboard is too big to draw safely in one go. Fewer columns or LCDs, or a smaller font. |
| Dashboard rows or columns are missing | They didn't fit. Add screens at the next `Page`/`Index`, lower `FontSize`, hide top lines or the footer, or choose fewer columns. The setup screen says how many weren't shown. |

---

## License

Copyright (C) 2026 LunixiaLIVE

C4MeshISR is free software under the [GNU General Public License v3.0](LICENSE). You may use it, change it and share it. If you share a changed copy, it must stay under GPL-3.0, keep this credit, say what you changed, and come with its source.

The credit line on the programmable block's screen (`by LunixiaLIVE  github.com/LunixiaLIVE/C4MeshISR`) is part of that notice. Keep it in copies you share.
