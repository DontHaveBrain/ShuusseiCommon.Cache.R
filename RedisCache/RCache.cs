using ShuseiCommon.HTTP.DefineHttpInteraction;

namespace ShuseiCommon.Common.RedisCache
{

    public interface RCache
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="keepTime">保持时间默认为3600秒,如果小于0则永久储存</param>
        /// <returns></returns>
        Task<Result<string>> Add(string key, object value, int keepTime = 60 * 60 * 1);
        /// <summary>
        /// 
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="keepTime">保持时间默认为3600秒</param>
        /// <returns></returns>
        Task<Result<string>> Update(string key, object value, int keepTime = 60 * 60 * 1);
        /// <summary>
        /// 删除某个键
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        Task<Result<string>> Delete(string key);
        /// <summary>
        /// 
        /// </summary>
        /// <typeparam name="T">储存对象的类型</typeparam>
        /// <param name="key"></param>
        /// <returns></returns>
        Task<Result<T>> Get<T>(string key);
    }
}
