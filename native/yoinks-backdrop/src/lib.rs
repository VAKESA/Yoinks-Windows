//! Native renderer for the Yoinks shimmering backdrop.
//!
//! A small, self-contained replacement for the previous per-pixel SkSL shader. It rasterises a
//! soft, saturated five-stop gradient (indigo → electric blue-violet → purple → magenta →
//! coral-rose) directly into a BGRA8 buffer at low resolution (e.g. 240×203); the UI layer stretches
//! the bitmap over the window with the GPU compositor.
//!
//! Motion is deliberately cheap: four soft ribbons whose centres orbit on slow Lissajous paths
//! (the centres are advanced on the UI thread once per frame and passed in) plus a slow drift of
//! the colour ramp. Per pixel the renderer only does a handful of multiply-adds and smoothstep
//! ramps — no noise, no fbm, no trig, no per-pixel time. In release builds the whole 240×203 frame
//! takes well under a millisecond on this machine, which lets the animation run at ~20 fps while
//! costing a few percent of one core.
//!
//! The ABI is deliberately plain C: the managed side holds one opaque context per backdrop,
//! fills a `Frame` description, calls `render`, and reads BGRA pixels from `pixels()`.

use std::slice;

/// Opaque frame description passed by the managed caller. `#[repr(C)]` matches the layout used
/// by the C# side (sequential fields, 4-byte floats).
#[repr(C)]
#[derive(Clone, Copy)]
pub struct Frame {
    pub width: u32,
    pub height: u32,
    /// Ribbon centres (normalised, aspect-corrected coordinates around the centre).
    pub ca_x: f32,
    pub ca_y: f32,
    pub cb_x: f32,
    pub cb_y: f32,
    pub cc_x: f32,
    pub cc_y: f32,
    pub cg_x: f32,
    pub cg_y: f32,
    /// Slow drift of the colour ramp, roughly -1..1.
    pub band: f32,
    /// Five colour stops, RGB in 0..1 (c0..c4).
    pub c0: [f32; 3],
    pub c1: [f32; 3],
    pub c2: [f32; 3],
    pub c3: [f32; 3],
    pub c4: [f32; 3],
    pub lum_min: f32,
    pub lum_amp: f32,
    pub shadow: f32,
    pub crest: f32,
}

/// One backdrop renderer context: owns the output BGRA buffer.
pub struct Context {
    pixels: Vec<u8>,
}

/// Smooth 0→1 ramp: polynomial smoothstep for `t = (x - edge0) * inv`, where `inv` is the
/// precomputed reciprocal `1 / (edge1 - edge0)` (or its negative when edge1 < edge0). Using a
/// constant multiply instead of a division matters: the shader evaluates ~10 of these per pixel,
/// and IEEE float division costs ~10-15 cycles each. `inv` is passed as a literal so the compiler
/// folds it; the result is numerically identical to the original `(x-e0)/(e1-e0)` within 1 LSB.
#[inline(always)]
fn ramp(x: f32, edge0: f32, inv: f32) -> f32 {
    let t = ((x - edge0) * inv).clamp(0.0, 1.0);
    t * t * (3.0 - 2.0 * t)
}

#[inline(always)]
fn mix(a: f32, b: f32, t: f32) -> f32 {
    a + (b - a) * t
}

#[inline(always)]
fn mix3(a: [f32; 3], b: [f32; 3], t: f32) -> [f32; 3] {
    [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)]
}

