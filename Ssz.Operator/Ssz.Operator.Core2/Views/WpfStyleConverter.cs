using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Ssz.Operator.Core
{
    /// <summary>
    ///     Turns a WPF Style of a control, as the drawings of the WPF editor keep them in the Custom styles
    ///     of their shapes, into an Avalonia ControlTheme.
    ///     <para>
    ///         Only the plain ones are taken: setters, a ControlTemplate, and triggers on one state of the
    ///         control (IsMouseOver, IsPressed, IsEnabled, IsChecked, IsFocused) whose setters set values.
    ///         Anything else (data or event triggers, multi-triggers, storyboards, resources) gives null,
    ///         and the control keeps the look of its theme, as it did before.
    ///     </para>
    /// </summary>
    public static class WpfStyleConverter
    {
        #region public functions

        public static string? TryConvert(string? wpfStyleXaml)
        {
            if (string.IsNullOrWhiteSpace(wpfStyleXaml))
                return null;

            try
            {
                XElement style = XElement.Parse(wpfStyleXaml!);
                if (style.Name != Wpf + "Style")
                    return null;

                string? targetType = ConvertTargetType(style.Attribute("TargetType")?.Value);
                if (targetType is null)
                    return null;

                var theme = new XElement(Ava + "ControlTheme",
                    new XAttribute(XNamespace.Xmlns + "x", X.NamespaceName),
                    new XAttribute("TargetType", targetType));

                foreach (XElement child in style.Elements())
                {
                    if (child.Name != Wpf + "Setter")
                        return null;

                    string property = StripOwner(child.Attribute("Property")?.Value);
                    if (IgnoredProperties.Contains(property))
                        continue;

                    if (property == "Template")
                    {
                        XElement? controlTemplate = child.Element(Wpf + "Setter.Value")?.Element(Wpf + "ControlTemplate");
                        if (controlTemplate is null)
                            return null;
                        if (!ConvertTemplate(controlTemplate, targetType, theme))
                            return null;
                        continue;
                    }

                    XElement? setter = ConvertSetter(child, property);
                    if (setter is null)
                        return null;
                    theme.Add(setter);
                }

                return theme.ToString(SaveOptions.DisableFormatting);
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion

        #region private functions

        private static bool ConvertTemplate(XElement wpfControlTemplate, string targetType, XElement theme)
        {
            var visualRoot = wpfControlTemplate.Elements()
                .Where(e => e.Name != Wpf + "ControlTemplate.Triggers" && e.Name != Wpf + "ControlTemplate.Resources")
                .ToList();
            if (visualRoot.Count != 1 || wpfControlTemplate.Element(Wpf + "ControlTemplate.Resources") is not null)
                return false;

            // The names of the template, and of what they name, for the triggers.
            var namedTypes = new Dictionary<string, string>();
            XElement? root = ConvertVisual(visualRoot[0], namedTypes);
            if (root is null)
                return false;

            theme.Add(new XElement(Ava + "Setter", new XAttribute("Property", "Template"),
                new XElement(Ava + "ControlTemplate", new XAttribute("TargetType", targetType), root)));

            XElement? triggers = wpfControlTemplate.Element(Wpf + "ControlTemplate.Triggers");
            if (triggers is null)
                return true;

            foreach (XElement trigger in triggers.Elements())
            {
                if (trigger.Name != Wpf + "Trigger")
                    return false;

                string? state = ConvertState(StripOwner(trigger.Attribute("Property")?.Value),
                    trigger.Attribute("Value")?.Value);
                if (state is null)
                    return false;

                foreach (XElement setter in trigger.Elements())
                {
                    if (setter.Name != Wpf + "Setter")
                        return false;

                    string property = StripOwner(setter.Attribute("Property")?.Value);
                    if (IgnoredProperties.Contains(property))
                        continue;

                    string selector = "^" + state;
                    string? targetName = setter.Attribute("TargetName")?.Value;
                    if (targetName is not null)
                    {
                        if (!namedTypes.TryGetValue(targetName, out string? targetTypeName))
                            return false;
                        selector += " /template/ " + targetTypeName + "#" + ConvertName(targetName, targetTypeName);
                    }

                    XElement? avaSetter = ConvertSetter(setter, property);
                    if (avaSetter is null)
                        continue; // A value Avalonia has no counterpart for: that state just does not show it.
                    theme.Add(new XElement(Ava + "Style", new XAttribute("Selector", selector), avaSetter));
                }
            }

            return true;
        }

        private static XElement? ConvertVisual(XElement wpf, Dictionary<string, string> namedTypes)
        {
            if (wpf.Name.Namespace != Wpf)
                return null;

            string typeName = wpf.Name.LocalName;
            if (typeName.Contains('.'))
            {
                // A property element: its content is converted as well.
                var propertyElement = new XElement(Ava + typeName);
                foreach (XElement child in wpf.Elements())
                {
                    XElement? converted = ConvertVisual(child, namedTypes);
                    if (converted is null)
                        return null;
                    propertyElement.Add(converted);
                }

                return propertyElement;
            }

            var ava = new XElement(Ava + typeName);
            foreach (XAttribute attribute in wpf.Attributes())
            {
                if (attribute.IsNamespaceDeclaration)
                    continue;

                string name = attribute.Name == X + "Name" ? "Name" : attribute.Name.LocalName;
                if (attribute.Name.Namespace != XNamespace.None && attribute.Name != X + "Name")
                    return null;
                if (IgnoredProperties.Contains(name))
                    continue;

                if (name == "Name")
                {
                    namedTypes[attribute.Value] = typeName;
                    ava.SetAttributeValue("Name", ConvertName(attribute.Value, typeName));
                    continue;
                }

                string? value = ConvertValue(attribute.Value);
                if (value is null)
                    continue;
                ava.SetAttributeValue(name, value);
            }

            if (typeName == "ContentPresenter")
            {
                // WPF gave the presenter of a template the content of the control by itself.
                if (ava.Attribute("Content") is null)
                    ava.SetAttributeValue("Content", "{TemplateBinding Content}");
                if (ava.Attribute("ContentTemplate") is null)
                    ava.SetAttributeValue("ContentTemplate", "{TemplateBinding ContentTemplate}");
                // The content control hosts its content in the presenter of this name.
                ava.SetAttributeValue("Name", "PART_ContentPresenter");
            }

            foreach (XElement child in wpf.Elements())
            {
                XElement? converted = ConvertVisual(child, namedTypes);
                if (converted is null)
                    return null;
                ava.Add(converted);
            }

            if (!wpf.HasElements && !string.IsNullOrWhiteSpace(wpf.Value))
                ava.Value = wpf.Value;

            return ava;
        }

        private static string ConvertName(string name, string typeName)
        {
            return typeName == "ContentPresenter" ? "PART_ContentPresenter" : name;
        }

        private static XElement? ConvertSetter(XElement wpfSetter, string property)
        {
            XAttribute? valueAttribute = wpfSetter.Attribute("Value");
            if (valueAttribute is not null)
            {
                string? value = ConvertValue(valueAttribute.Value);
                if (value is null)
                    return null;
                return new XElement(Ava + "Setter", new XAttribute("Property", property), new XAttribute("Value", value));
            }

            XElement? valueElement = wpfSetter.Element(Wpf + "Setter.Value")?.Elements().SingleOrDefault();
            if (valueElement is null)
                return null;
            var namedTypes = new Dictionary<string, string>();
            XElement? converted = ConvertVisual(valueElement, namedTypes);
            if (converted is null)
                return null;
            return new XElement(Ava + "Setter", new XAttribute("Property", property), converted);
        }

        private static string? ConvertValue(string value)
        {
            string v = value.Trim();
            if (!v.StartsWith("{"))
                return value;

            if (v.StartsWith("{TemplateBinding"))
            {
                string property = StripOwner(v.Substring("{TemplateBinding".Length).TrimEnd('}').Trim());
                return IgnoredProperties.Contains(property) ? null : "{TemplateBinding " + property + "}";
            }

            // The system colours of WPF, as Windows draws them by default.
            foreach (var (key, color) in SystemColors)
                if (v.Contains("SystemColors." + key))
                    return color;

            return null;
        }

        private static string? ConvertState(string property, string? value)
        {
            bool isTrue = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            bool isFalse = string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
            if (!isTrue && !isFalse)
                return null;

            string? pseudoClass = property switch
            {
                "IsMouseOver" => ":pointerover",
                "IsPressed" => ":pressed",
                "IsChecked" => ":checked",
                "IsFocused" or "IsKeyboardFocused" => ":focus",
                "IsEnabled" => ":disabled",
                _ => null
            };
            if (pseudoClass is null)
                return null;

            // IsEnabled is the only one named by its positive state.
            bool positive = property == "IsEnabled" ? isFalse : isTrue;
            return positive ? pseudoClass : ":not(" + pseudoClass + ")";
        }

        private static string? ConvertTargetType(string? wpfTargetType)
        {
            if (wpfTargetType is null)
                return null;
            string name = wpfTargetType.Trim();
            if (name.StartsWith("{x:Type"))
                name = name.Substring("{x:Type".Length).TrimEnd('}').Trim();
            return name switch
            {
                // Avalonia has no ButtonBase; its ToggleButton derives from Button.
                "ButtonBase" or "Button" => "Button",
                "ToggleButton" => "ToggleButton",
                "RepeatButton" => "RepeatButton",
                "TextBox" => "TextBox",
                "ComboBox" => "ComboBox",
                "CheckBox" => "CheckBox",
                _ => null
            };
        }

        private static string StripOwner(string? property)
        {
            if (property is null)
                return "";
            int dot = property.LastIndexOf('.');
            return dot >= 0 && !property.StartsWith("(") ? property.Substring(dot + 1) : property;
        }

        #endregion

        #region private fields

        private static readonly XNamespace Wpf = "http://schemas.microsoft.com/" + "winfx/2006/xaml/presentation";
        private static readonly XNamespace Ava = "https://github.com/avaloniaui";
        private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

        /// <summary>
        ///     WPF properties with nothing to do in Avalonia.
        /// </summary>
        private static readonly HashSet<string> IgnoredProperties = new()
        {
            "RecognizesAccessKey", "SnapsToDevicePixels", "OverridesDefaultStyle", "FocusVisualStyle", "UseLayoutRounding"
        };

        private static readonly (string Key, string Color)[] SystemColors =
        {
            ("GrayTextBrushKey", "#FF6D6D6D"),
            ("ControlTextBrushKey", "#FF000000"),
            ("ControlBrushKey", "#FFF0F0F0"),
            ("WindowBrushKey", "#FFFFFFFF"),
            ("WindowTextBrushKey", "#FF000000"),
            ("HighlightBrushKey", "#FF0078D7"),
            ("HighlightTextBrushKey", "#FFFFFFFF"),
            ("ControlDarkBrushKey", "#FFA0A0A0"),
            ("ControlLightBrushKey", "#FFE3E3E3")
        };

        #endregion
    }
}
