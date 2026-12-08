using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace JiYuToolbox
{
    internal sealed class CancelToken
    {
        public volatile bool IsSet;
    }
}
