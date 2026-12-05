using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Ssz.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Ssz.Operator.Core.ControlsCommon.Trends.GenericTrends
{
    // A plain Control: Avalonia does not call Render on a TemplatedControl without a template, so as
    // one this drew nothing. The font is the inherited one of the text elements.
    public class YAxisControl : Avalonia.Controls.Control
    {
        #region public functions

        public static readonly AvaloniaProperty DataProperty =
            AvaloniaProperty.Register<YAxisControl, string>(nameof(Data));

        public string Data
        {
            get { return (string)GetValue(DataProperty)!; }
            set { SetValue(DataProperty, value); }
        }

        public override void Render(DrawingContext dc)
        {
            var dataValues = CsvHelper.ParseCsvLine(",", Data);
            int count = dataValues.Length / 4;
            if (count == 0)
                return;
            FormattedText formattedText =
                            GetFormattedText("0", Brushes.Black);
            double delta = formattedText.Height + 2;
            for (int i = 0; i < count; i++)
            {
                var brush = new SolidColorBrush(Color.Parse(dataValues[4 * i] ?? @""));
                formattedText =
                            GetFormattedText(dataValues[4 * i + 3], brush);
                dc.DrawText(formattedText, new Point(-formattedText.Width - 1, 2 + delta * i));

                formattedText =
                            GetFormattedText(dataValues[4 * i + 2], brush);
                double start = Bounds.Height / 2 - delta * count / 2;
                dc.DrawText(formattedText, new Point(-formattedText.Width - 1, start + delta * i));

                formattedText =
                            GetFormattedText(dataValues[4 * i + 1], brush);
                dc.DrawText(formattedText, new Point(-formattedText.Width - 1, Bounds.Height - delta * count - 2 + delta * i));
            }

            base.Render(dc);
        }

        #endregion

        #region protected functions

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            if (e.Property == DataProperty)
                InvalidateVisual();
        }        

        #endregion

        #region private functions        

        private FormattedText GetFormattedText(string? text, IBrush? brush)
        {
            return new FormattedText(text ?? @"", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(GetValue(Avalonia.Controls.Documents.TextElement.FontFamilyProperty), GetValue(Avalonia.Controls.Documents.TextElement.FontStyleProperty), GetValue(Avalonia.Controls.Documents.TextElement.FontWeightProperty), GetValue(Avalonia.Controls.Documents.TextElement.FontStretchProperty)), 10, brush);
        }

        #endregion
    }
}
