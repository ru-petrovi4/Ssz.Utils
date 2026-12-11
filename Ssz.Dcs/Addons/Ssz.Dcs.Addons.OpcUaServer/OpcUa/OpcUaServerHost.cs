using Microsoft.Extensions.Logging;
using Opc.Ua;
using Opc.Ua.Configuration;
using Ssz.Utils.DataAccess;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace Ssz.Dcs.Addons.OpcUaServer.OpcUa
{
    /// <summary>
    ///     Builds the OPC UA application configuration in code (no XML config file) and controls the server lifetime.
    /// </summary>
    internal sealed class OpcUaServerHost
    {
        #region construction and destruction

        public OpcUaServerHost(OpcUaServerOptions options, IDataAccessProvider dataAccessProvider, Ssz.Utils.IDispatcher dispatcher, ILoggerFactory loggerFactory)
        {
            _options = options;
            _loggerFactory = loggerFactory;
            _logger = loggerFactory.CreateLogger<OpcUaServerHost>();
            _nodeManagerContext = new DcsNodeManagerContext
            {
                Options = options,
                DataAccessProvider = dataAccessProvider,
                Dispatcher = dispatcher,
                LoggerFactory = loggerFactory
            };
        }

        #endregion

        #region public functions

        public bool IsRunning { get; private set; }

        /// <summary>
        ///     Start is in progress (see <see cref="Start"/>).
        /// </summary>
        public bool IsStarting
        {
            get
            {
                lock (_syncRoot)
                    return _isStarting;
            }
        }

        public string? LastError { get; private set; }

        public DcsNodeManager? NodeManager => _server?.NodeManager;

        /// <summary>
        ///     Starts the server in the background. Does nothing if it is running, starting or stopped by <see cref="Stop"/>.
        ///     After a failed start it can be called again (the addon retries periodically).
        /// </summary>
        public void Start()
        {
            lock (_syncRoot)
            {
                if (_isStopped || _isStarting || IsRunning)
                    return;
                _isStarting = true;
            }

            _ = Task.Run(StartInternalAsync);
        }

        /// <summary>
        ///     Must be called in the addon dispatcher. A start in progress stops the server itself when it completes.
        /// </summary>
        public void Stop()
        {
            ApplicationInstance? application;
            SszOpcUaServer? server;
            lock (_syncRoot)
            {
                _isStopped = true;
                IsRunning = false;
                application = _application;
                server = _server;
                _application = null;
                _server = null;
            }

            StopApplication(application, server);

            _logger.LogInformation("OPC UA server stopped.");
        }

        #endregion

        #region private functions

        private async Task StartInternalAsync()
        {
            ApplicationInstance? application = null;
            SszOpcUaServer? server = null;
            try
            {
                var telemetry = new SszTelemetryContext(_loggerFactory);

                application = await CreateApplicationWithCertificateAsync(telemetry);

                server = new SszOpcUaServer(_nodeManagerContext);
                await application.StartAsync(server);

                bool isStopped;
                lock (_syncRoot)
                {
                    isStopped = _isStopped;
                    if (!isStopped)
                    {
                        _application = application;
                        _server = server;
                        IsRunning = true;
                        LastError = null;
                    }
                }

                if (isStopped)
                {
                    // Stop() was called while starting: the server must not keep the endpoint (port) open.
                    StopApplication(application, server);
                    return;
                }

                _logger.LogInformation("OPC UA server started. Endpoints: {Endpoints}",
                    String.Join(@"; ", server.GetEndpoints().Select(e => e.EndpointUrl).Distinct()));
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                _logger.LogError(ex, "OPC UA server start failed, will retry. Endpoint URL: {EndpointUrl}", _options.EndpointUrl);
                // Partially started server can keep the endpoint (port) open.
                StopApplication(application, server);
            }
            finally
            {
                lock (_syncRoot)
                    _isStarting = false;
            }
        }

        /// <summary>
        ///     Application with a valid instance certificate. The certificate becomes invalid when the application URI changes
        ///     (system name to connect, host name), expires or loses its private key: then the library fails
        ///     (for example "Cannot access private key for certificate"), so such certificates are deleted and a new one is created.
        /// </summary>
        private async Task<ApplicationInstance> CreateApplicationWithCertificateAsync(ITelemetryContext telemetry)
        {
            for (int attempt = 1; ; attempt += 1)
            {
                ApplicationConfiguration configuration = BuildConfiguration(telemetry);
                await configuration.ValidateAsync(ApplicationType.Server, CancellationToken.None);

                DeleteInvalidApplicationCertificates(configuration);

                var application = new ApplicationInstance(configuration, telemetry)
                {
                    ApplicationName = configuration.ApplicationName,
                    ApplicationType = ApplicationType.Server
                };

                string error;
                try
                {
                    if (await application.CheckApplicationInstanceCertificatesAsync(true, null, CancellationToken.None))
                        return application;
                    error = "Application instance certificate is invalid.";
                }
                catch (Exception ex) when (attempt == 1)
                {
                    error = ex.Message;
                }

                if (attempt > 1)
                    throw new InvalidOperationException(error);

                _logger.LogWarning("OPC UA application certificate check failed: {Error}. The certificate will be recreated.", error);
                DeleteApplicationCertificates(configuration, null);
            }
        }

        /// <summary>
        ///     Deletes the application certificates with the application subject that do not fit the configuration.
        /// </summary>
        private void DeleteInvalidApplicationCertificates(ApplicationConfiguration configuration)
        {
            CertificateIdentifier certificateIdentifier = configuration.SecurityConfiguration.ApplicationCertificate;
            string certsDirectory = Path.Combine(certificateIdentifier.StorePath, @"certs");
            if (!Directory.Exists(certsDirectory))
                return;

            string hostName = Opc.Ua.Utils.GetHostName();
            DateTime nowUtc = DateTime.UtcNow;

            foreach (string certificateFile in Directory.GetFiles(certsDirectory, @"*.der"))
            {
                string? reason;
                string? thumbprint = null;
                try
                {
                    using X509Certificate2 certificate = X509CertificateLoader.LoadCertificateFromFile(certificateFile);
                    if (!X509Utils.CompareDistinguishedName(certificate.Subject, certificateIdentifier.SubjectName))
                        continue; // Not the application certificate

                    thumbprint = certificate.Thumbprint;
                    reason = GetInvalidCertificateReason(certificate, configuration.ApplicationUri, hostName, nowUtc,
                        Path.Combine(certificateIdentifier.StorePath, @"private"));
                }
                catch (Exception ex)
                {
                    reason = "cannot be read: " + ex.Message;
                }

                if (reason is null)
                    continue;

                _logger.LogWarning("OPC UA application certificate {CertificateFile} {Reason}. The certificate will be recreated.", certificateFile, reason);
                if (thumbprint is null)
                    TryDeleteFile(certificateFile);
                else
                    DeleteApplicationCertificates(configuration, thumbprint);
            }
        }

        private static string? GetInvalidCertificateReason(X509Certificate2 certificate, string applicationUri, string hostName, DateTime nowUtc, string privateDirectory)
        {
            if (!X509Utils.GetApplicationUrisFromCertificate(certificate).Any(u => String.Equals(u, applicationUri, StringComparison.Ordinal)))
                return "has other application URI (" + String.Join(@", ", X509Utils.GetApplicationUrisFromCertificate(certificate)) + "), expected " + applicationUri;
            if (!X509Utils.GetDomainsFromCertificate(certificate).Any(d => String.Equals(d, hostName, StringComparison.OrdinalIgnoreCase)))
                return "has no host name " + hostName;
            if (certificate.NotBefore.ToUniversalTime() > nowUtc)
                return "is not yet valid (" + certificate.NotBefore + ")";
            if (certificate.NotAfter.ToUniversalTime() < nowUtc + CertificateRenewalPeriod)
                return "expires " + certificate.NotAfter;
            if (!Directory.Exists(privateDirectory) || Directory.GetFiles(privateDirectory, @"*[" + certificate.Thumbprint + @"]*").Length == 0)
                return "has no private key";
            return null;
        }

        /// <summary>
        ///     Deletes the application certificate files (own store): with the thumbprint or, if it is null, all of them.
        /// </summary>
        private void DeleteApplicationCertificates(ApplicationConfiguration configuration, string? thumbprint)
        {
            string storePath = configuration.SecurityConfiguration.ApplicationCertificate.StorePath;
            foreach (string directory in new[] { Path.Combine(storePath, @"certs"), Path.Combine(storePath, @"private") })
            {
                if (!Directory.Exists(directory))
                    continue;
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (thumbprint is null || Path.GetFileName(file).Contains(@"[" + thumbprint + @"]", StringComparison.OrdinalIgnoreCase))
                        TryDeleteFile(file);
                }
            }
        }

        private void TryDeleteFile(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Cannot delete OPC UA certificate file {File}.", file);
            }
        }

        private void StopApplication(ApplicationInstance? application, SszOpcUaServer? server)
        {
            try
            {
                server?.NodeManager?.Shutdown();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OPC UA node manager shutdown error.");
            }

            if (application is not null)
            {
                try
                {
                    application.StopAsync().AsTask().Wait(StopTimeout);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "OPC UA server stop error.");
                }
            }
        }

        private ApplicationConfiguration BuildConfiguration(ITelemetryContext telemetry)
        {
            string hostName = Opc.Ua.Utils.GetHostName();
            string applicationName = @"Ssz.Dcs.CentralServer OPC UA Server";
            string pkiDirectory = _options.PkiDirectory;
            Directory.CreateDirectory(pkiDirectory);

            var configuration = new ApplicationConfiguration(telemetry)
            {
                ApplicationName = applicationName,
                ApplicationUri = Opc.Ua.Utils.Format(@"urn:{0}:Ssz.Dcs.CentralServer:OpcUaServer:{1}", hostName, Uri.EscapeDataString(_options.SystemNameToConnect)),
                ProductUri = SszOpcUaServer.ProductUri,
                ApplicationType = ApplicationType.Server,
                SecurityConfiguration = new SecurityConfiguration
                {
                    ApplicationCertificate = new CertificateIdentifier
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = Path.Combine(pkiDirectory, @"own"),
                        SubjectName = Opc.Ua.Utils.Format(@"CN=Ssz.Dcs.CentralServer, O=Ssz, DC={0}", hostName)
                    },
                    TrustedIssuerCertificates = new CertificateTrustList
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = Path.Combine(pkiDirectory, @"issuer")
                    },
                    TrustedPeerCertificates = new CertificateTrustList
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = Path.Combine(pkiDirectory, @"trusted")
                    },
                    RejectedCertificateStore = new CertificateStoreIdentifier
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = Path.Combine(pkiDirectory, @"rejected")
                    },
                    AutoAcceptUntrustedCertificates = _options.AutoAcceptClientCertificates,
                    AddAppCertToTrustedStore = false,
                    MinimumCertificateKeySize = 2048,
                    RejectSHA1SignedCertificates = true,
                    SendCertificateChain = true
                },
                TransportConfigurations = new TransportConfigurationCollection(),
                TransportQuotas = new TransportQuotas
                {
                    OperationTimeout = 120000,
                    MaxStringLength = 4 * 1024 * 1024,
                    MaxByteStringLength = 4 * 1024 * 1024,
                    MaxArrayLength = 1024 * 1024,
                    MaxMessageSize = 16 * 1024 * 1024,
                    MaxBufferSize = 65535,
                    ChannelLifetime = 300000,
                    SecurityTokenLifetime = 3600000
                },
                ServerConfiguration = new ServerConfiguration
                {
                    BaseAddresses = new StringCollection { _options.EndpointUrl },
                    SecurityPolicies = BuildSecurityPolicies(),
                    UserTokenPolicies = BuildUserTokenPolicies(),
                    DiagnosticsEnabled = false,
                    MaxSessionCount = 100,
                    MinSessionTimeout = 10000,
                    MaxSessionTimeout = 3600000,
                    MaxBrowseContinuationPoints = 10,
                    MaxQueryContinuationPoints = 10,
                    MaxHistoryContinuationPoints = 100,
                    MaxRequestAge = 600000,
                    MinPublishingInterval = 100,
                    MaxPublishingInterval = 3600000,
                    PublishingResolution = 50,
                    MaxSubscriptionLifetime = 3600000,
                    MaxMessageQueueSize = 100,
                    MaxNotificationQueueSize = 1000,
                    MaxNotificationsPerPublish = 10000,
                    MinMetadataSamplingInterval = 1000,
                    MaxRegistrationInterval = 0,
                    MaxEventQueueSize = 10000,
                    MaxSubscriptionCount = 1000,
                    MaxPublishRequestCount = 20,
                    MinSubscriptionLifetime = 10000,
                    ServerCapabilities = new StringCollection { @"DA", @"AC", @"HD", @"HE" }
                }
            };

            return configuration;
        }

        private ServerSecurityPolicyCollection BuildSecurityPolicies()
        {
            var result = new ServerSecurityPolicyCollection();

            foreach (string policyName in _options.SecurityPolicies)
            {
                if (String.Equals(policyName, @"None", StringComparison.InvariantCultureIgnoreCase))
                {
                    result.Add(new ServerSecurityPolicy { SecurityMode = MessageSecurityMode.None, SecurityPolicyUri = SecurityPolicies.None });
                    continue;
                }

                string? policyUri = policyName switch
                {
                    _ when String.Equals(policyName, @"Basic256Sha256", StringComparison.InvariantCultureIgnoreCase) => SecurityPolicies.Basic256Sha256,
                    _ when String.Equals(policyName, @"Aes128_Sha256_RsaOaep", StringComparison.InvariantCultureIgnoreCase) => SecurityPolicies.Aes128_Sha256_RsaOaep,
                    _ when String.Equals(policyName, @"Aes256_Sha256_RsaPss", StringComparison.InvariantCultureIgnoreCase) => SecurityPolicies.Aes256_Sha256_RsaPss,
                    _ when String.Equals(policyName, @"Basic256", StringComparison.InvariantCultureIgnoreCase) => SecurityPolicies.Basic256,
                    _ when String.Equals(policyName, @"Basic128Rsa15", StringComparison.InvariantCultureIgnoreCase) => SecurityPolicies.Basic128Rsa15,
                    _ => null
                };

                if (policyUri is null)
                {
                    _logger.LogWarning("Unknown OPC UA security policy ignored: {PolicyName}", policyName);
                    continue;
                }

                result.Add(new ServerSecurityPolicy { SecurityMode = MessageSecurityMode.Sign, SecurityPolicyUri = policyUri });
                result.Add(new ServerSecurityPolicy { SecurityMode = MessageSecurityMode.SignAndEncrypt, SecurityPolicyUri = policyUri });
            }

            if (result.Count == 0)
            {
                result.Add(new ServerSecurityPolicy { SecurityMode = MessageSecurityMode.None, SecurityPolicyUri = SecurityPolicies.None });
                result.Add(new ServerSecurityPolicy { SecurityMode = MessageSecurityMode.SignAndEncrypt, SecurityPolicyUri = SecurityPolicies.Basic256Sha256 });
            }

            return result;
        }

        private UserTokenPolicyCollection BuildUserTokenPolicies()
        {
            var result = new UserTokenPolicyCollection();

            if (_options.AllowAnonymous)
                result.Add(new UserTokenPolicy(UserTokenType.Anonymous));

            if (_options.UserName != @"")
                result.Add(new UserTokenPolicy(UserTokenType.UserName));

            if (result.Count == 0)
            {
                _logger.LogWarning("Neither anonymous access nor user name is configured for the OPC UA server; anonymous access is enabled.");
                result.Add(new UserTokenPolicy(UserTokenType.Anonymous));
            }

            return result;
        }

        #endregion

        #region private fields

        private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);

        /// <summary>
        ///     The application certificate is recreated this time before it expires.
        /// </summary>
        private static readonly TimeSpan CertificateRenewalPeriod = TimeSpan.FromDays(30);

        private readonly object _syncRoot = new();

        private bool _isStarting;

        private bool _isStopped;

        private readonly OpcUaServerOptions _options;

        private readonly ILoggerFactory _loggerFactory;

        private readonly ILogger _logger;

        private readonly DcsNodeManagerContext _nodeManagerContext;

        private ApplicationInstance? _application;

        private SszOpcUaServer? _server;

        #endregion
    }
}
