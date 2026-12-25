namespace IchimonItto.Services;

/// <summary>問題データの形式が正しくない場合の例外です。Messageは画面にそのまま表示します。</summary>
public sealed class DeckFormatException(string message) : Exception(message);
