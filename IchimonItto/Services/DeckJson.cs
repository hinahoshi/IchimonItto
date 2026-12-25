using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using IchimonItto.Models;

namespace IchimonItto.Services;

/// <summary>問題データのJSONを読み書きします。</summary>
public static class DeckJson
{
    private const ulong FnvOffsetBasis = 14695981039346656037;
    private const ulong FnvPrime = 1099511628211;

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonWriterOptions WriteOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = true,
    };

    /// <summary>LLMの返答をそのまま受け取れるように、前後の文章やコードブロックの記号を除いて読み込みます。</summary>
    /// <exception cref="DeckFormatException">形式が正しくない場合に発生します。</exception>
    public static IReadOnlyList<DeckFolder> Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(ExtractJson(text), ReadOptions);
            var root = document.RootElement;
            var folders = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().Select(ReadFolder).ToList()
                : [ReadFolder(root)];

            return folders.Count > 0
                ? DeckFolder.Merge(folders)
                : throw new DeckFormatException("フォルダが1つも入っていません。");
        }
        catch (JsonException exception)
        {
            var line = (exception.LineNumber ?? 0) + 1;
            throw new DeckFormatException($"JSONとして読めません。{line}行目付近の記号の過不足を確認するか、LLMに出力し直させてください。");
        }
    }

    public static string Serialize(IReadOnlyList<DeckFolder> folders)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, WriteOptions))
        {
            if (folders.Count == 1)
            {
                WriteFolder(writer, folders[0]);
            }
            else
            {
                writer.WriteStartArray();

                foreach (var folder in folders)
                {
                    WriteFolder(writer, folder);
                }

                writer.WriteEndArray();
            }
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string ExtractJson(string text)
    {
        var trimmed = text.Trim().TrimStart('\uFEFF');
        var fenceStart = trimmed.IndexOf("```", StringComparison.Ordinal);
        var searchStart = trimmed.StartsWith('{') || trimmed.StartsWith('[') || fenceStart < 0 ? 0 : fenceStart;
        var start = trimmed.IndexOfAny(['{', '['], searchStart);

        if (start < 0)
        {
            throw new DeckFormatException("JSONが見つかりません。{ から } までを含めて貼り付けてください。");
        }

        var end = trimmed.LastIndexOf(trimmed[start] == '{' ? '}' : ']');

        return end > start
            ? trimmed[start..(end + 1)]
            : throw new DeckFormatException("JSONが途中で切れています。LLMに続きを出力させるか、問題数を減らしてください。");
    }

    private static DeckFolder ReadFolder(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new DeckFormatException("フォルダは { } で囲んだ形にしてください。");
        }

        var name = ReadText(element, "folder");

        if (name.Length == 0)
        {
            throw new DeckFormatException("folder（フォルダ名）がありません。");
        }

        var decks = ReadArray(element, "decks", $"フォルダ「{name}」").Select(deck => ReadDeck(deck, name)).ToList();
        return new DeckFolder(name, decks);
    }

    private static Deck ReadDeck(JsonElement element, string folderName)
    {
        var title = ReadText(element, "title");

        if (title.Length == 0)
        {
            throw new DeckFormatException($"フォルダ「{folderName}」に title（単元名）のない単元があります。");
        }

        var cards = ReadArray(element, "cards", $"単元「{title}」")
            .Select((card, index) => ReadCard(card, index + 1, folderName, title))
            .DistinctBy(card => card.Id)
            .ToList();
        return new Deck(title, cards);
    }

    private static Card ReadCard(JsonElement element, int number, string folderName, string deckTitle)
    {
        var question = ReadText(element, "question");
        var answer = ReadText(element, "answer");

        if (question.Length == 0 || answer.Length == 0)
        {
            var missingName = question.Length == 0 ? "question" : "answer";
            throw new DeckFormatException($"単元「{deckTitle}」の{number}問目に {missingName} がありません。");
        }

        var id = CreateId(folderName, deckTitle, question, answer);
        return new Card(id, question, answer, ReadText(element, "explanation"));
    }

    private static IReadOnlyList<JsonElement> ReadArray(JsonElement element, string propertyName, string ownerName)
    {
        var hasItems = element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Array
            && property.GetArrayLength() > 0;

        return hasItems
            ? property.EnumerateArray().ToList()
            : throw new DeckFormatException($"{ownerName}の {propertyName} が空か、[ ] で囲まれていません。");
    }

    // 「1945」のような答えは、LLMが数値として出力することがあります。
    private static string ReadText(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var property))
        {
            return string.Empty;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString()!.Trim(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => property.GetRawText(),
            _ => string.Empty,
        };
    }

    private static void WriteFolder(Utf8JsonWriter writer, DeckFolder folder)
    {
        writer.WriteStartObject();
        writer.WriteString("folder", folder.Name);
        writer.WriteStartArray("decks");

        foreach (var deck in folder.Decks)
        {
            writer.WriteStartObject();
            writer.WriteString("title", deck.Title);
            writer.WriteStartArray("cards");

            foreach (var card in deck.Cards)
            {
                WriteCard(writer, card);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteCard(Utf8JsonWriter writer, Card card)
    {
        writer.WriteStartObject();
        writer.WriteString("question", card.Question);
        writer.WriteString("answer", card.Answer);

        if (card.Explanation.Length > 0)
        {
            writer.WriteString("explanation", card.Explanation);
        }

        writer.WriteEndObject();
    }

    // string.GetHashCodeは起動ごとに値が変わるため、保存用のIdにはFNV-1aを使います。
    private static string CreateId(params string[] parts)
    {
        var hash = FnvOffsetBasis;

        foreach (var value in Encoding.UTF8.GetBytes(string.Join('\u001F', parts)))
        {
            hash = unchecked((hash ^ value) * FnvPrime);
        }

        return hash.ToString("x16");
    }
}
