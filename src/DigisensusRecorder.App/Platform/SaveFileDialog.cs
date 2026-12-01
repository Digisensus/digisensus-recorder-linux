using Avalonia.Platform.Storage;

namespace DigisensusRecorder.App;

public static class SaveFileDialog
{
    public static async Task<string?> ShowAsync(string suggestedName, string typeTitle, string extension)
    {
        if (FrontWindow.Current is not { } owner) return null;
        var saved = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(typeTitle) { Patterns = [$"*.{extension}"] }],
        });
        return saved?.TryGetLocalPath();
    }
}
