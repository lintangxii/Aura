AURA   /   0.4.9   •   Windows x64 preview

Exit Aura. Run Setup for this account, or extract the ZIP and keep Aura.exe,
Aura.exe.config, the DLLs and ui folder together. Remove Setup installations
in Windows Settings → Apps → Installed apps. Your library stays on this PC.
Settings → Desktop → Check startup reports the registered launcher path.
Requires .NET Framework 4.8, Edge WebView2 Runtime and WebGL 2 for 3D.
The build is unsigned. No administrator privileges or online account needed.

FIRST SCENE
Open Library → Pip · Night Shift → Customize. Move the pointer across Pip's
face, change Wind under Animation and try a background below the preview.
For skeletal animation, choose Forest Scout and try Survey, Walk or Run.
Drag a model to position it. Scroll over it to resize. Choose Preview to
inspect the scene, then click or press Esc to return.

Name your scene and Save. Saving an existing scene updates it. Use Library →
Save a copy before editing to preserve the original. Save before switching
pages. There is no undo or autosave. Apply wallpaper does not save a library
entry. Pick each display separately and apply a scene to it. To pause or
stop a particular display, select it in Settings. With a wallpaper running, minimize or close the
editor to release it and keep your wallpapers running. Double-click the
tray icon or launch Aura again to restore the editor. Pause and stop
actions in the tray affect all monitors. Save before choosing Exit Aura
from the tray. Unsaved edits stay in memory only until you quit.

IMPORT
Drop one file onto the window or choose Import. Formats include self-contained
GLB/glTF 2.0, VRM, FBX with embedded media, and OBJ geometry. Export without
Draco, Meshopt, KTX2 or external texture files. FBX material conversion varies
by exporter. Avatar expressions, tracking and spring physics require a
compatible VRM rig. One 3D model, one overlay image and one background per
scene. GIF, PNG, JPEG, WebP, MP4 and WebM are supported as backgrounds.
Codec support depends on WebView2. Animated GIF timing is browser-controlled.

STUDIO
• Model controls transformations, color tint, metal and roughness overrides.
• Animation plays one embedded clip at a time. Presets also move static models.
  Avatar tracking uses the mouse. No camera or microphone is involved.
• Timeline loops the model transform, lighting intensity, camera zoom and pan.
  Scrub to a time, change Model or Camera controls and select Set keyframe.
  Repeat at a different time. Play timeline interpolates between poses.
  Add matching first and last poses for a seamless loop.
• Background includes the library collection name, fit and color adjustments.
• Layers accepts a PNG, JPEG or WebP. Pick a solid key color and increase
  tolerance to remove it. Transparent PNG files need no color removal.
• Effects includes fog, snow, rain, storms, petals and fireflies. Choose
  24, 30 or 60 FPS and whether to pause under a fullscreen app.
  Aura checks the foreground window and the window at the center of each
  display so a visible fullscreen game can keep wallpapers paused when
  focus moves to another monitor. An overlay covering the center of an
  unfocused game can interfere with detection. Use Gaming mode in that case.
  Settings defaults to pausing eligible scenes on all displays. Choose
  Pause covered display to keep other screens running.
• Settings → Gaming pauses wallpaper playback and the preview
  while a recognized game is running, even when minimized or in the
  background. This is on by default and independent of fullscreen rules.
  Playback resumes within a few seconds of the last game exiting unless
  a manual or fullscreen pause still applies. A manual Gaming mode pause
  stays on until you turn it off or exit Aura.
  Under Game profiles, enter a process name such as dota2.exe or Mindustry.
  Adaptive widgets (default) pause video and sample system readings every
  three seconds. Live widgets refresh CPU and RAM every second. Freeze
  everything holds the last widget values. Keep playing overrides fullscreen
  and smart idle. Manual Gaming mode selects adaptive widgets. An explicit
  wallpaper pause always freezes playback and widgets.
  Settings → Performance shows Aura and WebView2 CPU, private memory, GPU
  engine usage and per-screen wallpaper FPS. The dashboard updates every
  two seconds while visible. A dash means a reading is unavailable.
  Home and Settings show the detected game.
  Aura checks the current Windows session locally every two seconds.
  It uses known executable names, Windows GameConfigStore entries,
  and window titles for Java editions of Minecraft and Mindustry.
  For a missed game, enter its executable name from Task Manager → Details
  under Game exceptions and additions. To ignore one, prefix it with a
  hyphen, for example MyRacer.exe, -OtherGame.exe. Leave the field to save.
  Use the game executable, since a launcher may stay running after a game
  closes. Adding javaw.exe explicitly includes every app using that name.
  Rules stay in your local Aura settings. Detection never launches games.
