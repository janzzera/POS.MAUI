
namespace POS.Maui.Data.Schema
{
    internal static class Migrations
    {
        /// Index 0 → upgrades DB to version 1, index 1 → version 2, ...
        /// RULE: never edit a migration that has shipped to a device. Append a new one.
        public static readonly string[][] All =
            [
                V1_Initial.Statements,
            // V2_Something.Statements,
            ];

        public static int LatestVersion => All.Length;
    }
}
