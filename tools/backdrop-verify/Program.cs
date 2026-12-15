// Golden-comparison harness for the Rust backdrop port (rust-anything style: record the original
// behaviour, replay identical inputs against the port, diff).
//
//   original : the SkSL shader that shipped in AuroraBackground.xaml.cs (saved verbatim in
//              sksl-original.txt), rendered with SkiaSharp.
//   port     : native/yoinks-backdrop (Rust, GNU target) through its C ABI.
//
// For a grid of animation times in both themes it renders both backends at the same 240x203 size
// and compares BGRA bytes. The Rust path adds a deterministic ±0.45 LSB ordered dither (to avoid
// 8-bit banding), so the expected difference is < 1.5 per channel; anything larger means the port
// drifted from the original. Also benchmarks both and writes PNG previews.
//
// Usage: dotnet run -c Release -- <rustDll> <skslPath> <outDir>

using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;

if (args.Length < 3)
{
    Console.WriteLine("usage: backdrop-verify <rustDll> <skslPath> <outDir>");
    return 2;
}

var rustPath = Path.GetFullPath(args[0]);
var shaderPath = Path.GetFullPath(args[1]);
var outDir = Path.GetFullPath(args[2]);
Directory.CreateDirectory(outDir);

const int W = 240, H = 203;
var sksl = File.ReadAllText(shaderPath);
using var effect = SKRuntimeEffect.CreateShader(sksl, out var errors);
if (effect is null)
{
    Console.WriteLine("SkSL compile failed: " + errors);
    return 2;
}

var native = NativeLibrary.Load(rustPath);
var create = Marshal.GetDelegateForFunctionPointer<CreateFn>(NativeLibrary.GetExport(native, "yoinks_backdrop_create"));
var render = Marshal.GetDelegateForFunctionPointer<RenderFn>(NativeLibrary.GetExport(native, "yoinks_backdrop_render"));
var free = Marshal.GetDelegateForFunctionPointer<FreeFn>(NativeLibrary.GetExport(native, "yoinks_backdrop_free"));
var abi = Marshal.GetDelegateForFunctionPointer<AbiFn>(NativeLibrary.GetExport(native, "yoinks_backdrop_abi_version"));
Console.WriteLine($"rust abi: {abi()}, dll: {Path.GetFileName(rustPath)} ({new FileInfo(rustPath).Length / 1024} KB)");

Frame MakeFrame(float t, bool dark)
{
    var g = t * 0.125f;
    var f = new Frame
    {
        Width = W, Height = H,
        CaX = (float)(-0.28 + 0.20 * Math.Cos(g)), CaY = (float)(0.08 + 0.16 * Math.Sin(g * 0.83)),
        CbX = (float)(0.36 + 0.20 * Math.Cos(g * 0.72 + 2.1)), CbY = (float)(0.02 + 0.17 * Math.Sin(g * 0.91 + 1.0)),
        CcX = (float)(0.18 + 0.25 * Math.Cos(g * 0.61 + 4.2)), CcY = (float)(0.36 + 0.15 * Math.Sin(g * 0.76 + 3.0)),
        CgX = (float)(-0.04 + 0.25 * Math.Cos(g * 0.48 + 1.3)), CgY = (float)(-0.26 + 0.14 * Math.Sin(g * 0.66 + 5.0)),
        Band = (float)Math.Sin(t * 0.083 + 1.1),
    };
    if (dark)
    {
        f.C0R = 0.102f; f.C0G = 0.039f; f.C0B = 0.322f;
        f.C1R = 0.290f; f.C1G = 0.169f; f.C1B = 1.000f;
        f.C2R = 0.635f; f.C2G = 0.169f; f.C2B = 1.000f;
        f.C3R = 1.000f; f.C3G = 0.149f; f.C3B = 0.722f;
        f.C4R = 1.000f; f.C4G = 0.341f; f.C4B = 0.647f;
        f.LumMin = 0.64f; f.LumAmp = 0.78f; f.Shadow = 0.38f; f.Crest = 0.34f;
    }
    else
    {
        f.C0R = 0.957f; f.C0G = 0.945f; f.C0B = 0.988f;
        f.C1R = 0.784f; f.C1G = 0.761f; f.C1B = 1.000f;
        f.C2R = 0.702f; f.C2G = 0.792f; f.C2B = 1.000f;
        f.C3R = 0.973f; f.C3G = 0.702f; f.C3B = 0.865f;
        f.C4R = 1.000f; f.C4G = 0.875f; f.C4B = 0.820f;
        f.LumMin = 0.86f; f.LumAmp = 0.20f; f.Shadow = 0.14f; f.Crest = 0.14f;
    }
    return f;
}

