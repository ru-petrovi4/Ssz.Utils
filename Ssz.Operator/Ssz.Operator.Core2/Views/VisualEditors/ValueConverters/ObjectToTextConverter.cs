using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using Ssz.Operator.Core.Properties;

namespace Ssz.Operator.Core.VisualEditors.ValueConverters
{
    public class ObjectToTextConverter : IValueConverter
    {
        #region public functions

        public static ObjectToTextConverter Instance = new();

        private const int MaxItemsToShow = 5;

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is null) return Resources.DefaultValue;

            // A collection says how many items it has and what the first of them are; its own
            // ToString() would only name its type, such as ObservableCollection`1[...].
            if (value is not string && value is IEnumerable enumerable)
            {
                List<object?> items = enumerable.Cast<object?>().ToList();
                List<string> itemTexts = items.Take(MaxItemsToShow)
                    .Select(i => i?.ToString() ?? @"")
                    .Where(t => !String.IsNullOrWhiteSpace(t))
                    .ToList();
                if (items.Count > MaxItemsToShow)
                    itemTexts.Add(@"...");
                string text = @"(" + items.Count + @")";
                if (itemTexts.Count > 0)
                    text += @" " + String.Join(@"; ", itemTexts);
                return text;
            }

            return value.ToString();
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        #endregion
    }
}