using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Microsoft.Extensions.Logging;
using Ssz.Operator.Core.Commands.DsCommandOptions;

namespace Ssz.Operator.Core
{
    /// <summary>
    ///     Cross-platform replacement for the WPF-era registry store.
    ///
    ///     The WPF version kept the Play windows layout, the touch screen rectangle and the
    ///     per-project values in the Windows Registry (HKCU\SOFTWARE\Ssz\Ssz.Operator), which only
    ///     exists on Windows. This version keeps the same data in a JSON file under the user's
    ///     application-data folder, so saving and restoring the Play windows works the same way on
    ///     Windows, Astra Linux and RED OS.
    ///
    ///     On Windows the file lives in %APPDATA%\Ssz\Ssz.Operator\settings.json, on Linux in
    ///     ~/.config/Ssz/Ssz.Operator/settings.json (Environment.SpecialFolder.ApplicationData).
    /// </summary>
    public static class AppRegistryOptions
    {
        #region public functions

        public const string SszOperatorSubKeyString = @"SOFTWARE\Ssz\Ssz.Operator";
        public const string TouchScreenRectValueName = @"TouchScreenRect";
        public const string TouchScreenModeValueName = @"TouchScreenMode";
        public const string PlayWindowsInfoValueName = @"PlayWindowsInfo";
        public const string VirtualKeyboardTypeValueName = @"VirtualKeyboardType";

        public const string DsPagesAndDsShapesLibrariesSubKeyString = @"DsPagesAndDsShapesLibraries";

        public static void GetScreensInfo(out Rect? touchScreen, out TouchScreenMode touchScreenMode,
            out List<WindowProps> rootWindowPropsCollection, out string virtualKeyboardType)
        {
            touchScreen = null;
            touchScreenMode = TouchScreenMode.MouseClick;
            rootWindowPropsCollection = new List<WindowProps>();
            virtualKeyboardType = "";

            try
            {
                var settings = Load();

                if (!string.IsNullOrWhiteSpace(settings.TouchScreenRect))
                {
                    try
                    {
                        var touchScreenRect = Rect.Parse(settings.TouchScreenRect);
                        if (touchScreenRect.Width != 0.0 && touchScreenRect.Height != 0.0)
                            touchScreen = touchScreenRect;
                    }
                    catch
                    {
                    }
                }

                if (!string.IsNullOrWhiteSpace(settings.TouchScreenMode) &&
                    Enum.TryParse(settings.TouchScreenMode, out TouchScreenMode parsedTouchScreenMode))
                    touchScreenMode = parsedTouchScreenMode;

                DsProjectSettings? dsProjectSettings = GetDsProjectSettingsOrNull(settings, createIfMissing: false);
                if (dsProjectSettings is not null && dsProjectSettings.PlayWindows.Count > 0)
                {
                    foreach (WindowRecord record in dsProjectSettings.PlayWindows)
                    {
                        var playWindowProps = new WindowProps();
                        if (record.Left.HasValue && record.Top.HasValue)
                            playWindowProps.WindowPosition = new PixelPoint(record.Left.Value, record.Top.Value);
                        playWindowProps.ContentWidth = record.Width;
                        playWindowProps.ContentHeight = record.Height;
                        playWindowProps.WindowFullScreen =
                            record.FullScreen ? DefaultFalseTrue.True : DefaultFalseTrue.False;

                        rootWindowPropsCollection.Add(playWindowProps);
                    }

                    virtualKeyboardType = dsProjectSettings.VirtualKeyboardType ?? "";
                }
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions.GetScreensInfo() error.");
            }
        }

        public static void SaveScreensInfo(
            IEnumerable<WindowProps> rootWindowPropsCollection,
            string virtualKeyboardType)
        {
            if (!DsProject.Instance.IsInitialized)
                return;

            try
            {
                var settings = Load();

                DsProjectSettings dsProjectSettings = GetDsProjectSettingsOrNull(settings, createIfMissing: true)!;

                var records = new List<WindowRecord>();
                foreach (WindowProps rootWindowProps in rootWindowPropsCollection)
                {
                    records.Add(new WindowRecord
                    {
                        Left = rootWindowProps.WindowPosition?.X,
                        Top = rootWindowProps.WindowPosition?.Y,
                        Width = rootWindowProps.ContentWidth,
                        Height = rootWindowProps.ContentHeight,
                        FullScreen = rootWindowProps.WindowFullScreen == DefaultFalseTrue.True,
                    });
                }

                dsProjectSettings.PlayWindows = records;
                dsProjectSettings.VirtualKeyboardType = virtualKeyboardType ?? "";

                Save(settings);
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions.SaveScreensInfo() error.");
            }
        }

