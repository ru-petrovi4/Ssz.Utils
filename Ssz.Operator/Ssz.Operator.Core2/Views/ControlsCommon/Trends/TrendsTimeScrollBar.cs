using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Ssz.Operator.Core.ControlsCommon.Trends
{
    /// <summary>
    ///     The trends a <see cref="TrendsTimeScrollBar"/> scrolls: the view models of the trends,
    ///     those of the addons with their own base class too.
    /// </summary>
    public interface ITimeScrollableTrends : INotifyPropertyChanged
    {
        DateRange VisibleDateRange { get; }

        void Zoom(DateRange dateRangeToBecomeVisible);
    }

    /// <summary>
    ///     Scrolls the trends of a plot view through the time with a horizontal scroll bar.
    ///     <para>
    ///         The scroll bar is in visible ranges: 0, its right end, is where the trends follow the
    ///         current time, -1 one range before, and so on back to the history it allows, a day at
    ///         least. Where the current time is in the visible range while following it (at the right
    ///         edge, or before it in the plots that show some future) is kept from the first range.
    ///     </para>
    /// </summary>
    public sealed class TrendsTimeScrollBar
    {
        #region construction and destruction

        /// <summary>
        ///     The view model is the data context of the plot view.
        /// </summary>
        public TrendsTimeScrollBar(Control plotView, ScrollBar scrollBar)
        {
            _plotView = plotView;
            _scrollBar = scrollBar;

            _scrollBar.AllowAutoHide = false;
            _scrollBar.SmallChange = 0.1;
            _scrollBar.LargeChange = 0.9;
            _scrollBar.ViewportSize = 1;
            _scrollBar.ValueChanged += OnScrollBarValueChanged;

            _plotView.DataContextChanged += (s, e) => SetViewModel(_plotView.DataContext as ITimeScrollableTrends);
            _plotView.Loaded += (s, e) => SubscribeToTimer();
            _plotView.Unloaded += (s, e) => UnsubscribeFromTimer();
            if (_plotView.IsLoaded)
                SubscribeToTimer();

            SetViewModel(_plotView.DataContext as ITimeScrollableTrends);
        }

        #endregion

        #region public functions

        public static readonly TimeSpan History = TimeSpan.FromDays(1);

        public const double MinimumHistoryRanges = 4;

        public void Update()
        {
            ITimeScrollableTrends? viewModel = _viewModel;
            if (viewModel is null)
                return;

            DateRange visibleDateRange = viewModel.VisibleDateRange;
            double rangeSeconds = visibleDateRange.Range.TotalSeconds;
            if (rangeSeconds <= 0)
                return;

            DateTime now = DateTime.Now;
            if (_nowFraction is null)
            {
                double fraction = visibleDateRange.Percentage(now);
                _nowFraction = fraction >= 0 && fraction <= 1 ? fraction : 1;
            }

            double value = (visibleDateRange.Maximum - GetMaximumAtEnd(now, visibleDateRange.Range)).TotalSeconds / rangeSeconds;
            if (value > -EndTolerance)
                value = 0;
            double minimum = -Math.Max(History.TotalSeconds / rangeSeconds, MinimumHistoryRanges);

            _updating = true;
            try
            {
                _scrollBar.Minimum = Math.Min(minimum, value);
                _scrollBar.Maximum = 0;
                _scrollBar.ViewportSize = 1;
                _scrollBar.Value = value;
            }
            finally
            {
                _updating = false;
            }
        }

        #endregion

        #region private functions

        private DateTime GetMaximumAtEnd(DateTime now, TimeSpan range)
        {
            return now + TimeSpan.FromTicks((long)(range.Ticks * (1 - (_nowFraction ?? 1))));
        }

        private void SetViewModel(ITimeScrollableTrends? viewModel)
        {
            if (ReferenceEquals(viewModel, _viewModel))
                return;

            if (_viewModel is not null)
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = viewModel;
            _nowFraction = null;
            if (_viewModel is not null)
                _viewModel.PropertyChanged += OnViewModelPropertyChanged;

            Update();
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is null || e.PropertyName == nameof(ITimeScrollableTrends.VisibleDateRange))
                Update();
        }

        private void OnScrollBarValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
        {
            ITimeScrollableTrends? viewModel = _viewModel;
            if (_updating || viewModel is null)
                return;

            TimeSpan range = viewModel.VisibleDateRange.Range;
            // Near enough the right end is the end: the trends follow the current time again.
            double value = e.NewValue > -EndTolerance ? 0 : e.NewValue;
            DateTime maximum = GetMaximumAtEnd(DateTime.Now, range) + TimeSpan.FromTicks((long)(range.Ticks * value));
            viewModel.Zoom(new DateRange(maximum - range, maximum));
        }

        private void SubscribeToTimer()
        {
            if (_subscribedToTimer)
                return;
            DsProject.Instance.GlobalUITimerEvent += OnGlobalUITimerEvent;
            _subscribedToTimer = true;
        }

        private void UnsubscribeFromTimer()
        {
            if (!_subscribedToTimer)
                return;
            DsProject.Instance.GlobalUITimerEvent -= OnGlobalUITimerEvent;
            _subscribedToTimer = false;
        }

        private void OnGlobalUITimerEvent(int phase)
        {
            if (phase != 0)
                return;

            // While the trends are scrolled back, the current time goes away from them.
            Update();
        }

        #endregion

        #region private fields

        private const double EndTolerance = 0.01;

        private readonly Control _plotView;
        private readonly ScrollBar _scrollBar;
        private ITimeScrollableTrends? _viewModel;
        private double? _nowFraction;
        private bool _updating;
        private bool _subscribedToTimer;

        #endregion
    }
}
