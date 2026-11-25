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
/// calls on PapEditorViewModel and applies the zoom factor to the drawing area.
/// </summary>
public partial class PapEditorView : UserControl
{
    private enum DragMode { None, MoveNode, Connect, Pan }

    private DragMode _dragMode;
    private NodeViewModel? _dragNode;
    private Point _dragStart;
    private Point _panStart;
    private Vector _panStartOffset;
    private double _nodeStartX;
    private double _nodeStartY;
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
        }
        _subscribedViewModel = ViewModel;
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
        ApplyZoom();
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

    /// <summary>Tells the view model which part of the drawing area is visible (for new elements).</summary>
    private void UpdateVisibleCenter()
    {
        if (ViewModel is not { } viewModel)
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

        switch (source?.DataContext)
        {
            case NodeViewModel node when source.Classes.Contains("anchor"):
                // Start connecting: drag from an anchor to another element.
                viewModel.SelectNode(node);
                _dragMode = DragMode.Connect;
                _dragNode = node;
                PreviewLine.StartPoint = point.Position;
                PreviewLine.EndPoint = point.Position;
                PreviewLine.IsVisible = true;
                e.Pointer.Capture(DrawingRoot);
                break;

            case NodeViewModel node:
                viewModel.SelectNode(node);
                if (e.ClickCount == 2)
                {
                    // Double click: edit the text of the element.
                    TextField.Focus();
                    TextField.SelectAll();
                }
                else
                {
                    _dragMode = DragMode.MoveNode;
                    _dragNode = node;
                    _dragStart = point.Position;
                    _nodeStartX = node.X;
                    _nodeStartY = node.Y;
                    e.Pointer.Capture(DrawingRoot);
                }
                break;

            case EdgeViewModel edge:
                viewModel.SelectEdge(edge);
                break;

            default:
                viewModel.ClearSelection();
                break;
        }
        e.Handled = true;
    }

    private void OnDrawingPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragMode == DragMode.Pan)
        {
            // Position relative to the visible area, so it does not change while scrolling.
            Point current = e.GetPosition(Scroller);
            Scroller.Offset = _panStartOffset - (current - _panStart);
            return;
        }
        if (ViewModel is not { } viewModel || _dragNode is null)
        {
            return;
        }
        Point position = e.GetPosition(DrawingRoot);

        if (_dragMode == DragMode.MoveNode)
        {
            viewModel.MoveNode(_dragNode,
                _nodeStartX + position.X - _dragStart.X,
                _nodeStartY + position.Y - _dragStart.Y);
        }
        else if (_dragMode == DragMode.Connect)
        {
            PreviewLine.EndPoint = position;
        }
    }

    private void OnDrawingPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ViewModel is { } viewModel && _dragNode is not null)
        {
            if (_dragMode == DragMode.MoveNode)
            {
                viewModel.CompleteMove(_dragNode, _nodeStartX, _nodeStartY);
            }
            else if (_dragMode == DragMode.Connect)
            {
                Point position = e.GetPosition(DrawingRoot);
                NodeViewModel? target = viewModel.FindNodeAt(position.X, position.Y);
                if (target is not null)
                {
                    viewModel.Connect(_dragNode, target);
                }
            }
        }

        PreviewLine.IsVisible = false;
        _dragMode = DragMode.None;
        _dragNode = null;
        e.Pointer.Capture(null);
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