• Studio → Camera offers Studio and Classic shading. Studio uses a
  depth-based ink outline. Set Ink outline to 0 px to skip that extra
  render pass. Match background light blends the backdrop into the lights
  on the model. A strength of 0 skips backdrop sampling.
• Camera includes mouse parallax, a local time brightness cycle, a soft
  contact shadow, outline glow and light tint sampled when loading a scene.
• Widgets are part of the wallpaper. Drag in Studio, then adjust size or
  opacity. Only the separate Launcher dock accepts desktop clicks. Use Studio to edit notes
  and operate the current Windows media session, including compatible
  Spotify sessions. GPU readings are an estimate based on 3D engine counters
  and may be absent. Music shows the track title and artist when available.
• Audio reactivity and Visualizer use the default output's peak level.
  No audio recording. A muted video is the default. Raising its volume
  may require a playback gesture depending on the installed runtime.

PERFORMANCE AND STARTUP
Settings → Performance defaults to smart idle and memory saving. When windows
cover a display's working area, that wallpaper pauses. Tiled windows count.
Transparent, layered and tool windows are skipped. Coverage is estimated
from window bounds. After a longer pause Aura releases cached 3D resources
and requests a lower WebView2 memory budget until playback resumes.
The scene stays loaded, so the amount freed varies with the scene.

Open Aura once from its permanent folder in each Windows account. New profiles
start automatically at sign-in. Existing profiles keep their setting. Change
Start Aura when I sign in to Windows under Settings → Desktop. If Windows
disabled Aura, use Windows Settings → Apps → Startup to allow it again.
Double-click the tray icon to open the editor. Stopped displays stay off.

LIBRARY AND SETTINGS
Search by title, filter by media or collection, adjust thumbnail sizes and
mark favorites. Themes opens saved scenes with their widgets. Settings has
a separate playlist for each screen. Check scenes in playback order, set
the interval and start rotation. Manually applying a scene stops rotation on
that monitor. Optional sign-in launch uses the AuraWall value in the current
user's Windows Run key. Open Aura again after moving the folder to update the path.
Reapply after changing your display arrangement or restarting Explorer.

UPDATES
Settings → Updates can check GitHub Releases now or automatically once a day.
Automatic installation is opt-in. Private releases need a fine-grained
GitHub token with read-only Contents access to lintangxii/Aura. Enter it
only in the native GitHub access dialog. Save a blank field to remove it.
The token is encrypted for the current Windows account.
With automatic updates enabled, interrupted downloads retry on the next
launch or automatic check. Use Check now to retry manually. Install the
full 0.4.9 package to upgrade the launcher that checks staged files.
Aura verifies the Windows ZIP against GitHub's SHA-256 asset digest, stages
the next version in %LOCALAPPDATA%\AuraWall\Updates and switches when you
next launch Aura. Trust only releases from the repository owner. The build
is unsigned. Use the original version option to roll back, or run the
original Aura.exe --skip-update if a new version fails to open.

PRIVACY AND SHARING
Discover is a local gallery. Use Library → Export .aura and Discover →
Import .aura to exchange scenes. Only import trusted packages. Share only
assets you have permission to distribute. Packages include your models,
images and videos, filenames and scene settings. Exports omit note text,
weather city, launcher choices and cached weather. Imports disable audio response, sound,
music, visualizer and weather until enabled again.
Weather is optional. Updating a city sends the city to Open-Meteo geocoding
and coordinates to Open-Meteo weather. Saved weather widgets refresh when
loaded and every 30 minutes. Data from Open-Meteo, https://open-meteo.com/
and GeoNames, https://www.geonames.org/ under CC BY 4.0.
The local profile at %LOCALAPPDATA%\AuraWall\Profile includes previous
Aura scenes. Removing a library entry does not purge imported media.
Export valuable scenes before resetting the profile. Library thumbnail
storage is limited by the browser's local storage quota.

NEW IN 0.3
• Physics adds a cape and hair ribbons to an upright model. Use Pip as a
  starting point. Adjust attachment height, size, damping and wind. These
  are procedural meshes with simple body collision shapes. Clipping may
  occur. Existing VRM spring chains are still supported separately.
