namespace IchimonItto.Services;

/// <summary>ほかのLLMに問題を作らせるための依頼文を組み立てます。</summary>
public static class PromptBuilder
{
    private const string DefaultFolderName = "内容に合うフォルダ名";
    private const string DefaultSource = "（この下に教材の文章を貼るか、ファイルを添付してください）";

    public static string Build(string folderName, string source)
    {
        var folder = string.IsNullOrWhiteSpace(folderName) ? DefaultFolderName : EscapeQuotes(folderName.Trim());
        var content = string.IsNullOrWhiteSpace(source) ? DefaultSource : source.Trim();

        return $$"""
            下の「教材」から一問一答の問題を作り、指定の形式のJSONだけを出力してください。

            # 出力形式
            ```json
            {
              "folder": "{{folder}}",
              "decks": [
                {
                  "title": "単元名",
                  "cards": [
                    {
                      "question": "問題文",
                      "answer": "答え",
                      "explanation": "補足の説明"
                    }
                  ]
                }
              ]
            }
            ```

            # 項目の決まり
            - folder は上の値をそのまま使う。「{{DefaultFolderName}}」の場合だけ、内容に合う名前に置き換える。
            - decks は教材の章や話題ごとに分ける。1つの話題だけなら1件でよい。
            - explanation は覚える助けになる補足を1〜2文で書く。不要なら項目ごと省く。
            - 値はすべて文字列にする。数値も "1945" のように引用符で囲む。
            - 文字列の中の " は \" 、改行は \n と書く。
            - HTML、Markdown、LaTeXは使わない。数式は x² や √2 のような文字で書く。

            # 問題の決まり
            - 1問で問うことは1つにし、答えが1つに決まる問題文にする。
            - 答えは単語か短い1文にする。
            - 英単語と訳のように対になる内容は、question と answer に語句だけを書く（例: "Hello" と "こんにちは"）。問題と答えを入れ替えて出題することがあるため。
            - 問題文だけを読んで意味が通るようにし、「上の表では」のように教材を指す言い方をしない。
            - 問題文に答えを含めない。
            - 教材に書かれている内容だけを使い、重要な点を漏らさない。同じ内容の問題は作らない。
            - 教材が問題と答えの形になっている場合は、その文面をできるだけ保つ。

            # 教材
            {{content}}
            """;
    }

    private static string EscapeQuotes(string text)
    {
        return text.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
