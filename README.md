# Aura

## Running in the Windows tray

With a wallpaper running, minimize or close the editor to keep the wallpaper running. Aura keeps the current scene draft in memory and disposes the editor. Double-click the tray icon, choose **Open Aura**, or launch Aura again to reopen it. Use **Exit Aura** in the tray to quit. Save unfinished work before exiting.

For native video wallpapers the editor's WebView2 processes exit after a short shutdown delay. Sign-in restoration briefly uses the editor to read the library before releasing it. Browser-based wallpapers still need WebView2 for playback. Gaming mode pauses wallpaper animation and video while desktop widgets keep updating. An explicit wallpaper pause also pauses widgets. Tray controls and native weather updates work with the editor closed.

## Game profiles and performance

In **Settings → Gaming**, save a profile with the executable name, such as `dota2.exe`, or enter `Mindustry` for the Java game. Automatic detection must be on. Profiles also register new game names. Exclusions override profiles. Aura follows one game at a time and scans for another when it exits.

| Profile | Wallpaper | Widgets |
| --- | --- | --- |
| Adaptive widgets (default) | Paused | System and media refresh every three seconds. Visualizers run at up to 10 Hz. |
| Live widgets | Paused | CPU, RAM and media refresh every second. GPU refreshes every three seconds. |
| Freeze everything | Paused | Hold the last reading |
| Keep playing | Playing even under fullscreen or smart idle | Normal refresh |

Manual Gaming mode takes priority and uses adaptive widgets. An explicit wallpaper pause always wins. Smart idle suspends covered displays outside Gaming mode. On supported video scenes, matching displays share text layout, system readings and simultaneous weather requests. Text is drawn at each monitor's own resolution. The Rust engine checks the default GPU for H.264 decode capability before trying an alternate hardware adapter. Windows Media Foundation chooses the actual decoder for the file.

Open **Settings → Performance** to see total CPU capacity used, private memory and GPU 3D and video decode engine usage for Aura and its WebView2 processes. The dashboard samples every two seconds while visible. Display FPS counts wallpaper frames, excluding widget redraws and game frames. Missing counters show a dash. GPU engines can overlap.

When two screens share a native video, Aura can reuse a converted frame if the buffer dimensions and crop match. Each screen keeps its own presentation surface so pausing one display leaves the other running.

Windows automatically uses the [Rust renderer](native/README.md) for supported video wallpapers. Each display can independently use the WebView2 player for other scenes or when native playback fails. The editor still uses WebView2. Start with `Aura.exe --legacy` to force compatibility playback.

A Three.js wallpaper studio for Windows and KDE Plasma 6. Customize the built-in animated fox and Pip avatar, bring your own media, or animate a model on a timeline.

## Windows 0.4.9 development build

