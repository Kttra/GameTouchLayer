# GameTouchLayer

Windows utility that adds better touchscreen support to games/applications through an invisible overlay and touch to mouse input translation.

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
  - **Right-click:** press and hold without moving for about half a second (500 ms by default, adjustable).
  - **Scroll:** drag with two fingers. It uses the mouse wheel in the touch-style direction (fingers down scrolls up), horizontally too.

  Turning a gesture on means the left button press is held back until GameTouchLayer knows what the touch is: a tap is sent when you lift your finger, and a drag starts as soon as you move past the threshold. With right-click on, holding a finger still sends a right click instead of holding the left button down. With only scroll on, a held finger presses after a split second (about 0.12 s) if no second finger joined in.

## Usage

Run the app and it sits in the system tray. Right click the tray icon for:

- **Show:** open the small GameTouchLayer window (you can also double-click the tray icon). Closing that window hides it again; the app keeps running in the tray.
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
- **Right-click** and **Scroll** gestures: both off by default, see above. The right-click hold time (200-2000 ms, default 500) is the right-click threshold: how long a finger has to stay put before it counts as a right click. Moving past the tap vs. drag distance before then cancels it and starts a drag instead.
- **Hide the mouse cursor over the overlay:** on by default. While the overlay is up, the Windows pointer is hidden everywhere, including during and right after a tap. The overlay steps aside while a touch is replayed so the click can reach the game, which would otherwise show its own arrow, so GameTouchLayer swaps the system pointer images for a blank one for as long as the overlay is shown and puts your normal cursors back as soon as it hides or the app exits. If the app is ever killed while the pointer is hidden, the next launch restores it (signing out also does). A cursor image a game draws itself isn't affected. Turn this off if you want to see the Windows arrow while the overlay is up, for example to check where the cursor is.

**Per-game settings:** select a game in the list and tick **Use custom settings for this game** to give it its own monitor, drag distance, gestures (including the right-click hold time) and cursor setting. Games without custom settings follow the defaults. Removing a game also removes its custom settings.

**General:**

- **Start with Windows:** launches GameTouchLayer when you sign in (current user, no admin needed). It only works when running the built `GameTouchLayer.exe`, not through `dotnet run`. This uses the normal per-user startup entry, which some handheld "full screen experience" setups may skip, so launching it from your launcher can be more reliable (see Start minimized below).
- **Start minimized to the tray:** off by default, so the app starts hidden with just the tray icon. Turn it off and a small window opens at launch (Turn touch routing on/off, Settings, Hide to tray, Exit). Launchers like Winhanced may only notice that an app started if it has a window, so turn this off if yours doesn't detect GameTouchLayer. Closing the window just hides it to the tray.
- **Always on top:** on by default. Keeps the GameTouchLayer window (the one that opens when Start minimized is off) and the Settings window above other windows, so they stay in view over a game. Untick it to let other windows cover them like normal windows; the Settings window follows the checkbox right away. The touch overlay, the toggle button and the app label are always on top regardless.
- **Always run as administrator:** off by default. Windows blocks a normal app from sending input to a program running as administrator, so if a game runs elevated, touch will seem to do nothing. With this on, GameTouchLayer restarts itself with administrator rights (you get the usual UAC prompt) and the tray tooltip says "(administrator)". Saving the setting offers to restart right away. If you decline the prompt it keeps running normally. Turning it off takes effect the next time you launch it. Like Start with Windows, it needs the built `GameTouchLayer.exe`, not `dotnet run`. Combined with Start with Windows you'll see the UAC prompt every time you sign in.
- **Toggle Enabled hotkey:** a global hotkey that flips **Enabled** from anywhere, including in a game. Click the box (or focus it and press Space), then press any key or combination, with or without Ctrl/Alt/Shift, including plain keys like `F` and even Tab, Enter or Esc. Click somewhere else to cancel without changing it, or click **Clear** to remove the hotkey. A key with no Ctrl/Alt/Shift is blocked in every other app while GameTouchLayer is running, so a plain `F` means you can't type the letter F anywhere. The Windows key works as a modifier too, but Windows reserves many Win+key combinations for itself, and those will be refused with a tray warning. Default is none. If another app already uses the combination you'll get a warning from the tray icon.
- **Overlay opacity (%):** 0-100, default `0` (invisible). Raise it temporarily to see exactly where the overlay is. Even at 0 the overlay is kept at a tiny minimum alpha (about 0.6%), because Windows stops delivering input to a fully transparent layered window.
- **Enable toggle button:** default is the top right corner (set it to `Hidden` to turn it off). Choose a corner (top left, top right, bottom left or bottom right) and a small `Touch: ON` / `Touch: OFF` button appears there whenever a configured game is in front. Click or tap it to turn touch routing on or off, the same as **Enabled** in the tray menu. It stays visible while routing is off so you can turn it back on, and it doesn't take focus from the game. **Opacity (%)** sets how see-through it is (10-100, default 60). If it shares a corner with the app label below, the label sits above the button.
- **Show active app label:** default is the top right corner (set it to `Hidden` to turn it off). **Box opacity (%)** sets how see-through the black box behind the text is (0-100, default 10, where 0 leaves just the text); the text itself always stays solid. Choose a corner (top left, top right, bottom left or bottom right) and a small label such as `GameTouchLayer: P5X` (the app name plus the game currently being bridged) appears in that corner of the monitor while a configured game is in front (even if touch routing is turned off), which is handy for confirming the app is running and which entry matched. This is for making sure the app is active.

