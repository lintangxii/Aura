//! Aura's experimental frame-server backend. The host makes every call on
//! its WinForms UI thread. Media Foundation callbacks only signal atomics.
mod widgets;
use std::{
    cell::RefCell,
    collections::BTreeMap,
    sync::{
        atomic::{AtomicBool, Ordering},
        Arc,
    },
    time::{Duration, Instant},
};
use windows::{
    core::{implement, Error, Interface, Result, BSTR, PCWSTR},
    Win32::{
        Foundation::*,
        Graphics::{
            Direct3D::*,
            Direct3D11::*,
            DirectComposition::*,
            Dxgi::{Common::*, *},
        },
        Media::MediaFoundation::*,
        System::Com::*,
    },
};

#[implement(IMFMediaEngineNotify)]
struct Events(Arc<AtomicBool>);
impl IMFMediaEngineNotify_Impl for Events_Impl {
    fn EventNotify(&self, event: u32, _: usize, _: u32) -> Result<()> {
        if event == MF_MEDIA_ENGINE_EVENT_ERROR.0 as u32 {
            self.0.store(true, Ordering::Release);
        }
        Ok(())
    }
}

struct Movie {
    engine: IMFMediaEngine,
    failed: Arc<AtomicBool>,
    last: Option<i64>,
    started: Instant,
    paused: bool,
    seek: f64,
}
impl Drop for Movie {
    fn drop(&mut self) {
        unsafe {
            let _ = self.engine.Shutdown();
        }
    }
}
impl Movie {
    unsafe fn open(manager: &IMFDXGIDeviceManager, url: &BSTR) -> Result<Self> {
        let factory: IMFMediaEngineClassFactory =
            CoCreateInstance(&CLSID_MFMediaEngineClassFactory, None, CLSCTX_INPROC_SERVER)?;
        let mut attrs = None;
        MFCreateAttributes(&mut attrs, 3)?;
        let attrs = attrs.ok_or_else(|| Error::from(E_FAIL))?;
        let failed = Arc::new(AtomicBool::new(false));
        let events: IMFMediaEngineNotify = Events(failed.clone()).into();
        attrs.SetUnknown(&MF_MEDIA_ENGINE_CALLBACK, &events)?;
        attrs.SetUnknown(&MF_MEDIA_ENGINE_DXGI_MANAGER, manager)?;
        attrs.SetUINT32(
            &MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT,
            DXGI_FORMAT_B8G8R8A8_UNORM.0 as u32,
        )?;
        let engine = factory.CreateInstance(0, &attrs)?;
        let movie = Self {
            engine,
            failed,
            last: None,
            started: Instant::now(),
            paused: false,
            seek: 0.,
        };
        movie.engine.SetMuted(true)?;
        movie.engine.SetLoop(true)?;
        movie.engine.SetSource(url)?;
        movie.engine.Play()?;
        Ok(movie)
    }
    unsafe fn next(&mut self) -> Result<bool> {
        if self.failed.load(Ordering::Acquire)
            || (self.last.is_none() && self.started.elapsed() > Duration::from_secs(10))
        {
            return Err(E_FAIL.into());
        }
        if self.engine.GetReadyState() < 2 {
            return Ok(false);
        }
        if self.seek > 0. {
            let _ = self.engine.SetCurrentTime(std::mem::take(&mut self.seek));
            return Ok(false);
        }
        // The generated wrapper discards S_FALSE (no new frame).
        let mut pts = 0;
        let hr = (self.engine.vtable().OnVideoStreamTick)(self.engine.as_raw(), &mut pts);
        hr.ok()?;
        if hr == S_FALSE || self.last == Some(pts) {
            return Ok(false);
        }
        self.last = Some(pts);
        Ok(true)
    }
}

fn crop(w: u32, h: u32, dw: u32, dh: u32) -> MFVideoNormalizedRect {
    let ratio = (dw as f32 * h as f32) / (dh as f32 * w as f32);
    let x = (1. - ratio.min(1.)) * 0.5;
    let y = (1. - ratio.recip().min(1.)) * 0.5;
    MFVideoNormalizedRect {
        left: x,
        right: 1. - x,
        top: y,
        bottom: 1. - y,
    }
}

// Both the output buffer size and the cover crop must match. For the same
// video, equal viewport aspect ratios imply the same normalized crop.
fn same_frame(a: RECT, b: RECT, (w, h): (u32, u32), (x, y): (u32, u32)) -> bool {
    a.right == b.right && a.bottom == b.bottom && w as u64 * y as u64 == h as u64 * x as u64
}

