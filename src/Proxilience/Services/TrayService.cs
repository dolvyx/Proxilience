using System.Drawing;
using System.IO;
using Forms = System.Windows.Forms;

namespace Proxilience.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? StartRequested;
    public event Action? StopRequested;
    public event Action? ExitRequested;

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

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть", null, (_, _) => ShowRequested?.Invoke());
        menu.Items.Add("Старт", null, (_, _) => StartRequested?.Invoke());
        menu.Items.Add("Стоп", null, (_, _) => StopRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitRequested?.Invoke());
        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => ShowRequested?.Invoke();
    }

    public void Show() => _icon.Visible = true;

    public void Hide() => _icon.Visible = false;

    public void SetStatus(bool running, string tip)
    {
        _icon.Text = tip.Length > 60 ? tip[..60] : tip;
        // Keep single icon; tooltip carries status.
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
        _icon.Visible = false;
        _icon.Dispose();
    }
}
