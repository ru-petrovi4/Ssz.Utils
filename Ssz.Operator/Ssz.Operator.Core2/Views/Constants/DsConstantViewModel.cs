using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Ssz.Operator.Core.Properties;
using Ssz.Utils;
//using Ssz.Utils.Wpf;

namespace Ssz.Operator.Core.Constants
{
    public class DsConstantViewModel : ViewModelBase
    {
        #region construction and destruction

        public DsConstantViewModel() : this(new DsConstant())
        {
        }

        public DsConstantViewModel(DsConstant dsConstant)
        {
            DsConstant = dsConstant;

            RefreshValuesItemsSource();

            Refresh_Foreground_ToolTip_BackgroundHintVisibility();
        }

        #endregion

        #region public functions

        public string Name
        {
            get => DsConstant.Name;
            set
            {
                // A name left blank stays blank, so that the row is not written as a constant
                // called "%()".
                var bareName = (value ?? "").Replace("%(", "").Replace(")", "").Trim();
                value = bareName == "" ? "" : "%(" + bareName + ")";
                if (DsConstant.Name == value) return;
                DsConstant.Name = value;
                OnPropertyChangedAuto();
            }
        }

        public string Desc
        {
            get => DsConstant.Desc;
            set
            {
                if (DsConstant.Desc == value) return;
                DsConstant.Desc = value;
                OnPropertyChangedAuto();
            }
        }

        public string Type
        {
            get => DsConstant.Type;
            set
            {
                if (DsConstant.Type == value) return;
                DsConstant.Type = value;

                RefreshValuesItemsSource();

                Refresh_Foreground_ToolTip_BackgroundHintVisibility();

                OnPropertyChangedAuto();
                OnPropertyChanged(nameof(IsColor));
            }
        }

        /// <summary>
        ///     Whether the value is a colour, which is chosen in the brush dialog rather than typed.
        /// </summary>
        public bool IsColor => String.Equals((Type ?? @"").Trim(), @"COLOR", StringComparison.OrdinalIgnoreCase);

        public string Value
        {
            get => DsConstant.Value;
            set
            {
                if (DsConstant.Value == value) return;
                DsConstant.Value = value;

                Refresh_Foreground_ToolTip_BackgroundHintVisibility();

                OnPropertyChangedAuto();
            }
        }

        public Brush Foreground
        {
            get => _foreground;
            set => SetValue(ref _foreground, value);
        }

        public string? ToolTip
        {
            get => _toolTip;
            set => SetValue(ref _toolTip, value);
        }

        public bool BackgroundHintVisibility
        {
            get => _backgroundHintVisibility;
            set => SetValue(ref _backgroundHintVisibility, value);
        }

        public ConstantValueViewModel[]? ValuesItemsSource
        {
            get => _valuesItemsSource;
            set
            {
                if (SetValue(ref _valuesItemsSource, value)) OnPropertyChanged(nameof(HasValues));
            }
        }

        /// <summary>
        ///     Whether the type of the constant has a list of known values to pick from.
        /// </summary>
        public bool HasValues => _valuesItemsSource is { Length: > 0 };

        public DsConstant DsConstant { get; }

        public bool IsEmpty()
        {
            return string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Desc) &&
                   string.IsNullOrWhiteSpace(Type) &&
                   string.IsNullOrWhiteSpace(Value);
        }

        #endregion

        #region private functions

        private void RefreshValuesItemsSource()
        {
            ValuesItemsSource = (ConstantValueViewModel[])
                DsProject.Instance.GetConstantValuesForDropDownList(DsConstant.Type).Clone();
        }

        private void Refresh_Foreground_ToolTip_BackgroundHintVisibility()
        {
            if (DsConstant.IsDsProjectDsConstant)
                BackgroundHintVisibility = false;
            else
                BackgroundHintVisibility = DsConstant.Value == @"";

            if (DsConstant.Value != @"" && _valuesItemsSource is not null && _valuesItemsSource.Length > 0)
            {
                var existing = _valuesItemsSource.FirstOrDefault(
                    pvd =>
                        pvd.Value == DsConstant.Value);
                if (existing is not null)
                {
                    Foreground = _normalBrush;
                    ToolTip = existing.Desc;
                    return;
                }

                Foreground = _errorBrush;
                ToolTip = Resources.ConstantValueNotInListWarning;
                return;
            }

            Foreground = _normalBrush;
            ToolTip = null;
        }

        #endregion

        #region private fields

        private Brush _foreground = null!;
        private string? _toolTip;
        private bool _backgroundHintVisibility;
        private readonly Brush _normalBrush = new SolidColorBrush(Colors.Black);
        private readonly Brush _errorBrush = new SolidColorBrush(Colors.Red);
        private ConstantValueViewModel[]? _valuesItemsSource;

        #endregion
    }
}