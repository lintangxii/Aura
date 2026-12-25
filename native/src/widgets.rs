//! Each badge owns a small retained DirectComposition surface. The host only
//! submits changes. Video frames never invalidate text or clock visuals.
use super::*;
use windows::{
    core::w,
    Win32::Graphics::{
        Direct2D::{Common::*, *},
        DirectWrite::*,
    },
};

pub(super) struct Paint {
    d2d: ID2D1Factory,
    write: IDWriteFactory,
    layouts: std::collections::VecDeque<Label>,
}
struct Label {
    text: Vec<u16>,
    bounds: (f32, f32),
    layout: IDWriteTextLayout,
    metrics: DWRITE_TEXT_METRICS,
}
impl Paint {
    pub unsafe fn new() -> Result<Self> {
        Ok(Self {
            d2d: D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, None)?,
            write: DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED)?,
            layouts: Default::default(),
        })
    }
    // Share line breaking and glyph shaping, then rasterize at each output's
    // native size. Equal aspect ratios have equal bounds in font-relative units.
    unsafe fn label(&mut self, text: &[u16], bounds: (f32, f32)) -> Result<&Label> {
        if let Some(index) = self
            .layouts
            .iter()
            .position(|l| l.bounds == bounds && l.text == text)
        {
            return Ok(&self.layouts[index]);
        }
        let format = self.write.CreateTextFormat(
            w!("Segoe UI"),
            None,
            DWRITE_FONT_WEIGHT_SEMI_BOLD,
            DWRITE_FONT_STYLE_NORMAL,
            DWRITE_FONT_STRETCH_NORMAL,
            32.,
            w!(""),
        )?;
        let layout = self
            .write
            .CreateTextLayout(text, &format, bounds.0, bounds.1)?;
        let mut metrics = DWRITE_TEXT_METRICS::default();
        layout.GetMetrics(&mut metrics)?;
        if self.layouts.len() >= 16 {
            self.layouts.pop_front();
        }
        self.layouts.push_back(Label {
            text: text.to_vec(),
            bounds,
            layout,
            metrics,
        });
        Ok(self.layouts.back().unwrap())
    }
}
pub(super) struct Badge {
    visual: IDCompositionVisual,
    tile: IDCompositionSurface,
    extent: (u32, u32),
    bars: [f32; 28],
}
fn color(rgb: u32, a: f32) -> D2D1_COLOR_F {
    let channel = |shift: u32| ((rgb >> shift) & 255) as f32 / 255.;
    D2D1_COLOR_F {
        r: channel(16),
        g: channel(8),
        b: channel(0),
        a,
    }
}
#[no_mangle]
pub extern "C" fn aura_widget_count(id: usize) -> i32 {
    let mut count = -1;
    with_renderer(|r| {
        if let Some(o) = r.outputs.get(&id) {
            count = o.badges.len() as i32
        }
        Ok(())
    });
    count
}
/// # Safety
/// text points to a zero terminated UTF-16 string valid for this call.
/// Slots are submitted in order after binding and updated in place.
#[no_mangle]
pub unsafe extern "C" fn aura_widget(
    id: usize,
    slot: usize,
    kind: u32,
    x: f32,
    y: f32,
    size: f32,
    alpha: f32,
    rgb: u32,
    text: *const u16,
    value: f32,
) -> i32 {
    with_renderer(|r| {
        let o = r
            .outputs
            .get_mut(&id)
            .ok_or_else(|| Error::from(E_HANDLE))?;
        if text.is_null()
            || slot > o.badges.len()
            || slot >= 32
            || kind > 3
            || ![x, y, size, alpha, value].iter().all(|v| v.is_finite())
        {
            return Err(E_INVALIDARG.into());
        }
        let (dw, dh) = (o.extent.0 as f32, o.extent.1 as f32);
        let em = (dh * size / 4100.).clamp(6., 256.) * if kind == 1 { 1.45 } else { 1. };
        let opacity = (alpha / 100.).clamp(0., 1.);
        let scale = em / 32.;
        let mut layout = None;
        let (width, height) = match kind {
            2 => (5. * em, 5. * em),
            3 => (10. * em, 3.5 * em),
            _ => {
                let units = |pixels: f32| (pixels / scale * 64.).round() / 64.;
                let label = r
                    .paint
                    .label(PCWSTR(text).as_wide(), (units(dw * 0.74), units(dh)))?;
                layout = Some(label.layout.clone());
                (
                    label.metrics.width * scale + 1.7 * em,
                    label.metrics.height * scale + 1.08 * em,
                )
            }
        };
        let extent = (width.ceil() as u32, height.ceil() as u32);
        if slot == o.badges.len() || o.badges[slot].extent != extent {
            let visual = r.composition.CreateVisual()?;
            let tile = r.composition.CreateSurface(
                extent.0,
                extent.1,
                DXGI_FORMAT_B8G8R8A8_UNORM,
                DXGI_ALPHA_MODE_PREMULTIPLIED,
            )?;
            visual.SetContent(&tile)?;
            let badge = Badge {
                visual,
                tile,
                extent,
                bars: [0.; 28],
            };
            o.overlay.AddVisual(&badge.visual, true, None)?;
            if slot == o.badges.len() {
                o.badges.push(badge)
            } else {
                o.overlay.RemoveVisual(&o.badges[slot].visual)?;
                o.badges[slot] = badge;
            }
        }
        let b = &mut o.badges[slot];
        b.visual.SetOffsetX2((x * dw / 100. - width / 2.).round())?;
        b.visual
            .SetOffsetY2((y * dh / 100. - height / 2.).round())?;
        let mut offset = POINT::default();
        let surface: IDXGISurface = b.tile.BeginDraw(None, &mut offset)?;
        // DirectComposition can pack several tiles into one atlas texture.
        let result = (|| -> Result<()> {
            let target = r.paint.d2d.CreateDxgiSurfaceRenderTarget(
                &surface,
                &D2D1_RENDER_TARGET_PROPERTIES {
                    pixelFormat: D2D1_PIXEL_FORMAT {
                        format: DXGI_FORMAT_B8G8R8A8_UNORM,
                        alphaMode: D2D1_ALPHA_MODE_PREMULTIPLIED,
                    },
                    dpiX: 96.,
                    dpiY: 96.,
                    ..Default::default()
                },
            )?;
            let brush = |ink, a| target.CreateSolidColorBrush(&color(ink, a * opacity), None);
            let fg = brush(rgb, 1.)?;
            let bg = brush(0x131425, 0.585)?;
            let border = brush(0xffffff, 0.16)?;
            let (l, t) = (offset.x as f32, offset.y as f32);
            let point = |x, y| D2D_POINT_2F { x: l + x, y: t + y };
            let rect = D2D_RECT_F {
                left: l,
                top: t,
                right: l + extent.0 as f32,
                bottom: t + extent.1 as f32,
            };
            let radius = if kind == 2 { width / 2. } else { 0.6 * em };
            let shape = D2D1_ROUNDED_RECT {
                rect: D2D_RECT_F {
                    left: l + 0.5,
                    top: t + 0.5,
                    right: rect.right - 0.5,
                    bottom: rect.bottom - 0.5,
                },
                radiusX: radius,
                radiusY: radius,
            };
            target.BeginDraw();
            target.PushAxisAlignedClip(&rect, D2D1_ANTIALIAS_MODE_ALIASED);
            target.Clear(None);
            target.FillRoundedRectangle(&shape, &bg);
            target.DrawRoundedRectangle(&shape, &border, 1., None);
            if let Some(label) = layout {
                target.SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
                target.SetTransform(&windows::Foundation::Numerics::Matrix3x2 {
                    M11: scale,
                    M22: scale,
                    M12: 0.,
                    M21: 0.,
                    M31: l + 0.85 * em,
                    M32: t + 0.54 * em,
                });
                target.DrawTextLayout(
                    D2D_POINT_2F::default(),
                    &label,
                    &fg,
                    D2D1_DRAW_TEXT_OPTIONS_CLIP,
                );
            } else if kind == 2 {
                let c = width / 2.;
                for (angle, len) in [(value / 2., 1.25), (value * 6., 1.96)] {
                    let (sin, cos) = angle.to_radians().sin_cos();
                    target.DrawLine(
                        point(c, c),
                        point(c + len * em * sin, c - len * em * cos),
                        &fg,
                        em * 0.125,
                        None,
                    );
                }
            } else {
                b.bars.rotate_left(1);
                b.bars[27] = value.clamp(0., 1.);
                for (i, v) in b.bars.iter().enumerate() {
                    let x = l + (0.85 + i as f32 * 0.3) * em;
                    let bottom = t + 2.95 * em;
                    target.FillRectangle(
                        &D2D_RECT_F {
                            left: x,
                            right: x + 0.18 * em,
                            top: bottom - (0.15 + 2.3 * v) * em,
                            bottom,
                        },
                        &fg,
                    );
                }
            }
            target.PopAxisAlignedClip();
            target.EndDraw(None, None)?;
            #[cfg(test)]
            verify_pixels(&r.device, &surface, offset, extent)?;
            Ok(())
        })();
        let end = b.tile.EndDraw();
        result?;
        end?;
        r.composition.Commit()
    })
}

