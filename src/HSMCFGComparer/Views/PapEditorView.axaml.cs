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

    /// <summary>Distance in pixels around the outline of an element from which a connection can be dragged.</summary>
    private const double OutlineTolerance = 7;

    private static readonly Cursor MoveCursor = new(StandardCursorType.SizeAll);
    private static readonly Cursor ConnectCursor = new(StandardCursorType.Cross);

    private DragMode _dragMode;
    private NodeViewModel? _connectSource;
    private Point _dragStart;
    private Point _panStart;
    private Vector _panStartOffset;
    private bool _centerViewPending = true;
    private Point? _zoomCenter;
    private Grid? _hoveredNodeGrid;
    private PapEditorViewModel? _subscribedViewModel;

    public PapEditorView()
    {
        InitializeComponent();

        DrawingRoot.PointerPressed += OnDrawingPointerPressed;
        DrawingRoot.PointerMoved += OnDrawingPointerMoved;
        DrawingRoot.PointerReleased += OnDrawingPointerReleased;
        DrawingRoot.PointerWheelChanged += OnDrawingPointerWheelChanged;
        DrawingRoot.PointerExited += (_, _) => UpdateOutlineHover(null, default);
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
        if (e.PropertyName == nameof(PapEditorViewModel.Zoom) && ViewModel is { } viewModel)
        {
            // Keep the canvas point that is currently in the middle of the view in the middle.
            _zoomCenter = new Point(viewModel.VisibleCenterX, viewModel.VisibleCenterY);
            ApplyZoom();
        }
    }

    private void ApplyZoom()
    {
        double zoom = ViewModel?.Zoom ?? 1.0;
        ZoomHost.LayoutTransform = new ScaleTransform(zoom, zoom);
        // The scroll position is corrected after the next layout pass (TryCenterView).
    }

    private void OnCenterViewRequested(object? sender, EventArgs e)
    {
        // Scrolling is only possible after the next layout pass (canvas size may have changed).
        _centerViewPending = true;
        Scroller.InvalidateMeasure();
    }

    /// <summary>
    /// After a layout pass: scrolls so that the requested canvas point (home point of a new or loaded
    /// flow chart, or the previous center when zooming) is in the middle of the visible area.
    /// </summary>
    private void TryCenterView()
    {
        if ((!_centerViewPending && _zoomCenter is null) || ViewModel is not { } viewModel || Scroller.Viewport.Width <= 0)
        {
            return;
        }
        Point target = _centerViewPending ? new Point(viewModel.HomeX, viewModel.HomeY) : _zoomCenter!.Value;
        _centerViewPending = false;
        _zoomCenter = null;
        Scroller.Offset = new Vector(
            target.X * viewModel.Zoom - Scroller.Viewport.Width / 2,
            target.Y * viewModel.Zoom - Scroller.Viewport.Height / 2);
        UpdateVisibleCenter();
    }

    /// <summary>Tells the view model which part of the drawing area is visible (for new elements).</summary>
    private void UpdateVisibleCenter()
    {
        // While a zoom is pending the scroll values are not up to date yet.
        if (ViewModel is not { } viewModel || Scroller.Viewport.Width <= 0 || _zoomCenter is not null)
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
            case NodeViewModel node when e.ClickCount < 2 && node.IsNearOutline(point.Position.X, point.Position.Y, OutlineTolerance):
                // Mouse on the outline: drag a connection to another element.
                viewModel.SelectNode(node);
                _dragMode = DragMode.Connect;
                _connectSource = node;
                ShowPreviewArrow(point.Position);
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
            case DragMode.None:
                UpdateOutlineHover(e.Source as Control, position);
                break;
            case DragMode.Pan:
                // Position relative to the visible area, so it does not change while scrolling.
                Scroller.Offset = _panStartOffset - (e.GetPosition(Scroller) - _panStart);
                break;
            case DragMode.MoveSelection:
                viewModel.MoveSelectionBy(position.X - _dragStart.X, position.Y - _dragStart.Y);
                break;
            case DragMode.Connect:
                ShowPreviewArrow(position);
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

        PreviewArrow.IsVisible = false;
        SelectionBox.IsVisible = false;
        DrawingRoot.Cursor = null;
        _dragMode = DragMode.None;
        _connectSource = null;
        e.Pointer.Capture(null);
    }

    /// <summary>Draws the preview arrow from the drag start to the current mouse position.</summary>
    private void ShowPreviewArrow(Point position)
    {
        PreviewArrow.Points = [(_dragStart.X, _dragStart.Y), (position.X, position.Y)];
        PreviewArrow.IsVisible = true;
    }

    /// <summary>
    /// Highlights the outline of the element under the mouse when a connection can be dragged
    /// from there, and shows the matching cursor (cross = connect, arrows = move).
    /// </summary>
    private void UpdateOutlineHover(Control? source, Point position)
    {
        Grid? nodeGrid = FindNodeGrid(source);
        if (_hoveredNodeGrid is not null && _hoveredNodeGrid != nodeGrid)
        {
            _hoveredNodeGrid.Classes.Set("connect", false);
        }
        _hoveredNodeGrid = nodeGrid;
        if (nodeGrid?.DataContext is not NodeViewModel node)
        {
            return;
        }

        bool onOutline = node.IsNearOutline(position.X, position.Y, OutlineTolerance);
        nodeGrid.Classes.Set("connect", onOutline);
        nodeGrid.Cursor = onOutline ? ConnectCursor : MoveCursor;
    }

    /// <summary>Returns the Grid of the element template that contains the control.</summary>
    private static Grid? FindNodeGrid(Control? control)
    {
        for (Control? current = control; current is not null; current = current.Parent as Control)
        {
            if (current is Grid grid && grid.Classes.Contains("node"))
            {
                return grid;
            }
        }
        return null;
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
