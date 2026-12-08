using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace POS.Maui.Data
{
    public static class Ids
    {
        public static string New() => Guid.CreateVersion7().ToString();
    }
}