struct Output {
    _target: IDCompositionTarget,
    video: IDCompositionVisual,
    overlay: IDCompositionVisual,
    badges: Vec<widgets::Badge>,
    chain: Option<IDXGISwapChain1>,
    extent: (u32, u32),
    size: RECT,
    source: Option<String>,
    awake: bool,
    frames: u64,
}
#[derive(Default)]
struct Stream {
    movie: Option<Movie>,
    position: f64,
}
struct Renderer {
    failed_output: usize,
    streams: BTreeMap<String, Stream>,
    outputs: BTreeMap<usize, Output>,
    manager: IMFDXGIDeviceManager,
    device: ID3D11Device,
    composition: IDCompositionDevice,
    factory: IDXGIFactory2,
    paint: widgets::Paint,
}
unsafe fn video_device(adapter: Option<&IDXGIAdapter>) -> Result<ID3D11Device> {
    let mut device = None;
    D3D11CreateDevice(
        adapter,
        if adapter.is_some() {
            D3D_DRIVER_TYPE_UNKNOWN
        } else {
            D3D_DRIVER_TYPE_HARDWARE
        },
        HMODULE::default(),
        D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_VIDEO_SUPPORT,
        None,
        D3D11_SDK_VERSION,
        Some(&mut device),
        None,
        None,
    )?;
    device.ok_or_else(|| Error::from(E_FAIL))
}

unsafe fn supports_avc(device: &ID3D11Device) -> bool {
    let Ok(video) = device.cast::<ID3D11VideoDevice>() else {
        return false;
    };
    (0..video.GetVideoDecoderProfileCount()).any(|i| {
        video
            .GetVideoDecoderProfile(i)
            .is_ok_and(|p| p == D3D11_DECODER_PROFILE_H264_VLD_NOFGT)
    })
}

