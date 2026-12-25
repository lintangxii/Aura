# Windows video renderer

Build from the repository root with a Windows x64 Rust toolchain, the .NET Framework 4.8 compiler, WebView2 Runtime and Media Foundation installed.

```powershell
.\build-rust.ps1 -Test
.\Aura.exe
```

Rust is selected automatically for supported wallpaper videos. The editor, startup registration and updates work as usual. The Windows ZIP and installer include `aura_video.dll`. If the DLL is missing or cannot start, Aura uses WebView2. Launch with `--legacy` to force that player for the whole session.

## Scope

- WebView2 runs the editor and owns the local asset library. It supplies the selected video and widget settings over a shared buffer and a small scene message. A native wallpaper window has no browser control or HTML overlay. Other displays can use the WebView2 player at the same time.
- Media Foundation decodes muted, normal-speed cover videos. Matching screens share a decoder unless video sharing is disabled. Separate videos can run independently. Direct3D 11 submits frames to per-display DirectComposition swap chains. The existing video scaling and 30 FPS conversion preferences apply before transfer.
- Rust uses Direct2D and DirectWrite to draw Clock, Analog, Calendar, System, Notes, Music, Visualizer and Weather. Each widget has a small transparent composition surface. Displays share up to 16 text layouts keyed by label and font-relative bounds. Each display draws glyphs at its own resolution. The host combines simultaneous Open-Meteo requests for the same city. The interactive launcher remains a native Windows dock.
- Rust handles muted cover videos up to 256 MiB at normal speed with supported Windows Media Foundation codecs. Other scenes, including audio playback, custom speed, filters, animation timelines, layers, models and rotating playlists, use the existing player. If a decoder fails, Aura switches only displays using that source. Reapplying a compatible scene retries native playback.
- The host creates a temporary video copy and removes it when its last output detaches. An abnormal exit can leave a copy behind. Only the UI thread calls the DLL.
- When all displays sleep, the video timer stops. With memory saving enabled the decoder is released after 2.5 seconds. Aura asks DXGI to trim unused allocations when all native outputs are paused. The last frame stays onscreen until playback resumes.
- When the Windows default adapter lacks an H.264 decoder profile, Aura probes alternate hardware adapters. Media Foundation can still use software decoding. If no alternative works, Aura tries the default device and retains the WebView2 fallback.

## 0.4.9 performance check

Two instrumented Windows builds played one shared video on 2560×1440 and 1920×1080 screens with the editor unloaded. Each run included 30 seconds of playback and about 101 seconds with Mindustry 160.9 running Fortress in the background. CPU is a percentage of total machine capacity. GPU columns are Windows engine counters for Aura. Memory is private allocation at the end of each sample.

| Build and mode | CPU | GPU 3D | GPU decode | MiB | Wallpaper FPS per screen |
| --- | ---: | ---: | ---: | ---: | ---: |
| 0.4.8 playback | 0.264% | 1.010% | 1.238% | 170.4 | 29.72 |
| 0.4.9 playback | 0.264% | 0.714% | 1.252% | 175.7 | 29.71 |
| 0.4.8 gaming | 0.048% | 0.016% | 0% | 124.8 | 0 |
| 0.4.9 gaming, adaptive | 0.033% | 0.006% | 0% | 123.3 | 0 |

The System widget redrew 90 times per display in 0.4.8 and 32 times in adaptive mode. Calendar and Weather repainted on request. Both displays resumed after the game exited. These single-machine samples vary with background activity and driver state.

## Checks

`build-rust.ps1 -Test` checks cover cropping and reads back synthetic GPU pixels to verify foreground, transparency and rounded corners. A hidden integration test on up to two displays checks native windows without browser controls, independent pause, Gaming mode, resume and a scene reload with all eight widget types. It also switches between engines and forces a decoder error. The package checks include explicit compatibility playback and the standard `--test --gaming-test` suite.

## Two-display comparison with 0.4.5

Hidden test windows at 2560×1440 and 1920×1080 used the same saved 1080p video and three widgets per display. Two passes reversed the order of the renderers. Each version had six active samples of about 14 seconds and two manual Gaming mode samples of about 9 seconds. Automatic game detection and window coverage were isolated so unrelated activity could not pause either run.

| Median | 0.4.5 | Native video and widgets |
| --- | ---: | ---: |
| Total CPU share | 1.85% | 0.60% |
| GPU 3D engine | 1.57% | 0.99% |
| GPU video decode | 1.24% | 1.20% |
| Private memory | 457 MiB | 316 MiB |
| Summed working sets | 536 MiB | 332 MiB |
| 1440p frames/s | 29.98 | 29.72 |
| 1080p frames/s | 30.00 | 29.72 |
| Gaming mode CPU | 0.79% | 0.58% |
| Gaming mode private memory | 447 MiB | 293 MiB |

CPU and memory include Aura and its WebView2 processes. CPU ranged from 1.48–3.28% for 0.4.5 and 0.54–0.79% for the native renderer. Summed working sets can count shared pages multiple times. Windows GPU engine counters overlap and should be read separately. Frame rates use browser playback and mirror counters or native swap chain submissions. Both displays stopped advancing in Gaming mode and resumed afterward. These measurements exclude physical scanout and game FPS. Results may vary with hardware and foreground activity.
