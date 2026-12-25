# Experimental Windows video renderer

Build from the repository root with a Windows x64 Rust toolchain, the .NET Framework 4.8 compiler, WebView2 Runtime and Media Foundation installed.

```powershell
.\build-rust.ps1 -Test
.\Aura.exe --rust-video
```

Exit other copies of Aura before launching the preview. The flag uses the normal local library and settings. It skips automatic update checks and leaves the existing launcher registration alone at startup. Changes you explicitly make in the editor still affect your profile. Launch without the flag to use the regular engine. The normal Windows ZIP release workflow does not include this experimental DLL.

## Scope

- The Rust DLL runs inside Aura. Media Foundation decodes one muted video at normal speed. Direct3D 11 presents the same frame to independent DirectComposition swap chains, cropping to cover each display and letting Windows upscale smaller frames.
- A transparent WebView2 layer keeps the existing widgets and effects. The editor, game detection, monitor selection and idle policy stay in the Windows host.
- The first eligible shared library video uses the native player. Keep sharing enabled. The browser handles unrelated videos, files over 256 MiB, custom playback speeds, audio, unsupported filters, models, image layers, parallax and unsupported codecs. The existing resolution and frame-rate preferences apply before native playback.
- The host writes a private temporary playback copy from the library blob and removes it when the final output detaches. An abnormal process exit can leave a temporary copy behind.
- The host stops the video timer when all outputs sleep. With memory saving enabled, it releases the decoder after 2.5 seconds, keeps the last displayed frame, then reopens and seeks on wake. Native initialization or playback failure falls back to WebView2.
- Only the WinForms UI thread may call the DLL. Each native output owns a composition target and two visuals. The host releases the WebView2 controller before detaching the native output.

## Checks

`build-rust.ps1 -Test` runs the crop tests and a hidden integration test on up to two displays using the bundled synthetic video. It checks frame counters, transparent widget pixels, independent pause, Gaming mode, resume and fallback on a speed change. The standard `--test --gaming-test` suite covers the original renderer separately.

## Desktop benchmark

Two 16:9 outputs at 2560×1440 and 1920×1080, one 1080p video at approximately 30 FPS, three widgets per screen. Compared with commit `c7d3637` using offscreen wallpaper windows and the same profile snapshot. Six active samples per renderer, about 14 seconds each, in two passes with reversed order. Five paused samples per renderer included a separate continuous 30-second manual Gaming mode check. No game FPS is implied.

| Median | 0.4.5 | Rust preview |
| --- | ---: | ---: |
| Total CPU share | 1.58% | 1.56% |
| GPU 3D engine | 1.54% | 1.39% |
| GPU video decode | 1.49% | 1.23% |
| Private memory | 466 MiB | 448 MiB |
| Summed working sets | 548 MiB | 548 MiB |
| Frames/s per output | 30.02 | 29.69 |
| Paused CPU | 0.13% | 0.12% |
| Paused private memory | 410 MiB | 409 MiB |

CPU and memory include Aura and its WebView2 processes. CPU varied by pass. GPU values are Windows per-engine counters and should not be added together. Frame counts use browser playback and mirror counters or native swap chain submissions. These are different counters, not a measurement of physical scanout. Keep the renderer opt-in until more hardware, refresh rates and video formats have been tested.