impl Renderer {
    unsafe fn create() -> Result<Self> {
        // Prefer the Windows default adapter to avoid cross-GPU copies. Aura's
        // playback copies are H.264. Try another GPU only when acceleration is absent.
        let default = video_device(None);
        if !default.as_ref().is_ok_and(|d| supports_avc(d)) {
            if let Ok(factory) = CreateDXGIFactory1::<IDXGIFactory1>() {
                let mut index = 0;
                while let Ok(adapter) = factory.EnumAdapters1(index) {
                    index += 1;
                    let Ok(desc) = adapter.GetDesc1() else {
                        continue;
                    };
                    if desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE.0 as u32 != 0 {
                        continue;
                    }
                    let Ok(device) = video_device(Some(&adapter)) else {
                        continue;
                    };
                    if supports_avc(&device) {
                        if let Ok(renderer) = Self::on_device(device) {
                            return Ok(renderer);
                        }
                    }
                }
            }
        }
        Self::on_device(default?)
    }
    unsafe fn on_device(device: ID3D11Device) -> Result<Self> {
        let mt: ID3D11Multithread = device.cast()?;
        let _ = mt.SetMultithreadProtected(true);
        let dxgi: IDXGIDevice = device.cast()?;
        let composition = DCompositionCreateDevice(&dxgi)?;
        let factory = dxgi.GetAdapter()?.GetParent()?;
        let (mut token, mut manager) = (0, None);
        MFCreateDXGIDeviceManager(&mut token, &mut manager)?;
        let manager = manager.ok_or_else(|| Error::from(E_FAIL))?;
        manager.ResetDevice(&device, token)?;
        Ok(Self {
            failed_output: 0,
            device,
            composition,
            factory,
            manager,
            paint: widgets::Paint::new()?,
            streams: BTreeMap::new(),
            outputs: BTreeMap::new(),
        })
    }
    unsafe fn attach(&mut self, id: usize, w: u32, h: u32) -> Result<i32> {
        if id == 0 || w == 0 || h == 0 || self.outputs.contains_key(&id) {
            return Err(E_INVALIDARG.into());
        }
        let target = self
            .composition
            .CreateTargetForHwnd(HWND(id as *mut _), true)?;
        let root = self.composition.CreateVisual()?;
        let video = self.composition.CreateVisual()?;
        let overlay = self.composition.CreateVisual()?;
        // Defer allocating a swap chain until the first video frame.
        root.AddVisual(&video, false, None)?;
        root.AddVisual(&overlay, true, &video)?;
        target.SetRoot(&root)?;
        self.composition.Commit()?;

        self.outputs.insert(
            id,
            Output {
                _target: target,
                video,
                overlay,
                badges: Vec::new(),
                chain: None,
                extent: (w, h),
                size: RECT {
                    left: 0,
                    top: 0,
                    right: w as i32,
                    bottom: h as i32,
                },
                source: None,
                awake: true,
                frames: 0,
            },
        );
        Ok(1)
    }
    unsafe fn tick(&mut self) -> Result<()> {
        for (url, stream) in &mut self.streams {
            let active = |o: &Output| o.awake && o.source.as_ref() == Some(url);
            // Record the source before any fallible decoder or presentation calls.
            self.failed_output = self
                .outputs
                .iter()
                .find(|(_, output)| output.source.as_ref() == Some(url))
                .map_or(0, |(id, _)| *id);
            let playing = self.outputs.values().any(active);
            if playing && stream.movie.is_none() {
                let mut movie = Movie::open(&self.manager, &BSTR::from(url.as_str()))?;
                movie.seek = stream.position;
                stream.movie = Some(movie);
            }
            let Some(movie) = &mut stream.movie else {
                continue;
            };
            if !playing {
                if !movie.paused {
                    movie.engine.Pause()?;
                    movie.paused = true;
                }
                continue;
            }
            if movie.paused {
                movie.engine.Play()?;
                movie.paused = false;
                movie.started = Instant::now();
            }
            if !movie.next()? {
                continue;
            }
            let (mut w, mut h) = (0, 0);
            movie
                .engine
                .GetNativeVideoSize(Some(&mut w), Some(&mut h))?;
            if w == 0 || h == 0 {
                return Err(E_FAIL.into());
            }
            // Keep the first back buffer available until all matching displays
            // have copied it. Presenting it early can rotate the swap chain.
            let mut converted: Option<(ID3D11Texture2D, RECT, (u32, u32))> = None;
            for o in self.outputs.values_mut().filter(|o| active(o)) {
                if o.chain.is_none() {
                    let (dw, dh) = o.extent;
                    // Upscale in the compositor rather than allocating oversized video buffers.
                    let factor = (w as f32 / dw as f32).min(h as f32 / dh as f32).min(1.);
                    let width = (dw as f32 * factor).round().max(1.) as u32;
                    let height = (dh as f32 * factor).round().max(1.) as u32;
                    let desc = DXGI_SWAP_CHAIN_DESC1 {
                        Width: width,
                        Height: height,
                        Format: DXGI_FORMAT_B8G8R8A8_UNORM,
                        SampleDesc: DXGI_SAMPLE_DESC {
                            Count: 1,
                            Quality: 0,
                        },
                        BufferUsage: DXGI_USAGE_RENDER_TARGET_OUTPUT,
                        BufferCount: 2,
                        SwapEffect: DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL,
                        Scaling: DXGI_SCALING_STRETCH,
                        AlphaMode: DXGI_ALPHA_MODE_IGNORE,
                        ..Default::default()
                    };
                    let chain =
                        self.factory
                            .CreateSwapChainForComposition(&self.device, &desc, None)?;
                    let transform = DXGI_MATRIX_3X2_F {
                        _11: dw as f32 / width as f32,
                        _22: dh as f32 / height as f32,
                        ..Default::default()
                    };
                    chain
                        .cast::<IDXGISwapChain2>()?
                        .SetMatrixTransform(&transform)?;
                    o.size.right = width as i32;
                    o.size.bottom = height as i32;
                    o.video.SetContent(&chain)?;
                    self.composition.Commit()?;
                    o.chain = Some(chain);
                }
                let chain = o.chain.as_ref().ok_or_else(|| Error::from(E_FAIL))?;
                let texture: ID3D11Texture2D = chain.GetBuffer(0)?;
                if let Some((first, rect, extent)) = converted.as_ref() {
                    if same_frame(*rect, o.size, *extent, o.extent) {
                        self.device
                            .GetImmediateContext()?
                            .CopyResource(&texture, first);
                        continue;
                    }
                }
                let source = crop(w, h, o.extent.0, o.extent.1);
                movie
                    .engine
                    .TransferVideoFrame(&texture, Some(&source), &o.size, None)?;
                if converted.is_none() {
                    converted = Some((texture, o.size, o.extent));
                }
            }
            for o in self.outputs.values_mut().filter(|o| active(o)) {
                let chain = o.chain.as_ref().ok_or_else(|| Error::from(E_FAIL))?;
                chain.Present(0, DXGI_PRESENT(0)).ok()?;
                o.frames += 1;
            }
        }
        Ok(())
    }
}

thread_local! {static RENDERER:RefCell<Option<Renderer>>=const{RefCell::new(None)};}
fn with_renderer(f: impl FnOnce(&mut Renderer) -> Result<()>) -> i32 {
    RENDERER.with(|cell| {
        let Ok(mut slot) = cell.try_borrow_mut() else {
            return E_UNEXPECTED.0;
        };
        let Some(r) = slot.as_mut() else {
            return E_HANDLE.0;
        };
        f(r).map_or_else(|e| e.code().0, |_| 0)
    })
}

