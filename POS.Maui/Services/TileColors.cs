
namespace POS.Maui.Services
{
    public static class TileColors
    {
        // 12 = 2 rows of 6 swatches in the form. Chosen to evoke real produce.
        public static readonly string[] Palette =
        [
            "#E53935", // tomato red
            "#8E24AA", // red onion
            "#5E35B1", // eggplant
            "#2E7D32", // kangkong / leafy dark
            "#43A047", // pechay green
            "#7CB342", // cabbage light green
            "#C0CA33", // calamansi lime
            "#FDD835", // corn / squash yellow
            "#FB8C00", // carrot orange
            "#C8A165", // potato tan
            "#6D4C41", // ginger / brown
            "#EFEBE9", // garlic off-white
        ];

        private static readonly Color Dark = Color.FromArgb("#111111");

        /// Picks near-black or white, whichever has the higher WCAG contrast against the tile.
        public static Color TextOn(Color bg)
        {
            static double Lin(float c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            var l = 0.2126 * Lin(bg.Red) + 0.7152 * Lin(bg.Green) + 0.0722 * Lin(bg.Blue);
            return (l + 0.05) / 0.05 >= 1.05 / (l + 0.05) ? Dark : Colors.White;
        }
    }
}