// Only the hidden synthetic test reads back pixels. A successful Present
// alone cannot distinguish a blank visual from a working widget.
#[cfg(test)]
unsafe fn verify_pixels(
    device: &ID3D11Device,
    surface: &IDXGISurface,
    offset: POINT,
    (width, height): (u32, u32),
) -> Result<()> {
    let source: ID3D11Texture2D = surface.cast()?;
    let mut staging = None;
    device.CreateTexture2D(
        &D3D11_TEXTURE2D_DESC {
            Width: width,
            Height: height,
            MipLevels: 1,
            ArraySize: 1,
            Format: DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc: DXGI_SAMPLE_DESC {
                Count: 1,
                Quality: 0,
            },
            Usage: D3D11_USAGE_STAGING,
            CPUAccessFlags: D3D11_CPU_ACCESS_READ.0 as u32,
            ..Default::default()
        },
        None,
        Some(&mut staging),
    )?;
    let staging = staging.ok_or_else(|| Error::from(E_FAIL))?;
    let ctx = device.GetImmediateContext()?;
    let (left, top) = (offset.x as u32, offset.y as u32);
    ctx.CopySubresourceRegion(
        &staging,
        0,
        0,
        0,
        0,
        &source,
        0,
        Some(&D3D11_BOX {
            left,
            top,
            right: left + width,
            bottom: top + height,
            front: 0,
            back: 1,
        }),
    );
    let mut data = D3D11_MAPPED_SUBRESOURCE::default();
    ctx.Map(&staging, 0, D3D11_MAP_READ, 0, Some(&mut data))?;
    let (mut clear, mut glass, mut white) = (false, false, false);
    for y in 0..height {
        let row = std::slice::from_raw_parts(
            data.pData.cast::<u8>().add((y * data.RowPitch) as usize),
            width as usize * 4,
        );
        for p in row.as_chunks::<4>().0 {
            clear |= p[3] == 0;
            glass |= (140..160).contains(&p[3]);
            white |= p.iter().all(|&v| v > 200);
        }
    }
    ctx.Unmap(&staging, 0);
    if clear && glass && white {
        Ok(())
    } else {
        Err(E_FAIL.into())
    }
}

