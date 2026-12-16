using System.Globalization;

namespace FlowBloxTest.Helper;

internal sealed class UICultureScope : IDisposable
{
    private readonly CultureInfo _previousCulture;

    public UICultureScope(string cultureName)
    {
        _previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
    }

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _previousCulture;
    }
}
