using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace GTEX.PosAssistant.Controls;

public partial class PosTitleBar : UserControl
{
    private Window? _window;
    public PosTitleBar() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window is null) return;
        _window.PropertyChanged += OnWindowPropertyChanged;
        CaptionText.Text = _window.Title;
        UpdateButtons();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null) _window.PropertyChanged -= OnWindowPropertyChanged;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.TitleProperty && _window is not null)
            CaptionText.Text = _window.Title;
        if (e.Property == Window.WindowStateProperty || e.Property == Window.CanMaximizeProperty ||
            e.Property == Window.CanMinimizeProperty) UpdateButtons();
    }

    private void UpdateButtons()
    {
        if (_window is null) return;
        var maximized = _window.WindowState == WindowState.Maximized;
        MaximizeIcon.IsVisible = !maximized;
        RestoreIcon.IsVisible = maximized;
        ToolTip.SetTip(MaximizeButton, maximized ? "Restore" : "Maximize");
        MinimizeButton.IsEnabled = _window.CanMinimize;
        MaximizeButton.IsEnabled = _window.CanMaximize;
    }

    private void ToggleWindow()
    {
        if (_window is { CanMaximize: true } w)
            w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void DragAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_window is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (e.ClickCount == 2) ToggleWindow();
        else _window.BeginMoveDrag(e);
    }

    private void Minimize(object? sender, RoutedEventArgs e)
    {
        if (_window is { CanMinimize: true } w) w.WindowState = WindowState.Minimized;
    }

    private void ToggleMaximize(object? sender, RoutedEventArgs e) => ToggleWindow();
    private void CloseWindow(object? sender, RoutedEventArgs e) => _window?.Close();
}
