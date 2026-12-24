# Beginner Mode: the full guide

> [Home](README.md) · [First night guide](FIRST-NIGHT.md) · 🇫🇷 [Version française](GUIDE.fr.md)

- [The "My evening" window](#-guide-the-my-evening-window)
- [Simplified Polar Alignment](#-guide-simplified-polar-alignment)
- [Simplified Sequencer](#-guide-simplified-sequencer)
- [Quick troubleshooting](#-quick-troubleshooting)

---

## 🌙 Guide: the "My evening" window

A separate window, opened when N.I.N.A. starts or with the "⭐" button at the top of both panels.
**The whole night is driven from here.** One big coloured button per screen: that is always the
next thing to do.

| Step | What you do there |
|---|---|
| 1 · Connect | One button connects the camera and the mount; you can pick another device from the list |
| 2 · Sharpness | Turn the focus ring: one big number goes down as the stars get sharper |
| 3 · Alignment | Two screws, two arrows, one number that must go down |
| 4 · Target | Type a name or press "Suggest", then "Slew the telescope" |
| 5 · Photos | How many photos, how many seconds, the finish time, "Start the run" |
| 6 · Pack up | Flats and darks if you asked for them, your picture, the report, park and disconnect |

![Choose the target](Images/ecrans/target-en.png)

The bottom strip shows the night: twilight, full darkness, forecast clouds, "now", the Moon, and
whether anything needs your attention. **More settings** (Photos step) holds the finer options.
**Night vision** turns the whole screen dark red.

**Colours** (settings icon) offers four themes: *Living sky* (sunset, then night blue: the default),
*Gallery* (slate blue and green), *Atlas black* (black background and softened white, easy on the
eyes at night) and *Atlas light* (for daytime: it dazzles in the dark).

![The settings and the four colour themes](Images/ecrans/colours-en.png)

![Night vision](Images/ecrans/night-en.png)

### Get my picture

When the run is over, "Get my picture" sorts the photos, uses your darks and flats if you took
any, aligns and combines everything, then softens the grain and balances colours from the stars.
Siril works hidden, and your original photos are never modified. Allow a few minutes and several
GB of free disk space for a long run. Siril missing? The plugin says so and gives the address. The
very first time, Siril installs its own tools: it needs Internet. Made for **colour** cameras.

![Evening finished](Images/ecrans/finished-en.png)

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
| Darks at the end | OFF | See below (15 by default) |
| Flats at the end | OFF | 20 photos of an even light, against dark corners and dust shadows. The plugin sets the exposure and tells you when to put the light in place |
| Refocus automatically | OFF | With a motorised focuser: at the start, then on a 2 °C change, every 2 hours, or when stars grow by 15 %. A failed attempt does not stop the run |
| Cool down before, warm up after | OFF | Goes down to −10 °C (adjustable), then warms up gently at the end, once the mount is parked |
| Pause if the stars disappear | OFF | Clouds or dew: after 3 almost empty photos, one try every 2 minutes, for one hour at most |
| Stop when the target leaves my sky window | ON | No effect until the sky window is turned on |
| Recentre if the mount drifts | ON | Measures the offset on your photos and puts the target back |
| 🔧 All settings | — | Offset, binning, filter (exact name), dither every X shots, number of darks |

The **estimated total duration** updates live ("about 1 h 05, ends around 23 h 40"). Enter
launches the search; the green button stays **pinned at the bottom of the panel**, always
visible however long the screen gets.

**At the end of the night**, the mount is parked first (or its tracking is stopped, if it cannot park), and only then
is the camera warmed up. The plugin checks the mount itself: if it does not confirm, its tracking is ordered off and you are
warned right away, on screen and on your phone if alerts are set up. "Park the mount and disconnect" also
waits for the warm-up to finish before it disconnects the camera, and leaves it connected (with a warning) if it is still cooling; "Disconnect without waiting" is there if you are in a hurry.

> ⚠ **Domes and safety monitors.** The N.I.N.A. 3.2 edition does not act on a safety monitor (rain, wind, clouds) and
> does not check that a dome shutter is open before slewing or taking photos. It is made for an evening next to the
> telescope, not for an unattended observatory. There, use the N.I.N.A. advanced sequencer with its own safety instructions.

**📱 Phone notifications** *(optional, set up once)*
1. Install the free **ntfy** app (Android/iPhone).
2. In the app: "Add subscription" → copy the channel name shown in the settings of "My evening"
   (the gear at the top) or in the panel (keep it private —
   it's your personal "frequency").
3. Flip the switch, then send a test.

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
- ❌ No stars at all — cap still on? clouds? focus?

The verdict calibrates itself on **your own run** (the median of your five best frames, so one
freak frame no longer skews everything after it). Two alarms, on screen and on your phone:
**nothing is progressing** for too long (cable, driver, stuck mount), and **the camera stopped
delivering frames** (three failed exposures in a row: the run stops cleanly and says so, instead
of announcing "run complete"). Buttons: ■ STOP (pinned at the bottom), 📊 interim report (opens
in your browser), open the advanced sequencer.

**🌡️ Darks** (if enabled) — when the lights finish, the panel asks you to **cover the
telescope** (+ phone alert), explains what darks are for, checks with a short photo that the cap really is on, then chains an identical run (same
exposure/gain/offset/binning, DARK image type). 15 darks are enough regardless of how many
lights you took. "No thanks" to skip. They are **also offered when you stop the run early**
(precisely when they used to be forgotten), as soon as at least one frame was taken.

**📊 The night report** — written automatically next to your images
(`Bilan 2026-07-19 2130 M 31.html`): the harvest (shots × exposure = total integration, darks,
gain), quality (validated / to watch / starless, best-average-worst HFR), the **sharpness curve
of the night**, and how to get your finished picture. The end screen shows the **actual** image
folder and a "📂 Open the image folder" button.

---

## ❓ Quick troubleshooting

| Symptom | Check |
|---|---|
| Panels don't show up | DLL in the right folder? N.I.N.A. restarted? N.I.N.A. 3.2 (not 3.3)? |
| Red "TPPA missing" banner | Install Three Point Polar Alignment from the Plugins tab |
| "Location not set" (no night hours shown) | "Locate me" at the bottom of "My evening": your town is found via the Internet. No Internet: "Edit by hand" |
| No test notification | Same channel name on both sides? Internet? Notifications allowed for the ntfy app? |
| No weather / no city | No internet — everything else keeps working |
| "⚠ TPPA not responding" / "no news from TPPA" | Check the error toasts at the bottom of N.I.N.A. (hardware disconnected?), click Cancel or Finish, then start again |
| "⚠ No new frame for N minutes" during a run | Camera or mount stopped answering: look at the advanced sequencer and the error toasts; ■ STOP, then restart |
| Red "Failed to load plugin Mode Debutant" toast right after installing, with a Windows Security notification | Windows 11 Smart App Control blocked the unsigned DLL. Not a virus. See [Developers](DEVELOPERS.md), 0.9.0 note |
| No suggestion with the sky window on | Window too narrow for tonight: check the azimuths (left edge → right edge, clockwise) or switch it off |
