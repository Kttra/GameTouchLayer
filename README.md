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

<details>
<summary>Click to view settings details</summary>

Games are matched by **process name** — the executable's name without `.exe`, case-insensitive (e.g. `P5X` for `P5X.exe`). In the **Games** list, type a name and click **Add** (or press Enter), pick from a dropdown of running apps with a window, or remove entries with **Remove selected** / Delete.

**Defaults (all games)** apply to every game unless it has custom settings:

| Setting | Default | Notes |
|---|---|---|
| Monitor | The game's current monitor (follows it) | Can be the primary monitor or a specific display (e.g. `DISPLAY1`). The overlay must be on the monitor your touchscreen is mapped to (Control Panel > Tablet PC Settings > Setup) — if touch does nothing, check this first. |
| Tap vs. drag distance | 24 px | How far a finger may wander before a tap becomes a drag. |
| Right-click / Scroll gestures | Both off | See [touch behavior](#how-it-works). Right-click hold time: 200-2000 ms, default 500; moving past the drag distance cancels it and starts a drag. |
| Hide mouse cursor over overlay | On | Swaps the system pointer for a blank one while the overlay is up (GameTouchLayer restores it on hide or exit; a killed app restores on next launch). In-game cursors are unaffected. Turn off to see the Windows arrow. |

**Per-game settings:** tick **Use custom settings for this game** to give a game its own monitor, drag distance, gestures and cursor setting. Games without custom settings follow the defaults; removing a game removes its custom settings.

**General options:**

| Option | Default | Notes |
|---|---|---|
| Start with Windows | Off | Per-user startup entry; some handheld "full screen" setups may skip it — launching from your own launcher can be more reliable. |
| Start minimized to the tray | Off | On: the app starts hidden with just the tray icon. Off: a small window appears at launch, which launchers such as Winhanced need in order to detect the app. Closing the window hides it to the tray. |
| Always on top | On | Keeps the GameTouchLayer and Settings windows above games. The overlay, toggle button and label are always on top regardless. |
| Always run as administrator | Off | Turn on if a game runs elevated, or Windows will block the injected input. Restarting requires a UAC prompt, offered on save. |
| Toggle Enabled hotkey | None | Global hotkey for flipping **Enabled** from anywhere. See [Toggle hotkey](#toggle-hotkey) below. |
| Overlay opacity | 0% (invisible) | Raise temporarily to see where the overlay is. 0% keeps a tiny minimum alpha (~0.6%) because Windows won't deliver input to a fully transparent window. |
| Enable toggle button | Top right corner | `Touch: ON/OFF` button in the chosen corner while a game is in front; opacity 10-100%, default 60. Set to `Hidden` to disable. |
| Show active app label | Top right corner | Label such as `GameTouchLayer: P5X` in the chosen corner; box opacity 0-100%, default 10 (text stays solid). Set to `Hidden` to disable. |

*Start with Windows* and *Always run as administrator* need the built `GameTouchLayer.exe`, not `dotnet run`.

#### Toggle hotkey

**Setting it:** click the hotkey box (or focus it and press Space), then press the key or combination you want. A plain key such as `F10` or a letter works, as does anything with Ctrl, Alt, Shift or Win. **Clear** removes it.

While the box says "Press any key...", GameTouchLayer blocks the whole keyboard so Windows shortcuts (such as Win+L) don't fire while you record. Clicking elsewhere cancels without changing the hotkey, and recording stops by itself after 8 seconds. Ctrl+Alt+Del is the one combination that can't be captured.

**Using it:** the hotkey is global, so a key without Ctrl/Alt/Shift is blocked in every other app while GameTouchLayer is running; pick a combination carefully. If Windows rejects it (another app already uses it, or Windows reserves it, as with many Win+key combinations), your previous hotkey stays active and a message says so.

**Notification:** when the hotkey flips Enabled, a small toast ("Touch routing enabled" / "disabled") appears for about a second and a half in the top-right corner of the monitor your cursor is on. It is skipped while the on-screen toggle button is showing, since the button already shows the state, and toggling from the tray menu, the main window or the button never shows it.

**Apply** saves changes without closing the dialog, **Save** saves and closes, **Cancel** closes without applying further changes. Settings persist in `%AppData%\GameTouchLayer\settings.json`; a fresh install starts with `P5X` in the list.

</details>

## Project layout

<details>
<summary>Click to view project layout details</summary>

| File | Purpose |
|---|---|
| `Program.cs` | Entry point (single-instance, admin restart, DPI setup) |
| `GameTouchLayer.csproj` / `GameTouchLayer.slnx` | Project and solution files (.NET 11, WinForms) |
| `Tray/TrayContext.cs` | Tray icon, hotkey, foreground-game polling, overlay show/hide |
| `Tray/MainForm.cs` | Small optional main window (for launchers that need a window) |
| `Tray/DarkMenuRenderer.cs` | Dark styling for the tray menu |
| `Overlay/TouchOverlay.cs` | The invisible touch-catching window |
| `Overlay/GestureEngine.cs` | Turns touches into clicks, drags, right-clicks and scrolls |
| `Overlay/AppLabel.cs` | Optional corner label showing the active app |
| `Overlay/ToggleButton.cs` | Optional on-screen Touch ON/OFF button |
| `Overlay/NotificationTag.cs` | Toast-style pop-up shown when the toggle hotkey switches touch routing |
| `Overlay/CornerLayout.cs` | Places the label, button and toast in a screen corner |
| `Settings/AppSettings.cs` | Settings model + JSON load/save |
| `Settings/GameProfile.cs` | The options that can differ per game |
| `Settings/ScreenCorner.cs` | Corner choices for the label and button (None, TopLeft, ...) |
| `Settings/SettingsForm.cs` | Settings dialog |
| `Settings/ProfileEditor.cs` | Editor for a set of per-game options (used for defaults and per game) |
| `Settings/HotkeyBox.cs` | Box that captures a hotkey |
| `Settings/StartupRegistration.cs` | Start-with-Windows registry entry |
| `Native/Inject.cs` | Mouse input injection (SendInput) |
| `Native/Elevation.cs` | Administrator check and elevated relaunch |
| `Native/CursorHider.cs` | Hides the system pointer while the overlay is up |
| `Native/Hotkey.cs` | Hotkey value and text parsing |
| `Native/HotkeyModifiers.cs` | Ctrl/Alt/Shift/Win flags |
| `Native/HotkeyWindow.cs` | Message-only window that owns the global hotkey |
| `Native/KeyboardHook.cs` | Low-level keyboard hook used while recording a hotkey, so system shortcuts don't fire |
| `Native/NativeMethods.cs` | Win32 interop declarations |

</details>

## Purpose

I created this project to make Persona 5: The Phantom X (P5X) playable on touchscreen devices running Windows. Since the PC version doesn't support touch input properly, this utility bridges the gap by translating touchscreen interactions into mouse input through an invisible overlay. While originally developed for P5X, the project may be useful for other games with similar limitations.

## Demo

Here's a demonstration of the utility running with Persona 5: The Phantom X

<video src="Media/app_demo.mp4" controls width="100%"></video>

The video first demonstrates how touchscreen input behaves with GameTouchLayer disabled, then shows how enabling it allows touchscreen taps to register as regular mouse clicks. It also demonstrates switching between controller and touchscreen input to show that GameTouchLayer does not interfere with the game's focus.