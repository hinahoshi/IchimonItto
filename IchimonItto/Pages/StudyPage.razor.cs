using IchimonItto.Models;
using IchimonItto.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace IchimonItto.Pages;

public sealed partial class StudyPage
{
    private const int DenseTickCount = 40;

    private ElementReference _studyElement;

    [Inject]
    private StudySession Session { get; set; } = default!;

    [Inject]
    private StudyProgress Progress { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    protected override void OnInitialized()
    {
        // 再読み込みで出題の途中経過が消えた場合は、選び直してもらいます。
        if (!Session.HasStarted)
        {
            Navigation.NavigateTo("", replace: true);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && Session.HasStarted && !Session.IsFinished)
        {
            await FocusAsync();
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Repeat)
        {
            return;
        }

        switch (args.Key)
        {
            case " " or "Enter" when !Session.IsAnswerVisible:
                await ShowAnswerAsync();
                break;
            case "ArrowLeft" when Session.IsAnswerVisible:
                await RecordAsync(false);
                break;
            case "ArrowRight" when Session.IsAnswerVisible:
                await RecordAsync(true);
                break;
        }
    }

    private async Task ShowAnswerAsync()
    {
        Session.ShowAnswer();
        await FocusAsync();
    }

    private async Task RecordAsync(bool isKnown)
    {
        var card = Session.Current;
        Session.Record(isKnown);
        await Progress.MarkAsync(card, isKnown);

        if (!Session.IsFinished)
        {
            await FocusAsync();
        }
    }

    private async Task GoBackAsync()
    {
        Session.GoBack();
        await FocusAsync();
    }

    private void Restart(IReadOnlyList<Card> cards)
    {
        Session.Start(Session.FolderName, cards, true, Session.IsReversed);
    }

    // 押したボタンが消えてもキー操作を続けられるように、出題欄へフォーカスを戻します。
    private ValueTask FocusAsync()
    {
        return _studyElement.FocusAsync(true);
    }
}
