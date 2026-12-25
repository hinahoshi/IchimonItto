namespace IchimonItto.Models;

/// <summary>「2026冬 〇〇テスト」のように単元をまとめるフォルダです。</summary>
public sealed record DeckFolder(string Name, IReadOnlyList<Deck> Decks)
{
    public IEnumerable<Card> Cards => Decks.SelectMany(deck => deck.Cards);

    /// <summary>同名のフォルダと単元をまとめます。単元名が重なった場合は後のものを採用します。</summary>
    public static IReadOnlyList<DeckFolder> Merge(IEnumerable<DeckFolder> folders)
    {
        var merged = new List<DeckFolder>();

        foreach (var folder in folders)
        {
            var index = merged.FindIndex(item => item.Name == folder.Name);

            if (index < 0)
            {
                merged.Add(new DeckFolder(folder.Name, MergeDecks(folder.Decks)));
            }
            else
            {
                merged[index] = new DeckFolder(folder.Name, MergeDecks(merged[index].Decks.Concat(folder.Decks)));
            }
        }

        return merged;
    }

    private static IReadOnlyList<Deck> MergeDecks(IEnumerable<Deck> decks)
    {
        var merged = new List<Deck>();

        foreach (var deck in decks)
        {
            var index = merged.FindIndex(item => item.Title == deck.Title);

            if (index < 0)
            {
                merged.Add(deck);
            }
            else
            {
                merged[index] = deck;
            }
        }

        return merged;
    }
}
