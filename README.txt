AURA   /   0.2   •   Windows x64 preview

Run Aura.exe from the extracted Aura folder. Keep the DLLs and ui folder with it.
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
stop a particular display, select it in Settings. Minimize Aura to keep
wallpapers running. Double-click the tray icon to restore Aura. Its pause
and stop actions affect all monitors. Closing the main window exits Aura.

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
• Camera includes mouse parallax, a local time brightness cycle, a soft
  contact shadow, outline glow and light tint sampled when loading a scene.
• Widgets are part of the wallpaper. Drag in Studio, then adjust size or
  opacity. Desktop clicks go through to Windows. Use Studio to edit notes
  and operate the current Windows media session, including compatible
  Spotify sessions. GPU readings are an estimate based on 3D engine counters
  and may be absent. Music shows the track title and artist when available.
• Audio reactivity and Visualizer use the default output's peak level.
  No audio recording. A muted video is the default. Raising its volume
  may require a playback gesture depending on the installed runtime.

LIBRARY AND SETTINGS
Search by title, filter by media or collection, adjust thumbnail sizes and
mark favorites. Themes opens saved scenes with their widgets. Settings has
a separate playlist for each screen. Check scenes in playback order, set
the interval and start rotation. Manually applying a scene stops rotation on
that monitor. Optional sign-in launch uses the AuraWall value in the current
user's Windows Run key. Disable the option before moving the executable.
Reapply after changing your display arrangement or restarting Explorer.

PRIVACY AND SHARING
Discover is a local gallery. Use Library → Export .aura and Discover →
Import .aura to exchange scenes. Only import trusted packages. Share only
assets you have permission to distribute. Packages include your models,
images and videos, filenames and scene settings. Exports omit note text,
weather city and cached weather. Imports disable audio response, sound,
music, visualizer and weather until enabled again.
Weather is optional. Updating a city sends the city to Open-Meteo geocoding
and coordinates to Open-Meteo weather. Saved weather widgets refresh when
loaded and every 30 minutes. Data from Open-Meteo, https://open-meteo.com/
and GeoNames, https://www.geonames.org/ under CC BY 4.0.
The local profile at %LOCALAPPDATA%\AuraWall\Profile includes previous
Aura scenes. Removing a library entry does not purge imported media.
Export valuable scenes before resetting the profile. Library thumbnail
storage is limited by the browser's local storage quota.

LIMITS
No hosted workshop, standalone clickable desktop app launchers, direct
Spotify account integration, automatic subject segmentation, full cloth
solver, custom shader editor or general 3D modeling/rigging tools.
Spring simulation is for existing VRM spring chains. Image layers use
color keying. Background lighting is an approximation. The desktop host
depends on Windows Explorer's internal wallpaper layer.

BUILD AND TEST
Aura.cs is the native host. ui/app.js, engine.js and motion.js are the UI,
render loop and model/widget code. Run build.cmd in a writable development
directory on Windows 11 with the .NET Framework compiler. If Windows blocks
compilation under Documents, copy the folder to a temporary build directory.
Aura.exe --check checks normal startup using a temporary profile.
Aura.exe --test uses a separate profile, renders sample scenes, checks
imports, tests up to two offscreen desktop windows, and exits. Diagnostics
are under %TEMP%\AuraTestView. The optional FBX test runs if a local test
fixture named bunny.fbx is present under ui. It is not distributed.

CREDITS
Three.js r180 (Three-LICENSE.txt), fflate (fflate-license.txt), pixiv
three-vrm 3.4.2 (VRM-LICENSE.txt), NAudio 1.10.0 (audio-license.txt),
WebView2 SDK 1.0.2903.40 (LICENSE.txt, NOTICE.txt).
Fox by PixelMannen, animation by tomkranis, conversion by @AsoboStudio and
@scurest. See Fox.md and https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/Fox
Pip is an original robot avatar for Aura. Backgrounds generated for Aura
with OpenAI image generation.
