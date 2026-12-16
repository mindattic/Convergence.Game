using System.Globalization;

namespace Convergence.Core
{
    /// <summary>Number parsing that reads "1.5" the same on every device locale (query strings, command lines, saves).</summary>
    public static class InvariantParse
    {
        public static bool TryFloat(string s, out float value) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        public static bool TryDouble(string s, out double value) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
