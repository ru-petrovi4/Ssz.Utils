using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;

namespace Ssz.Operator.Core.DsShapeViews
{
    /// <summary>
    ///     The look of the buttons of the Default style, as WPF drew them: its Aero chrome, a thin grey
    ///     rounded border and a gloss over the colour of the button, blue under the pointer. The drawings
    ///     were made against it, and Fluent's flat buttons without a border changed them.
    /// </summary>
    public static class WpfDefaultThemes
    {
        #region public functions

        /// <summary>
        ///     The theme for the control of a shape of the Default style, or null for one it has none for.
        /// </summary>
        public static ControlTheme? For(Control control)
        {
            if (control is ToggleButton)
                return XamlHelper.Load(ToggleButtonXaml) as ControlTheme;
            if (control is Button)
                return XamlHelper.Load(ButtonXaml) as ControlTheme;
            return null;
        }

        #endregion

        #region private fields

        private const string Body = @"
    <Setter Property=""Background"">
        <LinearGradientBrush StartPoint=""0%,0%"" EndPoint=""0%,100%"">
            <GradientStop Color=""#FFF3F3F3"" Offset=""0"" />
            <GradientStop Color=""#FFEBEBEB"" Offset=""0.5"" />
            <GradientStop Color=""#FFDDDDDD"" Offset=""0.5"" />
            <GradientStop Color=""#FFCDCDCD"" Offset=""1"" />
        </LinearGradientBrush>
    </Setter>
    <Setter Property=""BorderBrush"" Value=""#FF707070"" />
    <Setter Property=""Foreground"" Value=""#FF000000"" />
    <Setter Property=""HorizontalContentAlignment"" Value=""Center"" />
    <Setter Property=""VerticalContentAlignment"" Value=""Center"" />
    <Setter Property=""Padding"" Value=""1"" />
    <Setter Property=""Template"">
        <ControlTemplate>
            <Panel>
                <Border Name=""Chrome"" CornerRadius=""2.75"" BorderThickness=""1""
                        BorderBrush=""{TemplateBinding BorderBrush}"" Background=""{TemplateBinding Background}"" />
                <Border Name=""Gloss"" CornerRadius=""1.75"" Margin=""1"" BorderThickness=""1"" BorderBrush=""#B3FFFFFF"">
                    <Border.Background>
                        <LinearGradientBrush StartPoint=""0%,0%"" EndPoint=""0%,100%"">
                            <GradientStop Color=""#66FFFFFF"" Offset=""0"" />
                            <GradientStop Color=""#59FFFFFF"" Offset=""0.5"" />
                            <GradientStop Color=""#33FFFFFF"" Offset=""0.5"" />
                            <GradientStop Color=""#26FFFFFF"" Offset=""1"" />
                        </LinearGradientBrush>
                    </Border.Background>
                </Border>
                <ContentPresenter Name=""PART_ContentPresenter""
                                  Content=""{TemplateBinding Content}""
                                  ContentTemplate=""{TemplateBinding ContentTemplate}""
                                  Margin=""{TemplateBinding Padding}""
                                  HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                  VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""
                                  RecognizesAccessKey=""True"" />
            </Panel>
        </ControlTemplate>
    </Setter>
    <Style Selector=""^:pointerover /template/ Border#Chrome"">
        <Setter Property=""BorderBrush"" Value=""#FF3C7FB1"" />
        <Setter Property=""Background"">
            <LinearGradientBrush StartPoint=""0%,0%"" EndPoint=""0%,100%"">
                <GradientStop Color=""#FFEAF6FD"" Offset=""0"" />
                <GradientStop Color=""#FFD9F0FC"" Offset=""0.5"" />
                <GradientStop Color=""#FFBEE6FD"" Offset=""0.5"" />
                <GradientStop Color=""#FFA7D9F5"" Offset=""1"" />
            </LinearGradientBrush>
        </Setter>
    </Style>
    <Style Selector=""^:pressed /template/ Border#Chrome"">
        <Setter Property=""BorderBrush"" Value=""#FF2C628B"" />
        <Setter Property=""Background"">
            <LinearGradientBrush StartPoint=""0%,0%"" EndPoint=""0%,100%"">
                <GradientStop Color=""#FFC2E4F6"" Offset=""0"" />
                <GradientStop Color=""#FFC2E4F6"" Offset=""0.5"" />
                <GradientStop Color=""#FFA9D9F2"" Offset=""0.5"" />
                <GradientStop Color=""#FF90CBEB"" Offset=""1"" />
            </LinearGradientBrush>
        </Setter>
    </Style>
    <Style Selector=""^:disabled"">
        <Setter Property=""Foreground"" Value=""#FFADADAD"" />
    </Style>
    <Style Selector=""^:disabled /template/ Border#Chrome"">
        <Setter Property=""BorderBrush"" Value=""#FFADB2B5"" />
        <Setter Property=""Background"" Value=""#FFF4F4F4"" />
    </Style>";

        private const string CheckedStyle = @"
    <Style Selector=""^:checked /template/ Border#Chrome"">
        <Setter Property=""BorderBrush"" Value=""#FF2C628B"" />
        <Setter Property=""Background"">
            <LinearGradientBrush StartPoint=""0%,0%"" EndPoint=""0%,100%"">
                <GradientStop Color=""#FFC2E4F6"" Offset=""0"" />
                <GradientStop Color=""#FFC2E4F6"" Offset=""0.5"" />
                <GradientStop Color=""#FFA9D9F2"" Offset=""0.5"" />
                <GradientStop Color=""#FF90CBEB"" Offset=""1"" />
            </LinearGradientBrush>
        </Setter>
    </Style>";

        private const string Header = @"<ControlTheme TargetType=""{0}"" xmlns=""https://github.com/avaloniaui"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">";

        private static readonly string ButtonXaml = string.Format(Header, "Button") + Body + "\n</ControlTheme>";

        private static readonly string ToggleButtonXaml = string.Format(Header, "ToggleButton") + Body + CheckedStyle + "\n</ControlTheme>";

        #endregion
    }
}
