using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ShuseiCommon.Common.RedisCache.Entity
{
    public class RCacheOption
    {
        /// <summary>
        /// 名称，用来标识连接选项
        /// </summary>
        public string ClientName { get; set; } = "Default";
        /// <summary>
        /// 超级管理权限,false
        /// </summary>
        public bool AllowAdmin { get; set; } = false;
        /// <summary>
        /// 端口号
        /// </summary>
        public string EndPoints { get; set; } = "127.0.0.1:6379";
        /// <summary>
        /// 密码
        /// </summary>
        public string Password { get; set; } = "";
        /// <summary>
        /// 连接重试次数,3
        /// </summary>
        public int ConnectRetry { get; set; } = 3;
        /// <summary>
        /// 连接超时时间,毫秒10000
        /// </summary>
        public int ConnectTimeout { get; set; } = 10000;
        /// <summary>
        /// 连接超时是否抛出异常,true
        /// </summary>
        public bool AbortOnConnectFail { get; set; } = true;
        /// <summary>
        /// 默认数据库索引
        /// </summary>
        public int DefaultDatabase { get; set; } = 0;
        /// <summary>
        /// 是否加密,默认false
        /// </summary>
        public bool Ssl { get; set; } = false;
        public string Conbing()
        {
            var connectgString = $"{EndPoints},allowAdmin={AllowAdmin.ToString()},connectRetry={ConnectRetry.ToString()},connectTimeout={ConnectTimeout.ToString()},password={Password},defaultDatabase={DefaultDatabase},ssl={Ssl.ToString()},abortConnect=false";
            return connectgString;
        }
    }
}
