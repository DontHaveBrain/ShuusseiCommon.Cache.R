using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShuseiCommon.Common.RedisCache.Entity;
using ShuseiCommon.DependencyInjection;
using ShuseiCommon.HelpCommon;
using ShuseiCommon.HTTP.DefineHttpInteraction;
using StackExchange.Redis;
using System.Collections.Concurrent;

namespace ShuseiCommon.Common.RedisCache
{
    [Injection(type = typeof(RCache), serviceLifetime = ServiceLifetime.Singleton)]
    public class RedisCache : RCache
    {
        private readonly ConfigurationOptions _configurationOptions;
        private readonly ILogger<RedisCache> _log;

        // 使用 Lazy<T> 实现线程安全的延迟初始化，避免 lock 性能问题
        private readonly Lazy<ConnectionMultiplexer> _lazyConnection;

        // 全局连接缓存，确保相同配置共享连接
        private static readonly ConcurrentDictionary<string, Lazy<ConnectionMultiplexer>> ConnectionCache
            = new ConcurrentDictionary<string, Lazy<ConnectionMultiplexer>>();

        public RedisCache(ILogger<RedisCache> log, IConfiguration configuration)
        {
            var redisconfig = configuration.GetSection("Redis").Get<RCacheOption>();
            if (redisconfig == null)
            {
                throw new Exception("Redis配置为空");
            }
            _configurationOptions = ConfigurationOptions.Parse(redisconfig.Conbing());
            _log = log;
            _lazyConnection = GetOrCreateLazyConnection(_configurationOptions);
        }

        public RedisCache(string sectionName, ILogger<RedisCache> log, IConfiguration configuration)
        {
            var redisconfig = configuration.GetSection(sectionName).Get<RCacheOption>();
            if (redisconfig == null)
            {
                throw new Exception("Redis配置为空");
            }
            _configurationOptions = ConfigurationOptions.Parse(redisconfig.Conbing());
            _log = log;
            _lazyConnection = GetOrCreateLazyConnection(_configurationOptions);
        }

        public RedisCache(ConfigurationOptions configurationOptions, ILogger<RedisCache> log)
        {
            _configurationOptions = configurationOptions;
            _log = log;
            _lazyConnection = GetOrCreateLazyConnection(_configurationOptions);
        }

        /// <summary>
        /// 获取或创建 Lazy 连接（线程安全，无锁高性能）
        /// </summary>
        private Lazy<ConnectionMultiplexer> GetOrCreateLazyConnection(ConfigurationOptions options)
        {
            var cacheKey = options.ToString();
            return ConnectionCache.GetOrAdd(cacheKey, _ =>
                new Lazy<ConnectionMultiplexer>(() =>
                {
                    try
                    {
                        var connection = ConnectionMultiplexer.Connect(options);
                        connection.ConnectionFailed += (sender, args) =>
                        {
                            _log.LogError("Redis连接失败: {EndPoint}, {FailureType}", args.EndPoint, args.FailureType);
                        };
                        connection.ConnectionRestored += (sender, args) =>
                        {
                            _log.LogInformation("Redis连接恢复: {EndPoint}", args.EndPoint);
                        };
                        return connection;
                    }
                    catch (Exception ex)
                    {
                        _log.LogError(ex, "Redis连接初始化失败: {ClientName}", options.ClientName);
                        throw;
                    }
                }, LazyThreadSafetyMode.ExecutionAndPublication));
        }

        /// <summary>
        /// 获取 Redis 连接（线程安全，延迟初始化）
        /// </summary>
        private ConnectionMultiplexer Connection
        {
            get
            {
                var connection = _lazyConnection.Value;
                if (!connection.IsConnected)
                {
                    _log.LogWarning("Redis连接已断开，尝试重新连接...");
                    // 移除旧的缓存，下次访问时重新创建
                    var cacheKey = _configurationOptions.ToString();
                    ConnectionCache.TryRemove(cacheKey, out _);
                    throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis连接已断开");
                }
                return connection;
            }
        }

