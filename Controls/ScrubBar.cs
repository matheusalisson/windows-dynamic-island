using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>Draggable bar (progress / volume) that thickens on hover.</summary>
public sealed class ScrubBar : Grid
{
    private const double Thin = 5, Thick = 9;
    private readonly Border _track;
    private readonly Border _fill;

    public double Value { get; private set; }
    public bool IsDragging { get; private set; }

    public event Action<double>? Dragging;
    public event Action<double>? Committed;

    public Brush FillBrush
    {
        get => _fill.Background;
        set => _fill.Background = value;
    }

    public ScrubBar()
    {
        Height = 20;
        Background = Brushes.Transparent;
        Cursor = Cursors.Hand;

        _track = new Border
        {
            Height = Thin,
            CornerRadius = new CornerRadius(Thick / 2),
            Background = new SolidColorBrush(Color.FromArgb(0x3A, 0xFF, 0xFF, 0xFF)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _fill = new Border
        {
            Height = Thin,
            Width = 0,
            CornerRadius = new CornerRadius(Thick / 2),
            Background = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Children.Add(_track);
        Children.Add(_fill);

        SizeChanged += (_, _) => UpdateFill();
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.4;
    }

    public void SetFraction(double fraction)
    {
        if (IsDragging) return;
        Value = double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);
        UpdateFill();
    }

    private void UpdateFill() => _fill.Width = Math.Max(0, ActualWidth * Value);

    private void SetThick(bool thick)
    {
        var anim = new DoubleAnimation(thick ? Thick : Thin, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        _track.BeginAnimation(HeightProperty, anim);
        _fill.BeginAnimation(HeightProperty, anim);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        SetThick(true);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsDragging) SetThick(false);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsEnabled) return;
        IsDragging = true;
        CaptureMouse();
        Track(e);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsDragging) Track(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsDragging) return;
        Finish();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (IsDragging) Finish();
    }

    private void Finish()
    {
        IsDragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (!IsMouseOver) SetThick(false);
        Committed?.Invoke(Value);
    }

    private void Track(MouseEventArgs e)
    {
        double x = e.GetPosition(this).X;
        Value = ActualWidth > 0 ? Math.Clamp(x / ActualWidth, 0, 1) : 0;
        UpdateFill();
        Dragging?.Invoke(Value);
    }
}
