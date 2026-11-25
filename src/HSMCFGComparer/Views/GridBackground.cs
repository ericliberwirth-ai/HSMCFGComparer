using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Views;

/// <summary>
/// White drawing area with a visible 10 px grid (background of the PAP editor).
/// </summary>
public class GridBackground : Control, ICustomHitTest
{
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE4)), 1);

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        context.FillRectangle(Brushes.White, new Rect(size));

        for (double x = 0; x <= size.Width; x += PapEditorViewModel.GridSize)
        {
            context.DrawLine(GridPen, new Point(x, 0), new Point(x, size.Height));
        }
        for (double y = 0; y <= size.Height; y += PapEditorViewModel.GridSize)
        {
            context.DrawLine(GridPen, new Point(0, y), new Point(size.Width, y));
        }
    }

    /// <summary>The whole area reacts to clicks (click on empty area clears the selection).</summary>
    public bool HitTest(Point point) => true;
}
