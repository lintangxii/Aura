# Aura

A Windows desktop wallpaper studio built with C#, WebView2 and Three.js. Customize the built-in animated fox and Pip avatar, bring your own media, or animate a model on a timeline.

## Run locally

On Windows 11 x64 with the .NET Framework 4.8 compiler and Edge WebView2 Runtime, run `build.cmd` from a writable checkout. Open `Aura.exe` alongside its DLLs and `ui` folder. Start in **Library → Pip · Night Shift → Customize**.

The [user guide](README.txt) covers controls, privacy, supported formats, limitations and credits. Run `Aura.exe --test` for an isolated rendering and desktop attachment check. The test uses a separate temporary profile.

## Source

- `Aura.cs` hosts the editor and desktop surfaces.
- `ui/app.js` manages scenes and Studio.
- `ui/engine.js` and `ui/motion.js` render the wallpaper and widgets.
- `Pip-source.mjs` regenerates the supplied VRM using Three.js 0.180.0.

Third-party dependencies and sample assets retain their respective licenses. Do not commit your local media, profile, tokens or workshop data.
