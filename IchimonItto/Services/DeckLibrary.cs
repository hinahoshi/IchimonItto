using IchimonItto.Models;

namespace IchimonItto.Services;

/// <summary>組み込みの問題と、ブラウザに追加された問題をまとめて管理します。</summary>
public sealed class DeckLibrary(BrowserService browser)
{
    private const string StorageKey = "ichimonitto.folders";
    private const string ResourcePrefix = "Decks/";

    private readonly BrowserService _browser = browser;
    private readonly List<string> _loadErrors = [];

    private IReadOnlyList<DeckFolder> _builtInFolders = [];

    public IReadOnlyList<DeckFolder> Folders { get; private set; } = [];

    public IReadOnlyList<string> LoadErrors => _loadErrors;

    public async Task LoadAsync()
    {
        _loadErrors.Clear();
        _builtInFolders = LoadBuiltInFolders();
        Refresh(await LoadImportedFoldersAsync());
    }

    public DeckFolder? Find(string? folderName)
    {
        return Folders.FirstOrDefault(folder => folder.Name == folderName);
    }

    /// <summary>問題を追加して保存します。同じフォルダの同名の単元は置き換えます。</summary>
    /// <returns>保存できた場合はtrue。</returns>
    public async Task<bool> TryImportAsync(IReadOnlyList<DeckFolder> folders)
    {
        // 別のタブで追加された問題を上書きしないように、保存済みの内容を読み直します。
        var current = await LoadImportedFoldersAsync();
        return await TrySaveAsync(DeckFolder.Merge(current.Concat(folders)));
    }

    public async Task<bool> TryRemoveAsync(string folderName, string deckTitle)
    {
        var current = await LoadImportedFoldersAsync();
        var remaining = current
            .Select(folder => folder.Name == folderName
                ? folder with { Decks = folder.Decks.Where(deck => deck.Title != deckTitle).ToList() }
                : folder)
            .Where(folder => folder.Decks.Count > 0)
            .ToList();
        return await TrySaveAsync(remaining);
    }

    private async Task<bool> TrySaveAsync(IReadOnlyList<DeckFolder> folders)
    {
        var isSaved = await _browser.TrySaveAsync(StorageKey, DeckJson.Serialize(folders));

        if (isSaved)
        {
            Refresh(folders);
        }

        return isSaved;
    }

    private void Refresh(IReadOnlyList<DeckFolder> importedFolders)
    {
        var markedFolders = importedFolders.Select(folder => folder with
        {
            Decks = folder.Decks.Select(deck => deck with { IsImported = true }).ToList(),
        });
        Folders = DeckFolder.Merge(_builtInFolders.Concat(markedFolders));
    }

    private async Task<IReadOnlyList<DeckFolder>> LoadImportedFoldersAsync()
    {
        var json = await _browser.LoadAsync(StorageKey);
        return string.IsNullOrEmpty(json) || json == "[]" ? [] : DeckJson.Parse(json);
    }

    private IReadOnlyList<DeckFolder> LoadBuiltInFolders()
    {
        var assembly = typeof(DeckLibrary).Assembly;
        var folders = new List<DeckFolder>();
        var resourceNames = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        foreach (var resourceName in resourceNames)
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)!;
            using var reader = new StreamReader(stream);

            try
            {
                folders.AddRange(DeckJson.Parse(reader.ReadToEnd()));
            }
            catch (DeckFormatException exception)
            {
                _loadErrors.Add($"{resourceName}: {exception.Message}");
            }
        }

        return DeckFolder.Merge(folders);
    }
}
