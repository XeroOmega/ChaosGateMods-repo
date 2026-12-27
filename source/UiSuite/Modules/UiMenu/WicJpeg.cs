using System.Runtime.InteropServices;

namespace UiMenu;

/// <summary>
/// A JPEG decoder for the title videos: Windows' own image decoder (WIC, in every Windows and in Wine / Proton), called
/// through its COM function tables (no .NET COM support needed). One per thread: it is made and used on the video's
/// worker thread only.
/// </summary>
internal sealed unsafe partial class WicJpeg : IDisposable
{
    private static readonly Guid ClsidFactory = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    private static readonly Guid IidFactory = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
    private static readonly Guid Bgra32 = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");

    private nint _factory;
    private readonly bool _uninit;

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    private static partial void CoUninitialize();

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint obj);

    private WicJpeg(nint factory, bool uninit)
    {
        _factory = factory;
        _uninit = uninit;
    }

    /// <summary>The decoder, or null with why not (call on the thread that will use it).</summary>
    public static WicJpeg? Create(out string why)
    {
        why = "";
        var hr = CoInitializeEx(0, 0 /* COINIT_MULTITHREADED */);
        var uninit = hr >= 0; // S_OK or S_FALSE; RPC_E_CHANGED_MODE: already set up some other way, still usable
        if (CoCreateInstance(ClsidFactory, 0, 1 /* CLSCTX_INPROC_SERVER */, IidFactory, out var f) < 0 || f == 0)
        {
            if (uninit)
                CoUninitialize();
            why = "Windows' image decoder (WIC) isn't available";
            return null;
        }
        return new WicJpeg(f, uninit);
    }

    private static nint Fn(nint obj, int slot) => (*(nint**)obj)[slot];

    private static void Release(nint obj)
    {
        if (obj != 0)
            ((delegate* unmanaged[Stdcall]<nint, uint>)Fn(obj, 2))(obj);
    }

    /// <summary>Decodes <paramref name="jpeg"/> (<paramref name="length"/> bytes) into <paramref name="rgba"/>
    /// (<paramref name="w"/> x <paramref name="h"/>, 4 bytes a pixel); false if it isn't a JPEG of that size.</summary>
    public bool Decode(byte[] jpeg, int length, byte[] rgba, int w, int h)
    {
        nint stream = 0, decoder = 0, frame = 0, conv = 0;
        try
        {
            fixed (byte* src = jpeg)
            fixed (byte* dst = rgba)
            {
                var f = _factory;
                // IWICImagingFactory::CreateStream (14), IWICStream::InitializeFromMemory (16).
                if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Fn(f, 14))(f, &stream) < 0
                    || ((delegate* unmanaged[Stdcall]<nint, byte*, uint, int>)Fn(stream, 16))(stream, src, (uint)length) < 0)
                    return false;
                // CreateDecoderFromStream (4): no vendor, metadata on demand.
                if (((delegate* unmanaged[Stdcall]<nint, nint, Guid*, int, nint*, int>)Fn(f, 4))(f, stream, null, 0, &decoder) < 0)
                    return false;
                // IWICBitmapDecoder::GetFrame (13).
                if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Fn(decoder, 13))(decoder, 0, &frame) < 0)
                    return false;
                // IWICBitmapSource::GetSize (3).
                uint fw, fh;
                if (((delegate* unmanaged[Stdcall]<nint, uint*, uint*, int>)Fn(frame, 3))(frame, &fw, &fh) < 0 || fw != w || fh != h)
                    return false;
                // CreateFormatConverter (10); IWICFormatConverter::Initialize (8) to 32-bit BGRA; CopyPixels (7).
                if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Fn(f, 10))(f, &conv) < 0)
                    return false;
                var fmt = Bgra32;
                if (((delegate* unmanaged[Stdcall]<nint, nint, Guid*, int, nint, double, int, int>)Fn(conv, 8))(conv, frame, &fmt, 0, 0, 0.0, 0) < 0)
                    return false;
                if (((delegate* unmanaged[Stdcall]<nint, void*, uint, uint, byte*, int>)Fn(conv, 7))(conv, null, (uint)(w * 4), (uint)(w * h * 4), dst) < 0)
                    return false;
            }
            // BGRA to RGBA, opaque.
            for (var i = 0; i < w * h * 4; i += 4)
            {
                (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
                rgba[i + 3] = 255;
            }
            return true;
        }
        finally
        {
            Release(conv);
            Release(frame);
            Release(decoder);
            Release(stream);
        }
    }

    public void Dispose()
    {
        Release(_factory);
        _factory = 0;
        if (_uninit)
            CoUninitialize();
    }
}