/// Renders one frame into the context's buffer. Returns the pointer to the BGRA8 pixels (opaque)
/// or null on error; the caller reads `width * height * 4` bytes.
#[no_mangle]
pub extern "C" fn yoinks_backdrop_render(ctx: *mut Context, frame: *const Frame) -> *const u8 {
    if ctx.is_null() || frame.is_null() {
        return std::ptr::null();
    }
    let ctx = unsafe { &mut *ctx };
    let f = unsafe { &*frame };

    let w = f.width as usize;
    let h = f.height as usize;
    if w == 0 || h == 0 || w > 4096 || h > 4096 {
        return std::ptr::null();
    }
    let needed = w * h * 4;
    if ctx.pixels.len() != needed {
        ctx.pixels.resize(needed, 0);
    }

    // Raw pointer writes: avoids a bounds check on all four bytes for every pixel. The buffer is
    // resized above to exactly w*h*4, so every index below is in bounds by construction.
    let pixels = ctx.pixels.as_mut_ptr();
    let inv_w = 1.0 / f.width as f32;
    let inv_h = 1.0 / f.height as f32;
    let aspect = f.width as f32 / f.height.max(1) as f32;

    // Hoist struct fields read in the hot loop into locals (keeps them in registers).
    let ca_x = f.ca_x;
    let ca_y = f.ca_y;
    let cb_x = f.cb_x;
    let cb_y = f.cb_y;
    let cc_x = f.cc_x;
    let cc_y = f.cc_y;
    let cg_x = f.cg_x;
    let cg_y = f.cg_y;
    let band = f.band;
    let c0 = f.c0;
    let c1 = f.c1;
    let c2 = f.c2;
    let c3 = f.c3;
    let c4 = f.c4;
    let crest_amt = f.crest;
    let c4_scaled = [c4[0] * 1.05, c4[1] * 1.05, c4[2] * 1.05];
    let lum_min = f.lum_min;
    let lum_amp = f.lum_amp;
    let shadow = f.shadow;

    for y in 0..h {
        // Pixel centre in 0..1 (v), then aspect-corrected relative to the centre.
        let py = (y as f32 + 0.5) * inv_h - 0.5;
        let row = unsafe { pixels.add(y * w * 4) };
        for x in 0..w {
            let px = ((x as f32 + 0.5) * inv_w - 0.5) * aspect;

            // Four soft ribbons: smooth bands along rotated axes.
            let da = (px - ca_x) * 0.47 + (py - ca_y) * 0.88;
            let ga = 1.0 - ramp(da.abs(), 0.0, 2.173913); // 1/0.46
            let db = (px - cb_x) * 0.77 + (py - cb_y) * -0.64;
            let gb = 1.0 - ramp(db.abs(), 0.0, 2.380952); // 1/0.42
            let dc = (px - cc_x) * 0.97 + (py - cc_y) * 0.24;
            let gc = 1.0 - ramp(dc.abs(), 0.0, 2.083333); // 1/0.48
            let dg = (px - cg_x) * 0.36 + (py - cg_y) * 0.93;
            let gg = 1.0 - ramp(dg.abs(), 0.0, 1.388889); // 1/0.72

            // Colour ramp coordinate: diagonal flow + ribbon overlap + slow drift.
            let s = (0.44 + 0.46 * px + 0.22 * py + 0.20 * band
                + 0.34 * (ga - 0.45) + 0.28 * (gb - 0.45) + 0.10 * (gc - 0.40))
                .clamp(0.0, 1.0);

            let t1 = ramp(s, 0.02, 3.571429); // 1/0.28
            let t2 = ramp(s, 0.24, 3.125000); // 1/0.32
            let t3 = ramp(s, 0.54, 3.333333); // 1/0.30
            let t4 = ramp(s, 0.86, 7.142857) * 0.70; // 1/0.14

            let mut col = mix3(c0, c1, t1);
            col = mix3(col, c2, t2);
            col = mix3(col, c3, t3);
            col = mix3(col, c4, t4);

            // Luminance: bright where ribbons overlap, deeper in the gaps.
            let fold = (0.90 * ga + 0.95 * gb + 0.55 * gc + 0.50 * gg).clamp(0.0, 1.15);
            let mut lum = lum_min + lum_amp * ramp(fold, 0.05, 0.952381); // 1/1.05

            // Vignette + lower-left / upper-right shadow, like the reference composition.
            let corner_l = ramp(px + 0.65 * py + 0.10, 0.05, -0.952381); // (x-0.05)/(-1.05)
            let corner_r = ramp(px - 0.55 * py, 0.55, 1.428571); // 1/0.70
            lum *= 1.0 - shadow * corner_l;
            lum *= 1.0 - 0.55 * shadow * corner_r;
            // Radial vignette toward the window edges.
            let vx = px * 0.95;
            let vy = py * 0.85;
            let vv = ramp((vx * vx + vy * vy).sqrt(), 0.62, 2.173913); // 1/0.46
            lum *= 1.0 - 0.35 * shadow * vv;

            let l = lum.min(1.12);
            col[0] *= l;
            col[1] *= l;
            col[2] *= l;

            // Chromatic crest toward saturated coral-rose where magenta/pink ribbons overlap.
            let crest = ramp(gb + 0.72 * gc - 0.28, 0.42, 1.886792) * crest_amt; // 1/0.53
            col = mix3(col, c4_scaled, crest);

            // Hue-preserving tone map above 1.0: normalise by max channel, then add a tiny neutral
            // term only for the brightest pixels so crests glow without washing out to white.
            let m = col[0].max(col[1]).max(col[2]);
            if m > 1.0 {
                let inv = 1.0 / m;
                let over = (m - 1.0) * 0.16;
                col[0] = col[0] * inv + over;
                col[1] = col[1] * inv + over;
                col[2] = col[2] * inv + over;
            }

            // Write BGRA (opaque) with deterministic ±0.45 LSB ordered dithering to avoid 8-bit
            // banding. `+ 0.5` then truncation replaces a libm round() call (3 per pixel); the
            // colour is already clamped to 0..1, so the value is always in 0..255.5.
            let dither = (((x & 1) * 2 + (y & 1)) as f32 / 4.0 - 0.375) * 0.9;
            let r = (col[0].clamp(0.0, 1.0) * 255.0 + 0.5 + dither) as u8;
            let g = (col[1].clamp(0.0, 1.0) * 255.0 + 0.5 + dither) as u8;
            let b = (col[2].clamp(0.0, 1.0) * 255.0 + 0.5 + dither) as u8;
            unsafe {
                let p = row.add(x * 4);
                *p = b;
                *p.add(1) = g;
                *p.add(2) = r;
                *p.add(3) = 255;
            }
        }
    }

    pixels as *const u8
}

/// Creates a renderer context. Free it with `yoinks_backdrop_free`.
#[no_mangle]
pub extern "C" fn yoinks_backdrop_create() -> *mut Context {
    Box::into_raw(Box::new(Context { pixels: Vec::new() }))
}

/// Destroys a renderer context.
#[no_mangle]
pub extern "C" fn yoinks_backdrop_free(ctx: *mut Context) {
    if !ctx.is_null() {
        unsafe {
            drop(Box::from_raw(ctx));
        }
    }
}

/// Version of the native ABI, checked by the managed side after loading.
#[no_mangle]
pub extern "C" fn yoinks_backdrop_abi_version() -> u32 {
    1
}

/// Number of pixels currently held (width * height), or 0 before the first render.
#[no_mangle]
pub extern "C" fn yoinks_backdrop_pixel_len(ctx: *const Context) -> usize {
    if ctx.is_null() {
        return 0;
    }
    unsafe { (*ctx).pixels.len() }
}

// Keep the mutable-slice import used in debug builds / future zero-copy helpers.
#[allow(dead_code)]
fn _unused(p: *mut u8, n: usize) -> &'static mut [u8] {
    unsafe { slice::from_raw_parts_mut(p, n) }
}
