using System.Drawing;
using System.Windows.Forms;

namespace DeskOSD.App.Services;

public sealed class WinFormsTrayService : ITrayService
{
    private NotifyIcon? _notifyIcon;
    private Icon? _icon;
    private ContextMenuStrip? _menu;
    private bool _isVisible;
    private bool _disposed;

    public event EventHandler? ToggleWindowRequested;
    public event EventHandler? OpenRequested;
    public event EventHandler? ExitRequested;

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_disposed || _isVisible == value)
            {
                return;
            }

            _isVisible = value;
            if (value)
            {
                CreateIcon();
            }
            else
            {
                DestroyIcon();
            }
        }
    }

    private void CreateIcon()
    {
        if (_notifyIcon is not null)
        {
            return;
        }

        _icon = AppIconFactory.CreateMonitorIcon(32);
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Open DeskOSD", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "DeskOSD — Monitor Hardware Controls",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.MouseClick += OnNotifyIconMouseClick;
    }

    private void OnNotifyIconMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ToggleWindowRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void DestroyIcon()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.MouseClick -= OnNotifyIconMouseClick;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        _menu?.Dispose();
        _menu = null;

        _icon?.Dispose();
        _icon = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _isVisible = false;
        DestroyIcon();
    }
}
