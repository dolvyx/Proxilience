using System.ComponentModel;
using System.Runtime.CompilerServices;
using Proxilience.Shared;

namespace Proxilience.Models;

public sealed class ProxyRule : INotifyPropertyChanged
{
    private bool _enabled = true;
    private RuleKind _kind = RuleKind.Executable;
    private string _path = string.Empty;
    private string _note = string.Empty;

    public bool Enabled
    {
        get => _enabled;
        set => SetField(ref _enabled, value);
    }

    public RuleKind Kind
    {
        get => _kind;
        set => SetField(ref _kind, value);
    }

    public string Path
    {
        get => _path;
        set => SetField(ref _path, value);
    }

    public string Note
    {
        get => _note;
        set => SetField(ref _note, value);
    }

    public string KindLabel => Kind == RuleKind.Folder
        ? Loc.T("rule.kind.folder")
        : Loc.T("rule.kind.exe");

    public event PropertyChangedEventHandler? PropertyChanged;

    public void NotifyLabelsChanged() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(KindLabel)));

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (name == nameof(Kind))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(KindLabel)));
        }
    }
}
