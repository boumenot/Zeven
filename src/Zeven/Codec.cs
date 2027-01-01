using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Zeven.Interop;

namespace Zeven;

internal static class Codec
{
    private static void CodeStreams(ICompressCoder coder, StrategyBasedComWrappers cw,
        Stream input, Stream output, long outSize = -1)
    {
        var inWrapper = new InStreamWrapper(input);
        var outWrapper = new OutStreamWrapper(output);

        nint inCcw = cw.GetOrCreateComInterfaceForObject(inWrapper, CreateComInterfaceFlags.None);
        Guid iidSeqIn = Iid.ISequentialInStream;
        Marshal.QueryInterface(inCcw, in iidSeqIn, out nint inPtr);

        nint outCcw = cw.GetOrCreateComInterfaceForObject(outWrapper, CreateComInterfaceFlags.None);
        Guid iidSeqOut = Iid.ISequentialOutStream;
        Marshal.QueryInterface(outCcw, in iidSeqOut, out nint outPtr);

        try
        {
            int hr;
            if (outSize >= 0)
            {
                ulong size = (ulong)outSize;
                // SAFETY: ICompressCoder::Code reads the const UInt64* outSize only during
                // the call; `size` is a local that outlives it.
                unsafe
                {
                    hr = coder.Code(inPtr, outPtr, nint.Zero, (nint)(&size), nint.Zero);
                }
            }
            else
            {
                hr = coder.Code(inPtr, outPtr, nint.Zero, nint.Zero, nint.Zero);
            }

            Marshal.ThrowExceptionForHR(hr);
        }
        finally
        {
            if (inPtr != nint.Zero) { Marshal.Release(inPtr); }
            if (outPtr != nint.Zero) { Marshal.Release(outPtr); }
            Marshal.Release(inCcw);
            Marshal.Release(outCcw);
            GC.KeepAlive(inWrapper);
            GC.KeepAlive(outWrapper);
        }
    }

    private static void ApplyProperties(ICodecOptions options, ICompressSetCoderProperties setProps)
    {
        var props = options.GetProperties();
        int count = props.Count;
        if (count == 0)
        {
            return;
        }

        Span<uint> propIds = stackalloc uint[count];
        Span<PropVariant> propVals = stackalloc PropVariant[count];

        int allocatedCount = 0;
        try
        {
            foreach (var (propId, value) in props)
            {
                propIds[allocatedCount] = (uint)propId;
                propVals[allocatedCount] = value.ToPropVariant();
                allocatedCount++;
            }

            int hr;
            // SAFETY: SetCoderProperties reads `allocatedCount` elements from each array
            // during the call only. Both spans are stack memory of `count` elements, and
            // their bounds-checked indexers keep `allocatedCount` at or below `count`.
            unsafe
            {
                fixed (uint* pIds = propIds)
                fixed (PropVariant* pVals = propVals)
                {
                    hr = setProps.SetCoderProperties((nint)pIds, (nint)pVals, (uint)allocatedCount);
                }
            }
            Marshal.ThrowExceptionForHR(hr);
        }
        finally
        {
            for (int j = 0; j < allocatedCount; j++)
            {
                propVals[j].FreeBstr();
            }
        }
    }

    private static uint FindCodecIndex(ZevenLibrary lib, ulong codecId)
    {
        if (!lib.TryFindCodecIndex(codecId, out uint index))
        {
            throw new InvalidOperationException($"Codec {ZevenFormat.CodecName(codecId)} not found in 7z.dll");
        }
        return index;
    }

    private static nint CreateConfiguredEncoder(ZevenLibrary lib, ICodecOptions options)
    {
        nint encoderPtr = lib.CreateEncoderObject(FindCodecIndex(lib, options.CodecId));
        try
        {
            Guid iidSetProps = Iid.ICompressSetCoderProperties;
            Marshal.QueryInterface(encoderPtr, in iidSetProps, out nint setPropsPtr);
            if (setPropsPtr != nint.Zero)
            {
                try
                {
                    var setProps = (ICompressSetCoderProperties)lib.ComWrappers.GetOrCreateObjectForComInstance(
                        setPropsPtr, CreateObjectFlags.UniqueInstance);
                    ApplyProperties(options, setProps);
                }
                finally
                {
                    Marshal.Release(setPropsPtr);
                }
            }
        }
        catch
        {
            Marshal.Release(encoderPtr);
            throw;
        }
        return encoderPtr;
    }

