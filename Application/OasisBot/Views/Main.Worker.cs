using System.Drawing;
using System.Windows.Forms;

namespace RSBot.Views;

/// <summary>
///     Worker mode helpers of the main window. A worker runs the full bot (kernel, plugins, botbases)
///     but stays off screen; the multi account manager controls it through the slot pipe.
/// </summary>
public partial class Main
{
    private static readonly Point OffScreen = new Point(-32000, -32000);

    private bool _workerMode;
    private bool _workerWindowAllowed;

    /// <summary>
    ///     Gets a value indicating whether this window is a background worker of the manager.
    /// </summary>
    public bool IsWorkerMode => _workerMode;

    /// <summary>
    ///     Prepares the window to run hidden as a worker.
    /// </summary>
    public void EnterWorkerMode()
    {
        _workerMode = true;

        StartPosition = FormStartPosition.Manual;
        Location = OffScreen;
        ShowInTaskbar = false;
        WindowState = FormWindowState.Normal;

        try
        {
            notifyIcon.Visible = false;
        }
        catch
        {
            // ignored
        }

        // Some UI themes reposition the window when it is shown for the first time, so enforce the
        // off screen location once again.
        Shown += (sender, args) =>
        {
            if (_workerMode && !_workerWindowAllowed)
            {
                Location = OffScreen;
                ShowInTaskbar = false;
            }
        };
    }

    /// <summary>
    ///     Shows the bot window (used by the "open bot window" button of the manager).
    /// </summary>
    public void ShowWorkerWindow()
    {
        _workerWindowAllowed = true;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(160, 120);
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Show();
        BringToFront();
        Activate();
    }

    /// <summary>
    ///     Hides the bot window while keeping the worker running.
    /// </summary>
    public void HideWorkerWindow()
    {
        _workerWindowAllowed = false;
        ShowInTaskbar = false;
        Location = OffScreen;

        try
        {
            notifyIcon.Visible = false;
        }
        catch
        {
            // ignored
        }
    }
}
