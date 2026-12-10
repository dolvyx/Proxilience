using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Proxilience.Models;

public sealed class ProxyProfile : INotifyPropertyChanged
{
    private string _name = Proxilience.Shared.Loc.T("app.profile");

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public ProxySettings Proxy { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
}
