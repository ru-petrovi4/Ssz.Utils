using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ssz.Utils;
using Ssz.Utils.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition.Hosting;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Ssz.Utils.Addons
{
    /// <summary>
    ///     Only the thread that the Dispatcher was created on may access the AddonsManager directly. 
    ///     To access a AddonsManager from a thread other than the thread the AddonsManager was created on,
    ///     call BeginInvoke or BeginInvokeEx on the Dispatcher the AddonsManager is associated with.
    /// </summary>
    public class AddonsManager : IDispatcherObject
    {
        #region construction and destruction

        public AddonsManager(ILogger<AddonsManager> logger, IConfiguration configuration, IServiceProvider serviceProvider)
        {
            LoggersSet = new LoggersSet(logger, null);
            Configuration = configuration;
            ServiceProvider = serviceProvider;
        }

        #endregion

        #region public functions     

        /// <summary>
        ///     Addons list .csv file name.
        /// </summary>
        public const string AddonsCsvFileName = @"addons.csv";

        /// <summary>
        ///     Available addons info .csv file name.
        /// </summary>
        public const string AddonsAvailableCsvFileName = @"addons_available.csv";

        /// <summary>
        ///     != null only after Initialize(...)
        ///     To access a AddonsManager from a thread other than the thread the AddonsManager was created on,
        ///     call BeginInvoke or BeginInvokeEx on this Dispatcher.
        /// </summary>
        public IDispatcher? Dispatcher { get; private set; }

        public bool IsInitialized { get; private set; }

        /// <summary>
        ///     Switched ON addons.
        /// </summary>
        public ObservableCollection<AddonBase> Addons { get; private set; } = new();

        /// <summary>
        ///     Thread-safe Switched ON addons.
        /// </summary>
        public AddonBase[] AddonsThreadSafe => _addonsThreadSafe;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="userFriendlyLogger"></param>
        /// <param name="standardAddons"></param>
        /// <param name="addonsSearchPattern"></param>
        /// <param name="csvDb"></param>
        public void Initialize(IUserFriendlyLogger? userFriendlyLogger, AddonBase[]? standardAddons, CsvDb csvDb, IDispatcher dispatcher, Func<string?, string?>? substituteOptionFunc, AddonsManagerOptions addonsManagerOptions)
        {
            LoggersSet.SetUserFriendlyLogger(userFriendlyLogger);
            StandardAddons = standardAddons;
            AddonsManagerOptions = addonsManagerOptions;

            CsvDb = csvDb;            
            CsvDb.CsvFileChanged += OnCsvDb_CsvFileChanged;

            Dispatcher = dispatcher;
            _substituteOptionFunc = substituteOptionFunc;

            RefreshAvailableAddons();

            RefreshAddons();

            IsInitialized = true;
        }

        /// <summary>
        ///     
        /// </summary>
        public void Close()
        {            
            _addonsThreadSafe = new AddonBase[0];

            CsvDb.CsvFileChanged -= OnCsvDb_CsvFileChanged;

            Addons.SafeClear();

            _container = null;
        }

        public async Task<AddonStatuses> GetAddonStatusesAsync()
        {
            AddonStatuses result = new();

            foreach (AddonBase addon in Addons)
            {
                result.AddonStatusesCollection.Add(await addon.GetAddonStatusAsync());
            }

            return result;
        }

        /// <summary>
        ///     Addons are just created, only DllFileFullName propery is set.
        /// </summary>
        /// <returns></returns>
        public void RefreshAvailableAddons()
        {
            var availableAddonsList = new List<AddonBase>();

            if (StandardAddons is not null)
                availableAddonsList.AddRange(StandardAddons);

            if (!String.IsNullOrEmpty(AddonsManagerOptions!.AddonsSearchPattern) && AppContext.BaseDirectory is not null)
            {
                var exeDirectory = AppContext.BaseDirectory;

                var addonsFileInfos = new List<FileInfo>();

                foreach (string? addonsSearchPattern in CsvHelper.ParseCsvLine(@",", AddonsManagerOptions.AddonsSearchPattern))
                {
                    if (String.IsNullOrEmpty(addonsSearchPattern))
                        continue;

                    addonsFileInfos.AddRange(
                        Directory.GetFiles(exeDirectory, addonsSearchPattern, SearchOption.TopDirectoryOnly)
                            .Select(fn => new FileInfo(fn)));
                }

                try
                {
                    string addonsDirerctoryFullname = Path.Combine(exeDirectory, @"Addons");
                    if (Directory.Exists(addonsDirerctoryFullname))
                        addonsFileInfos.AddRange(
                            Directory.GetFiles(addonsDirerctoryFullname, AddonsManagerOptions.AddonsSearchPattern, SearchOption.AllDirectories)
                                .Select(fn => new FileInfo(fn)));
                }
                catch
                {
                }

                foreach (FileInfo addonFileInfo in addonsFileInfos)
                {
                    var availableAddon = TryGetAddon(addonFileInfo);
                    if (availableAddon is not null) 
                        availableAddonsList.Add(availableAddon);
                }
            }

            var availableAddonsDictionary = new Dictionary<Guid, AddonBase>();
            var addedAddonsWithDuplicates = new Dictionary<AddonBase, List<string>>();
            foreach (AddonBase addon in availableAddonsList)
            {
                if (!availableAddonsDictionary.TryGetValue(addon.Guid, out var addedAddon))
                {
                    availableAddonsDictionary.Add(addon.Guid, addon);
                }
                else
                {
                    var found = false;

                    //Find out if we have this plug in our duplicates list already.
                    foreach (var p in addedAddonsWithDuplicates.Keys)
                        if (p.Guid == addedAddon.Guid)
                            found = true;
                    if (!found)
                    {
                        List<string> duplicateFiles = new();
                        addedAddonsWithDuplicates.Add(addedAddon, duplicateFiles);

                        foreach (AddonBase p in availableAddonsList)
                            if (p.Guid == addedAddon.Guid && !ReferenceEquals(p, addedAddon))
                                //Only include the duplicates.  Do not include the original addon that is being
                                //"properly" loaded up.
                                duplicateFiles.Add(p.DllFileFullName);
                    }
                }
            }

#if !DEBUG
            if (addedAddonsWithDuplicates.Count > 0)
            {
                StringBuilder message = new StringBuilder();
                message.AppendLine(Properties.Resources.DuplicateAddonsMessage + " ");
                foreach (var key in addedAddonsWithDuplicates.Keys)
                {
                    message.Append(key.Identifier);
                    message.Append(" (");
                    message.Append(Path.GetFileName(key.DllFileFullName));
                    message.AppendLine(")");

                    message.Append("    using   - ");
                    message.AppendLine(Path.GetDirectoryName(key.DllFileFullName));
                    message.Append("    ignored - ");
                    foreach (string ignored in addedAddonsWithDuplicates[key])
                    {
                        message.AppendLine(ignored);
                    }
                }
                LoggersSet.LoggerAndUserFriendlyLogger.LogWarning(message.ToString());
            }
#endif

            var availableAddons = availableAddonsDictionary.Values.ToArray();

            if (AddonsManagerOptions.CanModifyAddonsCsvFiles)
            {
                List<string?[]> addonsAvailableFileData = new()
                {
                    new[] {
                        @"!Identifier",
                        @"!Desc",
                        @"!IsMultiInstance",
                        @"!IsAlwaysSwitchedOn"
                    }
                };

                foreach (AddonBase availableAddon in availableAddons)
                {
                    addonsAvailableFileData.Add(new[] {
                        availableAddon.Identifier,
                        availableAddon.Desc,
                        new Any(availableAddon.IsMultiInstance).ValueAsString(false),
                        new Any(availableAddon.IsAlwaysSwitchedOn).ValueAsString(false)
                    });

                    foreach (var optionsInfo in availableAddon.OptionsInfo)
                    {
                        addonsAvailableFileData.Add(new[] { availableAddon.Identifier + "." + optionsInfo.Item1, optionsInfo.Item2, optionsInfo.Item3 });
                    }
                }

                // Save unconditionally
                CsvDb.FileClear(AddonsAvailableCsvFileName);
                CsvDb.SetData(AddonsAvailableCsvFileName, addonsAvailableFileData);
                CsvDb.SaveData(AddonsAvailableCsvFileName);

                var addonsFileData = CsvDb.GetData(AddonsCsvFileName);
                CaseInsensitiveOrderedDictionary<List<string?>> new_AddonsFileData = new();
                new_AddonsFileData[@"!AddonInstanceId"] = new List<string?>()
                {
                    @"!AddonInstanceId",
                    @"!AddonIdentifier",
                    @"!IsSwitchedOn"
                };

                foreach (AddonBase availableAddon in availableAddons)
                {   
                    var addonLines = addonsFileData
                        .Where(i => i.Value.Count >= 3 && i.Value[1] == availableAddon.Identifier)
                        .Select(i => i.Value)
                        .ToList();
                    if (addonLines.Count == 0)
                    {
                        string addonInstanceId = availableAddon.Identifier + @".1";
                        new_AddonsFileData[addonInstanceId] = new List<string?>()
                            {
                                addonInstanceId,
                                availableAddon.Identifier,
                                (availableAddon.IsAlwaysSwitchedOn || availableAddon.IsSwitchedOnByDefault) ? @"true" : @"false"
                            };
                        ProcessAddonConfigDirectory(availableAddon, addonInstanceId);
                    }
                    else
                    {                        
                        foreach (int i in Enumerable.Range(0, addonLines.Count))
                        {
                            if (i > 0 && !availableAddon.IsMultiInstance)
                                break;
                            var addonLine = addonLines[i];
                            string addonInstanceId = addonLine[0]!;
                            bool isSwitchedOn;
                            if (availableAddon.IsAlwaysSwitchedOn)
                                isSwitchedOn = true;
                            else
                                isSwitchedOn = new Any(addonLine[2] ?? @"").ValueAsBoolean(false);
                            new_AddonsFileData[addonLine[0]!] = new List<string?>()
                            {
                                addonInstanceId,
                                availableAddon.Identifier,
                                isSwitchedOn ? @"true" : @"false"
                            };
                            ProcessAddonConfigDirectory(availableAddon, addonInstanceId);
                        }
                    }
                }
                
                var new_AddonsFileData_Values = new_AddonsFileData.OrderBy(i => i.Key).Select(i => i.Value).ToList();
                if (!CsvDb.FileEquals(AddonsCsvFileName, new_AddonsFileData_Values))
                {
                    CsvDb.FileClear(AddonsCsvFileName);
                    CsvDb.SetData(AddonsCsvFileName, new_AddonsFileData_Values);
                    CsvDb.SaveData(AddonsCsvFileName);
                }                
            }

            _availableAddons = availableAddons;
        }        

        /// <summary>
        ///     SourceId property is empty in result.
        /// </summary>
        /// <returns></returns>
        public ConfigurationFiles ReadConfiguration(string? invariantPathRelativeToRootDirectory)
        {
            ConfigurationFiles result = new();
            if (CsvDb.CsvDbDirectoryInfo is null)
                return result;

            try
            {
                if (String.IsNullOrEmpty(invariantPathRelativeToRootDirectory)) 
                {
                    foreach (FileInfo csvFileInfo in CsvDb.GetFileInfos())
                    {
                        result.ConfigurationFilesCollection.Add(ConfigurationFile.CreateFromFileInfo(csvFileInfo.Name, csvFileInfo, false));
                    }

                    foreach (DirectoryInfo subDirectoryInfo in CsvDb.CsvDbDirectoryInfo!.GetDirectories())
                    {
                        foreach (FileInfo fileInfo in subDirectoryInfo.GetFiles())
                        {
                            result.ConfigurationFilesCollection.Add(ConfigurationFile.CreateFromFileInfo(subDirectoryInfo.Name + @"/" + fileInfo.Name, fileInfo, false));
                        }
                    }
                }
                else
                {
                    int slashCount = invariantPathRelativeToRootDirectory!.Count(f => f == '/');

                    if (slashCount == 0 && !invariantPathRelativeToRootDirectory!.EndsWith(@".csv", StringComparison.InvariantCultureIgnoreCase))
                        throw new Exception("pathRelativeToRootDirectory must have .csv extension, if requests file from root directory.");
                    if (slashCount > 1)
                        throw new Exception("pathRelativeToRootDirectory must have no more that one '/'");

                    string fullPath = Path.GetFullPath(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, invariantPathRelativeToRootDirectory!.Replace('/', Path.DirectorySeparatorChar)));
                    if (!fullPath.StartsWith(Path.GetFullPath(CsvDb.CsvDbDirectoryInfo!.FullName) + Path.DirectorySeparatorChar))
                        throw new Exception("Unauthorized access.");

                    var fileInfo = new FileInfo(fullPath);
                    if (!fileInfo.Exists)
                        throw new Exception("pathRelativeToRootDirectory: file does not exist.");
                    
                    result.ConfigurationFilesCollection.Add(ConfigurationFile.CreateFromFileInfo(invariantPathRelativeToRootDirectory, fileInfo, true));
                }                
            }
            catch (Exception ex)
            {
                LoggersSet.LoggerAndUserFriendlyLogger.LogError(ex, @"Cannot read configuration files.");
            }            

            return result;
        }

        /// <summary>
        ///     Throws AddonCsvFileChangedOnDiskException, if any file changed on disk and no data writtten.
        ///     File content is always UTF8-encoded and \n as new line char, if .csv.
        ///     For working properly needs not null Dispatcher on this and child CsvDb objects.
        /// </summary>
        /// <param name="configurationFiles"></param>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public void WriteConfigurationThreadSafe(ConfigurationFiles configurationFiles)
        {
            if (Dispatcher is null)
                throw new InvalidOperationException(@"Dispatcher is null");
            if (CsvDb.Dispatcher is null)
                throw new InvalidOperationException(@"CsvDb.Dispatcher is null");
            if (CsvDb.CsvDbDirectoryInfo is null)
                throw new InvalidOperationException(@"CsvDb.CsvDbDirectoryInfo is null");

            List<ConfigurationFile> configurationFilesToWrite = new(configurationFiles.ConfigurationFilesCollection.Count);
            List<ConfigurationFile> configurationFilesToDelete = new(configurationFiles.ConfigurationFilesCollection.Count);

            foreach (ConfigurationFile configurationFile in configurationFiles.ConfigurationFilesCollection)
            {
                if (String.IsNullOrEmpty(configurationFile.Name))
                    continue;

                int slashCount = configurationFile.InvariantPathRelativeToRootDirectory.Count(f => f == '/');

                if (slashCount == 0 && configurationFile.Name != AddonsCsvFileName)
                    throw new Exception("Unauthorized access.");
                if (slashCount > 1)
                    throw new Exception("addonCsvFile.PathRelativeToRootDirectory must have no more that one '/'");

                if (configurationFile.IsDeleted)
                {
                    configurationFilesToDelete.Add(configurationFile);                    
                }
                else
                {
                    if (configurationFile.FileData is null)
                        throw new InvalidOperationException("configurationFile.FileData is null");

                    if (ConfigurationFile.EditableFilesExtensions.Any(ext => configurationFile.Name.EndsWith(ext, StringComparison.InvariantCultureIgnoreCase)))
                    {
                        string fileDataString = Encoding.UTF8.GetString(configurationFile.FileData);
                        fileDataString = TextFileHelper.NormalizeNewLineForCurrentOs(fileDataString);
                        configurationFile.FileData = StringHelper.GetUTF8BytesWithBomPreamble(fileDataString);
                    }

                    string fullPath = Path.GetFullPath(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, configurationFile.GetPathRelativeToRootDirectory_PlatformSpecific()));
                    if (!fullPath.StartsWith(Path.GetFullPath(CsvDb.CsvDbDirectoryInfo!.FullName) + Path.DirectorySeparatorChar))
                        throw new Exception("Unauthorized access.");

                    var fileInfo = new FileInfo(fullPath);
                    if (fileInfo.Exists)
                    {
                        ConfigurationFile onDiskConfigurationFile = ConfigurationFile.CreateFromFileInfo(configurationFile.InvariantPathRelativeToRootDirectory, fileInfo, true);
                        if (!configurationFile.FileData!.SequenceEqual(onDiskConfigurationFile.FileData!))
                        {
                            if (FileSystemHelper.FileSystemTimeIsLess(configurationFile.LastModified.UtcDateTime, fileInfo.LastWriteTimeUtc))
                                throw new AddonCsvFileChangedOnDiskException { FilePathRelativeToRootDirectory = configurationFile.GetPathRelativeToRootDirectory_PlatformSpecific() };
                            configurationFilesToWrite.Add(configurationFile);
                        }
                    }
                    else
                    {
                        configurationFilesToWrite.Add(configurationFile);
                    }
                }                            
            }

            foreach (ConfigurationFile configurationFile in configurationFilesToWrite)
            {
                var fileInfo = new FileInfo(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, configurationFile.GetPathRelativeToRootDirectory_PlatformSpecific()));
                //     Creates all directories and subdirectories in the specified path unless they
                //     already exist.
                Directory.CreateDirectory(fileInfo.Directory!.FullName);

                File.WriteAllBytes(fileInfo.FullName, configurationFile.FileData!);                
            }

            foreach (ConfigurationFile configurationFile in configurationFilesToDelete)
            {
                var fileInfo = new FileInfo(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, configurationFile.GetPathRelativeToRootDirectory_PlatformSpecific()));
                if (fileInfo.Exists)
                {
                    try
                    {
                        fileInfo.Delete();
                    }
                    catch
                    {
                    }
                }                
            }
        }

        /// <summary>
        ///     Returns new instance of switched ON addon.        
        /// </summary>
        /// <typeparam name="TAddon"></typeparam>
        /// <param name="addonDispatcher"></param>
        /// <returns></returns>
        public TAddon? CreateInitializedAddonThreadSafe<TAddon>(IDispatcher? addonDispatcher, CancellationToken cancellationToken, string? addonIdentifier = null)
            where TAddon : AddonBase
        {
            var addonsThreadSafe = _addonsThreadSafe;
            TAddon? addon;
            if (String.IsNullOrEmpty(addonIdentifier))
                addon = addonsThreadSafe.OfType<TAddon>()
                    .FirstOrDefault();
            else
                addon = addonsThreadSafe.OfType<TAddon>()
                    .FirstOrDefault(a => String.Equals(a.Identifier, addonIdentifier, StringComparison.InvariantCultureIgnoreCase));

            if (addon is null)
                return null;

            TAddon? newAddon = CreateAvailableAddonInternal(addon, addon.InstanceId, null, addonDispatcher) as TAddon;
            if (newAddon is null)
                return null;

            newAddon.Initialize(cancellationToken);

            return newAddon;
        }        

        /// <summary>
        ///     Create available but not necesary switched ON adddon. 
        ///     You must specify addonInstanceId or addonOptions.
        /// </summary>
        /// <param name="addonIdentifier"></param>
        /// <param name="addonInstanceId"></param>
        /// <param name="addonOptions"></param>
        /// <param name="addonDispatcher"></param>
        /// <returns></returns>
        public AddonBase? CreateAvailableAddon(string addonIdentifier, string addonInstanceId, IEnumerable<IEnumerable<string?>>? addonOptions, IDispatcher addonDispatcher)
        {
            if (!String.IsNullOrEmpty(addonInstanceId) && addonOptions is not null)
                throw new InvalidOperationException("You must specify addonInstanceId or addonOptions");

            if (String.IsNullOrEmpty(addonIdentifier))
            {
                LoggersSet.LoggerAndUserFriendlyLogger.LogError(Properties.Resources.AddonNameIsEmpty);
                return null;
            }

            var availableAddon = _availableAddons!.FirstOrDefault(
                p => String.Equals(p.Identifier, addonIdentifier, StringComparison.InvariantCultureIgnoreCase));
            if (availableAddon is null)
            {
                LoggersSet.LoggerAndUserFriendlyLogger.LogError(Properties.Resources.AvailableAddonIsNotFound, addonIdentifier);
                return null;
            }

            return CreateAvailableAddonInternal(availableAddon, addonInstanceId, addonOptions, addonDispatcher);
        }

        /// <summary>
        ///     
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public IEnumerable<T> GetExportedValues<T>()
        {
            var result = new List<T>();
            if (_container is not null)
                try
                {
                    result.AddRange(_container.GetExportedValues<T>());
                }
                catch (Exception ex)
                {
                    LoggersSet.Logger.LogError(ex, @"_container.GetExportedValues<T> Error.");
                }
            return result;
        }

        /// <summary>
        ///     Must be called in Dispatcher
        /// </summary>
        public void RefreshAddons()
        {
            if (Dispatcher is null)
                return;

            List<AddonBase> switchedOnAddons = new();
            List<AddonBase> switchedOffAddons = new();

            foreach (var line in CsvDb.GetData(AddonsCsvFileName).Values)
            {
                if (line.Count < 2 || String.IsNullOrEmpty(line[0]) || line[0]!.StartsWith("!"))
                    continue;

                string addonInstanceId = line[0]!;
                string addonIdentifier = line[1] ?? @"";
                bool isSwitchedOn = true;
                if (line.Count >= 3 && !String.IsNullOrEmpty(line[2]))
                    isSwitchedOn = new Any(line[2] ?? @"").ValueAsBoolean(false);

                var availableAddon = _availableAddons!.FirstOrDefault(
                    p => String.Equals(p.Identifier, addonIdentifier, StringComparison.InvariantCultureIgnoreCase));

                if (availableAddon is not null)
                {
                    if (availableAddon.IsAlwaysSwitchedOn || isSwitchedOn)
                    {
                        var availableAddonClone = CreateAvailableAddonInternal(availableAddon, addonInstanceId, null, Dispatcher);

                        if (availableAddonClone is not null)
                            switchedOnAddons.Add(availableAddonClone);
                    }
                    else
                    {
                        switchedOffAddons.Add(availableAddon);
                    }
                }
            }

            foreach (var availableAddon in _availableAddons!)
            {
                if (switchedOnAddons.Any(a => a.Guid == availableAddon.Guid))
                    continue;

                if (availableAddon.IsAlwaysSwitchedOn ||
                    (availableAddon.IsSwitchedOnByDefault && !switchedOffAddons.Any(a => a.Guid == availableAddon.Guid)))
                {
                    var availableAddonClone = CreateAvailableAddonInternal(availableAddon, availableAddon.Identifier + @".1", null, Dispatcher);

                    if (availableAddonClone is not null)
                        switchedOnAddons.Add(availableAddonClone);
                }
            }

            var catalog = new AggregateCatalog();

            foreach (var newAddon in switchedOnAddons)
            {
                newAddon.Initialized += (s, a) => { ((AddonBase)s!).CsvDb.CsvFileChanged += OnAddonCsvDb_CsvFileChanged; };
                newAddon.Closed += (s, a) => { ((AddonBase)s!).CsvDb.CsvFileChanged -= OnAddonCsvDb_CsvFileChanged; };

                if (!String.IsNullOrEmpty(newAddon.DllFileFullName))
                    catalog.Catalogs.Add(new DirectoryCatalog(
                            Path.GetDirectoryName(newAddon.DllFileFullName)!,
                            Path.GetFileName(newAddon.DllFileFullName)));
            }

            _container = new CompositionContainer(catalog);

            Addons.Update(switchedOnAddons.OrderBy(a => ((IObservableCollectionItem)a).ObservableCollectionItemId).ToArray(), CancellationToken.None);

            _addonsThreadSafe = Addons.ToArray();
        }

        #endregion        

        #region protected functions

        /// <summary>
        ///     Has UserFriendlyLogger after Initialize(...)
        /// </summary>
        protected ILoggersSet LoggersSet { get; private set; }

        protected IConfiguration Configuration { get; }

        protected IServiceProvider ServiceProvider { get; }

        protected AddonBase[]? StandardAddons { get; private set; }

        /// <summary>
        ///     Has value after Initialize()
        /// </summary>
        protected AddonsManagerOptions? AddonsManagerOptions { get; private set; } = null!;

        /// <summary>
        ///     Has value after Initialize()
        /// </summary>
        protected CsvDb CsvDb { get; private set; } = null!;

        #endregion

        #region private functions

        private void ProcessAddonConfigDirectory(AddonBase availableAddon, string addonInstanceId)
        {
            var addonConfigDirectoryInfo = new DirectoryInfo(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, addonInstanceId));
            try
            {
                // Creates all directories and subdirectories in the specified path unless they already exist.
                Directory.CreateDirectory(addonConfigDirectoryInfo.FullName);
                if (!addonConfigDirectoryInfo.Exists)
                    addonConfigDirectoryInfo = null;
            }
            catch
            {
                addonConfigDirectoryInfo = null;
            }
            if (addonConfigDirectoryInfo is not null)
            {
                var csvDb = ActivatorUtilities.CreateInstance<CsvDb>(ServiceProvider, addonConfigDirectoryInfo.FullName);

                availableAddon.ProcessAddonConfigDirectory(csvDb);                
            }
        }

        private void OnCsvDb_CsvFileChanged(object? sender, CsvFileChangedEventArgs args)
        {
            if (!IsInitialized)
                return;

            if (String.Equals(args.CsvFileName, AddonsCsvFileName, StringComparison.InvariantCultureIgnoreCase))
                RefreshAddons();
        }

        private void OnAddonCsvDb_CsvFileChanged(object? sender, CsvFileChangedEventArgs args)
        {
            if (!IsInitialized)
                return;

            if (String.Equals(args.CsvFileName, AddonBase.OptionsCsvFileName, StringComparison.InvariantCultureIgnoreCase))
                RefreshAddons();
        }

        /// <summary>
        ///     Thread safe.
        ///     You must specify addonInstanceId (addon config directory) or addonOptions.
        /// </summary>
        /// <param name="availableAddon"></param>
        /// <param name="addonInstanceId"></param>
        /// <param name="addonOptionsData"></param>
        /// <returns></returns>
        private AddonBase? CreateAvailableAddonInternal(
            AddonBase availableAddon, 
            string addonInstanceId, 
            IEnumerable<IEnumerable<string?>>? addonOptionsData,
            IDispatcher? addonDispatcher)
        {
            if (!String.IsNullOrEmpty(addonInstanceId) && addonOptionsData is not null)
                throw new InvalidOperationException("You must specify addonInstanceId or addonOptions");

            try
            {
                var availableAddonClone = (AddonBase)Activator.CreateInstance(availableAddon.GetType())!;
                availableAddonClone.DllFileFullName = availableAddon.DllFileFullName;                

                DirectoryInfo? addonConfigDirectoryInfo = null;
                if (!String.IsNullOrEmpty(addonInstanceId))
                {
                    if (addonInstanceId.Contains(Path.DirectorySeparatorChar))
                    {
                        LoggersSet.LoggerAndUserFriendlyLogger.LogError(Properties.Resources.AddonConfigDirectoryError_CannotContainPath, addonInstanceId);
                        return null;
                    }

                    addonConfigDirectoryInfo = new DirectoryInfo(Path.Combine(CsvDb.CsvDbDirectoryInfo!.FullName, addonInstanceId));
                    try
                    {
                        // Creates all directories and subdirectories in the specified path unless they already exist.
                        Directory.CreateDirectory(addonConfigDirectoryInfo.FullName);
                        if (!addonConfigDirectoryInfo.Exists)
                            addonConfigDirectoryInfo = null;
                    }
                    catch
                    {
                        addonConfigDirectoryInfo = null;
                    }
                    if (addonConfigDirectoryInfo is null)
                        LoggersSet.LoggerAndUserFriendlyLogger.LogError(Properties.Resources.AddonConfigDirectoryError, addonInstanceId);
                }

                var parameters = new List<object>();
                parameters.Add(LoggersSet.UserFriendlyLogger);
                if (addonConfigDirectoryInfo is not null)
                    parameters.Add(addonConfigDirectoryInfo.FullName);
                if (addonDispatcher is not null)
                    parameters.Add(addonDispatcher);

                availableAddonClone.CsvDb = ActivatorUtilities.CreateInstance<CsvDb>(ServiceProvider, parameters.ToArray());                
                if (addonOptionsData is not null)
                {
                    foreach (var addonOptionsValues in addonOptionsData)
                    {
                        availableAddonClone.CsvDb.SetValues(AddonBase.OptionsCsvFileName, addonOptionsValues);
                    }
                }
                var existingOptionsData = availableAddonClone.CsvDb.GetData(AddonBase.OptionsCsvFileName);
                foreach (var optionInfo in availableAddon.OptionsInfo)
                {
                    if (!existingOptionsData.ContainsKey(optionInfo.Item1))
                    {
                        availableAddonClone.CsvDb.SetValues(AddonBase.OptionsCsvFileName, new string?[] { optionInfo.Item1, optionInfo.Item3 });                        
                    }
                }
                if (AddonsManagerOptions!.CanModifyAddonsCsvFiles)
                    availableAddonClone.CsvDb.SaveData();

                availableAddonClone.OptionsSubstituted = new CaseInsensitiveOrderedDictionary<string?>(availableAddonClone.CsvDb.GetData(AddonBase.OptionsCsvFileName)
                    .Where(kvp => kvp.Key != @"").Select(kvp => new KeyValuePair<string, string?>(kvp.Key, kvp.Value.Count > 1 ? SubstituteOption(kvp.Value[1]) : null)));                

                var observableCollectionItemIds = new CaseInsensitiveOrderedDictionary<string?>(availableAddonClone.OptionsSubstituted);                    
                observableCollectionItemIds.Add(@"!addonIdentifier", availableAddonClone.Identifier);
                observableCollectionItemIds.Add(@"!addonInstanceId", addonInstanceId);                
                availableAddonClone.ObservableCollectionItemId = NameValueCollectionHelper.GetNameValueCollectionString(observableCollectionItemIds);
                availableAddonClone.InstanceId = addonInstanceId;                
                //availableAddonClone.Logger = ServiceProvider.GetService<ILogger<AddonBase>>()!;                
                availableAddonClone.Configuration = Configuration;
                availableAddonClone.ServiceProvider = ServiceProvider;                
                return availableAddonClone;
            }
            catch (Exception ex)
            {
                LoggersSet.LoggerAndUserFriendlyLogger.LogError(ex, Properties.Resources.DesiredAddonFailed, availableAddon.Identifier);
                return null;
            }
        }

        private string? SubstituteOption(string? optionValue)
        {
            if (_substituteOptionFunc is not null)
                return _substituteOptionFunc(optionValue);
            else             
                return optionValue;
        }        

        /// <summary>
        ///     Addon is just created, only DllFileFullName propery is set.
        /// </summary>
        /// <param name="dllFileInfo"></param>
        /// <returns></returns>
        private AddonBase? TryGetAddon(FileInfo dllFileInfo)
        {
            if (!dllFileInfo.Exists) return null;

            try
            {
                var catalog = new AggregateCatalog();
                catalog.Catalogs.Add(new DirectoryCatalog(dllFileInfo.DirectoryName ?? "", dllFileInfo.Name));
                using (var container = new CompositionContainer(catalog))
                {
                    var addon = container.GetExportedValues<AddonBase>().FirstOrDefault();
                    if (addon is not null)
                    {
                        addon.DllFileFullName = dllFileInfo.FullName;
                        return addon;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        //private FileInfo? GetAssemblyFileInfo(Assembly assembly)
        //{
        //    if (assembly.IsDynamic) return null;
        //    //string codeBase = assembly.Location;
        //    //var uri = new UriBuilder(codeBase);
        //    //string path = Uri.UnescapeDataString(uri.Path);
        //    //if (path.StartsWith(@"/")) path = @"//" + uri.Host + path;
        //    return new FileInfo(assembly.Location);
        //}

        #endregion

        #region private fields 

        private CompositionContainer? _container;

        /// <summary>
        ///     Addons are just created, only DllFileFullName propery is set.
        /// </summary>
        private AddonBase[]? _availableAddons;

        /// <summary>
        ///     Thread-safe Switched ON addons
        /// </summary>
        private AddonBase[] _addonsThreadSafe = new AddonBase[0];

        private Func<string?, string?>? _substituteOptionFunc;

        #endregion

        public class AddonCsvFileChangedOnDiskException : Exception
        {
            /// <summary>
            ///     Path relative to the root of the Files Store.
            ///     Path separator is always '/'. No '/' at the begin, no '/' at the end.   
            /// </summary>
            public string FilePathRelativeToRootDirectory { get; set; } = @"";
        }
    }

    public class AddonsManagerOptions
    {
        public string? AddonsSearchPattern { get; set; }

        /// <summary>
        ///     Whether AddonsManager can modify addons .csv files.
        /// </summary>
        public bool CanModifyAddonsCsvFiles { get; set; } = true;
    }
}