    /// <summary>
    /// Returns an empty array when the codec does not implement ICompressWriteCoderProperties.
    /// </summary>
    internal static byte[] CapturePropertyHeader(ICodecOptions options)
    {
        var lib = ZevenLibrary.Instance;
        nint encoderPtr = CreateConfiguredEncoder(lib, options);
        var cw = lib.ComWrappers;

        try
        {
            Guid iidWriteProps = Iid.ICompressWriteCoderProperties;
            Marshal.QueryInterface(encoderPtr, in iidWriteProps, out nint writePropsPtr);
            if (writePropsPtr != nint.Zero)
            {
                try
                {
                    var writeProps = (ICompressWriteCoderProperties)cw.GetOrCreateObjectForComInstance(
                        writePropsPtr, CreateObjectFlags.UniqueInstance);
                    using var propStream = new MemoryStream();
                    var outWrapper = new OutStreamWrapper(propStream);
                    nint outCcw = cw.GetOrCreateComInterfaceForObject(
                        outWrapper, CreateComInterfaceFlags.None);
                    Guid iidSeqOut = Iid.ISequentialOutStream;
                    Marshal.QueryInterface(outCcw, in iidSeqOut, out nint outPtr);

                    try
                    {
                        int hr = writeProps.WriteCoderProperties(outPtr);
                        Marshal.ThrowExceptionForHR(hr);
                    }
                    finally
                    {
                        if (outPtr != nint.Zero) { Marshal.Release(outPtr); }
                        Marshal.Release(outCcw);
                        GC.KeepAlive(outWrapper);
                    }

                    return propStream.ToArray();
                }
                finally
                {
                    Marshal.Release(writePropsPtr);
                }
            }

            return [];
        }
        finally
        {
            Marshal.Release(encoderPtr);
        }
    }

    /// <summary>
    /// Writes raw codec output with no Zeven framing. Each call uses a new encoder, so
    /// every block decodes independently.
    /// </summary>
    internal static void CompressBlock(ICodecOptions options, Stream input, Stream output)
    {
        var lib = ZevenLibrary.Instance;
        nint encoderPtr = CreateConfiguredEncoder(lib, options);
        var cw = lib.ComWrappers;

        try
        {
            var coder = (ICompressCoder)cw.GetOrCreateObjectForComInstance(
                encoderPtr, CreateObjectFlags.UniqueInstance);
            CodeStreams(coder, cw, input, output);
        }
        finally
        {
            Marshal.Release(encoderPtr);
        }
    }

    /// <summary>
    /// Reads raw codec input with no Zeven framing, using a new decoder per call.
    /// </summary>
    internal static void DecompressBlock(byte[] propertyHeader, ulong codecId,
            Stream input, Stream output, long outSize)
    {
        var lib = ZevenLibrary.Instance;
        nint decoderPtr = lib.CreateDecoderObject(FindCodecIndex(lib, codecId));
        var cw = lib.ComWrappers;

        try
        {
            Guid iidSetDecProps = Iid.ICompressSetDecoderProperties2;
            Marshal.QueryInterface(decoderPtr, in iidSetDecProps, out nint setDecPropsPtr);
            if (setDecPropsPtr != nint.Zero)
            {
                try
                {
                    var setDecProps = (ICompressSetDecoderProperties2)cw.GetOrCreateObjectForComInstance(
                        setDecPropsPtr, CreateObjectFlags.UniqueInstance);
                    int hr;
                    // SAFETY: SetDecoderProperties2 reads `size` bytes during the call only.
                    // The length comes from the pinned array itself.
                    unsafe
                    {
                        fixed (byte* pProps = propertyHeader)
                        {
                            hr = setDecProps.SetDecoderProperties2(
                                (nint)pProps, (uint)propertyHeader.Length);
                        }
                    }
                    Marshal.ThrowExceptionForHR(hr);
                }
                finally
                {
                    Marshal.Release(setDecPropsPtr);
                }
            }

            var coder = (ICompressCoder)cw.GetOrCreateObjectForComInstance(
                decoderPtr, CreateObjectFlags.UniqueInstance);
            CodeStreams(coder, cw, input, output, outSize);
        }
        finally
        {
            Marshal.Release(decoderPtr);
        }
    }
}
