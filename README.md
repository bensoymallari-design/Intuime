# Intuime

Intuime is a Windows desktop app for building touchscreen experiences. You design scenes on a canvas, drop in text, pictures, video, buttons, and hotspots, then wire what happens when someone taps, waits, or presses a key. Press Play and the same file runs as a kiosk.

It follows the same workflow as [Intuiface](https://www.intuiface.com/): a visual composer and a player. Intuime is its own app. It is not affiliated with Intuiface and does not open Intuiface project files.

The gallery sample opens on first launch. Tap through it with Preview, or press Play for full screen.

Use File, Import PowerPoint, or drop a `.ppt` or `.pptx` file on the canvas. Intuime turns the slides into pictures. Place your own buttons and set them to Next slide or Previous slide. Left and Right also move slides when those keys are free.

Save the project, then open Settings, Startup and play. Turn on Start Intuime when this computer starts, and Then play the saved project. After the computer starts, Intuime opens that saved file and plays it full screen. Esc returns to the composer.

To keep the slides on the extended screen, put the PowerPoint on a scene set to Extended screen, and put buttons on the main screen. On each button, add Next slide or Previous slide and choose that PowerPoint.

## What you can build

- Scenes at any resolution, including 1920×1080 and portrait 1080×1920
- Text, images, rectangles, ellipses, buttons, invisible hotspots, clocks, web links, video, audio, data lists, counters, and PowerPoint presentations
- Drag, resize, snap, zoom, layers, lock, hide, align, undo, copy, and paste
- Triggers: tap, double-tap, press, release, scene enter, scene leave, timer, and key
- Actions: change scene, show or hide, set text, move and resize with a duration, set variables, play media, open a web page, wait, restart, or exit
- `{{variables}}` in text, including `{{time}}` and `{{date}}`
- A data list that writes the tapped row into a variable, and a counter with a min and max
- Save a portable `.intuime` project. Images and media are copied into an `assets` folder beside the file

## Install on Windows

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) if `dotnet` is not already on your PATH. The script below can install it with winget.
2. In this folder, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\install-windows.ps1
```

3. Double-click `publish\Intuime-Setup.exe`.

That installer puts Intuime on the Start menu and the desktop. The icon is the orange Intuime mark, on the setup file, on `Intuime.exe`, and on the shortcuts. The installed app does not need the SDK. Video and audio are included through LibVLC (LGPL). See `THIRD-PARTY-NOTICES.txt`.

The script also leaves the unpacked app at `publish\win-x64\Intuime.exe` if you want to copy that folder without running the installer. The first run installs Inno Setup 6 when it is missing, because that is what builds the setup exe.

To work on the source instead of publishing:

```powershell
dotnet run --project src/Intuime
```

## Player keys

| Key | Action |
| --- | --- |
| Esc | Leave the player and return to the composer |
| F11 | Full screen |
| Left / Right | Previous / next scene in the gallery sample. On a scene with a PowerPoint, and no Left or Right key action, they move to the previous or next slide |

In the composer, F5 previews in a window and Shift+F5 presents full screen. Ctrl+S saves, Ctrl+Z undoes, and Ctrl+mouse wheel zooms.

## Project file

A project is a JSON file with the extension `.intuime`. Keep the `assets` folder next to it. Open it from File, or pass the folder around on a USB stick.

## Tests

```powershell
dotnet test Intuime.sln
dotnet run --project src/Intuime -- --self-check
```
