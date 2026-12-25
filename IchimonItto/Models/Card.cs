namespace IchimonItto.Models;

/// <summary>一問一答の1問です。Idは所属と内容から決まり、覚えた記録の照合に使います。</summary>
public sealed record Card(string Id, string Question, string Answer, string Explanation);
