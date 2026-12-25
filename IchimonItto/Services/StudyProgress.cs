using IchimonItto.Models;

namespace IchimonItto.Services;

/// <summary>「覚えた」と答えた問題を記録します。</summary>
public sealed class StudyProgress(BrowserService browser)
{
    private const string StorageKey = "ichimonitto.known";
    private const char Separator = ',';

    private readonly BrowserService _browser = browser;
    private readonly HashSet<string> _knownIds = [];

    public async Task LoadAsync()
    {
        var value = await _browser.LoadAsync(StorageKey) ?? string.Empty;
        _knownIds.Clear();
        _knownIds.UnionWith(value.Split(Separator, StringSplitOptions.RemoveEmptyEntries));
    }

    public bool IsKnown(Card card)
    {
        return _knownIds.Contains(card.Id);
    }

    public async Task MarkAsync(Card card, bool isKnown)
    {
        if (isKnown)
        {
            _knownIds.Add(card.Id);
        }
        else
        {
            _knownIds.Remove(card.Id);
        }

        await SaveAsync();
    }

    public async Task ResetAsync(IEnumerable<Card> cards)
    {
        _knownIds.ExceptWith(cards.Select(card => card.Id));
        await SaveAsync();
    }

    private async Task SaveAsync()
    {
        await _browser.TrySaveAsync(StorageKey, string.Join(Separator, _knownIds));
    }
}
