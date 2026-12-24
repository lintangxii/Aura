# Aura

A Windows desktop wallpaper studio built with C#, WebView2 and Three.js. Customize the built-in animated fox and Pip avatar, bring your own media, or animate a model on a timeline.

## 0.4

- Per-display smart idle and lower memory use during pauses
- A 12-app dock with folders, custom icons, running indicators and optional auto-hide
- Quiet sign-in startup from Settings → Desktop
- Opt-in GitHub Releases updates with checksum verification and rollback

- Offline U²-Net image cutouts with ONNX Runtime Web
- Simulated cape and hair attachments with wind, gravity and body collisions
- A native launcher dock with local-only app choices
- Automatic Gaming mode for recognized games, including windowed and background games, with executable additions and exclusions
- Separate fullscreen pause across all displays or just the covered display, plus a manual tray switch
- An on-device workshop and optional loopback catalog with a moderation queue
- Optional Spotify sign-in via PKCE. Register `http://127.0.0.1:43821/aura` and supply the public client ID in Settings. Never commit secrets.

## Run locally

On Windows 11 x64 with the .NET Framework 4.8 compiler and Edge WebView2 Runtime, run `build.cmd` from a writable checkout. Open `Aura.exe` alongside its DLLs and `ui` folder. Start in **Library → Pip · Night Shift → Customize**.

The [user guide](README.txt) covers controls, privacy, supported formats, limitations and credits. Run `Aura.exe --test` for an isolated rendering and desktop attachment check. The test uses a separate temporary profile.

## Release packaging

Build the intended commit with `build.cmd`. From the repository root run
`git archive --format=zip --prefix=Aura/ --add-file=Aura.exe -o ../Aura-0.4.0-Windows.zip HEAD`.
Test the extracted copy with `Aura.exe --test --gaming-test` and
`Aura.exe --check --startup`. For a future release, bump the version in
Updates.cs, ui/app.js and the guides. Use a stable tag such as `v0.4.1`
and attach `Aura-0.4.1-Windows.zip` to its GitHub Release. The updater
requires the asset digest and ignores source-only tags, drafts and previews.

## Source

- `Aura.cs` hosts the editor and desktop surfaces.
- `ui/app.js` manages scenes and Studio.
- `ui/engine.js` and `ui/motion.js` render the wallpaper and widgets.
- `Pip-source.mjs` regenerates the supplied VRM using Three.js 0.180.0.

- `Dock.cs` and `Spotify.cs` implement native integrations.
- `ui/matte.js` and `ui/simulation.js` implement image segmentation and physics.
- `workshop/` is optional. Use Node.js 22+ to run `node workshop/test.mjs`. The built-in local catalog works without Node.

Third-party dependencies and sample assets retain their respective licenses. Do not commit your local media, profile, tokens or workshop data.