        /// <summary>
        /// 获取数据库实例
        /// </summary>
        private IDatabase GetDatabase() => Connection.GetDatabase();

        #region 原生异步实现

        public async Task<Result<string>> Add(string key, object value, int keepTime = 3600)
        {
            try
            {
                var db = GetDatabase();
                string serializedValue = value.ToJson();

                bool result;
                if (keepTime <= 0)
                {
                    result = await db.StringSetAsync(key, serializedValue);
                }
                else
                {
                    result = await db.StringSetAsync(key, serializedValue, TimeSpan.FromSeconds(keepTime));
                }

                return result
                    ? Result<string>.Success($"添加成功: {key}")
                    : Result<string>.Fail("添加失败");
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis Add 失败: {Key}", key);
                return Result<string>.Fail(ex.Message);
            }
        }

        public async Task<Result<string>> Delete(string key)
        {
            try
            {
                var db = GetDatabase();
                var result = await db.KeyDeleteAsync(key);
                return new Result<string>
                {
                    status = result ? 1 : 0,
                    Data = result ? "删除成功" : "删除失败"
                };
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis Delete 失败: {Key}", key);
                return Result<string>.Fail(ex.Message);
            }
        }

        public async Task<Result<T>> Get<T>(string key)
        {
            try
            {
                var db = GetDatabase();
                RedisValue value = await db.StringGetAsync(key);

                if (!value.HasValue)
                {
                    return Result<T>.Fail("键没有找到");
                }

                string redisJson = value!;
                try
                {
                    T? deserializedValue = redisJson.ToObject<T>();
                    if (deserializedValue == null)
                    {
                        return Result<T>.Fail("反序列化结果为空");
                    }
                    return Result<T>.Success(deserializedValue);
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Redis 反序列化失败: {Key}, Json: {Json}", key, redisJson);
                    return Result<T>.Fail($"反序列化失败: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis Get 失败: {Key}", key);
                return Result<T>.Fail(ex.Message);
            }
        }

        public async Task<Result<string>> Update(string key, object value, int keepTime = 3600)
        {
            try
            {
                var db = GetDatabase();
                string serializedValue = value.ToJson();
                var result = await db.StringSetAsync(key, serializedValue, TimeSpan.FromSeconds(keepTime));

                return new Result<string>
                {
                    status = result ? 1 : 0,
                    Data = result ? $"更新成功: {key}" : "更新失败"
                };
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis Update 失败: {Key}", key);
                return Result<string>.Fail($"更新失败: {ex.Message}");
            }
        }

        #endregion

        #region 扩展方法（可选）

        /// <summary>
        /// 检查键是否存在
        /// </summary>
        public async Task<Result<bool>> ExistsAsync(string key)
        {
            try
            {
                var db = GetDatabase();
                var exists = await db.KeyExistsAsync(key);
                return Result<bool>.Success(exists);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis Exists 失败: {Key}", key);
                return Result<bool>.Fail(ex.Message);
            }
        }

        /// <summary>
        /// 设置键的过期时间
        /// </summary>
        public async Task<Result<bool>> SetExpireAsync(string key, int seconds)
        {
            try
            {
                var db = GetDatabase();
                var result = await db.KeyExpireAsync(key, TimeSpan.FromSeconds(seconds));
                return Result<bool>.Success(result);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis SetExpire 失败: {Key}", key);
                return Result<bool>.Fail(ex.Message);
            }
        }

        /// <summary>
        /// 获取键的剩余过期时间
        /// </summary>
        public async Task<Result<TimeSpan?>> GetTimeToLiveAsync(string key)
        {
            try
            {
                var db = GetDatabase();
                var ttl = await db.KeyTimeToLiveAsync(key);
                return Result<TimeSpan?>.Success(ttl);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Redis GetTTL 失败: {Key}", key);
                return Result<TimeSpan?>.Fail(ex.Message);
            }
        }

        #endregion
    }
}
