using IchimonItto.Models;

namespace IchimonItto.Services;

/// <summary>1回分の出題の進み具合を保持します。</summary>
public sealed class StudySession
{
    private Card[] _cards = [];
    private bool?[] _results = [];

    public string FolderName { get; private set; } = string.Empty;

    public bool IsReversed { get; private set; }

    public bool IsAnswerVisible { get; private set; }

    public int Index { get; private set; }

    /// <summary>各問の結果を取得します。未回答の問題はnullです。</summary>
    public IReadOnlyList<bool?> Results => _results;

    public bool HasStarted => _cards.Length > 0;

    public bool IsFinished => Index >= _cards.Length;

    public Card Current => _cards[Index];

    public string Front => IsReversed ? Current.Answer : Current.Question;

    public string Back => IsReversed ? Current.Question : Current.Answer;

    public int KnownCount => _results.Count(result => result == true);

    /// <summary>「まだ」と答えた問題を取得します。</summary>
    public IReadOnlyList<Card> RemainingCards => _cards.Where((_, index) => _results[index] == false).ToList();

    public void Start(string folderName, IEnumerable<Card> cards, bool isShuffled, bool isReversed)
    {
        FolderName = folderName;
        IsReversed = isReversed;
        _cards = cards.ToArray();
        _results = new bool?[_cards.Length];
        Index = 0;
        IsAnswerVisible = false;

        if (isShuffled)
        {
            Random.Shared.Shuffle(_cards);
        }
    }

    public void ShowAnswer()
    {
        IsAnswerVisible = true;
    }

    public void Record(bool isKnown)
    {
        _results[Index] = isKnown;
        Index++;
        IsAnswerVisible = false;
    }

    /// <summary>1問前に戻り、答え直せるようにします。</summary>
    public void GoBack()
    {
        Index--;
        _results[Index] = null;
        IsAnswerVisible = false;
    }
}
