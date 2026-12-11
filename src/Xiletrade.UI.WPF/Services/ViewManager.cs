using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using System.Windows;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.GitHub.Contract;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Services.Extension;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.Shared.Interop.Windows;
using Xiletrade.Library.ViewModels.Update;
using Xiletrade.Library.ViewModels.Whisper;
using Xiletrade.Library.Views;
using Xiletrade.UI.WPF.Views;

namespace Xiletrade.UI.WPF.Services;

/// <summary>
/// WPF UI Framework implementation of the IViewManager interface. 
/// </summary>
public class ViewManager : IViewManager
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<ViewManager> _logger;
    private readonly IUIService _ui;
    private readonly Action _showMainView;

    // View content cleared upon closing
    private IViewBase _configView;
    private IViewBase _regexView;
    private IViewBase _editorView;
    private PopView _popView;

    private IViewBase ConfigView => _sp.GetRequiredService<IConfigView>();
    private IViewBase StartView => _sp.GetRequiredService<IStartView>();
    private IViewBase RegexView => _sp.GetRequiredService<IRegexView>();
    private IViewBase EditorView => _sp.GetRequiredService<IEditorView>();

    private static Window MainWindow => Application.Current.MainWindow;

    public nint MainHandle { get; private set; }

    public ViewManager(IServiceProvider sp, ILogger<ViewManager> logger, IUIService ui)
    {
        _sp = sp;
        _logger = logger;
        _ui = ui;

        _showMainView = new(() =>
        {
            try
            {
                if (MainWindow is MainView view)
                {
                    view.Reveal();
                }
            }
            catch (Exception ex)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.LogDebug("Exception raised : {Message}", ex.Message);
            }
        });
#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }

    public void ShowMainView() => _ui.Invoke(_showMainView);

    public bool IsVisibleMainView() => MainWindow is not null && MainWindow.IsVisible;

    public bool IsVisibleConfigView() => _configView is { IsVisible: true };

    public bool IsVisibleAuxiliaryView() => FindVisibleAuxiliaryView() is not null;

    public void CloseMainView()
    {
        if (IsVisibleMainView()) MainWindow.Close();
    }

    public void ShowEditorView()
    {
        _configView?.Close();
        _editorView?.Close();
        _editorView = EditorView;
        _editorView.Show();
    }

    public void ShowConfigView()
    {
        CloseMainView();
        if (_configView is Window { IsVisible: true } window)
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }
            window.Activate();
            return;
        }
        _configView?.Close();
        _configView = ConfigView;
        _configView.Show();
    }

    public Task ShowStartView()
    {
        StartView.ShowDialog();
        return Task.CompletedTask;
    }

    public void ShowWhisperView(Tuple<FetchDataListing, OfferInfo> data)
    {
        var window = new WhisperListView(_sp.CreateInstance<WhisperViewModel>(data));
        window.Show();
    }

    public void ShowPopupView(string imgName)
    {
        CloseMainView();
        _popView?.Close();
        _popView = new PopView(imgName); // viewmodel not used.
    }

    public void SetMainHandle(object view)
    {
        if (view is not Window win)
        {
            throw new ArgumentException("The provided view must be a WPF Window.", nameof(view));
        }
        MainHandle = new System.Windows.Interop.WindowInteropHelper(win).Handle;
    }

    public void ShutDownNativeApp(int code = 0) => Application.Current.Shutdown(code);

    public void ShowRegexView()
    {
        CloseMainView();
        _regexView?.Close();
        _regexView = RegexView;
        _regexView.Show();
    }

    public void ShowUpdateView(GitHubRelease release)
    {
        var view = new UpdateView(_sp.CreateInstance<UpdateViewModel>(release));
        view.ShowDialog();
    }

    public void ClearFocus() => System.Windows.Input.Keyboard.ClearFocus(); // UI responsibility, contrary to what code say.

    public Task<string> ShowOpenFileViewAsync(string title, string filterName, string extension)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = title,
            Filter = GetFileFilter(filterName, extension),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            CheckFileExists = true,
            Multiselect = false
        };
        return Task.FromResult(ShowFileDialog(dialog) ? dialog.FileName : null);
    }

    public Task<string> ShowSaveFileViewAsync(string title, string filterName, string extension, string fileName)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = title,
            Filter = GetFileFilter(filterName, extension),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            FileName = fileName,
            DefaultExt = extension,
            AddExtension = true,
            OverwritePrompt = true
        };
        return Task.FromResult(ShowFileDialog(dialog) ? dialog.FileName : null);
    }

    private static string GetFileFilter(string filterName, string extension) => $"{filterName} (*.{extension})|*.{extension}";

    // owned by the main view when displayed : stays above it (topmost)
    private static bool ShowFileDialog(Microsoft.Win32.CommonDialog dialog)
        => (MainWindow is { IsVisible: true } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog()) is true;

    public PoeState GetPoeWindowState()
    {
        nint findPoeHwnd = Native.FindWindow(Strings.PoeClass, Strings.PoeCaption);
        bool poeLaunched = findPoeHwnd != nint.Zero;
        bool poeFocused = Native.GetForegroundWindow().Equals(findPoeHwnd);

        return poeFocused ? PoeState.LaunchedAndFocused :
            poeLaunched ? PoeState.Launched : PoeState.NotLaunched;
    }

    public void CloseOpenedView(ConfigShortcut shortcut)
    {
        if (FindVisibleAuxiliaryView() is { } window)
        {
            window.Close();
            return;
        }
        if (IsVisibleMainView())
        {
            CloseMainView();
            return;
        }

        // In case the shortcut is not correctly unregistered.
        // Acts as a relay: passes the intercepted event back to the game,
        // ensuring the keypress retains its effect in PoE when the app is not involved.
        nint findPoeHwnd = Native.FindWindow(Strings.PoeClass, Strings.PoeCaption);
        if (findPoeHwnd != nint.Zero)
        {
            Native.SendMessage(findPoeHwnd, Native.WM_KEYUP, new nint(shortcut.Keycode), nint.Zero);
        }
    }

    private static Window FindVisibleAuxiliaryView()
    {
        if (Application.Current is not { } application)
        {
            return null;
        }

        var windows = application.Windows;
        foreach (var name in Strings.WindowName.XiletradeWindowList)
        {
            foreach (Window window in windows)
            {
                if (window.IsVisible && window.Name == name)
                    return window;
            }
        }
        return null;
    }
}
