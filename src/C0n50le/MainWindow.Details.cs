using System.Numerics;
using C0n50le.Core.Audio;
using C0n50le.Core.Catalog;
using C0n50le.Core.Library;
using C0n50le.Core.Localization;
using C0n50le.Services;
using C0n50le.Ui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace C0n50le;

/// <summary>
/// A game's detail page. Everything follows from its title in the catalog: the logo, the pictures, the facts and the
/// description. The only thing to correct is the title itself, when the wrong one was matched.
/// </summary>
public sealed partial class MainWindow
{
    private Game? _detailsGame;

    /// <summary>The next alert's buttons that are not the usual grey/green, by index: "TvWarningButton" (leaving) or "TvDangerButton".</summary>
    private Dictionary<int, string>? _nextAlertTones;

    private bool DetailsOpen => DetailsPage.Visibility == Visibility.Visible;
    private bool PageOpen => SystemPage.Visibility == Visibility.Visible || DetailsOpen;

    private void OpenDetails(Game game)
    {
        if (PageOpen || IsOverlayOpen) return;
        _detailsGame = game;
        Sounds.Play(UiSound.Open);
        DetailsPage.Visibility = Visibility.Visible;
        HomePage.Visibility = Visibility.Collapsed;
        TopBar.Visibility = ShortcutBar.Visibility = HomeHints.Visibility = Visibility.Collapsed;
        PageDim.Opacity = 1;
        Motion.Fade(PageDim, 1, 220, _prefs.ReduceMotion);
        RenderDetails(0);
    }

    private void CloseDetails()
    {
        if (!DetailsOpen) return;
        Sounds.Play(UiSound.Back);
        DetailsPage.Visibility = Visibility.Collapsed;
        HomePage.Visibility = Visibility.Visible;
        AnimateHomeArrival();
        TopBar.Visibility = Visibility.Visible;
        UpdateShortcutBar();
        HomeHints.Visibility = Home.IsControllerMode ? Visibility.Visible : Visibility.Collapsed;
        Motion.Fade(PageDim, 0, 220, _prefs.ReduceMotion);
        var id = _detailsGame?.Id;
        _detailsGame = null;
        DetailsRows.Children.Clear();
        RenderCards();
        RefreshHero(fetch: false);
        if (id is not null && _games.FindIndex(game => game.Id == id) is >= 0 and var index) _selected = index;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, FocusSelection);
    }

    private void OnDetailsBackClick(object sender, RoutedEventArgs e) => CloseDetails();

    private void FocusDetails() => DetailsRows.Children.OfType<Button>().FirstOrDefault()?.Focus(FocusState.Keyboard);

    /// <summary>The card as it looks in the dock, the backgrounds in turn, and the rows.</summary>
    private void RenderDetails(int? focusRow = null)
    {
        if (_detailsGame is not { } game) return;
        var art = _prefs.ArtFor(game);
        var title = LibraryOrder.DisplayTitle(game, art);
        DetailsHeading.Text = title;
        DetailsSubtitle.Text = Strings.Get("GameDetails");
        DetailsCard.Children.Clear();
        DetailsCard.Children.Add(CardContent(title, art, _session?.Game.Id == game.Id, PlaytimeLabel(game)));
        // Beside the card: the rating square, then the facts wrapping under it.
        DetailsInfo.Children.Clear();
        foreach (var fact in GameBadges.For(game, art, SourceLabel(game.Source), PlaytimeLabel(game), 24, 520))
        {
            fact.HorizontalAlignment = HorizontalAlignment.Left;
            if (fact is TextBlock text) text.MaxLines = 4;
            DetailsInfo.Children.Add(fact);
        }
        DetailsBackgrounds.Children.Clear();
        foreach (var path in art.BackgroundsToShow(File.Exists).Take(5))
            DetailsBackgrounds.Children.Add(new Grid
            {
                Width = 88, Height = 50, CornerRadius = new CornerRadius(10), Background = ThemeManager.Brush("ControlBrush"),
                Children = { new Image { Source = LoadImage(path, 180), Stretch = Stretch.UniformToFill } }
            });

        DetailsRows.Children.Clear();
        DetailsFooter.Text = "";
        DetailRow("DetailsTitleRow", "DetailsTitleRowBody", art.IsMatched ? art.CatalogTitle : Strings.Get("TitleNotAssigned"), async () =>
        {
            var before = art.CatalogId;
            await SearchArtworkAsync(game);
            var after = _prefs.ArtFor(game);
            if (after.IsMatched && after.CatalogId != before) ShowToast(Strings.Format("TitleAssigned", after.CatalogTitle));
            RenderDetails(0);
        });
        DetailRow("EditGame", "EditGameBody", "", async () =>
        {
            // A starter card given an exe is a new game now: the page follows it.
            _detailsGame = await EditGameAsync(game);
            RenderDetails(1);
        });
        if (focusRow is { } row && row >= 0 && row < DetailsRows.Children.Count && DetailsRows.Children[row] is Button button)
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => button.Focus(FocusState.Keyboard));
    }

    private void DetailRow(string titleKey, string bodyKey, string value, Func<Task> action)
    {
        var button = Row(titleKey, bodyKey, value, chevron: true, DetailsRows, DetailsFooter);
        button.Click += async (_, _) =>
        {
            Sounds.Play(UiSound.Confirm);
            await RunAsync(action);
        };
    }
}