byte[] RenderSkia(Frame f)
{
    var uniforms = new SKRuntimeEffectUniforms(effect);
    uniforms["u_res"] = new[] { (float)W, (float)H };
    uniforms["u_ca"] = new[] { f.CaX, f.CaY };
    uniforms["u_cb"] = new[] { f.CbX, f.CbY };
    uniforms["u_cc"] = new[] { f.CcX, f.CcY };
    uniforms["u_cg"] = new[] { f.CgX, f.CgY };
    uniforms["u_band"] = f.Band;
    uniforms["u_c0"] = new[] { f.C0R, f.C0G, f.C0B, 1f };
    uniforms["u_c1"] = new[] { f.C1R, f.C1G, f.C1B, 1f };
    uniforms["u_c2"] = new[] { f.C2R, f.C2G, f.C2B, 1f };
    uniforms["u_c3"] = new[] { f.C3R, f.C3G, f.C3B, 1f };
    uniforms["u_c4"] = new[] { f.C4R, f.C4G, f.C4B, 1f };
    uniforms["u_lum_min"] = f.LumMin;
    uniforms["u_lum_amp"] = f.LumAmp;
    uniforms["u_shadow"] = f.Shadow;
    uniforms["u_crest"] = f.Crest;
    using var shader = effect.ToShader(uniforms);
    using var paint = new SKPaint { Shader = shader };
    using var bitmap = new SKBitmap(W, H, SKColorType.Bgra8888, SKAlphaType.Premul);
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Black);
    canvas.DrawRect(new SKRect(0, 0, W, H), paint);
    canvas.Flush();
    var bytes = new byte[W * H * 4];
    Marshal.Copy(bitmap.GetPixels(), bytes, 0, bytes.Length);
    return bytes;
}

byte[] RenderRust(Frame f)
{
    var ctx = create();
    try
    {
        var ptr = render(ctx, ref f);
        if (ptr == IntPtr.Zero) throw new InvalidOperationException("rust render returned null");
        var bytes = new byte[W * H * 4];
        Marshal.Copy(ptr, bytes, 0, bytes.Length);
        return bytes;
    }
    finally
    {
        free(ctx);
    }
}

var times = new[] { 0f, 3.5f, 11f, 23f, 47f, 61f, 90f };
double worstMean = 0, worstMax = 0; long over2 = 0, total = 0; int cases = 0;
Console.WriteLine();
Console.WriteLine("golden diff: SkSL original vs Rust port (BGRA, 0..255 per channel, dither ±0.45 LSB allowed)");
Console.WriteLine("  theme   t(s)   meanAbs   maxAbs   px>2    verdict");
foreach (var dark in new[] { true, false })
{
    foreach (var t in times)
    {
        var f = MakeFrame(t, dark);
        var a = RenderSkia(f);
        var b = RenderRust(f);
        double sum = 0; int mx = 0; long bad = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if ((i & 3) == 3) continue; // alpha is 255 in both
            int d = Math.Abs(a[i] - b[i]);
            sum += d; if (d > mx) mx = d; if (d > 2) bad++;
        }
        var n = a.Length / 4 * 3;
        var mean = sum / n;
        worstMean = Math.Max(worstMean, mean);
        worstMax = Math.Max(worstMax, mx);
        over2 += bad; total += n;
        var ok = mean < 1.5 && mx <= 3;
        if (!ok) cases++;
        Console.WriteLine($"  {(dark ? "dark " : "light")}  {t,5:0.0}  {mean,7:0.000}  {mx,6}  {bad,5}   {(ok ? "MATCH" : "DIFF")}");
    }
}
Console.WriteLine($"worst mean {worstMean:0.000}, worst max {worstMax}, channels beyond ±2: {over2}/{total}, mismatched cases: {cases}");

// Visual previews (same frame, t=20) for the docs.
foreach (var dark in new[] { true, false })
{
    var f = MakeFrame(20f, dark);
    var a = RenderSkia(f);
    var b = RenderRust(f);
    using var bmpA = new SKBitmap(W, H, SKColorType.Bgra8888, SKAlphaType.Premul);
    Marshal.Copy(a, 0, bmpA.GetPixels(), a.Length);
    using var imgA = SKImage.FromBitmap(bmpA);
    using var dataA = imgA.Encode(SKEncodedImageFormat.Png, 100);
    using (var fs = File.Create(Path.Combine(outDir, $"golden-sksl-{(dark ? "dark" : "light")}.png"))) dataA.SaveTo(fs);
    using var bmpB = new SKBitmap(W, H, SKColorType.Bgra8888, SKAlphaType.Premul);
    Marshal.Copy(b, 0, bmpB.GetPixels(), b.Length);
    using var imgB = SKImage.FromBitmap(bmpB);
    using var dataB = imgB.Encode(SKEncodedImageFormat.Png, 100);
    using (var fs = File.Create(Path.Combine(outDir, $"port-rust-{(dark ? "dark" : "light")}.png"))) dataB.SaveTo(fs);
}

