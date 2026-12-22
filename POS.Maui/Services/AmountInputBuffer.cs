using System.Globalization;

namespace POS.Maui.Services
{
    public sealed class AmountInputBuffer
    {
        private const int MaxWholeDigits = 5;   
        private const int MaxDecimals = 2;     
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public int MaxCents { get; set; } = 9_999_999;

        public string Text { get; private set; } = "";
        public bool IsEmpty => Text.Length == 0;
        public string Display => IsEmpty ? "0" : Text;

        public int? Cents
        {
            get { var c = ToCents(Text); return c > 0 ? (int)c : null; }
        }

        public void Clear() => Text = "";

        public bool Press(char key)
        {
            string next;
            if (key == '.')
            {
                if (Text.Contains('.')) return false;
                next = IsEmpty ? "0." : Text + ".";
            }
            else if (char.IsAsciiDigit(key))
            {
                next = Text == "0" ? key.ToString() : Text + key;  
            }
            else return false;

            return TryApply(next);
        }

        public void Backspace()
        {
            if (!IsEmpty) Text = Text[..^1];
        }

        public bool Set(int cents)
        {
            if (cents <= 0) return false;
            int whole = cents / 100, frac = cents % 100;
            var s = frac == 0 ? whole.ToString(Inv)
                  : frac % 10 == 0 ? $"{whole}.{frac / 10}"
                  : $"{whole}.{frac:00}";
            return TryApply(s);
        }

        private bool TryApply(string next)
        {
            if (!IsWellFormed(next) || ToCents(next) > MaxCents) return false;
            Text = next;
            return true;
        }

        private static bool IsWellFormed(string s)
        {
            var dot = s.IndexOf('.');
            var whole = dot < 0 ? s : s[..dot];
            var frac = dot < 0 ? "" : s[(dot + 1)..];
            return whole.Length <= MaxWholeDigits && frac.Length <= MaxDecimals;
        }

        private static long ToCents(string s)
        {
            if (s.Length == 0) return 0;
            var dot = s.IndexOf('.');
            var whole = dot < 0 ? s : s[..dot];
            var frac = (dot < 0 ? "" : s[(dot + 1)..]).PadRight(MaxDecimals, '0');
            return (whole.Length == 0 ? 0 : long.Parse(whole, Inv)) * 100 + long.Parse(frac, Inv);
        }
    }
}
