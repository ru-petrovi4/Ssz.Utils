using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Ssz.Operator.Core.ControlsDesign;
using Ssz.Operator.Core.ControlsPlay;
using Ssz.Operator.Core.DsShapes;

namespace Ssz.Operator.Core.DsShapeViews
{
    public class ComplexDsShapeView : DsShapeViewBase
    {
        #region construction and destruction

        public ComplexDsShapeView(ComplexDsShape dsShape, ControlsPlay.Frame? frame)
            : base(dsShape, frame)
        {
            _complexDsShape = dsShape;
            _canvas = new Canvas();

            foreach (DsShapeBase sh in _complexDsShape.DsShapes)
            {
                var newDsShapeView = DsShapeViewFactory.New(sh, frame);
                if (newDsShapeView is null) continue;

                _dsShapeViewsList.Add(newDsShapeView);
                _canvas.Children.Add(newDsShapeView);
            }

            if (VisualDesignMode)
                ConnectionPointDsShapeViews = GetConnectionPointDsShapeViews().ToArray();

            // The shapes inside are laid out for the size the shape has now.
            _dsShapeViewModel = DsShapeViewModel;
            _laidOutWidth = _dsShapeViewModel.DesignWidth;
            _laidOutHeight = _dsShapeViewModel.DesignHeight;
            _dsShapeViewModel.PropertyChanged += DsShapeViewModelOnPropertyChanged;

            Content = _canvas;
        }


        protected override void Dispose(bool disposing)
        {
            if (Disposed) return;

            if (disposing)
            {
                try
                {
                    _canvas.Children.Clear();
                }
                catch
                {
                }

                _dsShapeViewModel.PropertyChanged -= DsShapeViewModelOnPropertyChanged;

                foreach (DsShapeViewBase dsShapeView in _dsShapeViewsList) dsShapeView.Dispose();
                _dsShapeViewsList.Clear();
            }

            base.Dispose(disposing);
        }

        #endregion

        #region public functions

        public DsShapeViewBase[] DsShapeViews => _canvas.Children.OfType<DsShapeViewBase>().ToArray();

        public ConnectionPointDsShapeView[]? ConnectionPointDsShapeViews { get; }

        public override void Initialize(PlayDrawingViewModel? playDrawingViewModel)
        {
            base.Initialize(playDrawingViewModel);

            foreach (var dsShapeView in _canvas.Children.OfType<DsShapeViewBase>())
            {
                dsShapeView.Initialize(playDrawingViewModel);
            }
        }

        public void UpdateModelLayer()
        {
            //if (ConnectionPointDsShapeViews is null) return;
            //foreach (var cpsv in ConnectionPointDsShapeViews)
            //{
            //    if (cpsv.ConnectionPointInfo is null) continue;
            //    ConnectionPointInfo connectionPointInfo = cpsv.ConnectionPointInfo;
            //    if (connectionPointInfo is null) continue;

            //    foreach (DesignConnectorDsShapeView dcsv in connectionPointInfo.BeginDesignConnectorDsShapeViews)
            //        dcsv.GeometryDsShapeView.UpdateModelLayer();

            //    foreach (DesignConnectorDsShapeView dcsv in connectionPointInfo.EndDesignConnectorDsShapeViews)
            //        dcsv.GeometryDsShapeView.UpdateModelLayer();
            //}
        }

        #endregion

        #region private functions

        private List<ConnectionPointDsShapeView> GetConnectionPointDsShapeViews()
        {
            var result = new List<ConnectionPointDsShapeView>();

            foreach (var sv in _canvas.Children)
            {
                var connectionPointDsShapeView = sv as ConnectionPointDsShapeView;
                if (connectionPointDsShapeView is not null)
                {
                    result.Add(connectionPointDsShapeView);
                    continue;
                }

                var csv = sv as ComplexDsShapeView;
                if (csv is not null) result.AddRange(csv.GetConnectionPointDsShapeViews());
            }

            return result;
        }

        private void DsShapeViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName != nameof(DsShapeViewModel.DesignWidth) &&
                args.PropertyName != nameof(DsShapeViewModel.DesignHeight))
                return;

            // The width and the height are often set one after the other; the shapes inside are
            // scaled once for both, as they were when this followed the layout.
            if (_isFitToSizePosted) return;
            _isFitToSizePosted = true;
            Dispatcher.UIThread.Post(FitDsShapesToSize, DispatcherPriority.Render);
        }

        /// <summary>
        ///     Scales the shapes inside to the size the shape has been given.
        ///     <para>
        ///         The scale is taken from the size of the shape itself, not from the size of the
        ///         canvas on screen. Avalonia rounds the size of a control to whole pixels, which WPF
        ///         did not, so a shape 163.9 wide gets a canvas 164 wide: scaling by the canvas took
        ///         that rounding for a resize, moved the shapes inside and marked every page that has
        ///         a group of a fractional size as changed as soon as it was opened.
        ///     </para>
        /// </summary>
        private void FitDsShapesToSize()
        {
            _isFitToSizePosted = false;
            if (Disposed) return;

            double width = _dsShapeViewModel.DesignWidth;
            double height = _dsShapeViewModel.DesignHeight;
            double scaleX = width / _laidOutWidth;
            double scaleY = height / _laidOutHeight;
            if (double.IsNaN(scaleX) || double.IsInfinity(scaleX) || scaleX <= 0 ||
                double.IsNaN(scaleY) || double.IsInfinity(scaleY) || scaleY <= 0)
                return; // A size of nothing has no shapes inside to scale back from later.

            _laidOutWidth = width;
            _laidOutHeight = height;

            if (scaleX != 1.0 || scaleY != 1.0)
                foreach (DsShapeBase dsShape in _complexDsShape.DsShapes)
                {
                    dsShape.Transform(scaleX, scaleY);
                }
        }

        #endregion

        #region private fields

        private readonly ComplexDsShape _complexDsShape;

        private readonly Canvas _canvas;

        private readonly List<DsShapeViewBase> _dsShapeViewsList = new();

        private readonly DsShapeViewModel _dsShapeViewModel;

        /// <summary>
        ///     The size of the shape the shapes inside were last laid out for.
        /// </summary>
        private double _laidOutWidth;

        private double _laidOutHeight;

        private bool _isFitToSizePosted;

        #endregion
    }
}