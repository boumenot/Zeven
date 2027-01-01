using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Zeven.Interop;

#pragma warning disable CS9191 // Marshal.QueryInterface takes ref Guid, not in Guid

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
        Marshal.QueryInterface(inCcw, ref iidSeqIn, out nint inPtr);

        nint outCcw = cw.GetOrCreateComInterfaceForObject(outWrapper, CreateComInterfaceFlags.None);
        Guid iidSeqOut = Iid.ISequentialOutStream;
        Marshal.QueryInterface(outCcw, ref iidSeqOut, out nint outPtr);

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
        if (props.Count == 0)
        {
            return;
        }

        Span<uint> propIds = stackalloc uint[props.Count];
        Span<PropVariant> propVals = stackalloc PropVariant[props.Count];

        int allocatedCount = 0;
        try
        {
            foreach (var (propId, value) in props)
            {
                propIds[allocatedCount] = propId;
                propVals[allocatedCount] = PropVariant.FromObject(value);
                allocatedCount++;
            }

            int hr;
            // SAFETY: SetCoderProperties reads `props.Count` elements from each array
            // during the call only. Both spans are stack memory holding exactly that
            // many elements.
            unsafe
            {
                fixed (uint* pIds = propIds)
                fixed (PropVariant* pVals = propVals)
                {
                    hr = setProps.SetCoderProperties((nint)pIds, (nint)pVals, (uint)props.Count);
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

    /// <summary>
    /// Returns an empty array when the codec does not implement ICompressWriteCoderProperties.
    /// </summary>
    internal static byte[] CapturePropertyHeader(ICodecOptions options)
    {
        ulong codecId = options.CodecId;
        var lib = ZevenLibrary.Instance;
        int codecIndex = lib.FindCodecIndex(codecId);
        if (codecIndex < 0)
        {
            throw new InvalidOperationException($"Codec {ZevenFormat.CodecName(codecId)} not found in 7z.dll");
        }

        nint encoderPtr = lib.CreateEncoderObject((uint)codecIndex);
        var cw = lib.ComWrappers;

        try
        {
            Guid iidSetProps = Iid.ICompressSetCoderProperties;
            Marshal.QueryInterface(encoderPtr, ref iidSetProps, out nint setPropsPtr);
            if (setPropsPtr != nint.Zero)
            {
                try
                {
                    var setProps = (ICompressSetCoderProperties)cw.GetOrCreateObjectForComInstance(
                        setPropsPtr, CreateObjectFlags.UniqueInstance);
                    ApplyProperties(options, setProps);
                }
                finally
                {
                    Marshal.Release(setPropsPtr);
                }
            }

            Guid iidWriteProps = Iid.ICompressWriteCoderProperties;
            Marshal.QueryInterface(encoderPtr, ref iidWriteProps, out nint writePropsPtr);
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
                    Marshal.QueryInterface(outCcw, ref iidSeqOut, out nint outPtr);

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
    internal static void CompressBlock(ICodecOptions options, byte[] propertyHeader,
            Stream input, Stream output)
    {
        ulong codecId = options.CodecId;
        var lib = ZevenLibrary.Instance;
        int codecIndex = lib.FindCodecIndex(codecId);
        if (codecIndex < 0)
        {
            throw new InvalidOperationException($"Codec {ZevenFormat.CodecName(codecId)} not found in 7z.dll");
        }

        nint encoderPtr = lib.CreateEncoderObject((uint)codecIndex);
        var cw = lib.ComWrappers;

        try
        {
            Guid iidSetProps = Iid.ICompressSetCoderProperties;
            Marshal.QueryInterface(encoderPtr, ref iidSetProps, out nint setPropsPtr);
            if (setPropsPtr != nint.Zero)
            {
                try
                {
                    var setProps = (ICompressSetCoderProperties)cw.GetOrCreateObjectForComInstance(
                        setPropsPtr, CreateObjectFlags.UniqueInstance);
                    ApplyProperties(options, setProps);
                }
                finally
                {
                    Marshal.Release(setPropsPtr);
                }
            }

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
        int codecIndex = lib.FindCodecIndex(codecId);
        if (codecIndex < 0)
        {
            throw new InvalidOperationException($"Codec {ZevenFormat.CodecName(codecId)} not found in 7z.dll");
        }

        nint decoderPtr = lib.CreateDecoderObject((uint)codecIndex);
        var cw = lib.ComWrappers;

        try
        {
            Guid iidSetDecProps = Iid.ICompressSetDecoderProperties2;
            Marshal.QueryInterface(decoderPtr, ref iidSetDecProps, out nint setDecPropsPtr);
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
