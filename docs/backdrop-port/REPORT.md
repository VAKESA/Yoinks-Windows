# Backdrop port verification

Original: SkSL (SkiaSharp) — `sksl-original.txt`
Port: Rust `native/yoinks-backdrop` (cdylib, C ABI)

| check | result |
|---|---|
| cases (2 themes × 7 times, 240×203 BGRA) | 14 |
| worst mean abs diff (0..255) | 0,195 |
| worst max diff | 1 |
| channels beyond ±2 | 0/2046240 |
| mismatched cases | 0 |
| SkSL render | 3,029 ms/frame |
| Rust render | 0,933 ms/frame |
| speed-up | 3,2× |

The Rust path adds a deterministic ±0.45 LSB ordered dither, so sub-1-LSB differences are expected.
