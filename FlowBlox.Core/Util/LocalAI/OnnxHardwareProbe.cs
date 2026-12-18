using System.Management;
using System.Runtime.InteropServices;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Checks native GPU support without loading onnxruntime or onnxruntime-genai.
/// CUDA needs a CUDA 12 capable driver, CUDA 12 libraries and cuDNN 9, matching the bundled runtime.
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
            if (initialize(0) != 0 || 
                getCount(out var count) != 0 || 
                count == 0 || 
                getVersion(out var version) != 0 || 
                version < 12000)
            {
                return false;
            }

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

    public bool SupportsOpenVino()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            return false;

        var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        var providerPath = Path.Combine("openvino", "win-x64", "onnxruntime_providers_openvino.dll");
        if (!File.Exists(Path.Combine(dataDirectory, "onnxruntimes", providerPath))
            || !File.Exists(Path.Combine(dataDirectory, "onnxruntimesgenai", providerPath)))
            return false;

        return HasGraphicsAdapter((name, deviceId) =>
            deviceId.StartsWith(@"PCI\VEN_8086&", StringComparison.OrdinalIgnoreCase)
            && name.Contains(" Arc", StringComparison.OrdinalIgnoreCase));
    }

    public bool SupportsDirectMl() =>
        OperatingSystem.IsWindows() && HasGraphicsAdapter((_, deviceId) =>
            deviceId.StartsWith(@"PCI\VEN_1002&", StringComparison.OrdinalIgnoreCase)
            || deviceId.StartsWith(@"PCI\VEN_8086&", StringComparison.OrdinalIgnoreCase)
            || deviceId.StartsWith(@"PCI\VEN_10DE&", StringComparison.OrdinalIgnoreCase)
            || deviceId.StartsWith(@"PCI\VEN_5143&", StringComparison.OrdinalIgnoreCase));

    private static bool HasGraphicsAdapter(Func<string, string, bool> matches)
    {
        var adapterSize = Marshal.SizeOf<DisplayDevice>();
        for (uint index = 0; ; index++)
        {
            var adapter = new DisplayDevice { Size = adapterSize };
            if (!EnumDisplayDevices(null, index, ref adapter, 0))
                break;

            if (matches(adapter.Description, adapter.DeviceId))
                return true;
        }

        // WMI can also find a render adapter that is absent from the current display session.
        return HasWmiGraphicsAdapter(matches);
    }

    private static bool HasWmiGraphicsAdapter(Func<string, string, bool> matches)
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, PNPDeviceID FROM Win32_VideoController WHERE ConfigManagerErrorCode = 0");
        using var adapters = searcher.Get();
        foreach (ManagementObject adapter in adapters)
        {
            using (adapter)
            {
                var name = adapter["Name"] as string;
                var deviceId = adapter["PNPDeviceID"] as string;
                if (name != null && deviceId != null && matches(name, deviceId))
                    return true;
            }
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

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int CudaInitialize(uint flags);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int CudaGetInt(out int value);

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice adapter, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string RegistryKey;
    }
}
