# sail

A high-realism sailing simulator built in Unity (C#), focused on hydrodynamic and aerodynamic fidelity, manual rigging control on an Xbox controller, and real-world coastal navigation.

## Overview

- **Target Platform:** Xbox (Series X|S) via Developer Mode (UWP `.msix` / `.appx` package).
- **Development Environment:** Unity Personal Edition (C#) on Linux.
- **CI/CD:** Automated Windows UWP builds via GitHub Actions (`windows-latest`).

## MVP Scope & Features

- **Vessel:** Monohull cruiser (~34 ft / ~10.3 m, e.g., Beneteau Oceanis 34.1, PER-compliant) with polar speed diagrams, heel, leeway, apparent vs. true wind, unintentional gybe risk, and draft modeling.
- **Sail & Equipment Setup (Pre-voyage in Port):** Mainsail (1st, 2nd, and 3rd reefs), jib, genoa, gennaker/spinnaker, storm jib, inboard engine, and anchor.
- **Setting & Cartography:** Port de Torredembarra and surrounding coast (Costa Daurada, Tarragona) using editable local bathymetry/cartography files (`GeoJSON`/`JSON` or depth grid) for draft checks and future channel updates.
- **Harbour and coast:** The real pontoons, quays, breakwaters, streets and buildings of Torredembarra, with moored boats, the lighthouse and the hills behind. The breakwaters keep the waves out.
- **Reefing:** With too much sail for the wind the boat heels over and slows down, and the HUD suggests a reef. Reefed in time, she keeps her speed.
- **Real ships:** Ships that are really sailing between Tarragona and Calafell, from their AIS reports, with their names nearby and on the chart. It needs a free key, see below.
- **Logbook:** Every trip, from casting off to mooring again, with its miles under sail and under engine. It is kept on the console and opens from the port menu.
- **Autopilot:** Keeps the heading or the angle to the apparent wind. Turning the wheel, anchoring or berthing switches it off, and it warns when it can't hold the course.
- **Berthing:** Start tied up at a pontoon with the sails down, cast off, and tie up again on return. Pontoons, other boats and the shore stop the hull.
- **Weather:**
  - **Live Mode:** Real-time marine weather via the Open-Meteo Marine API (wind, gusts, wave height/period, cloud cover, local time) with local caching for offline use.
  - **Manual Override:** Freely configure wind, waves, weather, and time of day to test storms and specific conditions.
  - **Gusts and shifts:** The wind rises to the forecast gust, eases and shifts a few degrees.
  - **Day and night:** Sun, twilight, moon and stars follow the hour, which goes by while sailing: stopped, in real time, or an hour every five minutes (the default) or every minute. The boat shows its navigation lights from sunset to sunrise.
- **Sea and crew:** Crossing swells and wind chop, whitecaps, wake and drifting clouds. The skipper steers, works the engine and gives the orders, and the deckhand answers and works the rope in use. With the autopilot on, the skipper sits down and keeps a lookout.
- **Game Mode:** Free sail.
- **Languages:** English and Spanish, chosen in the port menu. It starts in the console's language.

### Real ships

1. Get a free key at [aisstream.io](https://aisstream.io). It is yours: don't put it in the repository or in a package that you share.
2. Save it, alone, in a text file called `aisstream_key.txt` in the game's data folder. On the console, that is `LocalState`, in the Xbox Device Portal's file explorer under `LocalAppData` and the game's package. In the Unity editor, it is `Application.persistentDataPath`.
3. In the port menu, choose **Real ships**. It shows whether it is connected and how many are in sight.

Only ships that send AIS and are heard by a volunteer's receiver appear, so many small boats don't. They can't be collided with. Not for navigation.

### More ports

Torredembarra comes with the game. Other ports are downloaded from a plain web server, such as one on a laptop at home, and then stay on the console.

1. Put the ports in a folder with an `index.json` and a folder for each port, and serve it: `python3 -m http.server 8000 --directory <folder>`. Only do this on your home network.
2. Save the address, such as `http://192.168.1.20:8000`, in a text file called `ports_server.txt`, next to `aisstream_key.txt` (see above).
3. In the port menu, choose it in **Port** and then **Go to**.

## Xbox Controller Mapping

| Control | Action |
| :--- | :--- |
| **Left Stick** | Turn the wheel to port / starboard. It stays where you leave it; press the stick to bring it amidships |
| **Right Stick** | Third-person orbital camera. Press it for the autopilot: keep the heading, keep the angle to the wind, or off. Turning the wheel takes over |
| **LT / RT** | Trim / ease active sheet, or less / more throttle. Keep LT held past the centre to push the sail to windward; let go and the wind swings it back |
| **LB / RB** | Cycle active control (sails on board, and throttle while the engine runs) |
| **D-Pad (Up / Down)** | Raise / lower halyards, or unroll / furl the genoa |
| **D-Pad (Left / Right)** | Reef in / out |
| **View** | Make the active sail fast where it is, also against the wind, or let it go |
| **Menu** | Make fast to the pontoon alongside, or cast off |
| **A / B / X / Y** | Engine, anchor, camera/zoom, weather/port menu |

## PC Version

Each build on `main` also makes `sail-pc-Linux` and `sail-pc-Windows`. Unpack one and run `SailSim` or `SailSim.exe`. An Xbox controller works as on the console, and without one the port menu lists the keys. The menu also has the graphics quality, full screen and quit. The files in the sections above go in `~/.config/unity3d/DefaultCompany/sail-simulator` on Linux and in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\sail-simulator` on Windows.

## Repository Setup & CI/CD (Xbox UWP)

The Unity project lives in `unity-project/SailSim` (open that folder in Unity Hub). Pull requests run the EditMode and PlayMode tests; every push to `main` (or manual trigger via *Actions*) uses `.github/workflows/build-xbox-uwp.yml` on `windows-latest` to export the Unity UWP solution and compile a sideloadable `.msix` / `.appx` package using MSBuild.

### Required GitHub Secrets

Configure the following secrets under **Settings → Secrets and variables → Actions**:

- `UNITY_LICENSE` — Your Unity Personal license file content (`.ulf`).
- `UNITY_EMAIL` — Your Unity account email.
- `UNITY_PASSWORD` — Your Unity account password.

### Deploying to Xbox Dev Mode

1. Download the `sail-xbox-uwp` artifact from the completed GitHub Actions run.
2. Open your Xbox Device Portal in a browser (`https://<xbox-ip>:11443`).
3. Upload and install the `.msix` / `.appx` package under **Apps → Add**.

## Data Sources

- **Depths and coast:** Institut Cartogràfic i Geològic de Catalunya (ICGC), [bathymetry v2.1](https://www.icgc.cat/en/Geoinformation-and-Maps/Data-and-products/Elevations/Bathymetry), CC BY 4.0, resampled to 5 m by `tools/import_bathymetry.py`.
- **Lights and beacons:** © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), ODbL 1.0, imported by `tools/import_seamarks.py`. `torredembarra_seamarks.json` is under the same licence, so changes to it must be shared under it too.
- **Harbour, streets and buildings:** © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), ODbL 1.0, imported by `tools/import_harbour.py`. `torredembarra_harbour.json` is under the same licence. Most building heights are estimated.
- **Hills:** produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved. The organisations in charge of the Copernicus programme do not incur any liability for any use of it.
- **Weather:** [Open-Meteo](https://open-meteo.com/), CC BY 4.0.
- **Real ships:** [aisstream.io](https://aisstream.io), a free service in beta, with each player's own key.
- **Boat speeds:** `monohull_34ft_polars.json`. The speeds in 6 knots of wind are estimated, at about two thirds of those in 10 knots.

Not for navigation.

## MVP Roadmap

- **M0 — Environment & Xbox Pipeline:** Unity setup on Linux, GitHub repo, `.gitignore`, GitHub Actions UWP workflow, and empty `.msix` deployment test in Xbox Dev Mode.
- **M1 — Physics & Water Prototype:** Basic water/waves, floating ~34 ft hull, auxiliary engine, and core wind physics (polars, heel, leeway) with Xbox controller input.
- **M2 — Rigging & Port Menu:** Pre-voyage sail/equipment selection screen and manual control of halyards, sheets and reefs while sailing.
- **M3 — Port de Torredembarra:** Coastline, harbour mouth, buoys, lights and editable local bathymetry, with draft checks and free sailing in the area.
- **M4 — Live & Manual Weather:** Open-Meteo with an offline cache, and a panel to force storms, gusts, wave height and time of day.
- **M5 — Polish & Xbox Validation:** Controller ergonomics, final HUD, performance, and long tests on the console.

M0 to M4 are in the game. M5 is under way: realistic sea, crew, autopilot and real ships are in, and the long tests on the console remain.
