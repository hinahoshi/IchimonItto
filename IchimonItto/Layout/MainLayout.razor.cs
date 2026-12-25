using IchimonItto.Services;
using Microsoft.AspNetCore.Components;

namespace IchimonItto.Layout;

public sealed partial class MainLayout
{
    private bool _isLoaded;

    [Inject]
    private DeckLibrary Library { get; set; } = default!;

    [Inject]
    private StudyProgress Progress { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await Library.LoadAsync();
        await Progress.LoadAsync();
        _isLoaded = true;
    }
}
