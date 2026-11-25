using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Views;

/// <summary>
/// PAP editor area. The code-behind only translates mouse and keyboard input into
/// calls on PapEditorViewModel and applies zoom and scroll position to the drawing area.
/// </summary>
public partial class PapEditorView : UserControl
{
    private enum DragMode { None, MoveSelection, Connect, SelectBox, Pan }

    private static readonly Cursor MoveCursor = new(StandardCursorType.SizeAll);

    private DragMode _dragMode;
    private NodeViewModel? _connectSource;
    private Point _dragStart;
    private Point _panStart;
    private Vector _panStartOffset;
    private bool _centerViewPending = true;
    private PapEditorViewModel? _subscribedViewModel;

    public PapEditorView()
    {
        InitializeComponent();

        DrawingRoot.PointerPressed += OnDrawingPointerPressed;
        DrawingRoot.PointerMoved += OnDrawingPointerMoved;
        DrawingRoot.PointerReleased += OnDrawingPointerReleased;
        DrawingRoot.PointerWheelChanged += OnDrawingPointerWheelChanged;
        Scroller.KeyDown += OnScrollerKeyDown;
        Scroller.ScrollChanged += (_, _) => UpdateVisibleCenter();
        Scroller.SizeChanged += (_, _) => UpdateVisibleCenter();
        Scroller.LayoutUpdated += (_, _) => TryCenterView();

        // Enter applies the text, Shift+Enter inserts a line break (handled before the TextBox sees the key).
        TextField.AddHandler(KeyDownEvent, OnTextFieldKeyDown, RoutingStrategies.Tunnel);
        TextField.LostFocus += (_, _) => ViewModel?.CommitText();
    }

