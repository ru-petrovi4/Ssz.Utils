using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Ssz.Operator.Core.Commands;
using Ssz.Operator.Core.ControlsPlay;

using Ssz.Operator.Core.DsShapes;

namespace Ssz.Operator.Core.DsShapeViews
{
    public class ComboBoxDsShapeView : ControlDsShapeView<ComboBox>
    {
        #region construction and destruction

        public ComboBoxDsShapeView(ComboBoxDsShape dsShape, ControlsPlay.Frame? frame)
            : base(new ComboBox(), dsShape, frame)
        {
            LookAsWpfComboBox();
        }

        #endregion

        #region protected functions

        protected override void OnDsShapeChanged(string? propertyName)
        {
            base.OnDsShapeChanged(propertyName);

            var dsShape = (ComboBoxDsShape) DsShapeViewModel.DsShape;
            if (propertyName is null || propertyName == nameof(dsShape.HorizontalContentAlignment))
                Control.SetConst(dsShape.Container,
                    ComboBox.HorizontalContentAlignmentProperty,
                    dsShape.HorizontalContentAlignment);
            if (propertyName is null || propertyName == nameof(dsShape.VerticalContentAlignment))
                Control.SetConst(dsShape.Container,
                    ComboBox.VerticalContentAlignmentProperty,
                    dsShape.VerticalContentAlignment);
            if (propertyName is null || propertyName == nameof(dsShape.MenuItemInfosCollection))
                if (!VisualDesignMode)
                    Control.ItemsSource = GetMenuItems();
            if (propertyName is null || propertyName == nameof(dsShape.SelectedIndexInfo))
                Control.SetBindingOrConst(dsShape.Container, ComboBox.SelectedIndexProperty,
                    dsShape.SelectedIndexInfo,
                    BindingMode.TwoWay,
                    UpdateSourceTrigger.Default, VisualDesignMode);
        }

        #endregion

        #region private functions

        /// <summary>
        ///     The look of a WPF ComboBox where the shape sets none of its own, as the drawings were made
        ///     for it: a light grey gradient with a grey border, and a small filled arrow in place of
        ///     Fluent's large chevron. These are styles, so the brushes a shape sets still win.
        /// </summary>
        private void LookAsWpfComboBox()
        {
            Styles.Add(new Style(x => x.OfType<ComboBox>())
            {
                Setters =
                {
                    new Setter(ComboBox.BackgroundProperty, new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                        GradientStops =
                        {
                            new GradientStop(Color.FromRgb(0xF0, 0xF0, 0xF0), 0),
                            new GradientStop(Color.FromRgb(0xE5, 0xE5, 0xE5), 1)
                        }
                    }),
                    new Setter(ComboBox.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0xAC, 0xAC, 0xAC)))
                }
            });
            // The template sets the glyph itself, above any style, so it is replaced once the template is there.
            Control.TemplateApplied += (s, e) =>
            {
                if (e.NameScope.Find<PathIcon>("DropDownGlyph") is not { } glyph)
                    return;
                glyph.Data = Geometry.Parse("M 0 0 L 3.5 4 L 7 0 Z");
                glyph.Width = 7;
                glyph.Height = 4;
                glyph.Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60));
            };
        }

        private IEnumerable<object> GetMenuItems()
        {
            var dsShape = (ComboBoxDsShape) DsShapeViewModel.DsShape;
            var container = dsShape.Container;
            var result = new List<object>();
            foreach (ICloneable item in dsShape.MenuItemInfosCollection)
            {
                /*
                var separatorMenuItemInfo = item as SeparatorMenuItemInfo;
                if (separatorMenuItemInfo is not null)
                {
                    var separator = new Separator();

                    separator.SetVisibilityBindingOrConst(dsShape.Container, IsVisibleProperty, separatorMenuItemInfo.IsVisibleInfo,
                        false,
                        VisualDesignMode);

                    result.Add(separator);
                    continue;
                }*/
                var menuItemInfo = item as MenuItemInfo;
                if (menuItemInfo is not null)
                {
                    menuItemInfo.ParentItem = dsShape;
                    menuItemInfo.DsCommand.ParentItem = dsShape;
                    var newMenuItem = new TextBlock();
                    newMenuItem.DataContext = DataContext;
                    // A WPF item inherited the font of its ComboBox. Avalonia draws the selected item in
                    // the box as a picture of the item in the drop-down, with the font of the drop-down:
                    // a bold combo box showed its value in normal weight.
                    newMenuItem.Bind(TextBlock.FontFamilyProperty, Control.GetObservable(ComboBox.FontFamilyProperty));
                    newMenuItem.Bind(TextBlock.FontSizeProperty, Control.GetObservable(ComboBox.FontSizeProperty));
                    newMenuItem.Bind(TextBlock.FontStyleProperty, Control.GetObservable(ComboBox.FontStyleProperty));
                    newMenuItem.Bind(TextBlock.FontWeightProperty, Control.GetObservable(ComboBox.FontWeightProperty));
                    newMenuItem.SetBindingOrConst(container, TextBlock.TextProperty, menuItemInfo.HeaderInfo,
                        BindingMode.OneWay,
                        UpdateSourceTrigger.Default);

                    newMenuItem.SetVisibilityBindingOrConst(container, IsVisibleProperty, menuItemInfo.IsVisibleInfo,
                        false,
                        VisualDesignMode);

                    if (!menuItemInfo.DsCommand.IsEmpty)
                    {
                        newMenuItem.Tag = new DsCommandView(Frame, menuItemInfo.DsCommand, DsShapeViewModel);
                        newMenuItem.PointerReleased +=
                            (sender, args) =>
                                Dispatcher.UIThread.InvokeAsync(new Action(((DsCommandView) ((Control) sender!).Tag!)
                                    .DoCommand));
                    }

                    result.Add(newMenuItem);
                }
            }

            return result.ToArray();
        }

        #endregion
    }
}