#[no_mangle]
pub extern "C" fn aura_attach(id: usize, w: u32, h: u32) -> i32 {
    RENDERER.with(|cell| unsafe {
        let Ok(mut slot) = cell.try_borrow_mut() else {
            return 0;
        };
        if slot.is_none() {
            if MFStartup(MF_VERSION, MFSTARTUP_FULL).is_err() {
                return 0;
            }
            *slot = Renderer::create().ok();
            if slot.is_none() {
                let _ = MFShutdown();
            }
        }
        slot.as_mut()
            .and_then(|r| r.attach(id, w, h).ok())
            .unwrap_or_default()
    })
}

/// # Safety
/// url must point to a valid nul-terminated UTF-16 local file URL. The host
/// groups matching sources and unbinds the last output before changing files.
#[no_mangle]
pub unsafe extern "C" fn aura_bind(id: usize, url: *const u16) -> i32 {
    with_renderer(|r| {
        let o = r
            .outputs
            .get_mut(&id)
            .ok_or_else(|| Error::from(E_HANDLE))?;
        if url.is_null() {
            return Err(E_INVALIDARG.into());
        }
        let uri = PCWSTR(url).to_string()?;
        r.streams.entry(uri.clone()).or_default();
        o.source = Some(uri);
        o.frames = 0;
        Ok(())
    })
}
#[no_mangle]
pub extern "C" fn aura_awake(id: usize, on: i32) -> i32 {
    with_renderer(|r| {
        r.outputs
            .get_mut(&id)
            .ok_or_else(|| Error::from(E_HANDLE))?
            .awake = on != 0;
        Ok(())
    })
}
#[no_mangle]
pub extern "C" fn aura_trim() -> i32 {
    with_renderer(|r| unsafe {
        for (key, stream) in &mut r.streams {
            if r.outputs
                .values()
                .any(|o| o.awake && o.source.as_ref() == Some(key))
            {
                continue;
            }
            if let Some(movie) = stream.movie.take() {
                stream.position = movie.engine.GetCurrentTime();
            }
        }
        if r.outputs.values().all(|o| !o.awake) {
            if let Ok(dxgi) = r.device.cast::<IDXGIDevice3>() {
                dxgi.Trim();
            }
        }
        Ok(())
    })
}
#[no_mangle]
pub extern "C" fn aura_failed_output() -> usize {
    let mut id = 0;
    with_renderer(|r| {
        id = r.failed_output;
        Ok(())
    });
    id
}
#[no_mangle]
pub extern "C" fn aura_tick() -> i32 {
    with_renderer(|r| unsafe { r.tick() })
}
#[no_mangle]
pub extern "C" fn aura_frames(id: usize) -> u64 {
    RENDERER.with(|s| {
        s.try_borrow()
            .ok()
            .and_then(|r| r.as_ref()?.outputs.get(&id).map(|o| o.frames))
            .unwrap_or(0)
    })
}
#[no_mangle]
pub extern "C" fn aura_release(id: usize, detach: i32) {
    RENDERER.with(|cell| unsafe {
        let Ok(mut slot) = cell.try_borrow_mut() else {
            return;
        };
        let Some(r) = slot.as_mut() else { return };
        if detach != 0 {
            r.outputs.remove(&id);
        } else if let Some(o) = r.outputs.get_mut(&id) {
            o.source = None;
            let _ = o.overlay.RemoveAllVisuals();
            o.badges.clear();
            let _ = o.video.SetContent(None::<&windows_core::IUnknown>);
            let _ = r.composition.Commit();
            o.chain = None;
        }
        r.streams
            .retain(|key, _| r.outputs.values().any(|o| o.source.as_ref() == Some(key)));
        if r.outputs.is_empty() {
            *slot = None;
            let _ = MFShutdown();
        }
    })
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn share_only_identical_video_frames() {
        let buffer = RECT {
            right: 1920,
            bottom: 1080,
            ..Default::default()
        };
        let smaller = RECT {
            right: 1280,
            bottom: 720,
            ..Default::default()
        };
        assert!(same_frame(buffer, buffer, (1920, 1080), (2560, 1440)));
        assert!(!same_frame(buffer, buffer, (1920, 1080), (1080, 1920)));
        assert!(!same_frame(buffer, smaller, (1920, 1080), (1280, 720)));
    }
    #[test]
    fn cover() {
        let c = crop(1920, 1080, 2560, 1440);
        assert_eq!((c.left, c.top, c.right, c.bottom), (0., 0., 1., 1.));
        let c = crop(1920, 1080, 1080, 1080);
        assert!((c.left - 0.21875).abs() < 1e-6);
        let c = crop(1080, 1920, 1080, 1080);
        assert!((c.top - 0.21875).abs() < 1e-6);
    }
}
