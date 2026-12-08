using System.Runtime.InteropServices;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Checks native GPU support without loading onnxruntime or onnxruntime-genai.
/// CUDA needs a CUDA 12 capable driver, CUDA 12 libraries and cuDNN 9, matching the bundled runtime.
/// AMD DirectML requires a hardware DXGI adapter supporting Direct3D 12 on Windows.
/// No external process, network request or model download is involved.
/// </summary>
public sealed class OnnxHardwareProbe : IOnnxHardwareProbe
{
    public bool SupportsCuda()
    {
        if (!Environment.Is64BitProcess || (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux()))
            return false;

        var driverName = OperatingSystem.IsWindows() ? "nvcuda.dll" : "libcuda.so.1";
        if (!NativeLibrary.TryLoad(driverName, out var driver))
            return false;

        try
        {
            var initialize = Marshal.GetDelegateForFunctionPointer<CudaInitialize>(NativeLibrary.GetExport(driver, "cuInit"));
            var getCount = Marshal.GetDelegateForFunctionPointer<CudaGetInt>(NativeLibrary.GetExport(driver, "cuDeviceGetCount"));
            var getVersion = Marshal.GetDelegateForFunctionPointer<CudaGetInt>(NativeLibrary.GetExport(driver, "cuDriverGetVersion"));
            if (initialize(0) != 0 || getCount(out var count) != 0 || count == 0
                || getVersion(out var version) != 0 || version < 12000)
                return false;

            var dependencies = OperatingSystem.IsWindows()
                ? new[] { "cudart64_12.dll", "cublas64_12.dll", "cublasLt64_12.dll", "cudnn64_9.dll" }
                : new[] { "libcudart.so.12", "libcublas.so.12", "libcublasLt.so.12", "libcudnn.so.9" };
            return dependencies.All(CanLoadLibrary);
        }
        finally
        {
            NativeLibrary.Free(driver);
        }
    }

    public bool SupportsAmdDirectML()
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess)
            return false;

        var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(ref factoryId, out var factory) < 0)
            return false;

        try
        {
            // IDXGIFactory1::EnumAdapters1 follows IUnknown, IDXGIObject and IDXGIFactory (slot 12).
            var enumerate = GetMethod<EnumerateAdapter>(factory, 12);
            for (uint index = 0; index < 64; index++)
            {
                if (enumerate(factory, index, out var adapter) < 0)
                    break;

                try
                {
                    // IDXGIAdapter1::GetDesc1 is slot 10, after the three IDXGIAdapter methods.
                    var describe = GetMethod<DescribeAdapter>(adapter, 10);
                    if (describe(adapter, out var description) < 0
                        || description.VendorId != 0x1002 || (description.Flags & 2) != 0)
                        continue;

                    var deviceId = new Guid("189819f1-1db6-4b57-be54-1821339b85f7");
                    // A null output validates support without allocating a device (S_FALSE means success).
                    if (D3D12CreateDevice(adapter, 0xb000, ref deviceId, IntPtr.Zero) >= 0)
                        return true;
                }
                finally
                {
                    Marshal.Release(adapter);
                }
            }
        }
        finally
        {
            Marshal.Release(factory);
        }
        return false;
    }

    private static bool CanLoadLibrary(string name)
    {
        if (!NativeLibrary.TryLoad(name, out var library))
            return false;

        NativeLibrary.Free(library);
        return true;
    }

    private static T GetMethod<T>(IntPtr instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId, out IntPtr factory);

    [DllImport("d3d12.dll", ExactSpelling = true)]
    private static extern int D3D12CreateDevice(IntPtr adapter, uint minimumFeatureLevel, ref Guid interfaceId, IntPtr device);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int CudaInitialize(uint flags);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int CudaGetInt(out int value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumerateAdapter(IntPtr factory, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int DescribeAdapter(IntPtr adapter, out AdapterDescription description);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSystemId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public long AdapterLuid;
        public uint Flags;
    }
}
