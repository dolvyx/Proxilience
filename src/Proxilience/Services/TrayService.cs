using System.Drawing;
using System.IO;
using Forms = System.Windows.Forms;
using Proxilience.Models;
using Proxilience.Shared;

namespace Proxilience.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private bool _disposed;
    private IReadOnlyList<ProxyProfile> _profiles = Array.Empty<ProxyProfile>();
    private string? _activeProfileId;

    public event Action? ShowRequested;
    public event Action? StartRequested;
    public event Action? StopRequested;
    public event Action? ExitRequested;
    public event Action<string>? ProfileSwitchRequested;

    public TrayService()
    {
        _icon = new Forms.NotifyIcon
        {
            Visible = false,
            Text = "Proxilience"
        };

        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "logo.ico");
            if (File.Exists(icoPath))
            {
                _icon.Icon = new Icon(icoPath);
            }
            else
            {
                _icon.Icon = SystemIcons.Application;
            }
        }
        catch
        {
            _icon.Icon = SystemIcons.Application;
        }

        RebuildMenu();
        _icon.DoubleClick += (_, _) => ShowRequested?.Invoke();
        Loc.LanguageChanged += RebuildMenu;
    }

    public void SetProfiles(IReadOnlyList<ProxyProfile> profiles, string? activeId)
    {
        _profiles = profiles;
        _activeProfileId = activeId;
        RebuildMenu();
    }

    public void RebuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Loc.T("app.tray.open"), null, (_, _) => ShowRequested?.Invoke());
        menu.Items.Add(Loc.T("app.start"), null, (_, _) => StartRequested?.Invoke());
        menu.Items.Add(Loc.T("app.stop"), null, (_, _) => StopRequested?.Invoke());

        if (_profiles.Count > 0)
        {
            menu.Items.Add(new Forms.ToolStripSeparator());
            var profilesMenu = new Forms.ToolStripMenuItem(Loc.T("app.tray.profiles"));
            foreach (var profile in _profiles)
            {
                var id = profile.Id;
                var item = new Forms.ToolStripMenuItem(profile.Name)
                {
                    Checked = string.Equals(id, _activeProfileId, StringComparison.Ordinal)
                };
                item.Click += (_, _) => ProfileSwitchRequested?.Invoke(id);
                profilesMenu.DropDownItems.Add(item);
            }

            menu.Items.Add(profilesMenu);
        }

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Loc.T("app.tray.exit"), null, (_, _) => ExitRequested?.Invoke());
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = menu;
        old?.Dispose();
    }

    public void Show() => _icon.Visible = true;

    public void Hide() => _icon.Visible = false;

    public void SetStatus(bool running, string tip)
    {
        _icon.Text = tip.Length > 60 ? tip[..60] : tip;
        _ = running;
    }

    public void Balloon(string title, string text)
    {
        try
        {
            _icon.ShowBalloonTip(2500, title, text, Forms.ToolTipIcon.Info);
        }
        catch
        {
            // ignore
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Loc.LanguageChanged -= RebuildMenu;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
