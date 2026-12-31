using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using C0n50le.Core.Localization;
using C0n50le.Services;

namespace C0n50le;

/// <summary>
/// The wait while a game starts: the home gives way to the game's own background, held still, and its logo glides from
/// the top shelf to the centre and breathes (a small zoom in, zoom out) until the game's window is up. Back on the
/// home, everything is as usual.
/// </summary>
public sealed partial class MainWindow
{
    // The shortest the screen stays up, the longest it waits (a little more than the session waits for a window), and
    // how long the game's window is asked to come in front before the home shows again.
    private static readonly TimeSpan LaunchLeast = TimeSpan.FromMilliseconds(1600), LaunchMost = TimeSpan.FromSeconds(60),
        HandOver = TimeSpan.FromSeconds(6);
    private TimeSpan? _handOverSince;
    private readonly Stopwatch _launchWatch = new();
    private int _launchRound;

    private bool LaunchVisible => LaunchLayer.Visibility == Visibility.Visible;

    private void BeginLaunch()
    {
        var round = ++_launchRound;
        _launchDismissed = false;
        _handOverSince = null;
        var reduce = !Motion.Enabled(_prefs.ReduceMotion);
        var hasLogo = HeroLogo.Visibility == Visibility.Visible && HeroLogo.Source is not null;
        FrameworkElement from = hasLogo ? HeroLogo : HeroTitleText;
        FrameworkElement subject = hasLogo ? LaunchLogo : LaunchTitle;
        (hasLogo ? (FrameworkElement)LaunchTitle : LaunchLogo).Visibility = Visibility.Collapsed;

        // Where the logo is now, in window coordinates, so that it leaves from exactly there.
        from.UpdateLayout();
        var box = from.TransformToVisual(Root).TransformBounds(new Windows.Foundation.Rect(0, 0, from.ActualWidth, from.ActualHeight));
        if (box.Width < 1 || box.Height < 1) box = new Windows.Foundation.Rect(Root.ActualWidth * .05, Root.ActualHeight * .7, 400, 100);
        if (hasLogo) LaunchLogo.Source = HeroLogo.Source;
        else
        {
            // The home's title is laid out in the scaled stage: at its on-screen size it breaks the same way and fits its
            // box, where at the stage's 76 a two-word name wrapped into a box one line high and was cut.
            var factor = box.Width / Math.Max(1, from.ActualWidth);
            LaunchTitle.FontSize = HeroTitleText.FontSize * factor;
            LaunchTitle.LineHeight = HeroTitleText.LineHeight * factor;
            LaunchTitle.Text = Home.HeroTitle;
        }
        subject.Width = box.Width + 1;
        subject.Height = box.Height;
        subject.Visibility = Visibility.Visible;

        // The game's background as the home shows it now, without the shelf gradients and without moving.
        LaunchBackdrop.Source = _backdropPath is { } path ? LoadImage(path, 1920) : null;
        LaunchLayer.Visibility = Visibility.Visible;
        _launchWatch.Restart();

        var centre = new Vector2((float)Root.ActualWidth / 2, (float)Root.ActualHeight / 2);
        var start = new Vector2((float)(box.X + box.Width / 2), (float)(box.Y + box.Height / 2)) - centre;
        var fit = (float)Math.Min(Root.ActualHeight * (hasLogo ? .30 : .12) / box.Height, Root.ActualWidth * .5 / box.Width);
        var scale = Math.Max(1f, hasLogo ? fit : Math.Min(fit, 1.8f));

        var back = ElementCompositionPreview.GetElementVisual(LaunchBack);
        var logo = ElementCompositionPreview.GetElementVisual(subject);
        ElementCompositionPreview.SetIsTranslationEnabled(subject, true);
        logo.CenterPoint = new Vector3((float)box.Width / 2, (float)box.Height / 2, 0);
        logo.StopAnimation("Scale");
        logo.StopAnimation("Translation");
        if (reduce)
        {
            back.Opacity = 1;
            logo.Properties.InsertVector3("Translation", Vector3.Zero);
            logo.Scale = new Vector3(scale, scale, 1);
            return;
        }

        var compositor = back.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(.2f, .8f), new Vector2(.2f, 1));
        // Everything else dissolves into the background while the logo is already on its way.
        back.Opacity = 0;
        Motion.Fade(LaunchBack, 1, 480, false);
        Motion.Fade(Hero, 0, 220, false);
        logo.Properties.InsertVector3("Translation", new Vector3(start, 0));
        logo.Scale = Vector3.One;

        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var move = compositor.CreateVector3KeyFrameAnimation();
        move.InsertKeyFrame(1, Vector3.Zero, ease);
        move.Duration = TimeSpan.FromMilliseconds(850);
        logo.StartAnimation("Translation", move);
        var grow = compositor.CreateVector3KeyFrameAnimation();
        grow.InsertKeyFrame(1, new Vector3(scale, scale, 1), ease);
        grow.Duration = TimeSpan.FromMilliseconds(850);
        logo.StartAnimation("Scale", grow);
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (round != _launchRound || !LaunchVisible) return;
            // Then it breathes: a little closer, a little further, until the game takes over.
            var breathe = compositor.CreateVector3KeyFrameAnimation();
            var big = scale * 1.07f;
            var soft = compositor.CreateCubicBezierEasingFunction(new Vector2(.45f, 0), new Vector2(.55f, 1));
            breathe.InsertKeyFrame(0, new Vector3(scale, scale, 1));
            breathe.InsertKeyFrame(.5f, new Vector3(big, big, 1), soft);
            breathe.InsertKeyFrame(1, new Vector3(scale, scale, 1), soft);
            breathe.Duration = TimeSpan.FromSeconds(2.4);
            breathe.IterationBehavior = AnimationIterationBehavior.Forever;
            logo.StartAnimation("Scale", breathe);
        };
    }

    /// <summary>
    /// Called on every poll of the running game. Once its window is up the game is brought in front, over this screen,
    /// and only then the screen goes: the home never shows in between, nor stays over a game that opened behind it.
    /// </summary>
    private void UpdateLaunch()
    {
        if (!LaunchVisible || _launchDismissed) return;
        var elapsed = _launchWatch.Elapsed;
        if (elapsed > LaunchMost) { EndLaunch(fade: IsForeground); return; }
        if (_session is not { HasWindow: true } session || elapsed < LaunchLeast) return;
        if (!IsForeground) { EndLaunch(); return; }
        _handOverSince ??= elapsed;
        if (elapsed - _handOverSince > HandOver)
        {
            AppLog.Write("Il gioco non è passato in primo piano");
            EndLaunch(fade: true);
            return;
        }
        // The next poll finds the home behind and drops the screen; until then it is asked again.
        session.Resume();
    }

    /// <summary>B / Esc while waiting: back to the home. The game was already asked to start, so it still opens.</summary>
    private void DismissLaunch()
    {
        // Already fading out.
        if (_launchDismissed) return;
        _launchDismissed = true;
        AppLog.Write("Schermata di avvio chiusa dall'utente");
        EndLaunch(fade: true);
        FocusSelection();
        ShowToast(Strings.Get("LaunchDismissed"));
    }

    private bool _launchDismissed;

    /// <summary>Puts the home back as it was: the game is in front, closed, or never came.</summary>
    private void EndLaunch(bool fade = false)
    {
        if (!LaunchVisible) return;
        var round = ++_launchRound;
        void Finish()
        {
            if (round != _launchRound) return;
            foreach (UIElement element in new UIElement[] { LaunchLogo, LaunchTitle })
            {
                var visual = ElementCompositionPreview.GetElementVisual(element);
                visual.StopAnimation("Scale");
                // Only the one that flew has Translation: stopping it on the other threw, which ended the game's session
                // at its first window or, after B/Esc, closed c0n50le.
                ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                visual.StopAnimation("Translation");
            }
            LaunchLayer.Visibility = Visibility.Collapsed;
            LaunchBackdrop.Source = null;
            ElementCompositionPreview.GetElementVisual(LaunchLayer).Opacity = 1;
            var hero = ElementCompositionPreview.GetElementVisual(Hero);
            hero.StopAnimation("Opacity");
            hero.Opacity = 1;
        }
        if (!fade || !Motion.Enabled(_prefs.ReduceMotion)) { Finish(); return; }
        Motion.Fade(LaunchLayer, 0, 350, false);
        _ = Task.Delay(380).ContinueWith(_ => DispatcherQueue.TryEnqueue(Finish), TaskScheduler.Default);
    }
}
