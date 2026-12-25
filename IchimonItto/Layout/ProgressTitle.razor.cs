using Microsoft.AspNetCore.Components;

namespace IchimonItto.Layout;

public sealed partial class ProgressTitle
{
    [Parameter]
    [EditorRequired]
    public string Text { get; set; } = string.Empty;

    [Parameter]
    public int KnownCount { get; set; }

    [Parameter]
    public int TotalCount { get; set; }

    private int Percentage => TotalCount == 0 ? 0 : KnownCount * 100 / TotalCount;
}
