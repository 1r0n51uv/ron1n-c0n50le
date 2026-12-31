using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.Text;

namespace C0n50le.Ui;

/// <summary>
/// A text that is never cut off with "…". When it does not fit it scrolls to its end (down when it wraps over
/// <see cref="MaxLines"/> lines, sideways when it is a single line), rests a moment, fades out and starts again from the
/// beginning. When it fits, or while it is not <see cref="Active"/>, it just sits there. With animations off it is cut
/// with "…" as a plain text would be.
/// </summary>
public sealed class ScrollingText : Panel
{
    // Pixels a second. A description scrolls at reading pace, about a line every two seconds; a title on one line can
    // go faster, since the eye follows a single line.
    private const float Speed = 42f, LineSpeed = 14f;
    private const float RestStart = 1.8f, RestEnd = 1.4f, LinesRestStart = 3.5f, LinesRestEnd = 3f, Fade = 0.35f;

    private readonly TextBlock _text = new();
    private double _overflow;
    private bool _vertical;
    private bool _scrolls;
    private double _animatedOverflow = -1;
    private bool _animatedActive;

    public ScrollingText()
    {
        Children.Add(_text);
        Unloaded += (_, _) => Stop();
        Loaded += (_, _) => InvalidateArrange();
    }

    public static readonly DependencyProperty TextProperty = Register(nameof(Text), "", (self, value) => self._text.Text = (string)value, true);
    public static readonly DependencyProperty FontSizeProperty = Register(nameof(FontSize), 15d, (self, value) => self._text.FontSize = (double)value, true);
    public static readonly DependencyProperty FontWeightProperty = Register(nameof(FontWeight), Microsoft.UI.Text.FontWeights.Normal,
        (self, value) => self._text.FontWeight = (FontWeight)value, true);
    public static readonly DependencyProperty ForegroundProperty = Register<Brush?>(nameof(Foreground), null,
        (self, value) => self._text.Foreground = value as Brush, false);
    public static readonly DependencyProperty TextAlignmentProperty = Register(nameof(TextAlignment), TextAlignment.Left,
        (self, value) => self._text.TextAlignment = (TextAlignment)value, true);
    public static readonly DependencyProperty LineHeightProperty = Register(nameof(LineHeight), 0d, (self, value) =>
    {
        self._text.LineHeight = (double)value;
        self._text.LineStackingStrategy = (double)value > 0 ? LineStackingStrategy.BlockLineHeight : LineStackingStrategy.MaxHeight;
    }, true);
    /// <summary>The lines that fit before it scrolls; 0 is a single line that scrolls sideways.</summary>
    public static readonly DependencyProperty MaxLinesProperty = Register(nameof(MaxLines), 0, (_, _) => { }, true);
    /// <summary>Shows only the whole lines that fit the height it is given, up to <see cref="MaxLines"/>.</summary>
    public static readonly DependencyProperty FitHeightProperty = Register(nameof(FitHeight), false, (_, _) => { }, true);
    /// <summary>False keeps it still, starting from its beginning (a card that is not the focused one).</summary>
    public static readonly DependencyProperty ActiveProperty = Register(nameof(Active), true, (_, _) => { }, false);

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
    public FontWeight FontWeight { get => (FontWeight)GetValue(FontWeightProperty); set => SetValue(FontWeightProperty, value); }
    public Brush? Foreground { get => (Brush?)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public TextAlignment TextAlignment { get => (TextAlignment)GetValue(TextAlignmentProperty); set => SetValue(TextAlignmentProperty, value); }
    public double LineHeight { get => (double)GetValue(LineHeightProperty); set => SetValue(LineHeightProperty, value); }
    public int MaxLines { get => (int)GetValue(MaxLinesProperty); set => SetValue(MaxLinesProperty, value); }
    public bool FitHeight { get => (bool)GetValue(FitHeightProperty); set => SetValue(FitHeightProperty, value); }
    public bool Active { get => (bool)GetValue(ActiveProperty); set => SetValue(ActiveProperty, value); }

    private static DependencyProperty Register<T>(string name, T fallback, Action<ScrollingText, object> apply, bool remeasure) =>
        DependencyProperty.Register(name, typeof(T), typeof(ScrollingText), new PropertyMetadata(fallback, (d, e) =>
        {
            var self = (ScrollingText)d;
            apply(self, e.NewValue!);
            if (remeasure) self.InvalidateMeasure();
            else self.InvalidateArrange();
        }));

    /// <summary>Sets <see cref="Active"/> on every scrolling text inside a card (the one that has the focus scrolls).</summary>
    public static void SetActive(DependencyObject root, bool active)
    {
        if (root is ScrollingText text) text.Active = active;
        else if (root is ContentControl { Content: DependencyObject content }) SetActive(content, active);
        else if (root is Panel panel)
            foreach (var child in panel.Children) SetActive(child, active);
    }

    protected override Size MeasureOverride(Size available)
    {
        _vertical = MaxLines > 0;
        _scrolls = Motion.Enabled(Motion.Reduce);
        _text.TextTrimming = _scrolls ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        if (_vertical)
        {
            _text.TextWrapping = TextWrapping.Wrap;
            var line = LineHeight > 0 ? LineHeight : Math.Max(1, FontSize * 1.35);
            var lines = FitHeight && !double.IsInfinity(available.Height)
                ? Math.Clamp((int)(available.Height / line), 1, MaxLines) : MaxLines;
            _text.MaxLines = _scrolls ? 0 : lines;
            var width = double.IsInfinity(available.Width) ? 4000 : available.Width;
            _text.Measure(new Size(width, double.PositiveInfinity));
            var view = Math.Min(_text.DesiredSize.Height, lines * line);
            _overflow = _scrolls ? Math.Max(0, _text.DesiredSize.Height - lines * line - 1) : 0;
            return new Size(Math.Min(width, _text.DesiredSize.Width), view);
        }
        _text.TextWrapping = TextWrapping.NoWrap;
        _text.MaxLines = 1;
        _text.Measure(new Size(_scrolls ? double.PositiveInfinity : available.Width, double.PositiveInfinity));
        var natural = _text.DesiredSize.Width;
        var shown = double.IsInfinity(available.Width) ? natural : Math.Min(natural, available.Width);
        _overflow = _scrolls ? Math.Max(0, natural - shown - 1) : 0;
        return new Size(shown, _text.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (_vertical) _text.Arrange(new Rect(0, 0, final.Width, Math.Max(final.Height, _text.DesiredSize.Height)));
        else _text.Arrange(new Rect(0, 0, Math.Max(final.Width, _text.DesiredSize.Width), final.Height));
        Clip = new RectangleGeometry { Rect = new Rect(0, 0, final.Width, final.Height) };
        if (_overflow != _animatedOverflow || Active != _animatedActive) Restart();
        return final;
    }

    private void Restart()
    {
        _animatedOverflow = _overflow;
        _animatedActive = Active;
        Stop();
        if (!Active || _overflow < 1 || !_scrolls) return;

        var visual = ElementCompositionPreview.GetElementVisual(_text);
        ElementCompositionPreview.SetIsTranslationEnabled(_text, true);
        var compositor = visual.Compositor;
        var travel = (float)_overflow;
        var move = Math.Max(1.5f, travel / (_vertical ? LineSpeed : Speed));
        var restStart = _vertical ? LinesRestStart : RestStart;
        var total = Fade + restStart + move + (_vertical ? LinesRestEnd : RestEnd) + Fade;
        float At(float seconds) => Math.Clamp(seconds / total, 0f, 1f);

        // Rests at the start, scrolls to the end at a steady pace, rests there, then (after the fade) the next turn
        // begins again from the start.
        var end = _vertical ? new Vector3(0, -travel, 0) : new Vector3(-travel, 0, 0);
        var position = compositor.CreateVector3KeyFrameAnimation();
        position.InsertKeyFrame(0, Vector3.Zero);
        position.InsertKeyFrame(At(Fade + restStart), Vector3.Zero);
        position.InsertKeyFrame(At(Fade + restStart + move), end, compositor.CreateLinearEasingFunction());
        position.InsertKeyFrame(1, end, compositor.CreateStepEasingFunction());
        position.Duration = TimeSpan.FromSeconds(total);
        position.IterationBehavior = AnimationIterationBehavior.Forever;

        var opacity = compositor.CreateScalarKeyFrameAnimation();
        opacity.InsertKeyFrame(0, 0);
        opacity.InsertKeyFrame(At(Fade), 1);
        opacity.InsertKeyFrame(At(total - Fade), 1);
        opacity.InsertKeyFrame(1, 0);
        opacity.Duration = TimeSpan.FromSeconds(total);
        opacity.IterationBehavior = AnimationIterationBehavior.Forever;

        visual.StartAnimation("Translation", position);
        visual.StartAnimation("Opacity", opacity);
    }

    private void Stop()
    {
        var visual = ElementCompositionPreview.GetElementVisual(_text);
        // The property must exist before it can be stopped or reset.
        ElementCompositionPreview.SetIsTranslationEnabled(_text, true);
        visual.StopAnimation("Translation");
        visual.StopAnimation("Opacity");
        visual.Opacity = 1;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
    }
}
