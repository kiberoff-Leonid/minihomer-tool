# miniHomer Tool v1.0.1

[Русский](README.md) | **English**

Unofficial Windows app for **Navin miniHomer** (SkyTraq Venus 6) GPS waypoints. It reads and
writes all five POI slots directly over the receiver's binary protocol, shows them on an
OpenStreetMap / Esri map, lets you drag the pins or type coordinates, and imports/exports GPX.

![miniHomer Tool](screenshot.png)

## Download

Prebuilt binaries are in the **[Releases](https://github.com/kiberoff-Leonid/minihomer-tool/releases)** section:

- **`miniHomer-Tool-1.0.1-Single-Setup.exe`** — one-file installer (.NET 4.8 and the PL2303 driver included);
- **`miniHomer-Tool-1.0.1-Portable.zip`** — portable build containing `MiniHomerTool.exe`;
- **`MiniHomerTool.exe`** — standalone executable (keep `MiniHomerTool.exe.config` next to it; .NET 4.8 required).

The repository contains source code only: binaries are attached to the GitHub Release.

## Why this project exists

The vendor's **nTrip** is tied to old Windows versions and stores waypoints in GDX projects.
This tool talks to the device itself:

- **no GPSBabel** — the SkyTraq binary protocol is implemented in C#;
- **no nTrip installation**;
- **no GDX files** — GPX only;
- one small WinForms app for Windows 10/11.

## Features

- **Five slots**: Home, Car, Boat, Heart, Bar. Read all at once, write only the changed slots.
- **Auto-connect**: one "Connect" button finds the COM port and baud rate (Prolific / miniHomer).
- **Auto-disconnect**: unplug the cable and the UI switches to "not connected" within a few seconds.
- **Map**: OSM and Esri satellite tiles, drag to pan, wheel to zoom, draggable waypoint pins.
- **Manual editing**: latitude/longitude fields under every slot; changes mark the slot and move the pin.
- **Write and verify**: writes POIs to the device flash, then reads them back and reports the difference.
- **GPX import/export**; the last open and save folders are remembered.
- **Local tile cache**: maps reopen faster and part of the map works offline.
- **Altitude is ignored**: the protocol requires three ECEF coordinates, so altitude is written as `0`.
  There are no altitude fields in the UI.

## Requirements

- Windows 10 or 11 (x64 or x86).
- **.NET Framework 4.8** — included in Windows 10 1903 and newer; the installer can add it on older builds.
- **Prolific PL2303** driver — Windows Update usually installs it; the installer can add it too.
- Internet access for map tiles (they are cached on disk after the first load).

## Installation

### Single-file installer

`miniHomer-Tool-1.0.1-Single-Setup.exe` contains the app, the **.NET Framework 4.8 offline installer**
and the **PL2303 driver**. Run it on a clean machine: if .NET 4.8 is missing, it is installed first.
A driver task appears when the driver is not detected.

### Portable

`miniHomer-Tool-1.0.1-Portable.zip` — unpack and run `MiniHomerTool.exe`; no installation required.

### Offline folder

`miniHomer-Tool-1.0.1-Offline-Dist.zip` — Setup, .NET 4.8, PL2303 driver and `Install.cmd` as
separate files; useful when the machine has no internet access.

The installers are not code-signed, so SmartScreen may ask for confirmation:
**More info → Run anyway**.

## Usage

1. Plug in the cable and click **Connect**. The app finds the port/baud and reads all five slots.
2. Edit a waypoint:
   - drag its pin on the map, or
   - type latitude/longitude under the slot, or
   - click an empty slot to create a pin at the map center.
3. Changed slots get the "modified" marker.
4. Click **Write** and confirm. The app writes the slots to flash and verifies them by reading back.
5. The **floppy** button saves the five points as GPX; the **yellow open folder** button loads
   GPX. **Read** resets unsaved changes.

## How it talks to the device

- Serial port, **38400 8N1**.
- Frame: `A0 A1 <len_hi> <len_lo> <payload> <xor> 0D 0A`.
- Read POI: `4D 00 <index>`; the reply contains `BC` and three big-endian doubles (ECEF).
- Write POI: `4C 00 <index>` + three big-endian doubles + attribute (`1` = flash).
- ECEF ↔ WGS-84 conversion in `Core/GeoMath.cs`.
- Empty slot: `|X|,|Y|,|Z| < 100`.
- No external GPS library and no GPSBabel.

## Build

Requirements:

- Visual Studio 2022 or .NET SDK 6+ with the .NET Framework 4.8 targeting pack;
- Inno Setup 7 for the single-file installer.

Application:

```powershell
dotnet build MiniHomerTool/MiniHomerTool.csproj -c Release -o dist
```

Installer:

1. Put the official .NET 4.8 offline installer (`NDP48-x86-x64-AllOS-ENU.exe`) into `prereq/`.
2. Put the official PL2303 driver (`PL23XX-M_LogoDriver_Setup_*.exe`) into `prereq/PL2303/`.
3. Compile `Installer/single.iss` with `ISCC.exe`.

Large binaries (installers, .NET, driver) are not committed to Git; attach them to GitHub Releases.

## Repository layout

```
MiniHomerTool/        WinForms app
  Core/               serial link, device protocol, ECEF math, GPX
  Map/                tile map, cache, markers
  UI/                 main window, slot editor, theme
Installer/            Inno Setup script; optional legacy C# setup
prereq/               .NET and driver installers (not committed)
dist/                 build output (not committed)
```

## Notes

This is an unofficial project and is not affiliated with Navin, SkyTraq, Prolific, OpenStreetMap
or Esri. Writing POIs to the device flash is done at your own risk — keep a GPX backup of your points.

Map data © OpenStreetMap contributors. Satellite imagery © Esri and its data providers.

## License

Not specified yet. Add a `LICENSE` file before publishing the repository.
