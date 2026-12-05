using Ssz.Operator.Core.ControlsCommon.Trends.GenericTrends;
using Ssz.Operator.Core.ControlsPlay;
using Ssz.Operator.Core.DsShapes;
using Ssz.Operator.Core.DsShapes.Trends;

namespace Ssz.Operator.Core.DsShapeViews;

public class TrendGroupDsShapeView : DsShapeViewBase
{
    #region construction and destruction

    public TrendGroupDsShapeView(TrendGroupDsShape dsShape, ControlsPlay.Frame? frame)
        : base(dsShape, frame)
    {
        Control = new TrendGroupControl();
        Content = Control;
    }

    protected override void Dispose(bool disposing)
    {
        if (Disposed) return;

        if (disposing)
            Control.Dispose();

        base.Dispose(disposing);
    }

    #endregion

    #region protected functions

    protected TrendGroupControl Control { get; }

    protected override void OnDsShapeChanged(string? propertyName)
    {
        base.OnDsShapeChanged(propertyName);

        var dsShape = (TrendGroupDsShape) DsShapeViewModel.DsShape;

        if (propertyName is null || propertyName == nameof(dsShape.DsTrendItemsCollection))
        {
            // As in WPF: the items find the constants of the shape (%(TAG) of a faceplate, say)
            // through it, and the trends belong to the window the shape is shown in.
            foreach (DsTrendItem dsTrendItem in dsShape.DsTrendItemsCollection)
                dsTrendItem.ParentItem = dsShape;
            Control.Jump(dsShape.DsTrendItemsCollection, Frame?.PlayWindow);
        }

        if (propertyName is null || propertyName == nameof(dsShape.Background))
        {
            Control.Background = dsShape.Background.GetBrush(dsShape.Container);
        }

        // The chart takes its colors when its template is applied, which is after the shape has
        // first set them, so they go through the plot view, which keeps them.
        if (propertyName is null || propertyName == nameof(dsShape.ChartBackground))
            Control.MainGenericTrendsPlotView.ChartBackground = dsShape.ChartBackground.GetBrush(dsShape.Container);

        if (propertyName is null || propertyName == nameof(dsShape.ChartGridBrush))
            Control.MainGenericTrendsPlotView.ChartGridBrush = dsShape.ChartGridBrush.GetBrush(dsShape.Container);

        if (propertyName is null || propertyName == nameof(dsShape.ChartAxisBrush))
            Control.MainGenericTrendsPlotView.ChartAxisBrush = dsShape.ChartAxisBrush.GetBrush(dsShape.Container);

        if (propertyName is null || propertyName == nameof(dsShape.TrendsInfoTableVisibility))
        {
            // Goes through the control so that the legend toggle button stays in sync.
            Control.IsTrendsInfoTableVisible = dsShape.TrendsInfoTableVisibility;
        }

        if (propertyName is null || propertyName == nameof(dsShape.TrendsAxisXVisibility))
        {
            if (Control.MainGenericTrendsPlotView.XAxis is not null)
                Control.MainGenericTrendsPlotView.XAxis.IsAxisVisible = dsShape.TrendsAxisXVisibility;
        }

        if (propertyName is null || propertyName == nameof(dsShape.TrendsAxisYVisibility))
        {
            if (Control.MainGenericTrendsPlotView.YAxis is not null)
                Control.MainGenericTrendsPlotView.YAxis.IsAxisVisible = dsShape.TrendsAxisYVisibility;
        }

        if (propertyName is null || propertyName == nameof(dsShape.TrendsScrollbarsVisibility))
        {
            if (Control.MainGenericTrendsPlotView.HorizontalScrollBar is not null)
                Control.MainGenericTrendsPlotView.HorizontalScrollBar.IsVisible =
                    dsShape.TrendsScrollbarsVisibility;
        }
    }

    #endregion
}
