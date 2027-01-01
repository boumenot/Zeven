using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Zeven.Interop;

namespace Zeven;

/// <summary>
/// Shared marshaling logic for applying archive properties via ISetProperties.
/// </summary>
internal static class ArchiveOptions
{
    public static void ApplyProperties(nint archivePtr, StrategyBasedComWrappers cw,
            List<(string Name, object Value)> props)
    {
        if (props.Count == 0) { return; }

        Guid iidSetProps = Iid.ISetProperties;
        Marshal.QueryInterface(archivePtr, in iidSetProps, out nint setPropsPtr);
        if (setPropsPtr == nint.Zero) { return; }

        try
        {
            var setProps = (ISetProperties)cw.GetOrCreateObjectForComInstance(
                setPropsPtr, CreateObjectFlags.UniqueInstance);

            Span<nint> names = stackalloc nint[props.Count];
            Span<PropVariant> values = stackalloc PropVariant[props.Count];

            int allocatedCount = 0;
            try
            {
                for (int i = 0; i < props.Count; i++)
                {
                    names[i] = Marshal.StringToBSTR(props[i].Name);
                    allocatedCount = i + 1;
                    values[i] = PropVariant.FromObject(props[i].Value);
                }

                int hr;
                // SAFETY: ISetProperties::SetProperties reads `props.Count` elements from
                // each array during the call only. Both spans are stack memory holding
                // exactly that many elements.
                unsafe
                {
                    fixed (nint* pNames = names)
                    fixed (PropVariant* pValues = values)
                    {
                        hr = setProps.SetProperties((nint)pNames, (nint)pValues, (uint)props.Count);
                    }
                }
                Marshal.ThrowExceptionForHR(hr);
            }
            finally
            {
                for (int i = 0; i < allocatedCount; i++)
                {
                    Marshal.FreeBSTR(names[i]);
                    values[i].FreeBstr();
                }
            }
        }
        finally
        {
            Marshal.Release(setPropsPtr);
        }
    }
}