    private PapEditorViewModel? ViewModel => DataContext as PapEditorViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedViewModel.CenterViewRequested -= OnCenterViewRequested;
        }
        _subscribedViewModel = ViewModel;
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            _subscribedViewModel.CenterViewRequested += OnCenterViewRequested;
        }
        ApplyZoom();
        _centerViewPending = true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PapEditorViewModel.Zoom))
        {
            ApplyZoom();
        }
    }

    private void ApplyZoom()
    {
        double zoom = ViewModel?.Zoom ?? 1.0;
        ZoomHost.LayoutTransform = new ScaleTransform(zoom, zoom);
        UpdateVisibleCenter();
    }

    private void OnCenterViewRequested(object? sender, EventArgs e)
    {
        // Scrolling is only possible after the next layout pass (canvas size may have changed).
        _centerViewPending = true;
        Scroller.InvalidateMeasure();
    }

    /// <summary>Scrolls so that the view model's home point is in the middle of the visible area.</summary>
    private void TryCenterView()
    {
        if (!_centerViewPending || ViewModel is not { } viewModel || Scroller.Viewport.Width <= 0)
        {
            return;
        }
        _centerViewPending = false;
        Scroller.Offset = new Vector(
            viewModel.HomeX * viewModel.Zoom - Scroller.Viewport.Width / 2,
            viewModel.HomeY * viewModel.Zoom - Scroller.Viewport.Height / 2);
        UpdateVisibleCenter();
    }

    /// <summary>Tells the view model which part of the drawing area is visible (for new elements).</summary>
    private void UpdateVisibleCenter()
    {
        if (ViewModel is not { } viewModel || Scroller.Viewport.Width <= 0)
        {
            return;
        }
        viewModel.VisibleCenterX = (Scroller.Offset.X + Scroller.Viewport.Width / 2) / viewModel.Zoom;
        viewModel.VisibleCenterY = (Scroller.Offset.Y + Scroller.Viewport.Height / 2) / viewModel.Zoom;
    }

    private void OnDrawingPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }
        PointerPoint point = e.GetCurrentPoint(DrawingRoot);

        // Right mouse button: move the sheet (scroll) while the button is held down.
        if (point.Properties.IsRightButtonPressed)
        {
            _dragMode = DragMode.Pan;
            _panStart = e.GetPosition(Scroller);
            _panStartOffset = Scroller.Offset;
            DrawingRoot.Cursor = MoveCursor;
            e.Pointer.Capture(DrawingRoot);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        // Focus the drawing area so that the Delete key works (this also applies the text field).
        Scroller.Focus();
        Control? source = e.Source as Control;
        _dragStart = point.Position;

        switch (source?.DataContext)
        {
            case NodeViewModel node when source.Classes.Contains("anchor"):
                // Start connecting: drag from an anchor to another element.
                viewModel.SelectNode(node);
                _dragMode = DragMode.Connect;
                _connectSource = node;
                PreviewLine.StartPoint = point.Position;
                PreviewLine.EndPoint = point.Position;
                PreviewLine.IsVisible = true;
                e.Pointer.Capture(DrawingRoot);
                break;

            case NodeViewModel node when e.ClickCount == 2:
                // Double click: edit the text of the element.
                viewModel.SelectNode(node);
                TextField.Focus();
                TextField.SelectAll();
                break;

            case NodeViewModel node:
                // Clicking an element that is part of a multiple selection keeps the selection,
                // so that all selected elements are moved together.
                if (!node.IsSelected)
                {
                    viewModel.SelectNode(node);
                }
                viewModel.BeginMove();
                _dragMode = DragMode.MoveSelection;
                e.Pointer.Capture(DrawingRoot);
                break;

            case EdgeViewModel edge:
                viewModel.SelectEdge(edge);
                break;

            default:
                // Empty area: clear the selection and start a selection box.
                viewModel.ClearSelection();
                _dragMode = DragMode.SelectBox;
                UpdateSelectionBox(point.Position);
                SelectionBox.IsVisible = true;
                e.Pointer.Capture(DrawingRoot);
                break;
        }
        e.Handled = true;
    }

    private void OnDrawingPointerMoved(object? sender, PointerEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }
        Point position = e.GetPosition(DrawingRoot);

        switch (_dragMode)
        {
            case DragMode.Pan:
                // Position relative to the visible area, so it does not change while scrolling.
                Scroller.Offset = _panStartOffset - (e.GetPosition(Scroller) - _panStart);
                break;
            case DragMode.MoveSelection:
                viewModel.MoveSelectionBy(position.X - _dragStart.X, position.Y - _dragStart.Y);
                break;
            case DragMode.Connect:
                PreviewLine.EndPoint = position;
                break;
            case DragMode.SelectBox:
                UpdateSelectionBox(position);
                break;
        }
    }

    private void OnDrawingPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            Point position = e.GetPosition(DrawingRoot);
            switch (_dragMode)
            {
                case DragMode.MoveSelection:
                    viewModel.CompleteMove();
                    break;
                case DragMode.Connect when _connectSource is not null:
                    NodeViewModel? target = viewModel.FindNodeAt(position.X, position.Y);
                    if (target is not null)
                    {
                        viewModel.Connect(_connectSource, target);
                    }
                    break;
                case DragMode.SelectBox:
                    viewModel.SelectInRectangle(_dragStart.X, _dragStart.Y, position.X, position.Y);
                    break;
            }
        }

        PreviewLine.IsVisible = false;
        SelectionBox.IsVisible = false;
        DrawingRoot.Cursor = null;
        _dragMode = DragMode.None;
        _connectSource = null;
        e.Pointer.Capture(null);
    }

    private void UpdateSelectionBox(Point position)
    {
        Canvas.SetLeft(SelectionBox, Math.Min(_dragStart.X, position.X));
        Canvas.SetTop(SelectionBox, Math.Min(_dragStart.Y, position.Y));
        SelectionBox.Width = Math.Abs(position.X - _dragStart.X);
        SelectionBox.Height = Math.Abs(position.Y - _dragStart.Y);
    }

    /// <summary>The mouse wheel zooms (scrolling is done with the right mouse button).</summary>
    private void OnDrawingPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }
        double delta = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
        if (delta != 0)
        {
            viewModel.ZoomBy(delta > 0 ? 1 : -1);
        }
        e.Handled = true; // the ScrollViewer must not scroll
    }

    private void OnScrollerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && ViewModel is { } viewModel && viewModel.DeleteSelectionCommand.CanExecute(null))
        {
            viewModel.DeleteSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnTextFieldKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            // Insert a line break at the caret (replacing a selection).
            string text = TextField.Text ?? "";
            int start = Math.Min(TextField.SelectionStart, TextField.SelectionEnd);
            int end = Math.Max(TextField.SelectionStart, TextField.SelectionEnd);
            TextField.Text = text.Remove(start, end - start).Insert(start, "\n");
            TextField.CaretIndex = start + 1;
        }
        else
        {
            ViewModel?.CommitText();
        }
        e.Handled = true;
    }
}
