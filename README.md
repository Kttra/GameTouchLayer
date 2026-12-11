# GameTouchLayer

Windows utility that adds touchscreen support to games through an invisible overlay and touch to mouse input translation.

Many PC games ignore touch input or handle it badly. GameTouchLayer sits on top of the game, catches your finger taps and drags, and replays them as ordinary left click mouse input, which the game already understands.

## How it works

1. A small tray app polls the foreground window and checks whether it belongs to one of your configured games.
2. While a configured game is in the foreground, a full-screen, invisible overlay is shown over the selected monitor (the one the game is on, by default). It does not take focus away from the game.
3. The overlay receives the raw touch, so the game never sees the touch itself. Windows therefore doesn't also turn it into its own mouse event.
4. Each touch is replayed as real mouse input (move, left button down, left button up)
5. When the game loses focus, the overlay hides again.

Touch behavior:

- **Taps:** the cursor stays pinned at the touch-down point until your finger moves more than 24 pixels (adjustable)
- **Drags:** once past that threshold, the cursor follows your finger with the button held down
- **Mouse:** a real mouse still works. The overlay steps aside when it detects mouse input
- **Single touch:** only one finger is tracked for clicks and drags, and extra fingers are ignored.
- **Optional gestures (off by default):**
  - **Right-click:** press and hold without moving for about half a second.
  - **Scroll:** drag with two fingers. It uses the mouse wheel in the touch-style direction (fingers down scrolls up), horizontally too.

  Turning a gesture on means the left button press is held back until GameTouchLayer knows what the touch is: a tap is sent when you lift your finger, and a drag starts as soon as you move past the threshold. With right-click on, holding a finger still sends a right click instead of holding the left button down. With only scroll on, a held finger presses after a split second (about 0.12 s) if no second finger joined in.

## Usage

Run the app and it sits in the system tray. Right click the tray icon for:

- **Enabled:** turn the overlay on or off without exiting.
- **Settings:** edit the games, defaults, per-game options, and general options.
- **Exit:** quit.

The settings dialog and tray menu use a dark theme. The dialog relies on WinForms' built-in dark mode, which .NET still marks as experimental, so some controls may look slightly off.

### Settings

Games are matched by **process name**, which is the executable's name without `.exe` (for example `P5X` for `P5X.exe`). Matching is case-insensitive. In the **Games** list you can:

- Type a process name and click **Add** (or press Enter).
- Pick from a dropdown of running apps that have a window.
- Remove entries with **Remove selected** or the Delete key.

**Defaults (all games)** apply to every game unless it has its own settings:

- **Monitor:** which monitor the overlay covers. Options are the monitor the game window is currently on (default, follows the game if you move it), the primary monitor, or a specific display such as `DISPLAY1`. The overlay has to sit on the monitor your touchscreen is mapped to, so if touch does nothing, check which display the touchscreen is assigned to in Windows (Control Panel > Tablet PC Settings > Setup) and pick that one.
- **Tap vs. drag distance (px):** how far a finger may wander before a tap becomes a drag. Default 24.
- **Right-click** and **Scroll** gestures: both off by default, see above.
- **Hide the mouse cursor over the overlay:** on by default. Turn it off if you want to see the Windows arrow while the overlay is up, for example to check where the cursor is or if a game relies on the system cursor.

**Per-game settings:** select a game in the list and tick **Use custom settings for this game** to give it its own monitor, drag distance, gestures and cursor setting. Games without custom settings follow the defaults. Removing a game also removes its custom settings.

**General:**

- **Start with Windows:** launches GameTouchLayer when you sign in (current user, no admin needed). It only works when running the built `GameTouchLayer.exe`, not through `dotnet run`.
- **Toggle Enabled hotkey:** a global hotkey that flips **Enabled** from anywhere, including in a game. Click the box and press the combination (a plain key must be an F-key), or click **Clear**. Default is none. If another app already uses the combination you'll get a warning from the tray icon.
- **Overlay opacity (%):** 0-100, default `0` (invisible). Raise it temporarily to see exactly where the overlay is. Even at 0 the overlay is kept at a tiny minimum alpha (about 0.6%), because Windows stops delivering input to a fully transparent layered window.
- **Show active app label:** default `None`. Choose a corner (top left, top right, bottom left or bottom right) and a small label such as `GameTouchLayer: P5X` (the app name plus the game currently being bridged) appears in that corner of the overlay's monitor while the overlay is active, which is handy for confirming the overlay is up and which entry matched. This is for making sure the app is active.

Click **Save** to apply changes immediately. They persist across runs in `%AppData%\GameTouchLayer\settings.json`. A fresh install starts with `P5X` in the list.

## Project layout

```
Program.cs                    entry point (single-instance, DPI setup)
Tray/TrayContext.cs           tray icon, hotkey, foreground-game polling, overlay show/hide
Tray/DarkMenuRenderer.cs      dark styling for the tray menu
Overlay/Overlay.cs            the invisible touch-catching window
Overlay/GestureEngine.cs      turns touches into clicks, drags, right-clicks and scrolls
Overlay/DebugBadge.cs         optional corner label (debug)
Overlay/BadgePosition.cs      corner choices for the label
Settings/AppSettings.cs       settings model + JSON load/save
Settings/GameProfile.cs       the options that can differ per game
Settings/SettingsForm.cs      settings dialog
Settings/ProfileEditor.cs     editor for a set of per-game options (used for defaults and per game)
Settings/HotkeyBox.cs         box that captures a hotkey
Settings/StartupRegistration.cs  start-with-Windows registry entry
Native/Inject.cs              mouse input injection (SendInput)
Native/Hotkey.cs              hotkey parsing and the global-hotkey window
Native/NativeMethods.cs       Win32 interop declarations
```

## Building

Requires Windows 10 (build 19041) or later and the .NET SDK matching the target framework in `GameTouchLayer.csproj`.

```
build.bat
```

This runs `dotnet run -c Release`.

## Limitations

I created this project to make Persona 5: The Phantom X (P5X) playable on touchscreen devices running Windows. Since the PC version doesn't support touch input properly, this utility bridges the gap by translating touchscreen interactions into mouse input through an invisible overlay. While originally developed for P5X, the project may be useful for other games with similar limitations.

- The overlay covers one monitor at a time (the game's monitor by default; selectable in Settings).
- Only one instance runs at a time.
- Windows only.
