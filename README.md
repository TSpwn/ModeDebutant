# Beginner Mode — a N.I.N.A. plugin for beginners

![Beginner Mode](Images/banniere.png)

*Formerly « Mode Débutant » (French name, still used in the French interface).*

> 🇫🇷 [Version française](README.fr.md)

**Jargon-free astrophotography.** A plugin for [N.I.N.A.](https://nighttime-imaging.eu/)
(Nighttime Imaging 'N' Astronomy) that adds two beginner-friendly panels on top of existing
features:

- 🎯 **Simplified Polar Alignment** — which knob to turn, which way, shown with big arrows,
  until you reach "✓ Target reached" (built on top of the TPPA plugin).
- 📷 **Simplified Sequencer** — type "M31", point the scope, set 3 numbers, press GO.
  Includes tonight's target suggestions, an hourly cloud forecast, phone notifications,
  automatic darks and an HTML night report.
- 🌙 **Ma soirée ("My evening")** — a separate, very visual window showing the six steps of the
  night, where you are and what to do next. Since 0.8.0 the whole night is driven from it
  (connect, focus, polar-align, pick and slew to a target, run the series and the darks)
  without going back to N.I.N.A.; since 0.9.0 it also lets you pick the camera and mount,
  change the usual settings and park/disconnect at the end. Made for coming back after months away from the hobby.

Written by Tom S (amateur astrophotographer) with the assistance of Claude (Anthropic).
License: MPL-2.0.

> ⚠️ **The plugin UI is currently French-only.** This page documents everything in English so
> you can decide whether it's for you (and contribute translations if you like!).

---

## 📦 Installation

1. Download `ModeDebutant.dll` from the **[Releases](../../releases)** page.
2. Create the folder `%LOCALAPPDATA%\NINA\Plugins\3.0.0\ModeDebutant\` and copy the DLL there.
   (Paste that path straight into the Windows Explorer address bar.)
3. Restart N.I.N.A. → **Imaging** tab → both panels are in the tool icon bar, top right
   (a target icon and a camera icon).

**Requirements**
- N.I.N.A. **3.2** (.NET 8), Windows.
- For the polar alignment panel: the **Three Point Polar Alignment (TPPA)** plugin installed
  (N.I.N.A. Plugins tab) and working plate-solving (ASTAP).
- The sequencer panel works without TPPA.

Prefer building from source? `dotnet build -c Release` (.NET 8 SDK, N.I.N.A. closed) — the DLL
deploys itself to the right folder.

---

## 🎯 Guide: Simplified Polar Alignment

The panel translates TPPA's measurements into physical gestures, and gathers every
start-of-the-evening setting.

**🔭 Live mount status** (banner at the very top, in every phase) — its position (azimuth /
altitude) re-read every second and what it's doing: "🟢 MOVING — let it finish", "✓ idle,
tracking on", "■ tracking off", "⏸ PARKED". Answers the classic "is it moving or is it stuck?",
including right after a Stop. Motion is detected from the driver **and** from the position
actually changing (some drivers report their state poorly). When it's your move, the fix sits on
the same line: an **Unpark** button when parked, a **▶ Resume tracking** button when tracking is
off (both hidden while an alignment or a mount test is running).

**📍 Your observing location** (top of the waiting screen)
| Element | What it's for |
|---|---|
| Location line | Latitude, longitude, elevation and hemisphere read from the N.I.N.A. profile — **everything depends on this**, make sure it's your place |
| City name | Looked up online for a quick sanity check (nothing shows without internet; never blocking) |
| ✏ Edit manually | Latitude/longitude in decimal degrees (comma accepted) + elevation in meters. Tip: right-click your house in Google Maps to read the values |
| 🌍 Locate me via internet | Sets everything automatically (city-level accuracy — plenty for polar alignment); elevation is derived from the terrain |
| Red warning (0°, 0°) | Location never set = wrong instructions. Fix it first |

**🔭 Your equipment** — focal length, aperture (type your lens's f-ratio, e.g. "2.8", **or**
your tube's diameter in mm, e.g. "72") and camera pixel size. The panel derives your sampling
(″/pixel) and field of view, which drive the sequencer's framing advice and target suggestions.
Warns when the focal length is missing.

**🔍 Focus assist** (do this **before** aligning: TPPA needs sharp stars) — point at a bright
star, start it, and the panel shoots every few seconds showing sharpness (HFR) **in huge
digits** with a trend arrow: "↘ improving — keep turning the same way", "↗ getting worse — turn
the other way", "→ stable and close to your best: that's very good". The last six readings
("2.81 → 2.60 → 2.41") show the trend at a glance; below a 5 % change between two frames the
panel says "stable" (that's seeing, not your focuser). Focus frames are not saved.
(With a Bahtinov mask: use the thumbnail and ignore the HFR number, which the diffraction spikes
distort.)

**Start options**
| Option | Default | Meaning |
|---|---|---|
| My mount moves by itself (GoTo) | ON | OFF = you rotate the mount by hand between shots |
| Start from current position | OFF | ON = measure where the scope points; OFF = TPPA slews to its start point first |
| Target accuracy | 20′ | Below this threshold the alignment is declared done and stops by itself. Under the slider the panel shows what that choice means **in pixels of trailing with your gear and your exposure** ("20′ = 0.7 pixel over 60 s: invisible ✔") and, when it's too much, the value to aim for |
| Exposure you'll shoot tonight | the sequencer's | Only used for that trailing estimate. Until you touch it, it follows the exposure set in the Simplified Sequencer |
| 🔧 All settings | empty | Exposure, gain, offset, binning, filter, search radius, rotation, move rate, East/West — empty = keep TPPA's own setting |

**During adjustment**: a big colored dial (total error), then **the number that tells you when
to stop** — trailing in pixels over your exposure ("0.7 pixel of trailing over a 60 s exposure —
harmless, you can stop") — and two screw cards, both always readable, the one to fix first
outlined in yellow:
- "Bottom screws (left-right)" = the azimuth knobs on the base;
- "Top screw (up-down)" = the latitude adjustment bolt.

Turn gently; numbers refresh after every plate-solve. A line tells you **how fresh the numbers
are** ("measurement received 4 s ago", or "⏳ no new measurement for 35 s — wait before touching
the screws again"). Once the target is reached and confirmed, it announces that TPPA has
finished and the button becomes "✓ FINISH — ALIGNMENT SUCCESSFUL". Thumbnail + star count +
sharpness (HFR) keep an eye on image quality.

**Guards**: camera/mount connected, focal length and pixel size filled in, **mount unparked
automatically on start**, no start while a mount test is running. Watchdog: TPPA silent at
start, TPPA stopping midway (it never says so — its silence is what gets detected), plate
solving failing in a loop — the warning also shows during adjustment. At the end, TPPA switches
sidereal tracking off: the plugin **warns** you (since 0.9.2 it no longer turns it back on by
itself); use **▶ Resume tracking**, or let the next centring / sequence start turn it back on.

---

## 📷 Guide: Simplified Sequencer

The preparation screen follows the order of an actual evening:

**🚦 Is everything ready?** (dashboard at the top, refreshed every 2 seconds) — live status of
the camera, the mount (connected? parked?), guiding (with a "Direct Guider" tip when dithering
is requested without a guider), your location, equipment/field of view and free disk space.
A banner sums it up: "All set", "Ready, with remarks" or "Not ready yet — fix the red lines".

**🧹 New evening** — clears last session's data (target, verdicts, report…) while keeping your
settings. **📊 Reopen last night's report** right below it.

**☁️ Tonight's weather** (info banner) — hourly cloud cover for your location: "Clear sky from
22 h to 2 h, cloudy after" + a strip like `21h★ 22h★ 23h☆ 0h☁` (★ clear · ☆ hazy · ☁ cloudy ·
☁☁ overcast). Reloaded by itself every 30 minutes, ⟳ forces it. (No internet → the banner just
disappears.)

**1 · The target** *(optional: with no target, you shoot wherever the scope points)*
| Element | Meaning |
|---|---|
| Search box + 🔍 | Type "M31", "NGC 7000", "Andromeda"… The list shows magnitude and visibility (✅ 32° up / 🚫 below the horizon right now) |
| 🌌 Suggest tonight's targets | The 5 best targets right now **for your location and your gear**: bright and large enough for beginners, high for several hours, away from a bright Moon, and a good fit for your frame. "🌟 best 62° around 23h · 🖼 fills your frame nicely" |
| Framing advice | Every object (search results and suggestions alike) is compared to **your** field of view: "🖼 fills your frame nicely", "good size", "⚠ larger than your frame — aim for the core", "⚠ tiny (postage stamp)" |
| 🔭 Point the telescope | GoTo + plate-solve centering on the selected target. Visibility is recomputed **at click time** (not the search result's, which may be an hour old), the mount is **unparked automatically**, and a "⏹ Cancel pointing" button stops the scope midway |
| 🏠 My sky window | For a balcony, a terrace, a courtyard: describe the patch of sky you can see (azimuth of its left and right edges, min and max altitude). Suggestions then only list what **crosses that window** tonight ("🏠 in your window from 22h10 until 0h40 (2 h 30)"), search results say so for each object, and pointing refuses a target outside it |

**2 · The imaging run**
| Setting | Default | Meaning |
|---|---|---|
| Number of shots | 30 | More shots = cleaner stacked image |
| Exposure time | 30 s | A good starting point with decent tracking |
| Gain / ISO | empty | Empty = keep the camera's current setting |
| Dithering | ON | Small offset between shots (better stacking). Needs guiding — **silently skipped otherwise** |
| Automatic meridian flip | ON | The mount flips by itself when the target crosses the meridian (skipped if no mount connected) |
| Precise centering at start | ON | Before the first frame: plate-solve and nudge the mount until the target is **dead center** — fixes an imprecise GoTo. Needs a selected target and a connected mount |
| Darks at the end | OFF | See below |
| 🔧 All settings | — | Offset, binning, filter (exact name), dither every X shots, number of darks |

The **estimated total duration** updates live ("about 1 h 05, ends around 23 h 40"). Enter
launches the search; the green button stays **pinned at the bottom of the panel**, always
visible however long the screen gets.

**📱 Phone notifications** *(optional, set up once)*
1. Install the free **ntfy** app (Android/iPhone).
2. In the app: "Add subscription" → copy the channel name shown in the panel (keep it private —
   it's your personal "frequency").
3. Flip the switch, then "📨 Send a test notification".

You'll receive: run started (with a "📱 alert sent ✔" receipt in the panel), suspicious frame
(only on **changes** — no spam), back to normal, "cover the telescope" for darks, final report.
Clouds rolling in or focus drifting: you'll know from the couch.

**▶ START THE RUN** — the plugin builds a **real sequence in N.I.N.A.'s advanced sequencer**
and starts it (a "see the details" button shows how it's built — a nice way to learn).
Blocking checks: camera connected, no sequence already running, no pointing in progress. A
parked mount no longer blocks: the sequence starts by unparking it. Then the night traps — the
list appears above the button, which turns into "▶ START ANYWAY" (a fast double-click does not
skip it, and the list is asked again if it changes): **weather** (≥ 70 % clouds before the end),
**dawn** (the Sun will be too high at the estimated end), **target setting** (below the horizon,
or under 20°, before the end), **sky window** (the target leaves it before the end: "there is
time for about 34 frames") and **disk space**. If the target was centered moments ago (under
10 minutes, mount still on it), the start-of-run centering is skipped.

**During the run**: "Photo 12 of 30" — the count of frames **actually taken** (a failed exposure
doesn't count; the run redoes it) —, progress bar, time remaining computed from the **measured**
cadence (download and dithering included), latest frame thumbnail, "⭐ 543 stars · HFR 2.1" and
the **automatic verdict**:
- ✅ Frame validated — sharpness stable, stars present;
- ⚠ Check focus — HFR is 30 % above that of your best frames;
- ⚠ Fewer stars — clouds or dew likely;
- ❌ No stars at all — cap on? big problem?

The verdict calibrates itself on **your own run** (the median of your five best frames, so one
freak frame no longer skews everything after it). Two alarms, on screen and on your phone:
**nothing is progressing** for too long (cable, driver, stuck mount), and **the camera stopped
delivering frames** (three failed exposures in a row: the run stops cleanly and says so, instead
of announcing "run complete"). Buttons: ■ STOP (pinned at the bottom), 📊 interim report (opens
in your browser), open the advanced sequencer.

**🌡️ Darks** (if enabled) — when the lights finish, the panel asks you to **cover the
telescope** (+ phone alert), explains what darks are for, then chains an identical run (same
exposure/gain/offset/binning, DARK image type). 15 darks are enough regardless of how many
lights you took. "No thanks" to skip. They are **also offered when you stop the run early**
(precisely when they used to be forgotten), as soon as at least one frame was taken.

**📊 The night report** — written automatically next to your images
(`Bilan 2026-07-19 2130 M 31.html`): the harvest (shots × exposure = total integration, darks,
gain), quality (validated / to watch / starless, best-average-worst HFR), the **sharpness curve
of the night**, and a 4-step Siril stacking guide. The end screen shows the **actual** image
folder and a "📂 Open the image folder" button.

---

## ❓ Quick troubleshooting

| Symptom | Check |
|---|---|
| Panels don't show up | DLL in the right folder? N.I.N.A. restarted? N.I.N.A. 3.2? |
| Red "TPPA missing" banner | Install Three Point Polar Alignment from the Plugins tab |
| "Location not set (0°, 0°)" | 📍 card → "Locate me via internet" or "Edit manually" |
| No test notification | Same channel name on both sides? Internet? Notifications allowed for the ntfy app? |
| No weather / no city | No internet — everything else keeps working |
| "⚠ TPPA not responding" / "no news from TPPA" | Check the error toasts at the bottom of N.I.N.A. (hardware disconnected?), click Cancel or Finish, then start again |
| "⚠ No new frame for N minutes" during a run | Camera or mount stopped answering: look at the advanced sequencer and the error toasts; ■ STOP, then restart |
| Red "Failed to load plugin Mode Debutant" toast right after installing, with a Windows Security notification | Windows 11 Smart App Control blocked the unsigned DLL. Not a virus. See the 0.9.0 technical note below |
| No suggestion with the sky window on | Window too narrow for tonight: check the azimuths (left edge → right edge, clockwise) or switch it off |

---

## 🔧 Technical notes (developers)

Full technical documentation (architecture, TPPA message-broker contract, sequencer object
model, decompilation notes) lives in the [French README](README.fr.md#-documentation-technique-développeurs).
The short version:

- **No reference to TPPA's DLL.** The polar alignment panel talks to TPPA exclusively through
  N.I.N.A.'s public inter-plugin message broker (`IMessageBroker`): it subscribes to
  `PolarAlignmentPlugin_PolarAlignment_AlignmentError` / `_Progress` and publishes
  `PolarAlignmentPlugin_DockablePolarAlignmentVM_StartAlignment` / `_StopAlignment`.
- **The sequencer panel only uses public NuGet interfaces** (`NINA.Plugin` 3.2.0.9001):
  it builds a real `SequenceRootContainer` (start/target/end areas + `DeepSkyObjectContainer`
  + `SmartExposure`, plus `MeridianFlipTrigger`) and drives it through `ISequenceMediator`
  (`SetAdvancedSequence`, `StartAdvancedSequence`, `CancelAdvancedSequence`). Per-frame quality
  comes from `ImagePrepared` + `StarDetectionAnalysis`.
- **`LoopCondition.CompletedIterations` also counts failed exposures** (checked in N.I.N.A.'s
  source: a failed item is marked FAILED and the loop moves on). A disconnected camera used to
  yield "30 of 30, run complete" without a single frame. Progress is read from
  `TakeExposure.ExposureCount` instead; a failed turn is replayed by extending `Iterations`, and
  three failures in a row end the run cleanly.
- **TPPA publishes nothing when it stops** (auto-finish or failure): its final empty status goes
  to the application status bar, not to the message broker. The panel infers the end from
  silence.
- Shared helpers: `Commandes.cs` (commands that always catch, log and notify — an exception
  escaping a click takes N.I.N.A. down) and `Calculs.cs` (pure math: alt/az, sky window,
  verdict reference medians).
- Screen timers must be created with `MinuteurEcran.Demarrer` (`Commandes.cs`), never with a bare
  `new DispatcherTimer()`: N.I.N.A. builds plugin panels on a worker thread during start-up, and
  a `DispatcherTimer` created there is bound to a dispatcher that never runs, so it never ticks
  (no error). Until 0.6.0 both panels therefore stayed frozen on their opening state.
- **"Ma soirée" window (0.7.0)**: a plain WPF `Window` owned by the plugin (`Soiree/`). It
  duplicates no logic: `SoireeVM` polls the public state of both panel view-models (which
  register themselves in the static `SoireeLien`) once per second and derives the current step.
  Navigation uses `IApplicationMediator.ChangeTab`, `DockableVM.IsVisible`, then activates the
  panel in AvalonDock by reflection (`ContentId` = VM class name). The close button hides the
  window; a small owned "pill" window stays on N.I.N.A. when the main one is hidden or covered
  (real z-order via `EnumWindows`). N.I.N.A.'s application-level implicit styles reach any
  window, so every text and button carries an explicit style/template.
- **Driving everything from "Ma soirée" (0.8.0)**: the window's buttons execute the panels'
  own commands and its text boxes bind to the panels' own properties, so no logic or guard is
  duplicated. Each step's button label and action are set together (a click always does what
  it says). When N.I.N.A. opens one of its dialogs (e.g. "Slew and center") its main window
  comes forward with it; the window re-activates itself 150 ms after losing activation unless
  a mouse button or Alt/Win is down, the cursor is over another process (taskbar), a modal
  dialog is waiting (`IsWindowEnabled` false), or the user clicked one of its "in N.I.N.A." links.
- **Renamed « Beginner Mode » (0.9.3)**: the plugin is now in the official N.I.N.A. catalogue,
  so its name is in English (same plugin, same identifier: N.I.N.A. updates it in place). New logo.
- **Follow-up of the N.I.N.A. review (0.9.3)**: an aborted mount stress test no longer
  restores tracking; the "Ma soirée" device picker uses only the public N.I.N.A. API (mediator
  `Rescan()`, profile device id, `Connect()`) instead of reading a private field; the
  description no longer mentions automatic tracking restore.
- **Mount safety (0.9.2)**: after polar alignment the plugin no longer re-enables tracking by
  itself; it warns that TPPA switched tracking off and tracking comes back through the
  “Resume tracking” button or the next centring / sequence start. The mount stress test always
  sends the stop command to both axes and aborts with a clear error if a stop is refused or the
  mount keeps moving. Automated tests (fake mount): `dotnet test Tests`. Tried with the N.I.N.A.
  camera simulator and the ASCOM .NET telescope simulator; not yet on the real mount.
- **French / English (0.9.1)**: the whole UI is available in both languages. Use the
  "English / Français" button at the bottom of the "Ma soirée" window, then restart N.I.N.A.
  The code is written in French; every displayed string goes through `Langue.T("…")` (or
  `{md:Tr '…'}` in XAML) and `Anglais.cs` holds the French → English dictionary. An entry
  missing from the dictionary simply stays in French. The English is machine-translated:
  corrections are welcome in `Anglais.cs`.
- **Desktop shortcut (0.9.1)**: `Outils/Raccourci-Ma-soiree.ps1` creates a desktop shortcut that
  opens "Ma soirée" maximised. It runs a hidden one-line PowerShell: if the named event
  `ModeDebutant.MaSoiree` exists (N.I.N.A. is running, the plugin listens to it) it signals it;
  otherwise it sets `MODEDEBUTANT_SOIREE=plein` and starts `NINA.exe`. No command-line argument
  is used, since N.I.N.A. parses its own. The window is raised with a brief
  `SetWindowPos(HWND_TOPMOST)` because a background process may not call `Activate()`.
- **Devices, settings and tidy-up in "Ma soirée" (0.9.0)**: N.I.N.A. only exposes "connect the
  selected device" to plugins, so the device list is reached by reflection (the mediator's
  `handler` field, then its `DeviceChooserVM`: `Devices`, `SelectedDevice`, `Rescan()`); if a
  future N.I.N.A. renames it the "Change" links simply disappear. Each step has a collapsed
  settings tile bound to the panels' own properties (GoTo mount, tolerance, sky window, gain,
  darks, dithering, park at end). Step 6 parks the mount (`ParkTelescope`, cancellable) and
  then disconnects camera and mount. A `PreviewMouseWheel` handler gives the wheel back to the
  centre area, because a TextBox's inner ScrollViewer swallows it.
- **Windows 11 Smart App Control**: the DLL is unsigned, and Smart App Control asks Microsoft's
  cloud for a verdict on every single build. A fresh build may be refused ("an application
  control policy has blocked this file", 0x800711C7; CodeIntegrity events 3077/3118) while the
  next one is accepted. It is a reputation block, not a malware detection.
- Target search: N.I.N.A.'s local sky database (`NINA.Astrometry.DatabaseInteraction`).
  Suggestions: local altitude simulation + NOVAS Moon position/illumination.
  Weather & terrain elevation: open-meteo (free, no key). Geolocation: ipapi.co.
  City lookup: BigDataCloud. Phone alerts: ntfy.sh. All web calls fail silently — nothing is
  ever blocking.
- **`ImagePrepared` hands you the *un-stretched* image.** Verified by decompiling
  `ImageControlVM.ProcessAndUpdateImage` (N.I.N.A. 3.2.0.9001): it computes the stretched
  render, then raises the event with the **original** one and keeps the stretched one for its
  own display. No profile setting or `PrepareImageParameters` changes this. Any plugin showing
  a preview from that event must re-stretch it — see `EtirerPourAffichage`, which mirrors
  N.I.N.A.'s own parameters exactly. Debayering, by contrast, *has* already happened.
- **Beware `NaN` in profile values.** A never-filled field (e.g. focal length) is `NaN`, and
  `NaN <= 0` is **false** — so `if (x <= 0)` silently lets it through. Always test
  `double.IsNaN(x) || x <= 0`.
- Build: `dotnet build -c Release` → auto-deploys to
  `%LOCALAPPDATA%\NINA\Plugins\3.0.0\ModeDebutant\`. WPF panels are discovered by N.I.N.A.'s
  DataTemplate naming convention (`<Namespace.VMClass>_Dockable`).
  N.I.N.A. must be **closed** (it locks the DLL). To compile without deploying, with N.I.N.A.
  still open: `dotnet build -c Release -p:DeployToNina=false`.

Contributions welcome — an English (or any other language) translation of the UI would be a
great first issue.
