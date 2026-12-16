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

}
