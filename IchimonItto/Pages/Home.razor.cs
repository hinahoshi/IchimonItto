using IchimonItto.Services;
using Microsoft.AspNetCore.Components;

namespace IchimonItto.Pages;

public sealed partial class Home
{
    [Inject]
    private DeckLibrary Library { get; set; } = default!;

    [Inject]
    private StudyProgress Progress { get; set; } = default!;
}
