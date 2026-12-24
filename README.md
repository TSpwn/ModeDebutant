<p align="center"><img src="Images/banniere.png" alt="Beginner Mode"></p>

<p align="center"><b>Astrophotography without the jargon, inside <a href="https://nighttime-imaging.eu/">N.I.N.A.</a></b><br>
One window, six steps, one big button at a time: from plugging in the camera to your finished picture.</p>

<p align="center">
<a href="https://github.com/TSpwn/ModeDebutant/releases/latest"><img src="https://img.shields.io/github/v/release/TSpwn/ModeDebutant?label=version&color=f2b84b" alt="Version"></a>
<img src="https://img.shields.io/badge/N.I.N.A.-3.2-2b4a9b" alt="N.I.N.A. 3.2">
<img src="https://img.shields.io/badge/language-English%20%7C%20Fran%C3%A7ais-2b4a9b" alt="English and French">
<a href="LICENSE"><img src="https://img.shields.io/badge/license-MPL--2.0-2b4a9b" alt="License MPL-2.0"></a>
</p>

<p align="center">
<a href="https://github.com/TSpwn/ModeDebutant/releases/latest"><b>⬇ Download</b></a> ·
<a href="FIRST-NIGHT.md"><b>First night guide</b></a> ·
<a href="GUIDE.md"><b>Full guide</b></a> ·
<a href="README.fr.md"><b>🇫🇷 Français</b></a>
</p>

<p align="center"><a href="https://github.com/TSpwn/ModeDebutant/releases/download/v0.9.9/video-beginner-mode-en.mp4"><img src="Images/video-en.gif" alt="Watch the 30-second video" width="800"></a></p>

<p align="center">▶ <a href="https://github.com/TSpwn/ModeDebutant/releases/download/v0.9.9/video-beginner-mode-en.mp4">Watch the 30-second video</a><br><sub>All screens on this page show simulated data on demonstration equipment.</sub></p>

## The whole night, step by step

| 1 · Connect | 2 · Sharpness | 3 · Alignment |
|---|---|---|
| ![Connect](Images/ecrans/connect-en.png) | ![Sharpness](Images/ecrans/sharpness-en.png) | ![Alignment](Images/ecrans/alignment-en.png) |
| Camera and mount, one button. | Turn the ring until the big number stops going down. | Two screws, two arrows, one number to bring down. |
| **4 · Target** | **5 · Photos** | **6 · Pack up** |
| ![Target](Images/ecrans/target-en.png) | ![Photos](Images/ecrans/series-en.png) | ![Pack up](Images/ecrans/finished-en.png) |
| Type "M31", or ask what is good tonight. | How many, how long, start. Every photo is checked. | Your picture, the night report, park and disconnect. |

## Why you will like it

- 🌙 **Made for the dark.** Night vision turns the whole screen dark red, and *Atlas black* keeps whites soft.
- 🖼 **A picture at the end, not a folder of files.** *Get my picture* combines the night with [Siril](https://siril.org) (free), working hidden. Colour cameras.
- 📱 **Stay warm.** An alert on your phone when the run starts, ends or has a problem.
- ☁️ **It watches the sky.** Cloud forecast, and an optional pause when the stars disappear.
- 🏠 **Balcony-friendly.** Describe the patch of sky you can see: it only suggests targets that cross it.
- 🎓 **You learn as you go.** It builds a real N.I.N.A. sequence that you can open and read.

| Night vision | Four colour themes |
|---|---|
| ![Night vision](Images/ecrans/night-en.png) | ![Settings and colour themes](Images/ecrans/colours-en.png) |

## Install

**The newest version, by hand (2 minutes)**
1. Download `ModeDebutant.dll` from the **[latest release](https://github.com/TSpwn/ModeDebutant/releases/latest)**.
2. Paste `%LOCALAPPDATA%\NINA\Plugins\3.0.0\` in the Windows Explorer address bar, create a folder
   named `Beginner Mode` there, and copy the file into it. If an older `ModeDebutant.dll` sits in
   another folder next to it, remove that one.
3. Restart N.I.N.A.: the "My evening" window opens by itself.

**From N.I.N.A.**: **Plugins** > **Available** > "Beginner Mode" (or "Mode Debutant", its former
name). Simpler, but the catalogue can be a few versions behind.

**You need**
- **N.I.N.A. 3.2** on Windows. The 3.3 nightly is not supported yet.
- For polar alignment: the **Three Point Polar Alignment** plugin and working plate-solving (ASTAP is free).
- *Optional*: Siril 1.4 or later for *Get my picture*, the free ntfy app for phone alerts.

> **Windows blocks the file?** The plugin is not signed yet, so Smart App Control can refuse it.
> Details in the [troubleshooting table](GUIDE.md#-quick-troubleshooting).

## Something to report?

More than 400 automatic tests run on every version. If something does not go as expected on your equipment,
or if you have an idea: **[tell me here](https://github.com/TSpwn/ModeDebutant/issues/new/choose)**.

> **First night?** Stay close to the mount, as with any new setup.

> **Observatory owners:** this is made for an evening next to your telescope. The N.I.N.A. 3.2 edition does **not** act on
> safety monitors (rain, wind) and does **not** check that a dome shutter is open. Do not use it for unattended imaging.

## Your privacy

No account, no tracking. The plugin only goes online for: the weather (Open-Meteo), the name of your town
(BigDataCloud), "Locate me" if you press it (ipapi.co), and phone alerts if you turn them on (ntfy.sh).

## More

[First night guide](FIRST-NIGHT.md) · [Full guide](GUIDE.md) · [What's new](https://github.com/TSpwn/ModeDebutant/releases) · [Developers](DEVELOPERS.md) · [Contributing](CONTRIBUTING.md) · [Siril OSC Studio](https://github.com/TSpwn/siril-osc-studio)

<sub>Made by Tom S, amateur astrophotographer, with the assistance of Claude (Anthropic). License: [MPL-2.0](LICENSE). Not affiliated with N.I.N.A. or Siril.</sub>
