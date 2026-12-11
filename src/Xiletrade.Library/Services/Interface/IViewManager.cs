using System;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.GitHub.Contract;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Services.Interface;

/// <summary>
/// Handles application view creation, display, and global UI operations.
/// </summary>
/// <remarks>
/// Implementations may target different UI frameworks.
/// </remarks>
public interface IViewManager
{
    nint MainHandle { get; }

    void ShowMainView();
    bool IsVisibleMainView();
    bool IsVisibleConfigView();
    bool IsVisibleAuxiliaryView();
    void CloseMainView();
    void ShowConfigView();
    void ShowEditorView();
    void ShowRegexView();
    void ShowPopupView(string imgName);
    Task ShowStartView();
    void ShowUpdateView(GitHubRelease release);
    void ShowWhisperView(Tuple<FetchDataListing, OfferInfo> data);
    void CloseOpenedView(ConfigShortcut shortcut);
    PoeState GetPoeWindowState();
    void ClearFocus();

    /// <summary>File selection of the system, in the documents folder by default.</summary>
    /// <param name="filterName">Name of the file type displayed.</param>
    /// <param name="extension">Extension of the files, without dot (e.g. "json").</param>
    /// <returns>Path of the file selected, null : cancelled.</returns>
    Task<string> ShowOpenFileViewAsync(string title, string filterName, string extension);

    /// <summary>File creation of the system, in the documents folder by default.</summary>
    /// <param name="fileName">Name of the file suggested.</param>
    /// <returns>Path of the file to write, null : cancelled.</returns>
    Task<string> ShowSaveFileViewAsync(string title, string filterName, string extension, string fileName);
    void SetMainHandle(object view);
    void ShutDownNativeApp(int exitCode = 0);
}