        public static void SaveScreensInfo(PixelRect? touchScreen, TouchScreenMode touchScreenMode)
        {
            try
            {
                var settings = Load();

                settings.TouchScreenRect = touchScreen.HasValue ? touchScreen.Value.ToString() : "";
                settings.TouchScreenMode = touchScreenMode.ToString();

                Save(settings);
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions.SaveScreensInfo() error.");
            }
        }

        public static string? GetDsProjectValue(string key)
        {
            if (!DsProject.Instance.IsInitialized)
                return null;

            try
            {
                var settings = Load();
                DsProjectSettings? dsProjectSettings = GetDsProjectSettingsOrNull(settings, createIfMissing: false);
                if (dsProjectSettings is null) return null;

                return dsProjectSettings.Values.TryGetValue(key, out string? value) ? value : null;
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions.GetDsProjectValue() error.");
                return null;
            }
        }

        public static void SetDsProjectValue(string key, string value)
        {
            if (!DsProject.Instance.IsInitialized)
                return;

            try
            {
                var settings = Load();
                DsProjectSettings dsProjectSettings = GetDsProjectSettingsOrNull(settings, createIfMissing: true)!;
                dsProjectSettings.Values[key] = value ?? "";
                Save(settings);
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions.SetDsProjectValue() error.");
            }
        }

        #endregion

        #region private functions

        private static string GetSettingsFileFullName()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Ssz", @"Ssz.Operator");
            return Path.Combine(dir, @"settings.json");
        }

        private static string GetDsProjectKeyString()
        {
            return DsProject.Instance.DsProjectFileFullName ?? @"";
        }

        private static DsProjectSettings? GetDsProjectSettingsOrNull(AppSettings settings, bool createIfMissing)
        {
            string key = GetDsProjectKeyString();
            if (string.IsNullOrEmpty(key))
                return null;

            if (settings.Projects.TryGetValue(key, out DsProjectSettings? dsProjectSettings))
                return dsProjectSettings;

            if (!createIfMissing)
                return null;

            dsProjectSettings = new DsProjectSettings();
            settings.Projects[key] = dsProjectSettings;
            return dsProjectSettings;
        }

        private static AppSettings Load()
        {
            try
            {
                string fileFullName = GetSettingsFileFullName();
                if (!File.Exists(fileFullName))
                    return new AppSettings();

                string json = File.ReadAllText(fileFullName);
                if (string.IsNullOrWhiteSpace(json))
                    return new AppSettings();

                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"AppRegistryOptions settings load error.");
                return new AppSettings();
            }
        }

        private static void Save(AppSettings settings)
        {
            string fileFullName = GetSettingsFileFullName();
            string? dir = Path.GetDirectoryName(fileFullName);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, _jsonSerializerOptions);
            File.WriteAllText(fileFullName, json);
        }

        #endregion

        #region private fields

        private static readonly JsonSerializerOptions _jsonSerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        #endregion

        private sealed class AppSettings
        {
            public string TouchScreenRect { get; set; } = "";
            public string TouchScreenMode { get; set; } = "";
            public Dictionary<string, DsProjectSettings> Projects { get; set; } = new();
        }

        private sealed class DsProjectSettings
        {
            public List<WindowRecord> PlayWindows { get; set; } = new();
            public string VirtualKeyboardType { get; set; } = "";
            public Dictionary<string, string> Values { get; set; } = new();
        }

        private sealed class WindowRecord
        {
            public int? Left { get; set; }
            public int? Top { get; set; }
            public double? Width { get; set; }
            public double? Height { get; set; }
            public bool FullScreen { get; set; }
        }
    }
}
