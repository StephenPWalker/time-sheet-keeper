using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace TimeSheetKeeper.App;

public interface IFileDialogService
{
    /// <summary>Asks where to save a spreadsheet. Returns null if cancelled.</summary>
    Task<string?> PickSavePathAsync(string suggestedFileName);

    void OpenWithDefaultApp(string path);
}

public class FileDialogService(TopLevel topLevel) : IFileDialogService
{
    public static string DefaultExportFolder
    {
        get
        {
            // MyDocuments can be empty on some Linux setups; fall back to ~/Documents.
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(docs))
                docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
            return Path.Combine(docs, "Timesheets");
        }
    }

    public async Task<string?> PickSavePathAsync(string suggestedFileName)
    {
        Directory.CreateDirectory(DefaultExportFolder);
        if (!topLevel.StorageProvider.CanSave)
            return FallbackPath(suggestedFileName);

        try
        {
            var start = await topLevel.StorageProvider.TryGetFolderFromPathAsync(DefaultExportFolder);
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export timesheet",
                SuggestedFileName = suggestedFileName,
                DefaultExtension = "xlsx",
                SuggestedStartLocation = start,
                ShowOverwritePrompt = true,
                FileTypeChoices = [new FilePickerFileType("Excel workbook") { Patterns = ["*.xlsx"] }],
            });
            return file?.TryGetLocalPath();
        }
        catch (Exception)
        {
            // The native/portal dialog isn't available (common on minimal Linux desktops):
            // save into the default export folder instead.
            return FallbackPath(suggestedFileName);
        }
    }

    /// <summary>A path in the default export folder that doesn't overwrite an existing file.</summary>
    private static string FallbackPath(string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName), ext = Path.GetExtension(fileName);
        string path = Path.Combine(DefaultExportFolder, fileName);
        for (int i = 2; File.Exists(path); i++)
            path = Path.Combine(DefaultExportFolder, $"{stem} ({i}){ext}");
        return path;
    }

    public void OpenWithDefaultApp(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