#[test]
fn native_widget_pixels() -> Result<()> {
    use windows::Win32::UI::WindowsAndMessaging::*;
    unsafe {
        CoInitializeEx(None, COINIT_APARTMENTTHREADED).ok()?;
        let window = CreateWindowExW(
            WINDOW_EX_STYLE::default(),
            w!("STATIC"),
            w!(""),
            WS_POPUP,
            0,
            0,
            1920,
            1080,
            None,
            None,
            None,
            None,
        )?;
        let id = window.0 as usize;
        assert_eq!(aura_attach(id, 1920, 1080), 1);
        for _ in 0..2 {
            assert_eq!(
                aura_widget(id, 0, 0, 50., 50., 100., 100., 0xffffff, w!("Shared").0, 1.),
                0
            );
        }
        RENDERER.with(|r| assert_eq!(r.borrow().as_ref().unwrap().paint.layouts.len(), 1));
        for (kind, label) in [
            (0, w!("Calendar")),
            (0, w!("New calendar text")),
            (1, w!("15:20")),
            (2, w!("")),
            (3, w!("")),
        ] {
            let hr = aura_widget(id, 0, kind, 50., 50., 100., 100., 0xffffff, label.0, 1.);
            assert_eq!(hr, 0, "widget {kind} did not produce the expected pixels");
            assert_eq!(aura_widget_count(id), 1);
        }
        aura_release(id, 0);
        assert_eq!(aura_widget_count(id), 0);
        aura_release(id, 1);
        DestroyWindow(window)?;
        CoUninitialize();
    }
    Ok(())
}
