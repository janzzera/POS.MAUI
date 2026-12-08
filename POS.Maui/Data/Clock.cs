using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace POS.Maui.Data
{
    public static class Clock
    {
        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static DateTimeOffset ToLocal(long ms) =>
            DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime();
    }
}
