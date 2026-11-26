using Google.Protobuf;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Ssz.DataAccessGrpc.Common;
using Ssz.Utils;
using Ssz.Utils.DataAccess;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace Ssz.DataAccessGrpc.ServerBase
{
    /// <summary>
    /// 
    /// </summary>
    public partial class ServerContext : IDataAccessServerContext
    {
        #region construction and destruction        
        
        public ServerContext(
            ILogger logger,
            DataAccessServerWorkerBase dataAccessServerWorker,
            string clientApplicationName, 
            string clientWorkstationName, 
            uint requestedServerContextTimeoutMs, 
            string requestedCultureName, 
            string systemNameToConnect, 
            CaseInsensitiveOrderedDictionary<string?> contextParams,
            ClaimsPrincipal? user)
        {
            Logger = logger;
            ServerWorker = dataAccessServerWorker;
            ClientApplicationName = clientApplicationName;
            ClientWorkstationName = clientWorkstationName;
            ContextTimeoutMs = ValidateContextTimeout(requestedServerContextTimeoutMs);
            CultureInfo = ValidateCultureName(requestedCultureName);
            SystemNameToConnect = systemNameToConnect;
            ContextParams = contextParams;
            User = user;

            ContextId = Guid.NewGuid().ToString();

            LastClientKeepAlive = DateTime.UtcNow;

            _callbackWorkingTask = CallbackWorkingTaskMainAsync(CallbackWorkingTask_CancellationTokenSource.Token);
        }

        /// <summary>
        ///   Should not be called. Use DisposeAsync() when possible.
        /// </summary>
        public void Dispose()
        {
            if (Disposed) 
                return;
            Disposed = true;

            Dispose(disposing: true);
#pragma warning disable CA1816 // Dispose methods should call SuppressFinalize
            GC.SuppressFinalize(this);
#pragma warning restore CA1816 // Dispose methods should call SuppressFinalize
        }

        public async ValueTask DisposeAsync()
        {
            if (Disposed) 
                return;
            Disposed = true;

            await DisposeAsyncCore();

            Dispose(disposing: false);
#pragma warning disable CA1816 // Dispose methods should call SuppressFinalize
            GC.SuppressFinalize(this);
#pragma warning restore CA1816 // Dispose methods should call SuppressFinalize
        }

        /// <summary>
        ///     Should not be called. Use DisposeAsync() when possible.
        /// </summary>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (!IsConcludeCalledByClient)
                {
                    lock (_messagesSyncRoot)
                    {
                        _contextStatusMessagesCollection.Add(new ContextStatusMessage
                        {
                            StateCode = ContextStateCodes.STATE_ABORTING
                        });
                    }
                }
                else
                {
                    CallbackWorkingTask_CancellationTokenSource.Cancel();
                }                

                // Dispose of the lists.
                foreach (ServerListRoot list in _listsManager)
                {
                    list.Dispose();
                }

                _listsManager.Clear();
            }
        }

        protected virtual async ValueTask DisposeAsyncCore()
        {
            if (!IsConcludeCalledByClient)
            {
                lock (_messagesSyncRoot)
                {
                    _contextStatusMessagesCollection.Add(new ContextStatusMessage
                    {
                        StateCode = ContextStateCodes.STATE_ABORTING
                    });
                }
            }
            else
            {
                CallbackWorkingTask_CancellationTokenSource.Cancel();
            }

            // Dispose of the lists.
            foreach (ServerListRoot list in _listsManager)
            {
                list.Dispose();
            }

            _listsManager.Clear();

            await _callbackWorkingTask;
        }

        /// <summary>
        ///   Invoked by the .NET Framework while doing heap managment (Finalize).
        /// </summary>
        ~ServerContext()
        {
            Dispose(false);
        }

        #endregion

        #region public functions

        public CancellationTokenSource CallbackWorkingTask_CancellationTokenSource { get; } = new CancellationTokenSource();

        public bool Disposed { get; private set; }

        public ILogger Logger { get; }

        public DataAccessServerWorkerBase ServerWorker { get; }

        /// <summary>
        ///   Application name handed to server when context was created.
        /// </summary>
        public string ClientApplicationName { get; }

        /// <summary>
        ///   Workstation name handed to server when context was created.
        /// </summary>
        public string ClientWorkstationName { get; }        

        /// <summary>
        ///   The negotiated timeout in milliseconds.
        /// </summary>
        public uint ContextTimeoutMs { get; }

        /// <summary>
        ///   User's culture, negotiated when context was created.
        /// </summary>
        public CultureInfo CultureInfo { get; }

        public string SystemNameToConnect { get; }

        public CaseInsensitiveOrderedDictionary<string?> ContextParams { get; private set; }

        public ClaimsPrincipal? User { get; set; }

        public event EventHandler ContextParamsChanged = delegate { };

        /// <summary>
        ///    Context identifier != ""
        /// </summary>
        public string ContextId { get; }        

        public ServerListRoot[] Lists
        {
            get
            {
                if (Disposed)
                    return new ServerListRoot[0];

                return _listsManager.ToArray();
            }
        }        

        /// <summary>
        ///    UTC
        /// </summary>
        public DateTime LastClientKeepAlive
        {
            get => new DateTime(Interlocked.Read(ref _lastClientKeepAlive_Ticks), DateTimeKind.Utc);
            set => Interlocked.Exchange(ref _lastClientKeepAlive_Ticks, value.Ticks);
        }

        public DateTime LastContextStatusMessage_STATE_OPERATIONAL { get; set; } = DateTime.MinValue;

        /// <summary>
        ///     Did the client call Conclude(...)
        /// </summary>
        public bool IsConcludeCalledByClient { get; set; }        

        public void UpdateContextParams(CaseInsensitiveOrderedDictionary<string?> contextParams)
        {
            ContextParams = contextParams;
            ContextParamsChanged(this, EventArgs.Empty);
        }

        public void DoWork(DateTime nowUtc, CancellationToken token)
        {
            if (Disposed)
                return;

            foreach (var list in _listsManager)
            {
                try
                {
                    list.DoWork(nowUtc, token);
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "list.DoWork() Error.");
                }
            }

            if (nowUtc - LastContextStatusMessage_STATE_OPERATIONAL >= TimeSpan.FromMilliseconds(5000))
            {
                if (!IsConcludeCalledByClient)
                {
                    AddCallbackMessage(
                            new ContextStatusMessage
                            {
                                StateCode = ContextStateCodes.STATE_OPERATIONAL
                            });
                    LastContextStatusMessage_STATE_OPERATIONAL = nowUtc;
                }
            }
        }               

        public async Task<List<Utils.DataAccess.AliasResult>?> WriteElementValuesAsync(uint listServerAlias, ReadOnlyMemory<byte> elementValuesCollectionBytes)
        {
            ServerListRoot? serverList;

            if (!_listsManager.TryGetValue(listServerAlias, out serverList))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Incorrect listServerAlias."));
            }

            return await serverList.WriteElementValuesAsync(elementValuesCollectionBytes);
        }

        public List<Utils.DataAccess.EventIdResult> AckAlarms(uint listServerAlias, string operatorName, string comment,
            IEnumerable<Ssz.Utils.DataAccess.EventId> eventIdsToAck)
        {
            ServerListRoot? serverList;

            if (!_listsManager.TryGetValue(listServerAlias, out serverList))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Incorrect listServerAlias."));
            }

            return serverList.AckAlarms(operatorName, comment, eventIdsToAck);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="listServerAlias"></param>
        /// <returns></returns>
        public void TouchList(uint listServerAlias)
        {
            ServerListRoot? serverList;

            if (!_listsManager.TryGetValue(listServerAlias, out serverList))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Incorrect listServerAlias."));
            }

            serverList.TouchList();
        }

        public async Task<ReadOnlyMemory<byte>> PassthroughAsync(string recipientPath, string passthroughName, ReadOnlyMemory<byte> dataToSend)
        {
            return await ServerWorker.PassthroughAsync(this, recipientPath, passthroughName, dataToSend);
        }

        public string LongrunningPassthrough(string recipientPath, string passthroughName, ReadOnlyMemory<byte> dataToSend)
        {
            return ServerWorker.LongrunningPassthrough(this, recipientPath, passthroughName, dataToSend);
        }

        public void LongrunningPassthroughCancel(string jobId)
        {
            ServerWorker.LongrunningPassthroughCancel(this, jobId);
        }

        public bool UserIsValid(ClaimsPrincipal? user)
        {            
            var contextOwnerId = ProtobufHelper.GetOwnerId(User);
            if (String.IsNullOrEmpty(contextOwnerId))
                return true;

            var ownerId = ProtobufHelper.GetOwnerId(user);
            return String.Equals(ownerId, contextOwnerId, StringComparison.InvariantCultureIgnoreCase);
        }

        #endregion

        #region protected functions

        /// <summary>
        ///   This method is used to validate the selected LocalId.  
        ///   It will default to 0x409 (US English) if not in the 
        ///   supported list.  This method may be overridden if 
        ///   an alternative validation is desired.
        /// </summary>
        /// <param name = "requestedServerCultureName"></param>
        /// <returns></returns>
        protected CultureInfo ValidateCultureName(string requestedServerCultureName)
        {            
            return CultureHelper.GetCultureInfo(requestedServerCultureName);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="requestedServerContextTimeoutMs"></param>
        /// <returns></returns>
        protected uint ValidateContextTimeout(uint requestedServerContextTimeoutMs)
        {            
            if (requestedServerContextTimeoutMs < 9 * 1000) 
                requestedServerContextTimeoutMs = 9 * 1000; // The minimum timeout is nine seconds.
            if (requestedServerContextTimeoutMs > 7 * 24 * 60 * 60 * 1000) 
                requestedServerContextTimeoutMs = 7 * 24 * 60 * 60 * 1000; // The maximum timeout is 1 week.
            return requestedServerContextTimeoutMs;
        }        

        #endregion

        #region private fields                

        /// <summary>
        ///   The collection of lists for this context.
        /// </summary>
        private ObjectManager<ServerListRoot> _listsManager = new ObjectManager<ServerListRoot>(20);

        private long _lastClientKeepAlive_Ticks;

        #endregion
    }
}