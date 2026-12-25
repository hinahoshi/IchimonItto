namespace IchimonItto.Models;

/// <summary>フォルダ内の単元です。</summary>
public sealed record Deck(string Title, IReadOnlyList<Card> Cards)
{
    /// <summary>このブラウザに追加された単元かどうかを取得します。</summary>
    public bool IsImported { get; init; }
}
