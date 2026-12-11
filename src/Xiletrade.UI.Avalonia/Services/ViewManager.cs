using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.GitHub.Contract;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Services.Extension;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Services.Linux;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.Shared.Interop.Windows;
using Xiletrade.Library.ViewModels.Update;
using Xiletrade.Library.ViewModels.Whisper;
using Xiletrade.Library.Views;
using Xiletrade.UI.Avalonia.Views;

namespace Xiletrade.UI.Avalonia.Services;

/// <remarks>
/// Avalonia UI Framework implementation of the IViewManager interface. 
/// </remarks>
public class ViewManager : IViewManager
{
    private readonly IServiceProvider _sp;
    private readonly IUIService _ui;

    // View content cleared upon closing
    private IViewBase _configView;
    private IViewBase _regexView;
    private IViewBase _editorView;
    private PopView _popView;

    private IViewBase MainView => _sp.GetRequiredService<IMainView>();
    private IViewBase ConfigView => _sp.GetRequiredService<IConfigView>();
    private IViewBase StartView => _sp.GetRequiredService<IStartView>();
    private IViewBase RegexView => _sp.GetRequiredService<IRegexView>();
    private IViewBase EditorView => _sp.GetRequiredService<IEditorView>();

    public nint MainHandle { get; private set; }

    public ViewManager(IServiceProvider sp, IUIService ui, ILogger<ViewManager> logger)
    {
        _sp = sp;
        _ui = ui;

#if DEBUG
        logger.LogInformation("Service launched");
#endif
    }

    public void CloseMainView() => MainView.Close();

    public bool IsVisibleMainView() => MainView.IsVisible;

    public bool IsVisibleConfigView() => _configView is { IsVisible: true };

    public bool IsVisibleAuxiliaryView() => FindVisibleAuxiliaryView() is not null;

    public void SetMainHandle(object view)
    {
        if (view is not Window win)
        {
            throw new ArgumentException("The provided view must be an Avalonia window.", nameof(view));
        }
        MainHandle = win.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
    }

    public void ShowConfigView()
    {
        CloseMainView();
        _configView?.Close();
        _configView = ConfigView;
        _configView.Show();
    }

    public void ShowEditorView()
    {
        _configView?.Close();
        _editorView?.Close();
        _editorView = EditorView;
        _editorView.Show();
    }

    public void ShowMainView()
    {
        var view = MainView;
        _ui.Invoke(view.Show);
    }

    public void ShowRegexView()
    {
        CloseMainView();
        _regexView?.Close();
        _regexView = RegexView;
        _regexView.Show();
    }

    public void ShowPopupView(string imgName)
    {
        CloseMainView();
        _popView?.Close();
        _popView = new PopView(imgName); // viewmodel not used.
    }

    public Task ShowStartView()
    {
        ShowAndWait(StartView);
        return Task.CompletedTask;
    }

    public void ShowUpdateView(GitHubRelease release)
    {
        var window = new UpdateView(_sp.CreateInstance<UpdateViewModel>(release));
        ShowAndWait(window);
    }

    public void ShowWhisperView(Tuple<FetchDataListing, OfferInfo> data)
    {
        var window = new WhisperListView(_sp.CreateInstance<WhisperViewModel>(data));
        window.Show();
    }

    public void ClearFocus()
    {
        if (MainView is Window win)
        {
            win?.Focus();
        }
    }

    public async Task<string> ShowOpenFileViewAsync(string title, string filterName, string extension)
    {
        if (MainView is not TopLevel topLevel)
        {
            return null;
        }
        var storage = topLevel.StorageProvider;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [GetFileType(filterName, extension)],
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Documents)
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string> ShowSaveFileViewAsync(string title, string filterName, string extension, string fileName)
    {
        if (MainView is not TopLevel topLevel)
        {
            return null;
        }
        var storage = topLevel.StorageProvider;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = fileName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [GetFileType(filterName, extension)],
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Documents)
        });
        return file?.TryGetLocalPath();
    }

    private static FilePickerFileType GetFileType(string filterName, string extension)
        => new(filterName) { Patterns = [$"*.{extension}"] };

    public void ShutDownNativeApp(int exitCode = 0)
    {
        if (Application.Current?.ApplicationLifetime 
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown(exitCode);
        }
    }

    // private

    /// <summary>
    /// Works like a dialog, blocks code execution and waits for the view to be closed.
    /// </summary>
    /// <param name="view"></param>
    private static void ShowAndWait(IViewBase view)
    {
        if (view is not Window win)
        {
            return;
        }

        var frame = new DispatcherFrame();
        win.Closed += (_, _) => frame.Continue = false;
        win.Show();
        Dispatcher.UIThread.PushFrame(frame); // blocks here, but the UI keeps running
    }

    public PoeState GetPoeWindowState()
    {
        if (OperatingSystem.IsWindows())
        {
            return GetWinPoeState();
        }
        if (OperatingSystem.IsLinux())
        {
            return GetLinuxPoeState();
        }
        return PoeState.NotLaunched;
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
        if (OperatingSystem.IsWindows())
        {
            RelayCloseShortcut(shortcut);
        }
    }

    [SupportedOSPlatform("linux")]
    private PoeState GetLinuxPoeState() => _sp.GetRequiredService<LinuxDesktopService>().GetPoeState();

    private static Window FindVisibleAuxiliaryView()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var win in desktop.Windows)
            {
                if (win.IsVisible && win is IConfigView or IEditorView or WhisperListView or PopView or IRegexView)
                {
                    return win;
                }
            }
        }
        return null;
    }

    [SupportedOSPlatform("windows")]
    private static PoeState GetWinPoeState()
    {
        nint findPoeHwnd = Native.FindWindow(Strings.PoeClass, Strings.PoeCaption);
        bool poeLaunched = findPoeHwnd.ToInt32() > 0;
        bool poeFocused = Native.GetForegroundWindow().Equals(findPoeHwnd);

        return poeFocused ? PoeState.LaunchedAndFocused :
            poeLaunched ? PoeState.Launched : PoeState.NotLaunched;
    }

    [SupportedOSPlatform("windows")]
    private static void RelayCloseShortcut(ConfigShortcut shortcut)
    {
        // In case the shortcut is not correctly unregistered.
        // Acts as a relay: passes the intercepted event back to the game,
        // ensuring the keypress retains its effect in PoE when the app is not involved.
        nint findPoeHwnd = Native.FindWindow(Strings.PoeClass, Strings.PoeCaption);
        if (findPoeHwnd != nint.Zero)
        {
            Native.SendMessage(findPoeHwnd, Native.WM_KEYUP, new nint(shortcut.Keycode), nint.Zero);
        }
    }
}