• Layers → Add image → AI cutout runs a local U²-Net model on a still
  image. Restore original before saving to undo. Background → Lift subject
  makes a cutout of an imported image over Midnight Bloom. Results vary
  with contrast and subject boundaries. Output is capped at 4096 px.
• Widgets → Launcher → Edit launcher dock supports 12 local apps.
  Drop .exe files or direct .lnk shortcuts without arguments in the editor.
  Reorder with Up and Down. Give apps the same folder name to group them,
  choose .ico or .png icons, or insert a separator before a slot. Save.
  A mint line marks a matching process name. Hover to magnify icons.
  Optional auto-hide reveals the dock near its saved position.
  Drag the preview to move the dock. Apply and focus the desktop to see
  native buttons. They hide when you focus another app. The dock skips
  duplicates and missing files. If no valid apps remain, it falls back
  to Notepad and Calculator. Choices are local at
  %LOCALAPPDATA%\AuraWall\launchers.txt and never exported.
• Library → Submit locally stores a snapshot in Discover for local review.
  Open to inspect or Approve to list it. Unlist moves it back to review.
  No internet or extra install is needed. For a separate local catalog,
  start workshop/start.cmd with Node.js 22+ and select Discover → Browse.
  This enables Library → Send to local server. In the workshop folder run
  node server.mjs queue and node server.mjs approve ID to review and list
  submissions. The server listens on 127.0.0.1:43822 only. Stop with Ctrl+C.
  Packages in workshop/workshop-data are accessible to local processes.
• Spotify is optional. Register a Spotify developer app with redirect URI
  http://127.0.0.1:43821/aura and enable the Web API. Enter only its public
  client ID in Settings, select Connect Spotify and sign in via your browser.
  Add Music in Widgets to see track information and control an active player.
  Spotify account access and playback restrictions apply. A Premium account
  may be required. The public ID is remembered. OAuth tokens live in memory
  during this session. Disconnect to return to Windows media controls.
  https://developer.spotify.com/dashboard

LIMITS
No public hosting, arbitrary garment rigging, mesh self-collision, custom
shader editor or general modeling tools. The desktop host
depends on Windows Explorer's internal wallpaper layer.

WINDOWS PLAYBACK
Aura picks Rust for supported muted cover videos and switches to WebView2
for other scenes or decoder failures. The choice is per display. To force
the compatibility player for a session, start Aura.exe --legacy.

BUILD AND TEST
Aura.cs is the native host. ui/app.js, engine.js and motion.js are the UI,
render loop and model/widget code. Run build.cmd in a writable development
directory on Windows 11 with the .NET Framework compiler and x64 Rust. If Windows blocks
compilation under Documents, copy the folder to a temporary build directory.
Aura.exe --check checks normal startup using a temporary profile.
Aura.exe --check --startup checks quiet tray launch and display restoration.
Aura.exe --test --gaming-test compares Classic, Studio and 1 px ink
on the same animated scene, then checks fullscreen pause and recovery.
See %TEMP%\AuraTestView\performance.txt for CPU and render frame counts
and GPU measurements where available. This does not measure game FPS.
Aura.exe --test uses a separate profile. It runs editor regression
checks, including a silent MP4, image thumbnails, malformed package input,
widget placement, timeline playback, search, favorites and preview state.
The integration pass renders sample scenes, checks
imports, tests up to two offscreen desktop windows, and exits. Diagnostics
are under %TEMP%\AuraTestView. The optional FBX test runs if a local test
fixture named bunny.fbx is present under ui. It is not distributed.
A successful run ends pass.txt with "complete". Failures write error.txt
and return a nonzero exit code. Run node workshop/test.mjs separately
for the local moderation, upload validation and download checks.

CREDITS
U²-Net small model by Qin et al. from https://github.com/danielgatis/rembg/releases/tag/v0.0.0
https://github.com/xuebinqin/U-2-Net (U2NET-license.txt)
ONNX Runtime Web 1.20.1 (ONNX-license.txt and ONNX-notices.txt)
Three.js r180 (Three-LICENSE.txt), fflate (fflate-license.txt), pixiv
three-vrm 3.4.2 (VRM-LICENSE.txt), NAudio 1.10.0 (audio-license.txt),
WebView2 SDK 1.0.2903.40 (LICENSE.txt, NOTICE.txt).
Fox by PixelMannen, animation by tomkranis, conversion by @AsoboStudio and
@scurest. See Fox.md and https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/Fox
Pip is an original robot avatar for Aura. Backgrounds generated for Aura
with OpenAI image generation.