// Benchmarks: pure render cost at 240x203.
const int N = 200;
var frames = new Frame[N];
for (int i = 0; i < N; i++) frames[i] = MakeFrame(20f + i * 0.05f, true);
var sw = Stopwatch.StartNew();
using (var bmp = new SKBitmap(W, H, SKColorType.Bgra8888, SKAlphaType.Premul))
{
    using var canvas = new SKCanvas(bmp);
    for (int i = 0; i < N; i++)
    {
        var f = frames[i];
        var uniforms = new SKRuntimeEffectUniforms(effect);
        uniforms["u_res"] = new[] { (float)W, (float)H };
        uniforms["u_ca"] = new[] { f.CaX, f.CaY }; uniforms["u_cb"] = new[] { f.CbX, f.CbY };
        uniforms["u_cc"] = new[] { f.CcX, f.CcY }; uniforms["u_cg"] = new[] { f.CgX, f.CgY };
        uniforms["u_band"] = f.Band;
        uniforms["u_c0"] = new[] { f.C0R, f.C0G, f.C0B, 1f }; uniforms["u_c1"] = new[] { f.C1R, f.C1G, f.C1B, 1f };
        uniforms["u_c2"] = new[] { f.C2R, f.C2G, f.C2B, 1f }; uniforms["u_c3"] = new[] { f.C3R, f.C3G, f.C3B, 1f };
        uniforms["u_c4"] = new[] { f.C4R, f.C4G, f.C4B, 1f };
        uniforms["u_lum_min"] = f.LumMin; uniforms["u_lum_amp"] = f.LumAmp; uniforms["u_shadow"] = f.Shadow; uniforms["u_crest"] = f.Crest;
        using var shader = effect.ToShader(uniforms);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(new SKRect(0, 0, W, H), paint);
    }
    canvas.Flush();
}
sw.Stop();
var skiaMs = sw.Elapsed.TotalMilliseconds / N;
Console.WriteLine($"bench {W}x{H}: SkSL(SkiaSharp) {skiaMs:0.000} ms/frame");

var ctx = create();
sw.Restart();
for (int i = 0; i < N; i++) { var f = frames[i]; _ = render(ctx, ref f); }
sw.Stop();
var rustMs = sw.Elapsed.TotalMilliseconds / N;
free(ctx);
Console.WriteLine($"bench {W}x{H}: Rust native   {rustMs:0.000} ms/frame  ({(rustMs > 0 ? skiaMs / rustMs : 0):0.0}x faster)");

File.WriteAllText(Path.Combine(outDir, "REPORT.md"),
    $"# Backdrop port verification\n\n" +
    $"Original: SkSL (SkiaSharp) — `sksl-original.txt`\nPort: Rust `native/yoinks-backdrop` (cdylib, C ABI)\n\n" +
    $"| check | result |\n|---|---|\n" +
    $"| cases (2 themes × {times.Length} times, {W}×{H} BGRA) | {2 * times.Length} |\n" +
    $"| worst mean abs diff (0..255) | {worstMean:0.000} |\n" +
    $"| worst max diff | {worstMax} |\n" +
    $"| channels beyond ±2 | {over2}/{total} |\n" +
    $"| mismatched cases | {cases} |\n" +
    $"| SkSL render | {skiaMs:0.000} ms/frame |\n" +
    $"| Rust render | {rustMs:0.000} ms/frame |\n" +
    $"| speed-up | {(rustMs > 0 ? skiaMs / rustMs : 0):0.0}× |\n\n" +
    $"The Rust path adds a deterministic ±0.45 LSB ordered dither, so sub-1-LSB differences are expected.\n");

Console.WriteLine();
Console.WriteLine(cases == 0 ? "RESULT: PASS — Rust port matches the SkSL original" : "RESULT: FAIL — port differs from original");
return cases == 0 ? 0 : 1;

[StructLayout(LayoutKind.Sequential)]
struct Frame
{
    public uint Width, Height;
    public float CaX, CaY, CbX, CbY, CcX, CcY, CgX, CgY, Band;
    public float C0R, C0G, C0B, C1R, C1G, C1B, C2R, C2G, C2B, C3R, C3G, C3B, C4R, C4G, C4B;
    public float LumMin, LumAmp, Shadow, Crest;
}

delegate IntPtr CreateFn();
delegate IntPtr RenderFn(IntPtr ctx, ref Frame frame);
delegate void FreeFn(IntPtr ctx);
delegate uint AbiFn();
