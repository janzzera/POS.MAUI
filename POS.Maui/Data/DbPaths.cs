using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace POS.Maui.Data
{
    public static class DbPaths
    {
        public static String Main => Path.Combine(FileSystem.AppDataDirectory, "vegpos.db3");
    }
}