Use **Apply** to put the changes into effect and save them without closing the dialog, **Save** to do the same and close it, or **Cancel** to close without applying anything more (anything already applied stays). They persist across runs in `%AppData%\GameTouchLayer\settings.json`. A fresh install starts with `P5X` in the list.

## Project layout

```
Program.cs                    entry point (single-instance, admin restart, DPI setup)
Tray/TrayContext.cs           tray icon, hotkey, foreground-game polling, overlay show/hide
Tray/MainForm.cs              small optional main window (for launchers that need a window)
Tray/DarkMenuRenderer.cs      dark styling for the tray menu
Overlay/TouchOverlay.cs       the invisible touch-catching window
Overlay/GestureEngine.cs      turns touches into clicks, drags, right-clicks and scrolls
Overlay/AppLabel.cs           optional corner label showing the active app
Overlay/ToggleButton.cs       optional on-screen Touch ON/OFF button
Overlay/CornerLayout.cs       places the label and button in a screen corner
Settings/AppSettings.cs       settings model + JSON load/save
Settings/GameProfile.cs       the options that can differ per game
Settings/ScreenCorner.cs      corner choices for the label and button (None, TopLeft, ...)
Settings/SettingsForm.cs      settings dialog
Settings/ProfileEditor.cs     editor for a set of per-game options (used for defaults and per game)
Settings/HotkeyBox.cs         box that captures a hotkey
Settings/StartupRegistration.cs  start-with-Windows registry entry
Native/Inject.cs              mouse input injection (SendInput)
Native/Elevation.cs           administrator check and elevated relaunch
Native/CursorHider.cs         hides the system pointer while the overlay is up
Native/Hotkey.cs              hotkey value and text parsing
Native/HotkeyModifiers.cs     Ctrl/Alt/Shift/Win flags
Native/HotkeyWindow.cs        message-only window that owns the global hotkey
Native/NativeMethods.cs       Win32 interop declarations
```

## Building

Requires Windows 10 (build 19041) or later and the .NET SDK matching the target framework in `GameTouchLayer.csproj`.

```
build.bat
```

This runs `dotnet run -c Release`.

## Purpose

I created this project to make Persona 5: The Phantom X (P5X) playable on touchscreen devices running Windows. Since the PC version doesn't support touch input properly, this utility bridges the gap by translating touchscreen interactions into mouse input through an invisible overlay. While originally developed for P5X, the project may be useful for other games with similar limitations.

## Demo

Here's a demonstration of the utility running with Persona 5: The Phantom X

<video src="media/app_demo.mp4" controls width="100%"></video>

The video first demonstrates how touchscreen input behaves with GameTouchLayer disabled, then shows how enabling it allows touchscreen taps to register as regular mouse clicks. It also demonstrates switching between controller and touchscreen input to show that GameTouchLayer does not interfere with the game's focus.