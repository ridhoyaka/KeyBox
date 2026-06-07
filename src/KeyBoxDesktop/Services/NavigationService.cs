using System.Windows.Controls;

namespace KeyBoxDesktop.Services;

/// <summary>
/// Simple navigation service that swaps the content of a host ContentControl.
/// </summary>
public class NavigationService
{
    private ContentControl? _host;

    public void SetHost(ContentControl host) => _host = host;

    public void NavigateTo(object viewOrViewModel)
    {
        if (_host is null) throw new InvalidOperationException("NavigationService host belum di-set.");
        _host.Content = viewOrViewModel;
    }
}
