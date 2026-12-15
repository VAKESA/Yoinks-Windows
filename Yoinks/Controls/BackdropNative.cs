namespace Yoinks.Controls;

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

/// <summary>
/// P/Invoke surface of the native Rust backdrop renderer (<c>native/yoinks-backdrop</c>).
/// The crate is a plain C-ABI cdylib; <see cref="BackdropNative"/> loads it from the app folder
/// and falls back to a harmless managed gradient when the DLL is missing (e.g. a stripped build),
/// so the UI never crashes because of the optional native acceleration.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class BackdropNative
{
    private const string DllName = "yoinks_backdrop.dll";

    /// <summary>C ABI version expected by this managed side.</summary>
    public const uint ExpectedAbi = 1;

    private static bool _probed;
    private static IntPtr _module;
    private static IntPtr _render;
    private static IntPtr _create;
    private static IntPtr _free;

    public static bool IsAvailable => Probe();

    private static bool Probe()
    {
        if (_probed)
        {
            return _render != IntPtr.Zero;
        }

        _probed = true;
        try
        {
            if (!NativeLibrary.TryLoad(DllName, typeof(BackdropNative).Assembly, null, out var module))
            {
                return false;
            }

            _module = module;
            var abiPtr = NativeLibrary.GetExport(module, "yoinks_backdrop_abi_version");
            var abi = Marshal.GetDelegateForFunctionPointer<AbiFn>(abiPtr)();
            if (abi != ExpectedAbi)
            {
                return false;
            }

            _create = NativeLibrary.GetExport(module, "yoinks_backdrop_create");
            _render = NativeLibrary.GetExport(module, "yoinks_backdrop_render");
            _free = NativeLibrary.GetExport(module, "yoinks_backdrop_free");
            return _render != IntPtr.Zero && _create != IntPtr.Zero && _free != IntPtr.Zero;
        }
        catch
        {
            _render = IntPtr.Zero;
            return false;
        }
    }

    public static IntPtr Create()
    {
        if (!Probe())
        {
            return IntPtr.Zero;
        }

        return Marshal.GetDelegateForFunctionPointer<CreateFn>(_create)();
    }

    /// <summary>Renders a frame; returns the pointer to BGRA8 pixels (owned by the context).</summary>
    public static IntPtr Render(IntPtr context, ref BackdropFrame frame)
    {
        if (!Probe() || context == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        return Marshal.GetDelegateForFunctionPointer<RenderFn>(_render)(context, ref frame);
    }

    public static void Free(IntPtr context)
    {
        if (context != IntPtr.Zero && _free != IntPtr.Zero)
        {
            Marshal.GetDelegateForFunctionPointer<FreeFn>(_free)(context);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint AbiFn();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr CreateFn();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr RenderFn(IntPtr context, ref BackdropFrame frame);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void FreeFn(IntPtr context);
}

/// <summary>
/// Frame description shared with the Rust renderer. The field order and types must match
/// <c>Frame</c> in <c>native/yoinks-backdrop/src/lib.rs</c> (repr(C), sequential floats).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BackdropFrame
{
    public uint Width;
    public uint Height;
    public float CaX, CaY, CbX, CbY, CcX, CcY, CgX, CgY, Band;

    public float C0R, C0G, C0B;
    public float C1R, C1G, C1B;
    public float C2R, C2G, C2B;
    public float C3R, C3G, C3B;
    public float C4R, C4G, C4B;

    public float LumMin, LumAmp, Shadow, Crest;
}
