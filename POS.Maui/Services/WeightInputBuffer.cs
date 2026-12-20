using System.Globalization;

namespace POS.Maui.Services
{
    public enum WeightUnit { Grams, Kilograms }

    public sealed class WeightInputBuffer
    {
        public const int MaxGrams = 50_000;      
        private const int MaxGramDigits = 5;     
        private const int MaxKgWholeDigits = 2;   
        private const int MaxKgDecimals = 3;     
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Text { get; private set; } = "";
        public WeightUnit Unit { get; private set; } = WeightUnit.Grams;

        public bool IsEmpty => Text.Length == 0;
        public string Display => IsEmpty ? "0" : Text;

        public int? Grams
        {
            get { var g = ToGrams(Text, Unit); return g > 0 ? (int)g : null; }
        }

        public void Clear()
        {
            Text = "";
            Unit = WeightUnit.Grams;
        }

        public bool Press(char key)
        {
            string next;
            var unit = Unit;

            if (key == '.')
            {
                if (Text.Contains('.')) return false;
                unit = WeightUnit.Kilograms;              
                next = IsEmpty ? "0." : Text + ".";
            }
            else if (char.IsAsciiDigit(key))
            {
                next = Text == "0" ? key.ToString() : Text + key;  
            }
            else return false;

            return TryApply(next, unit);
        }

        public void Backspace()
        {
            if (IsEmpty) return;
            Text = Text[..^1];
            if (IsEmpty) Unit = WeightUnit.Grams;    
        }

        public bool SetUnit(WeightUnit unit)
        {
            if (unit == Unit) return true;

            var next = unit == WeightUnit.Grams && Text.Contains('.')
                ? ToGrams(Text, Unit).ToString(Inv)
                : Text;
            if (next == "0") next = "";

            return TryApply(next, unit);
        }


        private bool TryApply(string next, WeightUnit unit)
        {
            if (!IsWellFormed(next, unit) || ToGrams(next, unit) > MaxGrams) return false;
            Text = next;
            Unit = unit;
            return true;
        }

        private static bool IsWellFormed(string s, WeightUnit unit)
        {
            var dot = s.IndexOf('.');
            if (unit == WeightUnit.Grams) return dot < 0 && s.Length <= MaxGramDigits;

            var whole = dot < 0 ? s : s[..dot];
            var frac = dot < 0 ? "" : s[(dot + 1)..];
            return whole.Length <= MaxKgWholeDigits && frac.Length <= MaxKgDecimals;
        }

        private static long ToGrams(string s, WeightUnit unit)
        {
            if (s.Length == 0) return 0;
            if (unit == WeightUnit.Grams) return long.Parse(s, Inv);

            var dot = s.IndexOf('.');
            var whole = dot < 0 ? s : s[..dot];
            var frac = (dot < 0 ? "" : s[(dot + 1)..]).PadRight(MaxKgDecimals, '0');
            return (whole.Length == 0 ? 0 : long.Parse(whole, Inv)) * 1000 + long.Parse(frac, Inv);
        }
    }
}
