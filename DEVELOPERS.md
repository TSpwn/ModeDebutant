# Beginner Mode: technical notes

> [Home](README.md) · [Contributing](CONTRIBUTING.md) · 🇫🇷 [Documentation complète](DEVELOPPEURS.md)

Full technical documentation (architecture, TPPA message-broker contract, sequencer object
model, decompilation notes) lives in the [French documentation](DEVELOPPEURS.md).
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
- **Your location (0.9.11)**: a fresh N.I.N.A. sits at 0°, 0°, which gave wrong night hours in "Ma soirée". The window now
  hides them, says "Location not set" and offers "Locate me" (`Soiree/SoireeLieu.cs`, reusing the alignment panel's
  `LocaliserParInternetCommand`) plus manual entry. It listens to `LocationChanged` and drops a computation started for the old location.
- **First-night hardening (0.9.11)**: a silent camera is reported as soon as the frame is late (`AlerteEnDirect`,
  `PoseEnRetard`) and the time left follows the real pace of the run (`RythmeDe`). A missed meridian flip warns without
  stopping the run (`SurveillerRetournement`). Cancelling while TPPA moves the mount stops it and checks that it
  stopped; closing N.I.N.A. then only sends the stop order (`ArretMonture.cs`). Double clicks run an action once (`GardeClic.cs`). Warnings share one banner that screen
  readers announce (`Theme/Bandeau.cs`). End times stay right across daylight-saving changes (`HeureDans`, `MinutesEntre`),
  and English times read 21:46 (`Langue.FormatHeure`). "Start a new evening" after a finished run goes back to the first step
  (`SoireeVM.NouvelleSoiree`).
- **Second N.I.N.A. review (0.9.10)**:
  - *End of night*: the generated sequence parks (`ParkScope`, or `SetTracking` off when the mount cannot park) **before**
    `WarmCamera`. N.I.N.A. reports success even when the driver refuses to park, so the plugin reads the mount itself
    (`QuandMontureDeFin`, `ConfirmerParcage`), orders tracking off if needed and warns at once. The meridian flip trigger
    sits on the target container, so it cannot fire during the end-of-night steps. "Pack up" parks, disconnects the mount, waits for the warm-up, then disconnects the camera (it stays connected if the warm-up is not confirmed). N.I.N.A. disconnects the equipment before `Teardown()`: anything that must still talk to the mount goes through `AvantFermeture` (WM_CLOSE of the main window).
  - *Profile switch*: the three view-models listen to `ProfileChanged` and reload settings, location and sky window. A
    running sequence keeps the target it started with.
  - *Teardown*: the plugin overrides `Teardown()`; subscriptions to N.I.N.A., timers and cancellation sources are released.
  - *Mount stress test*: tracking is not restored if a stop was refused or not confirmed, or after a command error or a
    disconnection, and the verdict says so.
  - *One description*: `AssemblyInfo.cs` and `Outils/manifeste-nina/manifest.json` are compared by a unit test.
  - *Release built by GitHub*: pushing a `v*` tag runs `.github/workflows/publier.yml` (tests, build, SHA256, draft release).
- **Not covered in the 3.2 edition**: `ISafetyMonitor` and dome shutter interlocks. The generated sequence contains no
  safety-monitor condition and no shutter check. Documented in the README and the guide.
- **Renamed « Beginner Mode » (0.9.3)**: the plugin entered the official N.I.N.A. catalogue as
  "Mode Debutant", so its name is now in English (same plugin, same identifier: N.I.N.A. updates it in place). New logo.
- **Follow-up of the N.I.N.A. review (0.9.3)**: an aborted mount stress test no longer
  restores tracking; the "Ma soirée" device picker uses only the public N.I.N.A. API (mediator
  `Rescan()`, profile device id, `Connect()`) instead of reading a private field; the
  description no longer mentions automatic tracking restore.
- **Mount safety (0.9.2)**: after polar alignment the plugin no longer re-enables tracking by
  itself; it warns that TPPA switched tracking off and tracking comes back through the
  “Resume tracking” button or the next centring / sequence start. The mount stress test always
  sends the stop command to both axes and aborts with a clear error if a stop is refused or the
  mount keeps moving. Automated tests (fake mount): `dotnet test Tests`.
- **French / English (0.9.1)**: the whole UI is available in both languages. Since 0.9.9 it
  starts in English, and the choice made in the window's settings applies at once.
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
  Weather & terrain elevation: open-meteo (free, no key). Geolocation: ipapi.co (only
  when you press the button). The weather and city lookups receive a position rounded to about
  10 km, and can be turned off in the plugin options ("Your privacy").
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

Contributions welcome — a correction of the English, or a translation into another language, would be a
great first issue.
