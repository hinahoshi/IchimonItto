using IchimonItto.Models;
using IchimonItto.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace IchimonItto.Pages;

public sealed partial class ImportPage
{
    private const int MaxFileCount = 50;
    private const long MaxFileSize = 5 * 1024 * 1024;

    private readonly List<string> _errors = [];

    private IReadOnlyList<DeckFolder> _folders = [];
    private string _folderName = string.Empty;
    private string _source = string.Empty;
    private string _json = string.Empty;
    private string _copyMessage = string.Empty;

    [Inject]
    private DeckLibrary Library { get; set; } = default!;

    [Inject]
    private BrowserService Browser { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    private string Prompt => PromptBuilder.Build(_folderName, _source);

    private async Task CopyPromptAsync()
    {
        var isCopied = await Browser.TryCopyAsync(Prompt);
        _copyMessage = isCopied ? "コピーしました" : "コピーできませんでした。「依頼文を見る」から選択してコピーしてください。";
    }

    private void HandleJsonInput(ChangeEventArgs args)
    {
        _json = args.Value?.ToString() ?? string.Empty;
        _errors.Clear();
        _folders = [];

        if (!string.IsNullOrWhiteSpace(_json) && TryParse(_json, string.Empty, out var folders))
        {
            _folders = folders;
        }
    }

    private async Task HandleFilesAsync(InputFileChangeEventArgs args)
    {
        _json = string.Empty;
        _errors.Clear();
        _folders = [];

        if (args.FileCount > MaxFileCount)
        {
            _errors.Add($"一度に選べるファイルは{MaxFileCount}個までです。");
            return;
        }

        var loadedFolders = new List<DeckFolder>();

        foreach (var file in args.GetMultipleFiles(MaxFileCount))
        {
            if (file.Size > MaxFileSize)
            {
                _errors.Add($"{file.Name}: 5MBを超えるファイルは読み込めません。");
                continue;
            }

            using var reader = new StreamReader(file.OpenReadStream(MaxFileSize));
            var text = await reader.ReadToEndAsync();

            if (TryParse(text, $"{file.Name}: ", out var folders))
            {
                loadedFolders.AddRange(folders);
            }
        }

        _folders = DeckFolder.Merge(loadedFolders);
    }

    private bool TryParse(string text, string errorPrefix, out IReadOnlyList<DeckFolder> folders)
    {
        try
        {
            folders = DeckJson.Parse(text);
            return true;
        }
        catch (DeckFormatException exception)
        {
            _errors.Add($"{errorPrefix}{exception.Message}");
            folders = [];
            return false;
        }
    }

    private bool IsReplacing(DeckFolder folder, Deck deck)
    {
        return Library.Find(folder.Name)?.Decks.Any(item => item.Title == deck.Title) == true;
    }

    private async Task ImportAsync()
    {
        if (!await Library.TryImportAsync(_folders))
        {
            _errors.Clear();
            _errors.Add("ブラウザの保存容量が足りず、追加できませんでした。使わない単元を削除してください。");
            return;
        }

        Navigation.NavigateTo(_folders.Count == 1 ? FolderPage.CreateUrl(_folders[0].Name) : "");
    }
}
