using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Ssz.Operator.Core.ControlsCommon
{
    /// <summary>
    ///     Gives the scroll bars of every DataGrid a place of their own.
    ///     <para>
    ///         The Fluent DataGrid lays its rows under its scroll bars, which are thin until the pointer
    ///         comes, and then widen over the rows: the last row, or the right column, was hidden as soon
    ///         as the pointer went to scroll (the legend of a mini trend, the alarm lists). Here the rows
    ///         stop where the scroll bars begin, and the scroll bars are always shown whole when they are
    ///         needed, as they were in WPF. The template sets the spans, above any style, so they are set
    ///         once the template is applied.
    ///     </para>
    /// </summary>
    public static class DataGridScrollBars
    {
        #region public functions

        public static void Install()
        {
            if (_installed)
                return;
            _installed = true;

            TemplatedControl.TemplateAppliedEvent.AddClassHandler<DataGrid>((dataGrid, e) => Apply(e.NameScope));
        }

        #endregion

        #region private functions

        private static void Apply(INameScope nameScope)
        {
            var rowsPresenter = nameScope.Find<Control>("PART_RowsPresenter");
            var verticalScrollBar = nameScope.Find<ScrollBar>("PART_VerticalScrollbar");
            var horizontalScrollBar = nameScope.Find<ScrollBar>("PART_HorizontalScrollbar");

            if (verticalScrollBar is not null)
                verticalScrollBar.AllowAutoHide = false;
            if (horizontalScrollBar is not null)
                horizontalScrollBar.AllowAutoHide = false;

            if (rowsPresenter?.GetVisualParent() is not Grid grid)
                return;

            int row = Grid.GetRow(rowsPresenter);
            int column = Grid.GetColumn(rowsPresenter);

            // The cells of the outer grid that the scroll bars sit in.
            Control? verticalCell = CellOf(verticalScrollBar, grid);
            Control? horizontalCell = CellOf(horizontalScrollBar, grid);

            if (horizontalCell is not null)
            {
                int horizontalRow = Grid.GetRow(horizontalCell);
                if (horizontalRow > row && Grid.GetRowSpan(rowsPresenter) > horizontalRow - row)
                    Grid.SetRowSpan(rowsPresenter, horizontalRow - row);
            }

            if (verticalCell is not null)
            {
                int verticalColumn = Grid.GetColumn(verticalCell);
                if (verticalColumn > column && Grid.GetColumnSpan(rowsPresenter) > verticalColumn - column)
                    Grid.SetColumnSpan(rowsPresenter, verticalColumn - column);
            }
        }

        /// <summary>
        ///     The child of the grid that holds the control, itself or one of its parents.
        /// </summary>
        private static Control? CellOf(Control? control, Grid grid)
        {
            if (control is null)
                return null;
            return control.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(c => c.GetVisualParent() == grid);
        }

        #endregion

        #region private fields

        private static bool _installed;

        #endregion
    }
}
