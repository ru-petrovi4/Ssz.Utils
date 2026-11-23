using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Ssz.Operator.Core.Constants;
using Ssz.Operator.Core.Utils;

namespace Ssz.Operator.Core.VisualEditors.PropertyGridTypeEditors.DsConstantsCollection
{
    /// <summary>
    ///     The value of a colour constant as the table shows it: a swatch of the colour and its name,
    ///     or, for a value that is not a colour (another constant, for one), the value as it is
    ///     written. An empty value shows nothing.
    ///     <para>
    ///         Ported from the WPF editor. It takes the value of the row it is in.
    ///     </para>
    /// </summary>
    public class ColorCellControl : ContentControl
    {
        #region construction and destruction

        public ColorCellControl()
        {
            VerticalContentAlignment = VerticalAlignment.Center;
            HorizontalContentAlignment = HorizontalAlignment.Left;

            Bind(ContentProperty, new Binding(@"Value") { Converter = ValueToContentConverter });
        }

        #endregion

        #region public functions

        /// <summary>
        ///     The colour a value names, or null when it names none.
        /// </summary>
        public static SolidDsBrush? GetSolidDsBrush(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var brush = ObsoleteAnyHelper.ConvertTo<DsBrushBase>(value, false) as SolidDsBrush;
            if (brush is null) return null;
            // A constant stands for a colour it will have when the project runs.
            if (ConstantsHelper.ContainsQuery(brush.ColorString)) return brush;
            return Color.TryParse(brush.ColorString, out _) ? brush : null;
        }

        #endregion

        #region private fields

        private static readonly IValueConverter ValueToContentConverter =
            new FuncValueConverter<string?, object?>(value =>
            {
                if (string.IsNullOrWhiteSpace(value)) return null;

                SolidDsBrush? brush = GetSolidDsBrush(value);
                if (brush is null) return new TextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center };

                return new BrushAndNameControl(brush);
            });

        #endregion
    }
}