For the current stable version (0.4.8), download [Aura Setup](https://github.com/lintangxii/Aura/releases/download/v0.4.8/Aura-0.4.8-Setup.exe) for a per-user installation with a Start menu shortcut, or extract the [Windows ZIP](https://github.com/lintangxii/Aura/releases/download/v0.4.8/Aura-0.4.8-Windows.zip). Exit Aura before installing. Uninstall through Windows Settings → Apps → Installed apps. The uninstaller leaves your profile and library intact.

Settings → Desktop → Check startup shows the registered launcher. Windows can separately disable startup apps. Automatic updates are opt-in. Interrupted downloads retry at the next automatic check or launch. The launcher checks staged files before use and can download a damaged update again. To replace an older launcher, install Setup or extract the full ZIP.

## Windows startup (0.4.4)

Extract the ZIP to a permanent folder and open Aura.exe once in each Windows account. New profiles start automatically at sign-in and restore active wallpapers in the tray. Use **Settings → Desktop → Start Aura when I sign in to Windows** to change this. Existing profiles keep their setting. If Windows disabled Aura, enable it under **Settings → Apps → Startup** in Windows.

## Apply to all screens on Windows (0.4.3)

Choose **All screens** in the display picker and click **Apply to all**, or use **Apply to all screens** on Home while a wallpaper is running. Aura copies the current scene and its settings to each connected display and stops playlist rotation on those displays. You can still change or pause each display independently.

## Video playback on Windows (0.4.2)

In Settings, Aura shares a decoder for the same muted library video at matching playback speeds. The larger display supplies the frames. Turn sharing off for independent playback. Fit video resolution is on by default. The optional 30 FPS setting reduces the encoded frame rate at normal playback speed.

Windows prepares playback copies locally on first use. Studio keeps the original. Unsupported conversions and files over 256 MiB use the original resolution and frame rate. Clear video cache removes generated copies while preserving library assets. With Save memory enabled, Gaming mode releases paused decoders after 2.5 seconds and keeps a still frame until playback resumes.

## 0.4 for Windows

- Per-display smart idle and lower memory use during pauses
- A 12-app dock with folders, custom icons, running indicators and optional auto-hide
- Automatic sign-in startup for new Windows profiles
- Opt-in GitHub Releases updates with checksum verification and rollback

- Offline U²-Net image cutouts with ONNX Runtime Web
- Simulated cape and hair attachments with wind, gravity and body collisions
- A native launcher dock with local-only app choices
- Automatic Gaming mode for recognized games, including windowed and background games, with executable additions and exclusions
- Separate fullscreen pause across all displays or just the covered display, plus a manual tray switch
- An on-device workshop and optional loopback catalog with a moderation queue
- Optional Spotify sign-in via PKCE. Register `http://127.0.0.1:43821/aura` and supply the public client ID in Settings. Never commit secrets.

## Character lighting

In **Studio → Camera**, choose **Studio** shading for cel shadows, hair highlights and dark edges on standard glTF materials. **Classic** restores the original material lighting. Studio is the default for scenes without a saved shading choice. Custom avatar shaders keep their own shading.

Set **Ink outline** from 0 to 3 px in Studio shading. The default 1 px stroke follows silhouettes and overlapping surfaces. Set it to 0 to skip the extra rendering pass.

Enable **Match background light** to blend the key, fill and rim lights with the visible background. Start at 40% for a subtle tint. The strength slider also controls how much background brightness affects the model. Video colors update gradually. Set strength to zero to return to manual lighting.

## Ubuntu with KDE Plasma 6

The Plasma wallpaper uses Qt WebEngine and runs on Wayland. The development environment uses Ubuntu 26.04, Plasma 6.6 and Qt 6.10. Install `qml6-module-qtwebengine` and `kpackagetool6` if missing.

1. Run `./build-plasma.sh --install` as your desktop user. Run without arguments to build only.
2. Right-click the desktop, open **Desktop and Wallpaper**, choose **Aura** as the wallpaper type and click **Apply**.
3. Right-click the desktop again and choose **Open Aura Studio**. Choose a scene in Library, customize it and click **Apply wallpaper**. Close Studio to leave the wallpaper running.
4. Pause or resume from Home. Select another wallpaper type in Plasma to stop Aura. To uninstall after switching, run `kpackagetool6 --type Plasma/Wallpaper --remove local.aura.wallpaper`.

Each display uses a separate local WebEngine profile. The Plasma version supports local scenes, the timeline and playlists. Windows game and fullscreen detection, tray controls, desktop cursor tracking, system audio and media integration, the launcher dock and Spotify are unavailable. Remote content is disabled for local pages. Package downloads and video codec support have not been verified.

## Windows

On Windows 11 x64 with the .NET Framework 4.8 compiler and Edge WebView2 Runtime, install x64 Rust and run `build.cmd` from a writable checkout. Without Cargo, the build produces the host only. Run `./build-rust.ps1 -Test` to verify native and mixed-display playback. Open `Aura.exe` alongside its DLLs and `ui` folder. Start in **Library → Pip · Night Shift → Customize**.

The [user guide](README.txt) covers controls, privacy, supported formats, limitations and credits. Run `Aura.exe --test` for an isolated rendering and desktop attachment check. The test uses a separate temporary profile.

## Release packaging

From a clean Windows checkout with PowerShell 7 and Node installed, run
`pwsh -File tools/release.ps1 -TestInstall` on a test account without an existing Setup installation.
The script packages the Git index, verifies the pinned Inno Setup compiler package or accepts
`-Compiler <path-to-ISCC.exe>`, runs app tests, and compares installed files before uninstalling.
Omit `-TestInstall` to skip installation. The verified build directory contains the ZIP,
Setup and SHA256SUMS.txt. Publish these files together with a stable tag such as `v0.4.9`.
Only the versioned Windows ZIP is used by the updater. Verify its GitHub digest against SHA256SUMS.txt.

## Source

- `Aura.cs` hosts the editor and desktop surfaces.
- `ui/app.js` manages scenes and Studio.
- `ui/engine.js` and `ui/motion.js` render the wallpaper and widgets.
- `Pip-source.mjs` regenerates the supplied VRM using Three.js 0.180.0.

- `Dock.cs` and `Spotify.cs` implement native integrations.
- `ui/matte.js` and `ui/simulation.js` implement image segmentation and physics.
- `workshop/` is optional. Use Node.js 22+ to run `node workshop/test.mjs`. The built-in local catalog works without Node.

Third-party dependencies and sample assets retain their respective licenses. Do not commit your local media, profile, tokens or workshop data.
