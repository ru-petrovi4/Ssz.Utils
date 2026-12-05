using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Ssz.Operator.Core.Commands;
using Ssz.Operator.Core.Commands.DsCommandOptions;
using Ssz.Operator.Core.ControlsPlay;
using Ssz.Operator.Core.ControlsPlay.GenericPlay;
using Ssz.Operator.Core.DataAccess;
using Ssz.Utils.DataAccess;

namespace Ssz.Operator.Core.ControlsCommon
{
    public partial class GenericAlarmListControl : UserControl, IAlarmListControl
    {
        #region construction and destruction

        public GenericAlarmListControl()
        {
            InitializeComponent();
        }

        public GenericAlarmListControl(IList itemsSource)
        {
            InitializeComponent();

            MainListBox.ItemsSource = itemsSource;
        }

        #endregion

        #region public functions

        /// <summary>
        ///     Acknowledges the alarms the list shows now, those scrolled out of sight being left, as
        ///     the WPF list did.
        /// </summary>
        public void AckAlarms()
        {
            var eventIds = new List<EventId>(200);
            var viewport = new Rect(MainListBox.Bounds.Size);

            foreach (Control container in MainListBox.GetRealizedContainers())
            {
                if (!container.IsVisible || container.DataContext is not GenericDsAlarmInfoViewModel alarm ||
                    alarm.EventId is null)
                    continue;

                Point? topLeft = container.TranslatePoint(new Point(0, 0), MainListBox);
                if (topLeft is null)
                    continue;
                if (!viewport.Intersects(new Rect(topLeft.Value, container.Bounds.Size)))
                    continue;

                eventIds.Add(alarm.EventId);
            }

            if (eventIds.Count > 0)
                DsDataAccessProvider.Instance.AckAlarms(eventIds.ToArray());
        }

        #endregion

        #region private functions

        /// <summary>
        ///     Double click on an alarm shows the page of its tag.
        /// </summary>
        private void MainListBoxOnDoubleTapped(object? sender, TappedEventArgs e)
        {
            if (MainListBox.SelectedItem is not GenericDsAlarmInfoViewModel selectedItem)
                return;

            var dsPageDrawing = DsProject.Instance.AllDsPagesCacheFindDsPageDrawing(selectedItem.TagName)
                .FirstOrDefault();
            if (dsPageDrawing is not null && !dsPageDrawing.IsFaceplate)
                CommandsManager.NotifyCommand(PlayDsProjectView.GetPlayWindow(this)?.MainFrame,
                    CommandsManager.JumpCommand,
                    new JumpDsCommandOptions
                    {
                        TargetWindow = TargetWindow.RootWindow,
                        FileRelativePath = DsProject.Instance.GetFileRelativePath(dsPageDrawing.FileFullName)
                    });
        }

        #endregion
    }
}
