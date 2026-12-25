using IchimonItto.Models;
using IchimonItto.Services;
using Microsoft.AspNetCore.Components;

namespace IchimonItto.Pages;

public sealed partial class FolderPage
{
    private const int ExampleMaxLength = 24;

    private readonly HashSet<string> _selectedDeckTitles = [];
    private readonly HashSet<string> _openDeckTitles = [];

    private DeckFolder? _folder;
    private string _exportUrl = string.Empty;
    private string _message = string.Empty;
    private bool _isReversed;
    private bool _isUnknownOnly;
    private bool _isShuffled = true;

    [SupplyParameterFromQuery]
    public string? Name { get; set; }

    [Inject]
    private DeckLibrary Library { get; set; } = default!;

    [Inject]
    private StudyProgress Progress { get; set; } = default!;

    [Inject]
    private StudySession Session { get; set; } = default!;

    [Inject]
    private BrowserService Browser { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    private bool AreAllDecksSelected => _selectedDeckTitles.Count == _folder!.Decks.Count;

    private Card ExampleCard => _folder!.Decks[0].Cards[0];

    private IReadOnlyList<Card> TargetCards => _folder!.Decks
        .Where(deck => _selectedDeckTitles.Contains(deck.Title))
        .SelectMany(deck => deck.Cards)
        .Where(card => !_isUnknownOnly || !Progress.IsKnown(card))
        .ToList();

    public static string CreateUrl(string folderName)
    {
        return $"folder?name={Uri.EscapeDataString(folderName)}";
    }

    protected override void OnParametersSet()
    {
        if (_folder is not null && _folder.Name == Name)
        {
            return;
        }

        LoadFolder();
        _selectedDeckTitles.Clear();
        _openDeckTitles.Clear();
        _message = string.Empty;

        if (_folder is not null)
        {
            _selectedDeckTitles.UnionWith(_folder.Decks.Select(deck => deck.Title));
        }
    }

    private static void Toggle(HashSet<string> titles, string title)
    {
        if (!titles.Remove(title))
        {
            titles.Add(title);
        }
    }

    private static string Shorten(string text)
    {
        return text.Length > ExampleMaxLength ? $"{text[..ExampleMaxLength]}…" : text;
    }

    private void LoadFolder()
    {
        _folder = Library.Find(Name);
        _exportUrl = _folder is null
            ? string.Empty
            : $"data:application/json;charset=utf-8,{Uri.EscapeDataString(DeckJson.Serialize([_folder]))}";
    }

    private void ToggleAllDecks()
    {
        if (AreAllDecksSelected)
        {
            _selectedDeckTitles.Clear();
        }
        else
        {
            _selectedDeckTitles.UnionWith(_folder!.Decks.Select(deck => deck.Title));
        }
    }

    private void Start()
    {
        Session.Start(_folder!.Name, TargetCards, _isShuffled, _isReversed);
        Navigation.NavigateTo("study");
    }

    private async Task RemoveDeckAsync(Deck deck)
    {
        if (!await Browser.ConfirmAsync($"「{deck.Title}」を削除しますか？ 元に戻せません。"))
        {
            return;
        }

        var isRemoved = await Library.TryRemoveAsync(_folder!.Name, deck.Title);
        _message = isRemoved ? string.Empty : "ブラウザに保存できず、削除できませんでした。";
        LoadFolder();

        if (_folder is null)
        {
            Navigation.NavigateTo("");
            return;
        }

        _openDeckTitles.Remove(deck.Title);
        _selectedDeckTitles.IntersectWith(_folder.Decks.Select(item => item.Title));
    }

    private async Task ResetProgressAsync()
    {
        if (await Browser.ConfirmAsync("このフォルダの覚えた記録をすべて消しますか？"))
        {
            await Progress.ResetAsync(_folder!.Cards);
        }
    }
}
